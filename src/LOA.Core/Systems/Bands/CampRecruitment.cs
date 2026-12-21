using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Services.Content;
using LOA.Services.Modifiers;
using LOA.Services.Scripting;
using LOA.State;

namespace LOA.Systems.Bands
{
    /// <summary>One band the camp offers: its template, troop and price, and whether it can be recruited now.</summary>
    public sealed class RecruitChoice
    {
        public RecruitChoice(BandTemplate template, TroopInfo troop, bool byUnlock, PriceQuote quote, BandFailure failure, bool byMarriage)
            : this(template, troop, byUnlock ? (byMarriage ? BandOpening.Marriage : BandOpening.Unlock) : BandOpening.Culture, quote, failure,
                CampRecruitment.MaxTier, false)
        {
        }

        public RecruitChoice(BandTemplate template, TroopInfo troop, BandOpening openedBy, PriceQuote quote, BandFailure failure, int maxTier, bool topTierNeedsClan)
        {
            Template = template;
            Troop = troop;
            OpenedBy = openedBy;
            ByUnlock = openedBy != BandOpening.Culture;
            Quote = quote;
            Failure = failure;
            ByMarriage = openedBy == BandOpening.Marriage;
            MaxTier = maxTier;
            TopTierNeedsClan = topTierNeedsClan;
        }

        /// <summary>What opens the band to the player: their culture, an unlock, a purpose, a road offer.</summary>
        public BandOpening OpenedBy { get; }

        /// <summary>The highest troop tier the company can recruit now (<see cref="CampRecruitment.MaxTierNow"/>).</summary>
        public int MaxTier { get; }

        /// <summary>True when the top tier is held back only by the clan tier, so the hint can say so.</summary>
        public bool TopTierNeedsClan { get; }

        public BandTemplate Template { get; }

        public TroopInfo Troop { get; }

        /// <summary>True if something other than the hero's own culture opens it: an unlock, a purpose, a road offer.</summary>
        public bool ByUnlock { get; }

        public bool ByMarriage { get; }

        public PriceQuote Quote { get; }

        /// <summary>None if it can be recruited now, otherwise why not (full company, too little gold).</summary>
        public BandFailure Failure { get; }

        public bool CanRecruit => Failure == BandFailure.None;
    }

    /// <summary>What opens a band to the player's camp.</summary>
    public enum BandOpening
    {
        /// <summary>A recruitable band of the hero's own culture.</summary>
        Culture,

        /// <summary>unlock_band, or a culture's noble line after 30 lord contracts for it.</summary>
        Unlock,

        /// <summary>The spouse's culture, from clan tier 3.</summary>
        Marriage,

        /// <summary>Another culture's recruitable bands, opened by unlock_culture_bands.</summary>
        Region,

        /// <summary>A band group the company's purpose opens (&lt;OpensBands&gt;).</summary>
        Purpose,

        /// <summary>A one-off road or battle offer (recruit_picked_band).</summary>
        Offer,

        /// <summary>A bandit band, open to an outlaw company.</summary>
        Outlaw,
    }

    /// <summary>The game facts camp recruitment reads besides the hero and the modifiers. Each may be null in tests.</summary>
    public sealed class RecruitmentAccess
    {
        /// <summary>The player clan's tier.</summary>
        public Func<int>? ClanTier { get; set; }

        /// <summary>The band groups the company's current purpose opens.</summary>
        public Func<IReadOnlyList<PurposeBands>>? PurposeBands { get; set; }

        /// <summary>The culture of the settlement nearest the player, for road offers.</summary>
        public Func<string?>? LocalCulture { get; set; }
    }

    /// <summary>
    /// Recruiting bands from the camp, CK3 men-at-arms style. The hero's own culture's recruitable bands of
    /// tiers 1 to 6 are open; unlock_band, unlock_culture_bands, the purpose's &lt;OpensBands&gt;, marriage and road
    /// offers open others. Every band, however it is open, waits for the tier ladder: tier 2 plus band_max_tier
    /// (the Barracks tents), and tier 6 also needs clan tier 2. The price is the game's recruit price per man × men
    /// × the company factor with the new band counted × the band markup (+10% from tier 3), then band_recruit_cost.
    /// Holds no state, so LoaServices makes one on demand. Design: "Troops and rewards", Recruiting from the camp.
    /// </summary>
    public sealed class CampRecruitment
    {
        /// <summary>The lowest tier the culture rule opens.</summary>
        public const int MinTier = 1;

        /// <summary>The highest tier the culture rule opens, and the top of the tier ladder.</summary>
        public const int MaxTier = 6;

        /// <summary>NPC adventurer companies keep to the middle tiers (NpcAdventurerService).</summary>
        public const int NpcMinTier = 2;

        public const int NpcMaxTier = 5;

        /// <summary>The highest tier a company can recruit before band_max_tier: tiers 1 and 2.</summary>
        public const int BaseMaxTier = 2;

        /// <summary>The clan tier the top tier (6) also needs.</summary>
        public const int TopTierClanTier = 2;

        /// <summary>The band's Source, for the ledger and the console.</summary>
        public const string Source = "camp";

        private readonly BandService _bands;
        private readonly ITroopWorld _troops;
        private readonly IGameWorld _world;
        private readonly ModifierService _modifiers;
        private readonly BandUnlocks _unlocks;
        private readonly ContentRegistry<BandTemplate>? _templates;
        private readonly Func<string?>? _alliedCulture;
        private readonly Func<string, bool>? _patronage;
        private readonly Func<string, bool>? _outlawRecruitment;
        private readonly RecruitmentAccess _access;

        public CampRecruitment(BandService bands, ITroopWorld troops, IGameWorld world, ModifierService modifiers, BandUnlocks unlocks,
            ContentRegistry<BandTemplate>? templates, Func<string?>? alliedCulture = null,
            Func<string, bool>? patronage = null, Func<string, bool>? outlawRecruitment = null, RecruitmentAccess? access = null)
        {
            _access = access ?? new RecruitmentAccess();
            _bands = bands ?? throw new ArgumentNullException(nameof(bands));
            _troops = troops ?? throw new ArgumentNullException(nameof(troops));
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _modifiers = modifiers ?? throw new ArgumentNullException(nameof(modifiers));
            _unlocks = unlocks ?? throw new ArgumentNullException(nameof(unlocks));
            _templates = templates;
            _alliedCulture = alliedCulture;
            _patronage = patronage;
            _outlawRecruitment = outlawRecruitment;
        }

        /// <summary>The player hero's culture id, or null.</summary>
        public string? HeroCultureId => _world.MainHeroId is string hero ? _world.GetCultureId(hero) : null;

        /// <summary>
        /// True if the culture rule opens the band for a hero of <paramref name="heroCultureId"/>: recruitable,
        /// tier 1 to 6, and meant for that culture. The Barracks tier limit and unlocks are checked separately.
        /// </summary>
        public static bool IsOpenByCulture(BandTemplate template, TroopInfo troop, string? heroCultureId) =>
            IsOpenByCulture(template, troop, heroCultureId, MinTier, MaxTier);

        /// <summary>The culture rule over a tier range: NPC companies use <see cref="NpcMinTier"/> to <see cref="NpcMaxTier"/>.</summary>
        public static bool IsOpenByCulture(BandTemplate template, TroopInfo troop, string? heroCultureId, int minTier, int maxTier) =>
            template.Recruitable
            && troop.Tier >= minTier && troop.Tier <= maxTier
            && template.IsForCulture(heroCultureId, troop.CultureId);

        /// <summary>The band_max_tier modifiers, for the tier tooltip.</summary>
        public StatBreakdown MaxTierBreakdown => _modifiers.Calculate(StatKeys.BandMaxTier);

        /// <summary>The player clan's tier, or 0 when it isn't known.</summary>
        public int ClanTier => _access.ClanTier?.Invoke() ?? 0;

        /// <summary>The tier the camp can train up to before the clan tier gate: tier 2 plus band_max_tier, 1 to 6.</summary>
        public int CampMaxTier
        {
            get
            {
                var value = MaxTierBreakdown.ApplyTo(BaseMaxTier);
                var tier = float.IsNaN(value) ? BaseMaxTier : (int)Math.Floor(value + 0.0001f);
                return Math.Max(1, Math.Min(MaxTier, tier));
            }
        }

        /// <summary>
        /// The highest troop tier the company can recruit now: <see cref="CampMaxTier"/>, but the top tier only from
        /// clan tier <see cref="TopTierClanTier"/>.
        /// </summary>
        public int MaxTierNow => MaxTierFor(CampMaxTier, ClanTier);

        public static int MaxTierFor(int campMaxTier, int clanTier) =>
            campMaxTier >= MaxTier && clanTier < TopTierClanTier ? MaxTier - 1 : campMaxTier;

        public static bool IsOpenByAlliance(BandTemplate template, TroopInfo troop, string? heroCultureId, string? alliedCultureId) =>
            !string.IsNullOrEmpty(alliedCultureId)
            && !string.Equals(heroCultureId, alliedCultureId, StringComparison.Ordinal)
            && IsOpenByCulture(template, troop, alliedCultureId);

        /// <summary>
        /// Every band the camp offers now, open or greyed out: own-culture bands first, then unlocked ones, each
        /// by tier then id. Bands whose troop is missing from the game are left out.
        /// </summary>
        public IReadOnlyList<RecruitChoice> Choices()
        {
            if (_templates == null)
            {
                return Array.Empty<RecruitChoice>();
            }

            _bands.Reconcile();
            var culture = HeroCultureId;
            var alliedCulture = _alliedCulture?.Invoke();
            var gold = Gold();
            var choices = new List<RecruitChoice>();
            foreach (var entry in _templates.Entries)
            {
                var choice = ChoiceFor(entry.Value, culture, alliedCulture, gold, offered: false);
                if (choice != null && choice.Failure != BandFailure.NotRecruitable)
                {
                    choices.Add(choice);
                }
            }

            // Bands the player can recruit now come first, then those short only of gold, then the locked ones; each
            // group keeps the culture-then-unlocked, tier-by-tier order.
            return choices
                .OrderBy(c => AvailabilityRank(c.Failure))
                .ThenBy(c => c.ByUnlock)
                .ThenBy(c => c.Troop.Tier)
                .ThenBy(c => c.Template.Id, StringComparer.Ordinal)
                .ToList();
        }

        private static int AvailabilityRank(BandFailure failure) => failure switch
        {
            BandFailure.None => 0,
            BandFailure.NotEnoughGold => 1,
            _ => 2,
        };

        /// <summary>
        /// Bands a road or battle offer can bring: the recruitable bands of the culture of the settlement nearest the
        /// player, any tier up to the ladder, whether or not the player could recruit them from the camp. Each can be
        /// recruited now or lacks only gold. An outlaw, or a player far from any settlement, is offered from the camp
        /// list instead.
        /// </summary>
        public IReadOnlyList<RecruitChoice> Offers()
        {
            if (_templates == null)
            {
                return Array.Empty<RecruitChoice>();
            }

            var local = _access.LocalCulture?.Invoke();
            if (_outlawRecruitment != null || string.IsNullOrEmpty(local))
            {
                return Choices().Where(c => c.Failure == BandFailure.None || c.Failure == BandFailure.NotEnoughGold).ToList();
            }

            _bands.Reconcile();
            var culture = HeroCultureId;
            var alliedCulture = _alliedCulture?.Invoke();
            var gold = Gold();
            var offers = new List<RecruitChoice>();
            foreach (var entry in _templates.Entries)
            {
                var template = entry.Value;
                if (template.Bandit || _troops.GetTroop(template.TroopId) is not TroopInfo troop || !IsOpenByCulture(template, troop, local))
                {
                    continue;
                }

                var choice = ChoiceFor(template, culture, alliedCulture, gold, offered: true);
                if (choice != null && (choice.Failure == BandFailure.None || choice.Failure == BandFailure.NotEnoughGold))
                {
                    offers.Add(choice);
                }
            }

            return offers.OrderBy(c => c.Troop.Tier).ThenBy(c => c.Template.Id, StringComparer.Ordinal).ToList();
        }

        /// <summary>
        /// The camp's offer of one band, or null if no loaded band has the id or its troop is missing. With
        /// <paramref name="offered"/>, a road or battle offer opens it, but the tier ladder still holds.
        /// </summary>
        public RecruitChoice? Choice(string templateId, bool offered = false)
        {
            var template = _templates?.Find(templateId);
            if (template == null)
            {
                return null;
            }

            _bands.Reconcile();
            return ChoiceFor(template, HeroCultureId, _alliedCulture?.Invoke(), Gold(), offered);
        }

        /// <summary>What recruiting the band costs now, with the company factor counting the new band.</summary>
        public PriceQuote Quote(BandTemplate template)
        {
            if (template == null)
            {
                throw new ArgumentNullException(nameof(template));
            }

            var ledger = _bands.Ledger;
            var factor = BandService.CompanyFactorFor(ledger.Count + 1, ledger.TotalFullSize + template.Size);
            var tier = _troops.GetTroop(template.TroopId)?.Tier ?? 0;
            return PriceQuote.Create(_troops.GetRecruitCost(template.TroopId), template.Size, factor, _modifiers.Calculate(StatKeys.BandRecruitCost),
                PriceQuote.RecruitmentMarkup, PriceQuote.TierMarkupFor(tier));
        }

        /// <summary>
        /// Recruits a band: checks it is open, takes the gold and adds the full band to the party. With
        /// <paramref name="offered"/>, a road or battle offer opens it, as for <see cref="Choice"/>.
        /// </summary>
        public BandResult Recruit(string templateId, bool offered = false)
        {
            var template = _templates?.Find(templateId);
            if (template == null)
            {
                return BandResult.Fail(BandFailure.UnknownBand);
            }

            _bands.Reconcile();
            var choice = ChoiceFor(template, HeroCultureId, _alliedCulture?.Invoke(), Gold(), offered);
            if (choice == null)
            {
                return BandResult.Fail(BandFailure.NoTroop);
            }

            if (!choice.CanRecruit)
            {
                return BandResult.Fail(choice.Failure);
            }

            if (!_bands.TryPay(choice.Quote.Total, out var failure))
            {
                return BandResult.Fail(failure);
            }

            var given = _bands.Give(template, Source);
            if (!given.Ok)
            {
                // No men joined, so hand the gold back.
                if (choice.Quote.Total > 0 && _world.MainHeroId is string hero)
                {
                    _world.ChangeGold(hero, choice.Quote.Total);
                }

                return given;
            }

            return BandResult.Done(given.Band!, given.Men, choice.Quote.Total);
        }

        private RecruitChoice? ChoiceFor(BandTemplate template, string? culture, string? alliedCulture, int gold, bool offered)
        {
            var troop = _troops.GetTroop(template.TroopId);
            if (troop == null)
            {
                return null;
            }

            var opening = OpeningFor(template, troop, culture, alliedCulture, offered);
            var campMax = CampMaxTier;
            var maxTier = MaxTierFor(campMax, ClanTier);
            var quote = Quote(template);
            BandFailure failure;
            if (opening == null)
            {
                failure = BandFailure.NotRecruitable;
            }
            else if (troop.Tier > maxTier)
            {
                failure = BandFailure.TierLocked;
            }
            else if (!_bands.HasRoom)
            {
                failure = BandFailure.OverCapacity;
            }
            else if (gold < quote.Total)
            {
                failure = BandFailure.NotEnoughGold;
            }
            else
            {
                failure = BandFailure.None;
            }

            return new RecruitChoice(template, troop, opening ?? BandOpening.Unlock, quote, failure, maxTier, campMax > maxTier);
        }

        /// <summary>What opens the band to the player now, or null if nothing does. The tier ladder is checked apart.</summary>
        private BandOpening? OpeningFor(BandTemplate template, TroopInfo troop, string? culture, string? alliedCulture, bool offered)
        {
            if (_outlawRecruitment != null)
            {
                if (template.Bandit || _outlawRecruitment(troop.Id))
                {
                    return BandOpening.Outlaw;
                }

                return offered ? BandOpening.Offer : (BandOpening?)null;
            }

            if (IsOpenByCulture(template, troop, culture))
            {
                return BandOpening.Culture;
            }

            if (_unlocks.IsUnlocked(template.Id) || _patronage?.Invoke(troop.Id) == true)
            {
                return BandOpening.Unlock;
            }

            foreach (var unlocked in _unlocks.UnlockedCultures)
            {
                if (IsOpenByCulture(template, troop, unlocked))
                {
                    return BandOpening.Region;
                }
            }

            if (template.Group != null && _access.PurposeBands?.Invoke() is { } groups)
            {
                foreach (var group in groups)
                {
                    if (string.Equals(group.Group, template.Group, StringComparison.Ordinal)
                        && (!group.OwnCulture || (culture != null && template.IsForCulture(culture, troop.CultureId))))
                    {
                        return BandOpening.Purpose;
                    }
                }
            }

            if (IsOpenByAlliance(template, troop, culture, alliedCulture))
            {
                return BandOpening.Marriage;
            }

            return offered ? BandOpening.Offer : (BandOpening?)null;
        }

        /// <summary>
        /// True when a band of this troop type is open to the player now: a template with this troop that the
        /// player's culture, unlocks, purpose or marriage open, and whose tier is within the ladder. Capacity and gold
        /// are not asked. A promotion's target must pass this ("a band must be unlocked for it to be upgraded").
        /// </summary>
        public bool IsTroopOpen(string troopId)
        {
            if (_templates == null || string.IsNullOrEmpty(troopId))
            {
                return false;
            }

            var culture = HeroCultureId;
            var alliedCulture = _alliedCulture?.Invoke();
            var maxTier = MaxTierNow;
            foreach (var entry in _templates.Entries)
            {
                var template = entry.Value;
                if (!string.Equals(template.TroopId, troopId, StringComparison.Ordinal) || _troops.GetTroop(troopId) is not TroopInfo troop)
                {
                    continue;
                }

                if (troop.Tier <= maxTier && OpeningFor(template, troop, culture, alliedCulture, false) != null)
                {
                    return true;
                }
            }

            return false;
        }

        private int Gold() => _world.MainHeroId is string hero ? _world.GetGold(hero) : 0;
    }
}
