using System;
using System.Collections.Generic;
using System.Linq;
using Helpers;
using LOA.Services;
using LOA.Systems.Landing;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Core.ImageIdentifiers;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.Adapters
{
    /// <summary>
    /// The player's clan and kingdom for landing (C24). Kingdom creation has changed between Bannerlord versions, so
    /// every call for it is here. Checked against refs/1.5.7:
    /// <list type="bullet">
    /// <item>KingdomManager.CreateKingdom(name, informalName, culture, founderClan, initialPolicies, ...), which leaves
    /// mercenary service, carries the founder's wars over and fires KingdomCreatedEvent; called as GovernorCampaignBehavior
    /// does, with the culture's DefaultPolicyList.</item>
    /// <item>KingdomCreationModel.GetAvailablePlayerKingdomCultures, Kingdom.ChangeKingdomName(name, informalName),
    /// InformationManager.ShowTextInquiry(TextInquiryData) and FactionHelper.IsKingdomNameApplicable, as the governor's
    /// "found a kingdom" dialogue names the realm.</item>
    /// <item>KingdomManager.AbdicateTheThrone, which hands the throne to the most influential eligible clan or, with
    /// none, takes the ruling clan out and destroys the kingdom; ChangeKingdomAction.ApplyByLeaveKingdom, which gives
    /// every settlement of the leaving clan to the kingdom's leader, and ApplyByLeaveKingdomAsMercenary.</item>
    /// <item>ChangeOwnerOfSettlementAction.ApplyByGift (and ApplyByDefault, for loa.give_fief, as campaign.give_settlement_to_player).</item>
    /// <item>Clan.Fiefs, Tier, Kingdom, IsUnderMercenaryService and Culture; Kingdom.RulingClan, Leader, Culture, Fiefs,
    /// IsEliminated and UnresolvedDecisions; MobileParty.MapEvent and SiegeEvent, and Hero.IsPrisoner, as
    /// DefaultKingdomCreationModel.IsPlayerKingdomAbdicationPossible checks them.</item>
    /// </list>
    /// Nothing here throws into the game.
    /// </summary>
    internal sealed class CampaignRealm : IRealmWorld
    {
        private const string SystemName = LandingService.SystemName;

        private Kingdom? _founded;

        // The player and other factions cache their wars (Clan/Kingdom.UpdateFactionsAtWarWith in refs/1.5.7).
        internal static void RefreshFactionHostility()
        {
            if (Campaign.Current == null || Clan.PlayerClan == null)
            {
                return;
            }

            foreach (var faction in Kingdom.All.Cast<IFaction>().Concat(Clan.All))
            {
                faction.UpdateFactionsAtWarWith();
            }
        }

        public string? PlayerClanId => Campaign.Current == null ? null : Clan.PlayerClan?.StringId;

        public int FiefCount => Campaign.Current == null ? 0 : Clan.PlayerClan?.Fiefs?.Count ?? 0;

        public int ClanTier => Campaign.Current == null ? 0 : Clan.PlayerClan?.Tier ?? 0;

        public RealmStanding Standing
        {
            get
            {
                var clan = Campaign.Current == null ? null : Clan.PlayerClan;
                var kingdom = clan?.Kingdom;
                if (clan == null || kingdom == null)
                {
                    return RealmStanding.Independent;
                }

                if (clan.IsUnderMercenaryService)
                {
                    return RealmStanding.Mercenary;
                }

                return kingdom.RulingClan == clan ? RealmStanding.Ruler : RealmStanding.Vassal;
            }
        }

        public string? RealmName => Campaign.Current == null ? null : Clan.PlayerClan?.Kingdom?.Name?.ToString();

        public bool InEncounter => Campaign.Current != null && MobileParty.MainParty is MobileParty party && (party.MapEvent != null || party.SiegeEvent != null);

        public bool IsPrisoner => Campaign.Current != null && Hero.MainHero?.IsPrisoner == true;

        public bool HasPendingRealmDecisions
        {
            get
            {
                var kingdom = Campaign.Current == null ? null : Clan.PlayerClan?.Kingdom;
                return kingdom != null && kingdom.RulingClan == Clan.PlayerClan && kingdom.UnresolvedDecisions.Count > 0;
            }
        }

        public bool FoundRealm(out string realmName, out string reason)
        {
            realmName = string.Empty;
            try
            {
                var clan = Campaign.Current == null ? null : Clan.PlayerClan;
                if (clan == null || Campaign.Current?.KingdomManager == null)
                {
                    reason = "there is no campaign";
                    return false;
                }

                var culture = RealmCulture(clan);
                if (culture == null)
                {
                    reason = "no culture can found a kingdom";
                    return false;
                }

                var name = new TextObject(new TextObject("{=loa_realm_default_name}Realm of {CLAN}").SetTextVariable("CLAN", clan.Name).ToString());
#if GAME_1_4
                Campaign.Current.KingdomManager.CreateKingdom(name, name, culture, clan, culture.DefaultPolicyList);
                _founded = clan.Kingdom;
#else
                _founded = Campaign.Current.KingdomManager.CreateKingdom(name, name, culture, clan, culture.DefaultPolicyList);
#endif
                realmName = _founded?.Name?.ToString() ?? name.ToString();
                reason = string.Empty;
                LoaLog.Info(SystemName, $"Created the kingdom {_founded?.StringId ?? "?"} ({realmName}) with culture {culture.StringId}");
                return _founded != null;
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Could not create the player's kingdom", ex);
                reason = ex.Message;
                return false;
            }
        }

        public void AskRealmName()
        {
            var kingdom = _founded;
            if (kingdom == null || Campaign.Current == null)
            {
                return;
            }

            try
            {
                var title = new TextObject("{=loa_realm_name_title}Name your realm").ToString();
                var text = new TextObject("{=loa_realm_name_text}Your banner flies over your own lands now. What will your realm be called?").ToString();
                InformationManager.ShowTextInquiry(new TextInquiryData(title, text, true, true,
                    GameTexts.FindText("str_done").ToString(), GameTexts.FindText("str_cancel").ToString(),
                    name => Rename(kingdom, name), null, false, FactionHelper.IsKingdomNameApplicable, string.Empty, kingdom.Name.ToString()));
            }
            catch (Exception ex)
            {
                LoaLog.Warn(SystemName, $"Could not ask for the realm's name; it stays {kingdom.Name}: {ex.Message}");
            }
        }

        public string? KingdomId => Campaign.Current == null ? null : Clan.PlayerClan?.Kingdom?.StringId;

        public IReadOnlyList<KingdomOption> Kingdoms
        {
            get
            {
                var clan = Campaign.Current == null ? null : Clan.PlayerClan;
                if (clan == null || Kingdom.All == null)
                {
                    return Array.Empty<KingdomOption>();
                }

                return Kingdom.All
                    .Where(k => k != null && !k.IsEliminated && k.RulingClan != clan && k.Leader != null && k.Leader.IsAlive && k.Leader != Hero.MainHero)
                    .Select(k => new KingdomOption(k.StringId, k.Leader.StringId, FactionManager.IsAtWarAgainstFaction(clan, k), k.Leader.GetRelationWithPlayer()))
                    .ToList();
            }
        }

        // Checked against refs/1.5.7: LordConversationsCampaignBehavior's oath consequence (EndMercenaryServiceAction.
        // EndByBecomingVassal for the employer's own kingdom, else EndByLeavingKingdom and ChangeKingdomAction.
        // ApplyByJoinToKingdom), its ReceiveVassalRewards (VassalRewardsModel troops, equipment and relation with the
        // leader, there through the receive screens, here straight into the party) and GainKingdomInfluenceAction.
        // ApplyForJoiningFaction with VassalRewardsModel.InfluenceReward.
        public bool SwearFealty(string rulerId, out string realmName, out string reason)
        {
            realmName = string.Empty;
            try
            {
                var clan = Campaign.Current == null ? null : Clan.PlayerClan;
                var ruler = CampaignContracts.FindHero(rulerId);
                var kingdom = ruler?.Clan?.Kingdom;
                if (clan == null || kingdom == null || kingdom.Leader != ruler)
                {
                    reason = "that hero rules no kingdom";
                    return false;
                }

                realmName = kingdom.Name?.ToString() ?? kingdom.StringId;
                if (clan.Kingdom == kingdom && clan.IsUnderMercenaryService)
                {
                    EndMercenaryServiceAction.EndByBecomingVassal(clan);
                }
                else
                {
                    if (clan.IsUnderMercenaryService)
                    {
                        EndMercenaryServiceAction.EndByLeavingKingdom(clan);
                    }

                    ChangeKingdomAction.ApplyByJoinToKingdom(clan, kingdom);
                }

                var rewards = Campaign.Current!.Models.VassalRewardsModel;
                var party = MobileParty.MainParty;
                if (party != null)
                {
                    party.MemberRoster.Add(rewards.GetTroopRewardsForJoiningKingdom(kingdom));
                    party.ItemRoster.Add(rewards.GetEquipmentRewardsForJoiningKingdom(kingdom));
                }

                ChangeRelationAction.ApplyPlayerRelation(ruler, rewards.RelationRewardWithLeader);
                GainKingdomInfluenceAction.ApplyForJoiningFaction(Hero.MainHero, rewards.InfluenceReward);
                reason = string.Empty;
                LoaLog.Info(SystemName, $"Swore fealty to {kingdom.StringId} ({ruler!.StringId})");
                return clan.Kingdom == kingdom;
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Could not swear the player's clan to a kingdom", ex);
                reason = ex.Message;
                return false;
            }
        }

        public bool LeaveRealm(string? successorId, out int fiefsGiven, out string reason)
        {
            fiefsGiven = 0;
            try
            {
                var clan = Campaign.Current == null ? null : Clan.PlayerClan;
                if (clan == null)
                {
                    reason = "there is no campaign";
                    return false;
                }

                var kingdom = clan.Kingdom;
                if (!string.IsNullOrEmpty(successorId))
                {
                    return HandOver(clan, kingdom, successorId!, out fiefsGiven, out reason);
                }

                if (kingdom != null && kingdom.RulingClan == clan)
                {
                    LoaLog.Info(SystemName, $"Abdicating the throne of {kingdom.StringId}");
                    Campaign.Current!.KingdomManager.AbdicateTheThrone(kingdom);
                }

                // With an heir the player is a vassal now; with none, the kingdom is gone and the clan is out of it.
                if (clan.Kingdom != null)
                {
                    if (clan.IsUnderMercenaryService)
                    {
                        ChangeKingdomAction.ApplyByLeaveKingdomAsMercenary(clan);
                    }
                    else
                    {
                        ChangeKingdomAction.ApplyByLeaveKingdom(clan);
                    }
                }

                var returned = new Dictionary<CultureObject, Hero>();
                foreach (var town in clan.Fiefs.ToList())
                {
                    var settlement = town.Settlement;
                    var lord = NewLord(settlement) ?? ReturnTo(settlement, returned);
                    if (lord == null)
                    {
                        LoaLog.Warn(SystemName, $"No ruler to give {settlement.StringId} to; the clan keeps it");
                        continue;
                    }

                    if (settlement.OwnerClan != lord.Clan)
                    {
                        ChangeOwnerOfSettlementAction.ApplyByGift(settlement, lord);
                    }

                    fiefsGiven++;
                    LoaLog.Info(SystemName, $"Gave {settlement.StringId} to {lord.StringId}");
                }

                reason = string.Empty;
                return true;
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Could not give up the player's realm", ex);
                reason = ex.Message;
                return false;
            }
        }

        // ---- Choosing who takes the realm ----

        public IReadOnlyList<RealmSuccessor> Successors()
        {
            var list = new List<RealmSuccessor>();
            var clan = Campaign.Current == null ? null : Clan.PlayerClan;
            if (clan == null)
            {
                return list;
            }

            foreach (var hero in clan.Companions)
            {
                if (CanLead(hero))
                {
                    list.Add(new RealmSuccessor(hero.StringId, hero.Name.ToString(), SuccessorKind.Companion));
                }
            }

            foreach (var hero in clan.Heroes)
            {
                if (hero != Hero.MainHero && CanLead(hero) && hero.CompanionOf == null)
                {
                    list.Add(new RealmSuccessor(hero.StringId, hero.Name.ToString(), SuccessorKind.Family));
                }
            }

            // A clan that once ruled a kingdom that has since fallen, and now follows no one.
            foreach (var fallen in Kingdom.All.Where(k => k.IsEliminated && k.RulingClan is Clan ruling && ruling != clan
                && !ruling.IsEliminated && ruling.Kingdom == null && ruling.Leader != null && CanLead(ruling.Leader)))
            {
                var leader = fallen.RulingClan!.Leader;
                if (list.All(s => s.Id != leader.StringId))
                {
                    list.Add(new RealmSuccessor(leader.StringId, leader.Name.ToString(), SuccessorKind.FormerRuler));
                }
            }

            list.Add(new RealmSuccessor(RealmSuccessor.NewHouseId, (clan.Culture?.Name ?? Hero.MainHero.Culture?.Name)?.ToString() ?? string.Empty, SuccessorKind.NewHouse));
            return list;
        }

        private static bool CanLead(Hero hero) =>
            hero.IsAlive && !hero.IsPrisoner && !hero.IsChild && !hero.IsDisabled && hero.Age >= Campaign.Current.Models.AgeModel.HeroComesOfAge;

        public bool AskSuccessor(IReadOnlyList<RealmSuccessor> options, out string reason)
        {
            try
            {
                var behavior = LOA.Systems.Events.EventsBehavior.Current;
                if (behavior == null)
                {
                    reason = "the events behaviour is not running";
                    return false;
                }

                var offered = RealmHeirEvent.Offered(options);
                var pending = LoaServices.Events.PrepareAdHoc(RealmHeirEvent.Build(offered), MobileParty.MainParty?.CurrentSettlement?.StringId, out reason);
                if (pending == null)
                {
                    return false;
                }

                var variables = new Dictionary<string, string>(StringComparer.Ordinal);
                var slot = 0;
                foreach (var option in offered)
                {
                    if (option.Kind == SuccessorKind.NewHouse)
                    {
                        variables[RealmHeirEvent.CultureVariable] = option.Name;
                        continue;
                    }

                    slot++;
                    var relation = option.Kind switch
                    {
                        SuccessorKind.Companion => new TextObject("{=loa_realm_heir_companion}{NAME}, your companion"),
                        SuccessorKind.Family => new TextObject("{=loa_realm_heir_family}{NAME}, of your family"),
                        _ => new TextObject("{=loa_realm_heir_former}{NAME}, heir of a fallen throne"),
                    };
                    variables[RealmHeirEvent.Variable + slot] = relation.SetTextVariable("NAME", option.Name).ToString();
                }

                pending.TextVariables = variables;
                return behavior.Offer(pending, out reason);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to show the realm successor dilemma", ex);
                reason = ex.Message;
                return false;
            }
        }

        /// <summary>
        /// Gives the realm to the chosen hero: a companion or family member leaves the clan for a house of their own, a former
        /// ruler's clan joins the realm, or a new lord is made. The successor's clan takes the throne when the player has it, and
        /// every town and castle; then the player's clan leaves. Follows Clan.CreateCompanionToLordClan, ChangeRulingClanAction
        /// and ChangeKingdomAction.ApplyByJoinToKingdom (refs/1.5.7).
        /// </summary>
        private bool HandOver(Clan clan, Kingdom? kingdom, string successorId, out int fiefsGiven, out string reason)
        {
            fiefsGiven = 0;
            var fiefs = clan.Fiefs.Select(t => t.Settlement).ToList();
            var home = fiefs.FirstOrDefault() ?? kingdom?.Fiefs.Select(t => t.Settlement).FirstOrDefault();
            var heir = successorId == RealmSuccessor.NewHouseId ? NewHouseLord(clan, home) : Hero.FindFirst(h => h.StringId == successorId);
            if (heir == null || !heir.IsAlive)
            {
                reason = $"no one can take the realm ({successorId})";
                return false;
            }

            Clan heirClan;
            if (heir.Clan == clan || heir.CompanionOf == clan || heir.Clan == null)
            {
                if (home == null)
                {
                    reason = "there is no town or castle to seat a new house in";
                    return false;
                }

                if (heir.CompanionOf != null)
                {
                    CampaignHeirs.TurnToLord(clan, heir);
                }

                if (heir.IsWanderer)
                {
                    heir.SetNewOccupation(Occupation.Lord);
                }

                if (heir.PartyBelongedTo == MobileParty.MainParty)
                {
                    MobileParty.MainParty.MemberRoster.AddToCounts(heir.CharacterObject, -1);
                }

                heirClan = Clan.CreateCompanionToLordClan(heir, home, HouseName(heir, clan.Culture ?? heir.Culture, home), BannerIconFor(clan, heir));
                GiveOwnBanner(heirClan, clan.Culture ?? heir.Culture);
                LoaLog.Info(SystemName, $"{heir.StringId} founded {heirClan.StringId} and holds {home.StringId}");
                fiefs.Remove(home);
                fiefsGiven++;
            }
            else
            {
                heirClan = heir.Clan;
                if (kingdom != null && heirClan.Kingdom != kingdom)
                {
                    ChangeKingdomAction.ApplyByJoinToKingdom(heirClan, kingdom, default, showNotification: false);
                }
            }

            if (kingdom != null && kingdom.RulingClan == clan)
            {
                // The realm takes its new ruler's banner, not the one the player flew.
                var banner = new Banner(heirClan.Banner);
                ChangeRulingClanAction.Apply(kingdom, heirClan);
                kingdom.Banner = banner;
                LoaLog.Info(SystemName, $"{heirClan.StringId} rules {kingdom.StringId}");
            }

            if (clan.Kingdom != null)
            {
                if (clan.IsUnderMercenaryService)
                {
                    ChangeKingdomAction.ApplyByLeaveKingdomAsMercenary(clan);
                }
                else
                {
                    ChangeKingdomAction.ApplyByLeaveKingdom(clan);
                }
            }

            foreach (var settlement in fiefs)
            {
                ChangeOwnerOfSettlementAction.ApplyByGift(settlement, heir);
                fiefsGiven++;
                LoaLog.Info(SystemName, $"Gave {settlement.StringId} to {heir.StringId}");
            }

            // With no realm of the player's to inherit, the heir founds one: a house with towns and no crown is no ruler.
            MakeRuler(heirClan);

            reason = string.Empty;
            return true;
        }

        private static Hero? NewHouseLord(Clan clan, Settlement? home) => NewHouseLord(clan.Culture ?? Hero.MainHero.Culture, home);

        private static Hero? NewHouseLord(CultureObject? culture, Settlement? home)
        {
            var templates = culture?.LordTemplates;
            if (templates == null || templates.Count == 0 || home == null)
            {
                return null;
            }

            var template = templates[(int)(LoaServices.Random.NextFloat() * templates.Count) % templates.Count];
            var hero = HeroCreator.CreateSpecialHero(template, home, null, null, 35);
            hero.ChangeState(Hero.CharacterStates.Active);
            return hero;
        }

        private static int BannerIconFor(Clan clan, Hero heir) => BannerIconOf(clan.Culture ?? heir.Culture ?? Hero.MainHero.Culture);

        private static int BannerIconOf(CultureObject? culture)
        {
            var icons = culture?.PossibleClanBannerIconsIDs;
            return icons == null || icons.Count == 0 ? 1 : icons[(int)(LoaServices.Random.NextFloat() * icons.Count) % icons.Count];
        }

        /// <summary>For loa.give_fief: hands a town or castle to the player, as campaign.give_settlement_to_player does.</summary>
        public bool GiveFief(string settlementId, out string reason)
        {
            try
            {
                var settlement = Campaign.Current == null ? null : Settlement.Find(settlementId);
                if (settlement == null || !settlement.IsFortification)
                {
                    reason = $"{settlementId} is not a town or castle";
                    return false;
                }

                ChangeOwnerOfSettlementAction.ApplyByDefault(Hero.MainHero, settlement);
                reason = string.Empty;
                return true;
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, $"Could not give {settlementId} to the player", ex);
                reason = ex.Message;
                return false;
            }
        }

        /// <summary>The clan's culture when it can found a kingdom, else the player's, else the first the game allows.</summary>
        private static CultureObject? RealmCulture(Clan clan)
        {
            var allowed = Campaign.Current.Models?.KingdomCreationModel?.GetAvailablePlayerKingdomCultures()?.ToList() ?? new List<CultureObject>();
            if (allowed.Count == 0)
            {
                return clan.Culture;
            }

            if (clan.Culture != null && allowed.Contains(clan.Culture))
            {
                return clan.Culture;
            }

            var own = Hero.MainHero?.Culture;
            return own != null && allowed.Contains(own) ? own : allowed[0];
        }

        /// <summary>Who gets a fief the player gives up: the ruler of a standing kingdom of its culture, else the ruler with the most fiefs.</summary>
        private static Hero? NewLord(Settlement settlement)
        {
            var kingdoms = Kingdom.All
                .Where(k => !k.IsEliminated && k.RulingClan != null && k.RulingClan != Clan.PlayerClan && k.Leader != null && k.Leader != Hero.MainHero)
                .ToList();
            // Only a ruler of the fief's own people: the rest of the lands are returned to heirs and new houses of their own culture.
            return kingdoms.Where(k => k.Culture == settlement.Culture).OrderByDescending(k => k.Fiefs.Count).FirstOrDefault()?.Leader;
        }

        /// <summary>
        /// A banner of its own for a clan the game just made. CreateCompanionToLordClan colours it from the map faction of the
        /// fief it was given, which is the player's, so every new house looked like the player's. This keeps the culture's
        /// icons but draws the colours at random.
        /// </summary>
        private static void GiveOwnBanner(Clan clan, CultureObject? culture)
        {
            try
            {
                var colours = Banner.CreateRandomClanBanner();
                var banner = Banner.CreateOneColoredBannerWithOneIcon(colours.GetPrimaryColor(), colours.GetFirstIconColor(), BannerIconOf(culture ?? clan.Culture));
                clan.Banner = banner;
                clan.Color = colours.GetPrimaryColor();
                clan.Color2 = colours.GetFirstIconColor();
            }
            catch (Exception ex)
            {
                LoaLog.Warn(SystemName, $"Could not give {clan.StringId} a banner of its own: {ex.Message}");
            }
        }

        /// <summary>A house name of the culture, from the game's own clan name generator, else "House" and the lord's name.</summary>
        private static TextObject HouseName(Hero lord, CultureObject? culture, Settlement? home)
        {
            try
            {
                if (culture != null)
                {
                    return NameGenerator.Current.GenerateClanName(culture, home);
                }
            }
            catch (Exception ex)
            {
                LoaLog.Warn(SystemName, $"The game could not name a house of {culture?.StringId}: {ex.Message}");
            }

            return new TextObject("{=loa_realm_house_name}House {NAME}").SetTextVariable("NAME", lord.FirstName);
        }

        /// <summary>
        /// The name of a kingdom founded for a clan: the old kingdom the clan once ruled, else the name of a fallen kingdom of
        /// its culture that no standing kingdom bears (so a returned Vlandia is Vlandia again), else a form built on the
        /// culture's name, such as "Kingdom of Vlandia", that no kingdom has. The clan's name if every one is taken.
        /// </summary>
        private static TextObject KingdomNameFor(Clan clan, CultureObject culture)
        {
            var standing = new HashSet<string>(Kingdom.All.Where(k => !k.IsEliminated).Select(k => k.Name.ToString()), StringComparer.OrdinalIgnoreCase);
            var fallen = Kingdom.All.Where(k => k.IsEliminated && !standing.Contains(k.Name.ToString())).ToList();
            var old = fallen.FirstOrDefault(k => k.RulingClan == clan) ?? fallen.FirstOrDefault(k => k.Culture == culture);
            if (old != null)
            {
                return new TextObject(old.Name.ToString());
            }

            var people = culture.Name.ToString();
            var forms = new[]
            {
                new TextObject("{=loa_realm_name_kingdom}Kingdom of {CULTURE}"),
                new TextObject("{=loa_realm_name_realm}The {CULTURE} Realm"),
                new TextObject("{=loa_realm_name_crown}Crown of {CULTURE}"),
                new TextObject("{=loa_realm_name_new}New {CULTURE}"),
            };
            var start = (int)(LoaServices.Random.NextFloat() * forms.Length) % forms.Length;
            for (var i = 0; i < forms.Length; i++)
            {
                var candidate = forms[(start + i) % forms.Length].SetTextVariable("CULTURE", people).ToString();
                if (!standing.Contains(candidate) && !Kingdom.All.Any(k => string.Equals(k.Name.ToString(), candidate, StringComparison.OrdinalIgnoreCase)))
                {
                    return new TextObject(candidate);
                }
            }

            return new TextObject(new TextObject("{=loa_realm_default_name}Realm of {CLAN}").SetTextVariable("CLAN", clan.Name).ToString());
        }

        /// <summary>A clan the player's realm passes to, or a fallen throne's heir, with no kingdom: they found one and rule it.</summary>
        private static void MakeRuler(Clan clan)
        {
            try
            {
                if (clan.Kingdom != null || Campaign.Current?.KingdomManager == null)
                {
                    return;
                }

                var culture = clan.Culture ?? Hero.MainHero.Culture;
                if (culture == null)
                {
                    return;
                }

                var name = KingdomNameFor(clan, culture);
#if GAME_1_4
                Campaign.Current.KingdomManager.CreateKingdom(name, name, culture, clan, culture.DefaultPolicyList);
                var kingdom = clan.Kingdom;
#else
                var kingdom = Campaign.Current.KingdomManager.CreateKingdom(name, name, culture, clan, culture.DefaultPolicyList);
#endif
                LoaLog.Info(SystemName, $"{clan.StringId} founded {kingdom?.StringId ?? "a kingdom"} and rules it");
            }
            catch (Exception ex)
            {
                LoaLog.Warn(SystemName, $"Could not make {clan.StringId} a ruler: {ex.Message}");
            }
        }

        /// <summary>
        /// Nobody rules a standing kingdom to take a fief back (the player held every one): the heir of a fallen throne of the
        /// fief's own culture, any fallen throne's heir, or a new house of that culture, the same one for each fief of it.
        /// </summary>
        private static Hero? ReturnTo(Settlement settlement, Dictionary<CultureObject, Hero> houses)
        {
            var culture = settlement.Culture;
            if (culture != null && houses.TryGetValue(culture, out var made))
            {
                return made;
            }

            var heirs = Kingdom.All
                .Where(k => k.IsEliminated && k.RulingClan is Clan ruling && ruling != Clan.PlayerClan && !ruling.IsEliminated && ruling.Kingdom == null
                    && ruling.Leader != null && CanLead(ruling.Leader))
                .ToList();
            var heir = heirs.FirstOrDefault(k => k.Culture == culture)?.RulingClan?.Leader;
            if (heir != null)
            {
                MakeRuler(heir.Clan);
                return heir;
            }

            var lord = culture == null ? null : NewHouseLord(culture, settlement);
            if (lord == null)
            {
                return null;
            }

            var houseClan = Clan.CreateCompanionToLordClan(lord, settlement, HouseName(lord, culture, settlement), BannerIconOf(culture!));
            GiveOwnBanner(houseClan, culture);
            MakeRuler(houseClan);
            houses[culture!] = lord;
            return lord;
        }

        private static void Rename(Kingdom kingdom, string name)
        {
            try
            {
                var trimmed = (name ?? string.Empty).Trim();
                if (trimmed.Length == 0 || !FactionHelper.IsKingdomNameApplicable(trimmed).Item1)
                {
                    return;
                }

                var text = new TextObject(trimmed);
                kingdom.ChangeKingdomName(text, text);
                LoaLog.Info(SystemName, $"Named the realm {trimmed}");
            }
            catch (Exception ex)
            {
                LoaLog.Warn(SystemName, $"Could not rename the realm: {ex.Message}");
            }
        }
    }
}
