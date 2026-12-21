using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services;
using LOA.Services.Scripting;
using LOA.State;
using LOA.Systems.Bands;

namespace LOA.Systems.Landing
{
    /// <summary>Why the player can't found or abandon a realm right now (C24). None means they can.</summary>
    public enum LandingBlock
    {
        None,

        /// <summary>The Landing switch is off in Mod Options.</summary>
        Off,

        /// <summary>No campaign, or no player clan.</summary>
        NoGame,

        /// <summary>Founding needs an adventurer company; the clan is already landed.</summary>
        AlreadyLanded,

        /// <summary>Abandoning needs a landed clan; the clan is already an adventurer.</summary>
        AlreadyAdventurer,

        /// <summary>Founding needs a clan that answers to no liege. A vassal or a ruler can't.</summary>
        Sworn,

        InEncounter,

        Prisoner,

        /// <summary>A ruler must settle the kingdom's votes before giving up the throne, as vanilla asks.</summary>
        PendingDecisions,

        /// <summary>The ruler who made a vassal offer can't take the oath now: gone, at war with the player, or estranged.</summary>
        OfferClosed,
    }

    /// <summary>What the game should do after a change landing heard about.</summary>
    public enum LandingReaction
    {
        None,

        /// <summary>The clan became landed. The service has told the player.</summary>
        Landed,

        /// <summary>An independent adventurer took a fief. The service has pointed them at Found a realm.</summary>
        FoundHint,

        /// <summary>A landed clan lost its last town or castle. The caller offers the realm_lost event.</summary>
        RealmLost,
    }

    /// <summary>
    /// Landing (C24, roadmap phase 9). An adventurer company becomes landed by founding a realm, by the game's own
    /// kingdom creation, or by being granted a town or castle as a vassal. A landed clan becomes an adventurer again by
    /// abandoning its realm, which the game offers when it loses its last fief. Landed or not is the adventurer flag
    /// in <see cref="AdventurerState"/>, which the recruitment lockdown, provisions, adventurer wages, band shaping,
    /// the camp's bonuses and the contract board already read, so clearing it switches recruitment back on and ends
    /// the adventurer's bonuses, and setting it brings them back. Artifacts, trait bonuses and bands are kept either
    /// way. Plain C#: the game is behind <see cref="IRealmWorld"/>. A new, stateless service each time.
    /// </summary>
    public sealed class LandingService
    {
        public const string SystemName = "Landing";

        /// <summary>The event offered when a landed clan loses its last town or castle.</summary>
        public const string RealmLostEventId = "loa:realm_lost";

        private readonly IRealmWorld _realm;
        private readonly AdventurerState _adventurers;
        private readonly BandLedger? _ledger;
        private readonly ITroopWorld? _troops;
        private readonly Action<ScriptLine>? _notify;

        /// <param name="ledger">The player's bands, or null when bands are off: then no one leaves on abandoning.</param>
        public LandingService(IRealmWorld realm, AdventurerState adventurers, bool enabled, BandLedger? ledger = null, ITroopWorld? troops = null,
            Action<ScriptLine>? notify = null)
        {
            _realm = realm ?? throw new ArgumentNullException(nameof(realm));
            _adventurers = adventurers ?? throw new ArgumentNullException(nameof(adventurers));
            Enabled = enabled;
            _ledger = ledger;
            _troops = troops;
            _notify = notify;
        }

        public bool Enabled { get; }

        public IRealmWorld Realm => _realm;

        /// <summary>True when the player's clan is an adventurer company.</summary>
        public bool IsAdventurer => _adventurers.IsAdventurer(_realm.PlayerClanId);

        /// <summary>Whether the player can found a realm now, leaving out the costs and the fief the decision asks for.</summary>
        public LandingBlock CanFound()
        {
            if (!Enabled)
            {
                return LandingBlock.Off;
            }

            if (_realm.PlayerClanId == null)
            {
                return LandingBlock.NoGame;
            }

            if (!IsAdventurer)
            {
                return LandingBlock.AlreadyLanded;
            }

            var standing = _realm.Standing;
            if (standing == RealmStanding.Vassal || standing == RealmStanding.Ruler)
            {
                return LandingBlock.Sworn;
            }

            return Free();
        }

        /// <summary>Whether the player can abandon their realm now.</summary>
        public LandingBlock CanAbandon()
        {
            if (!Enabled)
            {
                return LandingBlock.Off;
            }

            if (_realm.PlayerClanId == null)
            {
                return LandingBlock.NoGame;
            }

            if (IsAdventurer)
            {
                return LandingBlock.AlreadyAdventurer;
            }

            var free = Free();
            if (free != LandingBlock.None)
            {
                return free;
            }

            return _realm.Standing == RealmStanding.Ruler && _realm.HasPendingRealmDecisions ? LandingBlock.PendingDecisions : LandingBlock.None;
        }

        /// <summary>
        /// Founds a realm and makes the clan landed, then asks the player for the realm's name. The flag is cleared
        /// first, so the game's own kingdom-created event finds a landed clan and says nothing more.
        /// </summary>
        public EffectResult Found()
        {
            var block = CanFound();
            if (block != LandingBlock.None)
            {
                return EffectResult.Skipped(Explain(block));
            }

            var clan = _realm.PlayerClanId!;
            _adventurers.Set(clan, false);
            if (!_realm.FoundRealm(out var name, out var reason))
            {
                _adventurers.Set(clan, true);
                return EffectResult.Skipped(reason);
            }

            LoaLog.Info(SystemName, $"Founded {name}; {clan} is landed");
            _notify?.Invoke(new ScriptLine(
                "{=loa_landing_founded}{REALM} is founded and your company is landed. Towns and villages will raise men for you again, and the adventurer's camp is kept, its bonuses easing to a quarter over a month.",
                true, ("REALM", name)));
            _realm.AskRealmName();
            return EffectResult.Done($"Founded {name}; the clan is landed");
        }

        /// <summary>
        /// Gives up adventuring without taking a realm: the clan becomes landed at once and plays the vanilla way, recruiting
        /// through towns and villages and eating real food, with the camp kept at a quarter. Needs no fief or kingdom. Abandon
        /// your realm is the way back to the road.
        /// </summary>
        public EffectResult GiveUpAdventuring()
        {
            var block = CanFound();
            if (block != LandingBlock.None)
            {
                return EffectResult.Skipped(Explain(block));
            }

            var clan = _realm.PlayerClanId!;
            _adventurers.Set(clan, false);
            LoaLog.Info(SystemName, $"{clan} gave up adventuring; landed");
            _notify?.Invoke(new ScriptLine(
                "{=loa_landing_gave_up}You give up the adventurer's road. Towns and villages raise men for you again and the company eats the vanilla way. The camp is kept, its bonuses easing to a quarter over a month. Abandon your realm, from the Decisions tab, takes you back to the road.",
                true));
            return EffectResult.Done($"{clan} gave up adventuring; the clan is landed");
        }

        /// <summary>
        /// Gives up the realm: the throne, the kingdom and every town and castle. Men not in a band leave, and the clan is
        /// an adventurer company again. The flag is set first, so losing the fiefs on the way doesn't offer realm_lost.
        /// </summary>
        public EffectResult Abandon(string? successorId = null)
        {
            var block = CanAbandon();
            if (block != LandingBlock.None)
            {
                return EffectResult.Skipped(Explain(block));
            }

            var clan = _realm.PlayerClanId!;
            var realm = _realm.RealmName;
            _adventurers.Set(clan, true);
            if (!_realm.LeaveRealm(successorId, out var given, out var reason))
            {
                _adventurers.Set(clan, false);
                return EffectResult.Skipped(reason);
            }

            var left = DismissUnbanded();
            LoaLog.Info(SystemName, $"{clan} gave up {realm ?? "its lands"}: {given} fief(s) given away after leaving, {left} unbanded men left; adventurer again");
            _notify?.Invoke(new ScriptLine(
                "{=loa_landing_abandoned}You give up your lands and titles and take to the road again. {MEN} men without a band leave the company.",
                false, ("MEN", left.ToString(System.Globalization.CultureInfo.InvariantCulture))));
            return EffectResult.Done($"Abandoned {realm ?? "the clan's lands"}; {left} unbanded men left; the clan is an adventurer");
        }

        /// <summary>Puts the "Who takes the realm?" dilemma up. Its options abandon the realm to the one chosen, through <see cref="Abandon"/>.</summary>
        public EffectResult AskToAbandon()
        {
            var block = CanAbandon();
            if (block != LandingBlock.None)
            {
                return EffectResult.Skipped(Explain(block));
            }

            // Nothing to hand over (no crown, no towns): a clan that only gave up adventuring goes back to the road at once.
            if (_realm.FiefCount == 0 && _realm.Standing != RealmStanding.Ruler)
            {
                return Abandon();
            }

            return _realm.AskSuccessor(_realm.Successors(), out var reason)
                ? EffectResult.Done("Asked the player who gets the realm")
                : EffectResult.Skipped(reason);
        }

        /// <summary>
        /// Whether the player can swear fealty to the kingdom this hero rules now (batch 7 note 3): Landing is on, the clan
        /// is an adventurer company sworn to no one (a mercenary contract is fine), the player is free, and the ruler's
        /// kingdom could still make the offer.
        /// </summary>
        public LandingBlock CanSwearFealty(string? rulerId)
        {
            var block = CanFound();
            if (block != LandingBlock.None)
            {
                return block;
            }

            var kingdom = rulerId == null ? null : _realm.Kingdoms.FirstOrDefault(k => k.RulerId == rulerId);
            return kingdom != null && VassalOffers.CanOffer(kingdom) ? LandingBlock.None : LandingBlock.OfferClosed;
        }

        /// <summary>Swears the company to the kingdom this hero rules, as a vassal. The clan is landed.</summary>
        public EffectResult SwearFealty(string? rulerId)
        {
            var block = CanSwearFealty(rulerId);
            if (block != LandingBlock.None)
            {
                return EffectResult.Skipped(Explain(block));
            }

            if (!_realm.SwearFealty(rulerId!, out var realmName, out var reason))
            {
                return EffectResult.Skipped(reason);
            }

            // Joining a kingdom lands the clan through OnSworeFealty; a mercenary sworn to its own employer joins no new
            // kingdom, so land it here as well. OnSworeFealty does nothing the second time.
            OnSworeFealty(realmName);
            return EffectResult.Done($"Swore fealty to {realmName}; the clan is landed");
        }

        /// <summary>A kingdom was created. When the player rules it and is still an adventurer (vanilla's own way, through a governor), the clan becomes landed at no LOA cost.</summary>
        public LandingReaction OnKingdomCreated(bool playerRules, string realmName)
        {
            if (!Enabled || !playerRules || _realm.PlayerClanId == null || !IsAdventurer)
            {
                return LandingReaction.None;
            }

            _adventurers.Set(_realm.PlayerClanId, false);
            LoaLog.Info(SystemName, $"The game founded {realmName} for the player; {_realm.PlayerClanId} is landed");
            _notify?.Invoke(new ScriptLine(
                "{=loa_landing_founded}{REALM} is founded and your company is landed. Towns and villages will raise men for you again, and the adventurer's camp is kept, its bonuses easing to a quarter over a month.",
                true, ("REALM", realmName)));
            return LandingReaction.Landed;
        }

        /// <summary>
        /// The player's clan gained a town or castle. A vassal who gains one, granted or captured, becomes landed (a
        /// vassal holding a fief can't be a free company). An independent company (or a mercenary) that holds one stays
        /// an adventurer and is pointed at Found a realm.
        /// </summary>
        public LandingReaction OnFiefGained(FiefGain how, string settlementName)
        {
            if (!Enabled || _realm.PlayerClanId == null || !IsAdventurer)
            {
                return LandingReaction.None;
            }

            switch (_realm.Standing)
            {
                case RealmStanding.Vassal:
                case RealmStanding.Ruler:
                    _adventurers.Set(_realm.PlayerClanId, false);
                    LoaLog.Info(SystemName, $"{_realm.PlayerClanId} holds {settlementName} as a vassal; landed");
                    _notify?.Invoke(new ScriptLine(
                        "{=loa_landing_granted}With {SETTLEMENT} in your hands you are a landed lord. Towns and villages will raise men for you again, and the adventurer's camp is kept, its bonuses easing to a quarter over a month.",
                        true, ("SETTLEMENT", settlementName)));
                    return LandingReaction.Landed;
                case RealmStanding.Independent:
                case RealmStanding.Mercenary:
                    LoaLog.Info(SystemName, $"{_realm.PlayerClanId} holds {settlementName} as an adventurer; pointed at Found a realm");
                    _notify?.Invoke(new ScriptLine(
                        "{=loa_landing_found_hint}{SETTLEMENT} is yours. To rule it as a lord, found a realm from the Decisions tab of the camp screen.",
                        true, ("SETTLEMENT", settlementName)));
                    return LandingReaction.FoundHint;
                default:
                    return LandingReaction.None;
            }
        }

        /// <summary>
        /// Batch 4 note 1: the player swore fealty to a kingdom as its vassal (vanilla's oath, or a defection). An oath
        /// ends the free company: the clan is landed and plays the vanilla way. A mercenary contract is not an oath and
        /// leaves the company as it was.
        /// </summary>
        public LandingReaction OnSworeFealty(string realmName)
        {
            if (!Enabled || _realm.PlayerClanId == null || !IsAdventurer)
            {
                return LandingReaction.None;
            }

            _adventurers.Set(_realm.PlayerClanId, false);
            LoaLog.Info(SystemName, $"{_realm.PlayerClanId} swore fealty to {realmName}; landed");
            _notify?.Invoke(new ScriptLine(
                "{=loa_landing_sworn}You are sworn to {REALM}. Your free company is now a lord's household: towns and villages raise men for you again, and the adventurer's camp is kept, its bonuses easing to a quarter over a month. To take to the road again, give up your holdings from the camp menu.",
                true, ("REALM", realmName)));
            return LandingReaction.Landed;
        }

        /// <summary>
        /// When a campaign loads: a clan still flagged as an adventurer that rules a kingdom, or is sworn to one as a
        /// vassal, is landed. This settles saves from before LOA or from before C24, where the flag was set regardless,
        /// and (batch 4) saves where the player swore fealty while still an adventurer.
        /// </summary>
        public LandingReaction SettleOnLoad() => Settle(true);

        /// <summary>
        /// Lands a clan still flagged as an adventurer that rules a kingdom or is sworn to one as a vassal. Run on load,
        /// when the player joins or founds a kingdom, and each day, so a route the events above miss (an oath that
        /// raised no event, a fief taken some other way) can't leave a vassal locked out of recruiting.
        /// </summary>
        public LandingReaction Settle(bool onLoad)
        {
            if (!Enabled || _realm.PlayerClanId == null || !IsAdventurer)
            {
                return LandingReaction.None;
            }

            var standing = _realm.Standing;
            if (standing != RealmStanding.Ruler && standing != RealmStanding.Vassal)
            {
                return LandingReaction.None;
            }

            _adventurers.Set(_realm.PlayerClanId, false);
            LoaLog.Info(SystemName, $"{_realm.PlayerClanId} is a {standing.ToString().ToLowerInvariant()} with {_realm.FiefCount} fief(s); landed{(onLoad ? " on load" : " on a check")}");
            _notify?.Invoke(new ScriptLine(
                "{=loa_landing_loaded}You hold lands of your own, so your company counts as landed. Towns and villages raise men for you, and the adventurer's camp bonuses don't apply.",
                true));
            return LandingReaction.Landed;
        }

        /// <summary>The player's clan lost a town or castle. A landed clan left with none is offered the road (realm_lost).</summary>
        public LandingReaction OnFiefLost()
        {
            if (!Enabled || _realm.PlayerClanId == null || IsAdventurer || _realm.FiefCount > 0)
            {
                return LandingReaction.None;
            }

            LoaLog.Info(SystemName, $"{_realm.PlayerClanId} lost its last town or castle");
            return LandingReaction.RealmLost;
        }

        /// <summary>Takes out of the party every regular man who isn't in a band. Heroes and prisoners stay. Returns how many left.</summary>
        public int DismissUnbanded()
        {
            if (_ledger == null || _troops == null)
            {
                return 0;
            }

            var left = 0;
            foreach (var pair in UnbandedMen(_ledger, _troops.PartyTroops()))
            {
                left += _troops.RemoveFromParty(pair.Key, pair.Value);
            }

            _ledger.Reconcile(_troops.GetPartyCount);
            return left;
        }

        /// <summary>For each troop in the party, how many are more than its bands hold. Troops with no band count in full.</summary>
        public static IReadOnlyDictionary<string, int> UnbandedMen(BandLedger ledger, IEnumerable<KeyValuePair<string, int>> partyTroops)
        {
            if (ledger == null)
            {
                throw new ArgumentNullException(nameof(ledger));
            }

            var banded = ledger.Bands.GroupBy(b => b.TroopId, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Sum(b => b.FullSize), StringComparer.Ordinal);
            var unbanded = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var pair in partyTroops ?? Enumerable.Empty<KeyValuePair<string, int>>())
            {
                banded.TryGetValue(pair.Key, out var room);
                var over = pair.Value - room;
                if (over > 0)
                {
                    unbanded[pair.Key] = unbanded.TryGetValue(pair.Key, out var had) ? had + over : over;
                }
            }

            return unbanded;
        }

        /// <summary>A block in plain English, for logs and the console.</summary>
        public static string Explain(LandingBlock block)
        {
            switch (block)
            {
                case LandingBlock.None: return "nothing stands in the way";
                case LandingBlock.Off: return "Landing is switched off in Mod Options";
                case LandingBlock.NoGame: return "there is no campaign";
                case LandingBlock.AlreadyLanded: return "the player's clan is already landed";
                case LandingBlock.AlreadyAdventurer: return "the player's clan is already an adventurer company";
                case LandingBlock.Sworn: return "the player's clan is sworn to a kingdom as a vassal or rules one";
                case LandingBlock.InEncounter: return "the player is in a battle or a siege";
                case LandingBlock.Prisoner: return "the player is a prisoner";
                case LandingBlock.PendingDecisions: return "the player's kingdom has votes waiting";
                case LandingBlock.OfferClosed: return "that ruler can no longer take the player's oath";
                default: return block.ToString();
            }
        }

        /// <summary>A block as the player reads it, in a decision's or an option's tooltip.</summary>
        public static ScriptLine Line(LandingBlock block)
        {
            switch (block)
            {
                case LandingBlock.Off: return new ScriptLine("{=loa_cond_landing_off}Landing is switched off", false);
                case LandingBlock.AlreadyLanded: return new ScriptLine("{=loa_cond_landing_landed}Only an adventurer company can found a realm", false);
                case LandingBlock.AlreadyAdventurer: return new ScriptLine("{=loa_cond_landing_adventurer}You have no realm to give up", false);
                case LandingBlock.Sworn: return new ScriptLine("{=loa_cond_landing_sworn}Not while sworn to a kingdom as its vassal", false);
                case LandingBlock.InEncounter: return new ScriptLine("{=loa_cond_landing_encounter}Not during a battle or a siege", false);
                case LandingBlock.Prisoner: return new ScriptLine("{=loa_cond_landing_prisoner}Not while a prisoner", false);
                case LandingBlock.PendingDecisions: return new ScriptLine("{=loa_cond_landing_votes}Your kingdom's votes must be settled first", false);
                case LandingBlock.OfferClosed: return new ScriptLine("{=loa_cond_landing_offer_closed}The offer no longer stands: the ruler is gone, at war with you, or no longer trusts you", false);
                default: return new ScriptLine("{=loa_cond_landing_no_game}Only in a campaign", false);
            }
        }

        private LandingBlock Free()
        {
            if (_realm.IsPrisoner)
            {
                return LandingBlock.Prisoner;
            }

            return _realm.InEncounter ? LandingBlock.InEncounter : LandingBlock.None;
        }
    }
}
