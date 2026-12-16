using System;
using System.Collections.Generic;
using System.Linq;
using Helpers;
using LOA.Services;
using LOA.Systems.Bands;
using LOA.Systems.NpcAdventurers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Core.ImageIdentifiers;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.ObjectSystem;

namespace LOA.Adapters
{
    /// <summary>
    /// The campaign as NPC adventurer companies see it (C25). Checked against refs/1.5.7:
    /// RebellionsCampaignBehavior.CreateRebelPartyAndClan and Clan.CreateSettlementRebelClan (the recipe for a new clan and
    /// its leader: HeroCreator.CreateSpecialHero, Clan.CreateClan, ChangeClanName, Culture, Banner, SetInitialHomeSettlement,
    /// SetLeader, AddRenown, Hero.Clan, ChangeState, CampaignEventDispatcher.OnClanCreated), MobilePartyHelper.SpawnLordParty
    /// and LordPartyComponent.InitializeLordPartyProperties (fills the party from the clan's default template, so the roster is
    /// replaced after), TroopRoster (AddToCounts, TotalManCount, TotalRegulars), MobileParty (SetPartyUsedByQuest,
    /// Ai.SetDoNotMakeNewDecisions, SetMoveGoToSettlement, SetMoveEscortParty, SetMovePatrolAroundSettlement, SetMoveModeHold,
    /// ShouldJoinPlayerBattles, CurrentSettlement, Position), CampaignVec2.Distance, GiveGoldAction.ApplyBetweenCharacters,
    /// Hero.ChangeHeroGold, PartyWageModel.GetTroopRecruitmentCost, DestroyPartyAction.Apply and DestroyClanAction.Apply
    /// (which removes the clan's living heroes too), MBObjectManager.GetObjectTypeList&lt;CultureObject&gt;, Banner.CreateOneColoredBannerWithOneIcon.
    /// For a company at war with the player: FactionManager.IsAtWarAgainstFaction (which asks the diplomacy model's
    /// GetShallowDiplomaticStance first), IFaction.UpdateFactionsAtWarWith, FactionsAtWarWith and WarPartyComponents,
    /// Clan.Settlements, PartyBase.SetVisualAsDirty (as MakePeaceAction redraws the other side), Settlement.MapFaction.
    /// </summary>
    public sealed class CampaignNpcAdventurers : INpcWorld
    {
        private const MobileParty.NavigationType Land = MobileParty.NavigationType.Default;
        private const float Far = 100000f;

        private readonly IRandom _random;

        public CampaignNpcAdventurers(IRandom random)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        public NpcCreated? Create(NpcSpawnSpec spec, out string reason)
        {
            reason = string.Empty;
            if (Campaign.Current == null || Hero.MainHero == null)
            {
                reason = "no campaign";
                return null;
            }

            var culture = FindCulture(spec.CultureId) ?? PickCulture(_random);
            if (culture == null)
            {
                reason = "no culture with hero templates";
                return null;
            }

            var settlement = FindSettlement(spec.NearSettlementId) ?? (spec.AnyTown ? RandomTown(culture, _random) : null) ?? NearestTownToPlayer();
            if (settlement == null)
            {
                reason = "no town to start at";
                return null;
            }

            var templates = culture.RebelliousHeroTemplates != null && culture.RebelliousHeroTemplates.Count > 0
                ? culture.RebelliousHeroTemplates
                : culture.LordTemplates;
            var eligible = templates?.Where(template => !spec.MaleLeader || !template.IsFemale).ToArray();
            if (spec.MaleLeader && (eligible == null || eligible.Length == 0) && templates != culture.LordTemplates)
            {
                eligible = culture.LordTemplates?.Where(template => !template.IsFemale).ToArray();
            }

            if (eligible == null || eligible.Length == 0)
            {
                reason = "culture " + culture.StringId + " has no hero templates";
                return null;
            }

            var template = eligible[_random.Next(eligible.Length)];
            var hero = HeroCreator.CreateSpecialHero(template, settlement, null, null, _random.Next(24, 41));
            if (!string.IsNullOrEmpty(spec.HeroName))
            {
                var name = new TextObject(spec.HeroName);
                hero.SetName(name, name);
            }

            var clan = Clan.CreateClan(LOA.Integration.GameClans.NpcCompanyIdStem);
            var companyName = string.IsNullOrEmpty(spec.CompanyName)
                ? PickCompanyName(culture.StringId)
                : new TextObject(spec.CompanyName);

            clan.ChangeClanName(companyName, companyName);
            clan.Culture = culture;
            var icons = culture.PossibleClanBannerIconsIDs;
            var icon = icons != null && icons.Count > 0 ? icons[_random.Next(icons.Count)] : -1;
            clan.Banner = Banner.CreateOneColoredBannerWithOneIcon(culture.Color2, culture.Color, icon);
            clan.Color = culture.Color2;
            clan.Color2 = culture.Color;
            clan.SetInitialHomeSettlement(settlement);
            clan.SetLeader(hero);
            hero.Clan = clan;
            hero.ChangeState(Hero.CharacterStates.Active);
            clan.AddRenown(50f, false);
            if (spec.Gold > hero.Gold)
            {
                hero.ChangeHeroGold(spec.Gold - hero.Gold);
            }

            var party = MobilePartyHelper.SpawnLordParty(hero, settlement);
            if (party == null)
            {
                DestroyClanAction.Apply(clan);
                reason = "the party could not be made";
                return null;
            }

            FillRoster(party, culture, spec);
            party.Party.SetCustomName(companyName);
            Lock(party);
            CampaignEventDispatcher.Instance.OnClanCreated(clan, false);
            return new NpcCreated(hero.StringId, clan.StringId, party.StringId, culture.StringId);
        }

        // ---- Sponsored companies (batch 7 note 5) ----
        // Checked against refs/1.5.7: Clan.WarPartyLimit and WarPartyComponents (CompanionRolesCampaignBehavior compares
        // the two the same way), Hero.IsChild, GovernorOf, CanLeadParty, IsPlayerCompanion, and
        // MobilePartyHelper.CreateNewClanMobileParty (Helpers/MobilePartyHelper.cs), which takes the hero out of the main
        // party and spawns their lord party beside it.

        public IReadOnlyList<SponsorCandidate> SponsorCandidates()
        {
            if (Campaign.Current == null || MobileParty.MainParty == null)
            {
                return Array.Empty<SponsorCandidate>();
            }

            return MobileParty.MainParty.MemberRoster.GetTroopRoster()
                .Select(element => element.Character?.HeroObject)
                .Where(hero => hero != null && hero != Hero.MainHero && hero.Clan == Clan.PlayerClan && hero.IsAlive && !hero.IsChild
                    && !hero.IsPrisoner && hero.GovernorOf == null && hero.CanLeadParty())
                .Select(hero => new SponsorCandidate(hero!.StringId, hero.Name?.ToString() ?? hero.StringId, hero.IsPlayerCompanion, hero.Culture?.StringId))
                .ToList();
        }

        public bool ClanHasPartyRoom =>
            Campaign.Current != null && Clan.PlayerClan != null && Clan.PlayerClan.WarPartyLimit > Clan.PlayerClan.WarPartyComponents.Count;

        public NpcCreated? CreateSponsored(string heroId, NpcSpawnSpec spec, out string reason)
        {
            reason = string.Empty;
            var hero = FindHero(heroId);
            if (Campaign.Current == null || hero == null || hero.Clan != Clan.PlayerClan)
            {
                reason = "the hero is not in your clan";
                return null;
            }

            var party = MobilePartyHelper.CreateNewClanMobileParty(hero, Clan.PlayerClan);
            if (party == null)
            {
                reason = "the party could not be made";
                return null;
            }

            if (spec.Gold > 0)
            {
                hero.ChangeHeroGold(spec.Gold);
            }

            var culture = hero.Culture ?? Clan.PlayerClan.Culture;
            if (culture != null)
            {
                FillRoster(party, culture, spec);
            }

            var name = new TextObject("{=loa_npc_sponsored_name}{LEADER}'s Company").SetTextVariable("LEADER", hero.Name);
            party.Party.SetCustomName(name);
            Lock(party);
            return new NpcCreated(hero.StringId, Clan.PlayerClan.StringId, party.StringId, culture?.StringId ?? string.Empty);
        }

        public void Unlock(string partyId)
        {
            var party = FindParty(partyId);
            if (party != null)
            {
                party.SetPartyUsedByQuest(false);
                party.Ai.SetDoNotMakeNewDecisions(false);
            }
        }

        public string PartyName(string partyId) => FindParty(partyId)?.Name?.ToString() ?? partyId;

        public void AskSponsor(IReadOnlyList<SponsorCandidate> candidates, int gold, int prestige, Action<string> chosen)
        {
            try
            {
                var elements = new List<InquiryElement>();
                foreach (var candidate in candidates)
                {
                    var hero = FindHero(candidate.HeroId);
                    if (hero == null)
                    {
                        continue;
                    }

                    var hint = candidate.IsCompanion
                        ? new TextObject("{=loa_npc_sponsor_pick_companion}A companion. They lead the company as a party of your clan.")
                        : new TextObject("{=loa_npc_sponsor_pick_family}Family. They lead the company as a party of your clan.");
                    elements.Add(new InquiryElement(candidate.HeroId, hero.Name.ToString(),
                        new CharacterImageIdentifier(CharacterCode.CreateFrom(hero.CharacterObject)), true, hint.ToString()));
                }

                if (elements.Count == 0)
                {
                    return;
                }

                var text = new TextObject("{=loa_npc_sponsor_pick_text}Who leads the new company? It costs {GOLD} gold, which becomes its purse, and {PRESTIGE} Prestige. It works contracts of its own, and its renown goes to your clan.")
                    .SetTextVariable("GOLD", gold).SetTextVariable("PRESTIGE", prestige);
                var data = new MultiSelectionInquiryData(
                    new TextObject("{=loa_npc_sponsor_pick_title}Sponsor a company").ToString(), text.ToString(),
                    elements, true, 1, 1,
                    GameTexts.FindText("str_done").ToString(), GameTexts.FindText("str_cancel").ToString(),
                    picked =>
                    {
                        try
                        {
                            if (picked != null && picked.Count > 0 && picked[0].Identifier is string id)
                            {
                                chosen(id);
                            }
                        }
                        catch (Exception ex)
                        {
                            LoaLog.Error(NpcAdventurerService.SystemName, "Failed to sponsor the chosen company", ex);
                        }
                    },
                    null);
                MBInformationManager.ShowMultiSelectionInquiry(data);
            }
            catch (Exception ex)
            {
                LoaLog.Error(NpcAdventurerService.SystemName, "Failed to show the sponsor picker", ex);
            }
        }

        public bool HeroActive(string heroId)
        {
            var hero = FindHero(heroId);
            return hero != null && hero.IsAlive && !hero.IsPrisoner;
        }

        public string? PartyOf(string heroId)
        {
            var party = FindHero(heroId)?.PartyBelongedTo;
            return party != null && party.IsActive && party.LeaderHero?.StringId == heroId ? party.StringId : null;
        }

        public int Men(string partyId) => FindParty(partyId)?.MemberRoster?.TotalManCount ?? 0;

        public int Gold(string heroId) => FindHero(heroId)?.Gold ?? 0;

        public void ChangeGold(string heroId, int amount)
        {
            var hero = FindHero(heroId);
            if (hero != null && amount != 0)
            {
                hero.ChangeHeroGold(Math.Max(amount, -hero.Gold));
            }
        }

        public int PlayerGold => Campaign.Current == null ? 0 : Hero.MainHero?.Gold ?? 0;

        public void ChangePlayerGold(int amount)
        {
            if (Campaign.Current == null || Hero.MainHero == null || amount == 0)
            {
                return;
            }

            if (amount > 0)
            {
                GiveGoldAction.ApplyBetweenCharacters(null, Hero.MainHero, amount);
            }
            else
            {
                GiveGoldAction.ApplyBetweenCharacters(Hero.MainHero, null, -amount);
            }
        }

        public string? TownOf(string partyId)
        {
            var settlement = FindParty(partyId)?.CurrentSettlement;
            return settlement != null && settlement.IsTown ? settlement.StringId : null;
        }

        public float Distance(string partyId, string settlementId)
        {
            var party = FindParty(partyId);
            var settlement = FindSettlement(settlementId);
            return party == null || settlement == null ? Far : party.Position.Distance(settlement.GatePosition);
        }

        public float DistanceToPlayer(string partyId)
        {
            var party = FindParty(partyId);
            var main = Campaign.Current == null ? null : MobileParty.MainParty;
            return party == null || main == null ? Far : party.Position.Distance(main.Position);
        }

        public IReadOnlyList<string> TownsNear(string partyId, int count)
        {
            var party = FindParty(partyId);
            if (party == null || Town.AllTowns == null || count <= 0)
            {
                return Array.Empty<string>();
            }

            var faction = party.MapFaction;
            return Town.AllTowns
                .Where(t => t?.Settlement != null && t.Settlement.IsActive)
                .Select(t => t.Settlement)
                .Where(s => faction == null || s.MapFaction == null || !FactionManager.IsAtWarAgainstFaction(faction, s.MapFaction))
                .OrderBy(s => party.Position.Distance(s.GatePosition))
                .Take(count)
                .Select(s => s.StringId)
                .ToList();
        }

        public void GoTo(string partyId, string settlementId)
        {
            var party = FindParty(partyId);
            var settlement = FindSettlement(settlementId);
            if (party != null && settlement != null)
            {
                party.ShouldJoinPlayerBattles = false;
                party.SetMoveGoToSettlement(settlement, Land, false);
            }
        }

        public void FollowPlayer(string partyId)
        {
            var party = FindParty(partyId);
            var main = Campaign.Current == null ? null : MobileParty.MainParty;
            if (party != null && main != null)
            {
                party.ShouldJoinPlayerBattles = true;
                party.SetMoveEscortParty(main, Land, false);
            }
        }

        public void RefreshWarWithPlayer(string clanId)
        {
            var clan = FindClan(clanId);
            var player = Campaign.Current == null ? null : Clan.PlayerClan;
            if (clan == null || player == null)
            {
                return;
            }

            try
            {
                RefreshWar(clan, player);
            }
            catch (Exception ex)
            {
                LoaLog.Error("NpcAdventurers", $"Failed to refresh {clanId}'s war with the player", ex);
            }
        }

        private static void RefreshWar(Clan clan, Clan player)
        {
            clan.UpdateFactionsAtWarWith();
            player.UpdateFactionsAtWarWith();
            if (player.MapFaction != null && player.MapFaction != player)
            {
                player.MapFaction.UpdateFactionsAtWarWith();
            }

            foreach (var settlement in clan.Settlements.ToList())
            {
                settlement?.Party?.SetVisualAsDirty();
            }

            foreach (var component in clan.WarPartyComponents.ToList())
            {
                component?.MobileParty?.Party?.SetVisualAsDirty();
            }
        }

        public void Release(string partyId, string? nearTownId)
        {
            var party = FindParty(partyId);
            if (party == null)
            {
                return;
            }

            party.ShouldJoinPlayerBattles = false;
            var town = FindSettlement(nearTownId);
            if (town != null)
            {
                party.SetMovePatrolAroundSettlement(town, Land, false);
            }
            else
            {
                party.SetMoveModeHold();
            }
        }

        public void Relock(string partyId)
        {
            var party = FindParty(partyId);
            if (party != null)
            {
                Lock(party);
                if (party.ActualClan?.Name is TextObject name)
                {
                    party.Party.SetCustomName(name);
                }
            }
        }

        public bool AddTroops(string partyId, string troopId, int count)
        {
            var party = FindParty(partyId);
            var troop = FindTroop(troopId);
            if (party == null || troop == null || count <= 0)
            {
                return false;
            }

            party.MemberRoster.AddToCounts(troop, count);
            return true;
        }

        public int TroopCount(string partyId, string troopId) =>
            FindTroop(troopId) is CharacterObject troop ? FindParty(partyId)?.MemberRoster.GetTroopCount(troop) ?? 0 : 0;

        public void LoseMen(string partyId, float share)
        {
            var party = FindParty(partyId);
            if (party == null || share <= 0f)
            {
                return;
            }

            var roster = party.MemberRoster;
            var toLose = (int)Math.Round(roster.TotalRegulars * Math.Min(1f, share));
            for (var i = roster.Count - 1; i >= 0 && toLose > 0; i--)
            {
                var element = roster.GetElementCopyAtIndex(i);
                if (element.Character == null || element.Character.IsHero || element.Number <= 0)
                {
                    continue;
                }

                var remove = Math.Min(toLose, element.Number);
                var fromWounded = Math.Max(0, remove - Math.Max(0, element.Number - element.WoundedNumber));
                roster.AddToCounts(element.Character, -remove, false, -fromWounded);
                toLose -= remove;
            }
        }

        // Same roster calls as LoseMen: TroopRoster.GetElementCopyAtIndex and AddToCounts (refs/1.5.7 TroopRoster.cs).
        public int TrimToBands(string partyId, IReadOnlyDictionary<string, int> allowed)
        {
            var party = FindParty(partyId);
            if (party == null || allowed == null)
            {
                return 0;
            }

            var roster = party.MemberRoster;
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            var removed = 0;
            for (var i = roster.Count - 1; i >= 0; i--)
            {
                var element = roster.GetElementCopyAtIndex(i);
                if (element.Character == null || element.Character.IsHero || element.Number <= 0)
                {
                    continue;
                }

                var id = element.Character.StringId;
                var room = (allowed.TryGetValue(id, out var cap) ? cap : 0) - (seen.TryGetValue(id, out var had) ? had : 0);
                var remove = Math.Max(0, element.Number - Math.Max(0, room));
                seen[id] = had + element.Number - remove;
                if (remove == 0)
                {
                    continue;
                }

                // Wounded men go first: the extras are most often freed prisoners, who join wounded.
                roster.AddToCounts(element.Character, -remove, false, -Math.Min(remove, element.WoundedNumber));
                removed += remove;
            }

            return removed;
        }

        public int TroopCost(string heroId, string troopId)
        {
            var troop = FindTroop(troopId);
            var model = Campaign.Current?.Models?.PartyWageModel;
            var buyer = FindHero(heroId);
            if (troop == null || model == null || buyer == null)
            {
                return 0;
            }

            return Math.Max(0, model.GetTroopRecruitmentCost(troop, buyer, false).RoundedResultNumber);
        }

        public TroopInfo? Troop(string troopId) => LoaServices.Troops.GetTroop(troopId);

        public IReadOnlyList<string> Cultures() =>
            UsableCultures().Select(c => c.StringId).OrderBy(id => id, StringComparer.Ordinal).ToList();

        public void AddRenown(string clanId, float amount)
        {
            if (amount > 0f)
            {
                FindClan(clanId)?.AddRenown(amount, false);
            }
        }

        public string HeroName(string heroId) => FindHero(heroId)?.Name?.ToString() ?? heroId;

        public string CompanyName(string clanId) => FindClan(clanId)?.Name?.ToString() ?? clanId;

        public string SettlementName(string settlementId) => FindSettlement(settlementId)?.Name?.ToString() ?? settlementId;

        /// <summary>
        /// Sets Hero.EncyclopediaText (public setter, saved with the hero; EncyclopediaHeroPageVM shows it as the page's
        /// text), checked in refs/1.5.7 Hero.cs. {newline} is the game's own line break in TextObjects.
        /// </summary>
        public void SetProfile(string heroId, NpcProfile profile)
        {
            try
            {
                var hero = FindHero(heroId);
                if (hero == null || profile == null)
                {
                    return;
                }

                if (hero.Clan is Clan clan && clan.Name?.GetID() == "loa_npc_company_name")
                {
                    var name = PickCompanyName(clan.Culture?.StringId);
                    clan.ChangeClanName(name, name);
                    hero.PartyBelongedTo?.Party.SetCustomName(name);
                }

                var town = profile.TownId == null ? null : FindSettlement(profile.TownId)?.Name;
                TextObject activity;
                switch (profile.Activity)
                {
                    case NpcActivity.Working when profile.JobName != null:
                        activity = new TextObject(profile.JobName);
                        break;
                    case NpcActivity.ToJob:
                        activity = new TextObject("{=loa_npc_activity_to_job}Riding to {TOWN} for work");
                        break;
                    case NpcActivity.Riding:
                        activity = new TextObject("{=loa_npc_activity_riding}Riding to {TOWN}, looking for work");
                        break;
                    case NpcActivity.Hired:
                        activity = new TextObject("{=loa_npc_activity_hired}Riding with you, under contract");
                        break;
                    default:
                        activity = town != null
                            ? new TextObject("{=loa_npc_activity_resting}Resting in {TOWN}")
                            : new TextObject("{=loa_npc_activity_resting_road}Resting on the road");
                        break;
                }

                activity.SetTextVariable("TOWN", town ?? TextObject.GetEmpty());
                var text = new TextObject("{=loa_npc_profile}An adventurer company: {GOAL}. {DESCRIPTION}{newline}{newline}Now: {ACTIVITY}.{newline}Jobs done: {DONE}. Jobs failed: {FAILED}.");
                text.SetTextVariable("GOAL", new TextObject(profile.GoalName));
                text.SetTextVariable("DESCRIPTION", new TextObject(profile.GoalDescription));
                text.SetTextVariable("ACTIVITY", activity);
                text.SetTextVariable("DONE", profile.Done);
                text.SetTextVariable("FAILED", profile.Failed);
                hero.EncyclopediaText = text;
            }
            catch (Exception ex)
            {
                LoaLog.Warn(NpcAdventurerService.SystemName, $"Could not write {heroId}'s encyclopedia entry: {ex.Message}");
            }
        }

        public void Remove(string heroId, string clanId, string partyId)
        {
            if (Campaign.Current == null)
            {
                return;
            }

            var party = FindParty(partyId);
            if (party != null && party.IsActive && party.MapEvent == null)
            {
                DestroyPartyAction.Apply(null, party);
            }

            var hero = FindHero(heroId);
            var clan = FindClan(clanId);
            if (hero != null && hero.IsPrisoner)
            {
                // A prisoner stays with their captor; the clan goes once they are freed or die.
                LoaLog.Info(NpcAdventurerService.SystemName, "Left " + heroId + " with their captor; the company is gone.");
                return;
            }

            if (clan != null && !clan.IsEliminated)
            {
                DestroyClanAction.Apply(clan);
            }
            else if (hero != null && hero.IsAlive)
            {
                KillCharacterAction.ApplyByRemove(hero, false, true);
            }
        }

        private static void Lock(MobileParty party)
        {
            party.SetPartyUsedByQuest(true);
            party.Ai.SetDoNotMakeNewDecisions(true);
        }

        private static void FillRoster(MobileParty party, CultureObject culture, NpcSpawnSpec spec)
        {
            var roster = party.MemberRoster;
            for (var i = roster.Count - 1; i >= 0; i--)
            {
                var element = roster.GetElementCopyAtIndex(i);
                if (element.Character != null && !element.Character.IsHero && element.Number > 0)
                {
                    roster.AddToCounts(element.Character, -element.Number, false, -element.WoundedNumber);
                }
            }

            var added = 0;
            foreach (var (troopId, count) in spec.Troops)
            {
                var troop = FindTroop(troopId);
                if (troop != null && count > 0)
                {
                    roster.AddToCounts(troop, count);
                    added += count;
                }
                else
                {
                    LoaLog.Warn(NpcAdventurerService.SystemName, "No troop " + troopId + " for a new company; skipped.");
                }
            }

            if (added == 0 && culture.BasicTroop != null && spec.DefaultMen > 0)
            {
                roster.AddToCounts(culture.BasicTroop, spec.DefaultMen);
            }
        }

        private TextObject PickCompanyName(string? culture)
        {
            var options = LoaServices.Content?.AdventurerNicknames.Entries.Select(e => e.Value).ToList();
            var pool = options?.Where(n => n.Culture != null && n.Culture == culture).ToList();
            if (pool != null && pool.Count > 0)
            {
                return new TextObject(pool[_random.Next(pool.Count)].Name);
            }

            var fallback = options?.Where(n => n.Culture == null).ToList();
            return fallback != null && fallback.Count > 0
                ? new TextObject(fallback[_random.Next(fallback.Count)].Name)
                : new TextObject("{=loa_npc_nick_generic}The Free Pennants");
        }

        private static IEnumerable<CultureObject> UsableCultures()
        {
            if (Campaign.Current == null || MBObjectManager.Instance == null)
            {
                return Enumerable.Empty<CultureObject>();
            }

            return MBObjectManager.Instance.GetObjectTypeList<CultureObject>().Where(c =>
                c != null && c.IsMainCulture && c.BasicTroop != null
                && ((c.RebelliousHeroTemplates != null && c.RebelliousHeroTemplates.Count > 0) || (c.LordTemplates != null && c.LordTemplates.Count > 0)));
        }

        private static CultureObject? FindCulture(string? cultureId)
        {
            if (string.IsNullOrEmpty(cultureId))
            {
                return null;
            }

            var id = cultureId!.StartsWith("culture:", StringComparison.Ordinal) ? cultureId.Substring("culture:".Length) : cultureId;
            return UsableCultures().FirstOrDefault(c => c.StringId == id);
        }

        private static CultureObject? PickCulture(IRandom random)
        {
            var main = Hero.MainHero?.Culture;
            var usable = UsableCultures().ToList();
            if (usable.Count == 0)
            {
                return null;
            }

            // Half the companies share the player's culture, so the ones met early feel local.
            return main != null && usable.Contains(main) && random.NextFloat() < 0.5f ? main : usable[random.Next(usable.Count)];
        }

        private static Settlement? RandomTown(CultureObject culture, IRandom random)
        {
            if (Town.AllTowns == null)
            {
                return null;
            }

            var towns = Town.AllTowns.Where(t => t?.Settlement != null && t.Settlement.IsActive).Select(t => t.Settlement).ToList();
            var own = towns.Where(s => s.Culture == culture).ToList();
            var pool = own.Count > 0 ? own : towns;
            return pool.Count > 0 ? pool[random.Next(pool.Count)] : null;
        }

        private static Settlement? NearestTownToPlayer()
        {
            var main = MobileParty.MainParty;
            if (main == null || Town.AllTowns == null)
            {
                return null;
            }

            return Town.AllTowns
                .Where(t => t?.Settlement != null && t.Settlement.IsActive)
                .Select(t => t.Settlement)
                .OrderBy(s => main.Position.Distance(s.GatePosition))
                .FirstOrDefault();
        }

        /// <summary>
        /// Puts back any company that vanilla diplomacy pulled into kingdom politics before LoaDiplomacyModel stopped it
        /// (older saves): a company in a kingdom leaves it, and a company at war with a kingdom or clan makes peace.
        /// Bandits stay enemies, as does the player's faction for a company content made hostile: both are wars the
        /// diplomacy model fixes (GetShallowDiplomaticStance), which MakePeaceAction can't end. A hostile company whose
        /// war lists are out of date (the player changed kingdom, or the game loaded them first) gets them rebuilt. Checked against refs/1.5.7: ChangeKingdomAction.ApplyByLeaveKingdom and
        /// ApplyByLeaveKingdomAsMercenary, Clan.IsUnderMercenaryService and FactionsAtWarWith, MakePeaceAction.Apply.
        /// </summary>
        public static void KeepCompaniesIndependent()
        {
            if (Campaign.Current == null)
            {
                return;
            }

            foreach (var clan in Clan.All.Where(c => LOA.Integration.GameClans.IsNpcCompany(c) && !c.IsEliminated).ToList())
            {
                try
                {
                    if (clan.Kingdom != null)
                    {
                        var kingdom = clan.Kingdom.StringId;
                        if (clan.IsUnderMercenaryService)
                        {
                            ChangeKingdomAction.ApplyByLeaveKingdomAsMercenary(clan, false);
                        }
                        else
                        {
                            ChangeKingdomAction.ApplyByLeaveKingdom(clan, false);
                        }

                        LoaLog.Info("NpcAdventurers", $"{clan.StringId} left {kingdom}: adventurer companies stay out of kingdoms");
                    }

                    var diplomacy = Campaign.Current.Models.DiplomacyModel;
                    foreach (var enemy in clan.FactionsAtWarWith.Where(f => f != null && !f.IsBanditFaction && f != clan
                                 && !diplomacy.GetShallowDiplomaticStance(clan, f).HasValue).ToList())
                    {
                        MakePeaceAction.Apply(clan, enemy);
                        LoaLog.Info("NpcAdventurers", $"{clan.StringId} made peace with {enemy.StringId}");
                    }

                    var player = Clan.PlayerClan;
                    var playerSide = player?.MapFaction;
                    if (player != null && playerSide != null && diplomacy.GetShallowDiplomaticStance(clan, playerSide) == DiplomacyModel.DiplomacyStance.War
                        && !clan.FactionsAtWarWith.Contains(playerSide))
                    {
                        RefreshWar(clan, player);
                        LoaLog.Info("NpcAdventurers", $"{clan.StringId} is at war with {playerSide.StringId}: rebuilt the war lists");
                    }
                }
                catch (Exception ex)
                {
                    LoaLog.Error("NpcAdventurers", $"Failed to take {clan.StringId} out of kingdom politics", ex);
                }
            }
        }

        private static Hero? FindHero(string heroId) =>
            Campaign.Current == null || string.IsNullOrEmpty(heroId) ? null : Hero.Find(heroId);

        private static Clan? FindClan(string clanId) =>
            Campaign.Current == null || string.IsNullOrEmpty(clanId) ? null : Clan.FindFirst(c => c.StringId == clanId);

        private static MobileParty? FindParty(string partyId) =>
            Campaign.Current == null || string.IsNullOrEmpty(partyId)
                ? null
                : MobileParty.All.FirstOrDefault(p => p != null && p.IsActive && p.StringId == partyId);

        private static Settlement? FindSettlement(string? settlementId)
        {
            if (Campaign.Current == null || string.IsNullOrEmpty(settlementId))
            {
                return null;
            }

            var id = settlementId!;
            var colon = id.IndexOf(':');
            return Settlement.Find(colon >= 0 ? id.Substring(colon + 1) : id);
        }

        private static CharacterObject? FindTroop(string troopId)
        {
            if (Campaign.Current == null || string.IsNullOrEmpty(troopId))
            {
                return null;
            }

            var id = troopId.StartsWith("troop:", StringComparison.Ordinal) ? troopId.Substring("troop:".Length) : troopId;
            var troop = CharacterObject.Find(id);
            return troop == null || troop.IsHero ? null : troop;
        }
    }
}
