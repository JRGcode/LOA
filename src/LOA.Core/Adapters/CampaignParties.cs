using System;
using System.Collections.Generic;
using System.Linq;
using Helpers;
using LOA.Services.Content;
using LOA.Services.Spawning;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.ObjectSystem;

namespace LOA.Adapters
{
    /// <summary>
    /// The game behind the PartySpawner. Party creation and movement changed between versions, so every such
    /// call is here. Follows the quest parties in refs/1.5.7 Issues/CaravanAmbushIssueBehavior.cs (create a
    /// bandit party at the nearest hideout's clan, clear and refill its roster, SetPartyUsedByQuest,
    /// IgnoreByOtherPartiesTill, Ai.SetDoNotMakeNewDecisions, InitializePartyTrade with
    /// QuestHelper.CalculateInitialGoldForBanditQuestParty). Checked against refs/1.5.7:
    /// PartyComponents/BanditPartyComponent.CreateBanditParty, MobileParty.CreateParty (makes the id unique),
    /// MobileParty.UpdateLocator, Position (CampaignVec2), MapEvent, SiegeEvent, Aggressiveness, the SetMove*
    /// methods with NavigationType, MobilePartyAi.SetInitiative, DestroyPartyAction.Apply(null, party),
    /// VisualTrackerManager.RegisterObject and RemoveTrackedObject, IMapScene.GetAccessiblePointNearPosition,
    /// SettlementHelper.FindNearestSettlementToPoint and FindNearestHideoutToMobileParty, Settlement.All, Find,
    /// Position and GatePosition, Clan.BanditFactions, PartyTemplateObject.Stacks (PartyTemplateStack.Character, MinValue,
    /// MaxValue) and CampaignTime.DaysFromNow.
    /// </summary>
    internal sealed class CampaignParties : IPartyWorld
    {
        private const MobileParty.NavigationType Land = MobileParty.NavigationType.Default;

        private readonly Dictionary<string, MobileParty> _cache = new Dictionary<string, MobileParty>(StringComparer.Ordinal);

        public MapPoint? PlayerPosition => Campaign.Current == null || MobileParty.MainParty == null ? null : ToPoint(MobileParty.MainParty.Position);

        public int PlayerLevel => Campaign.Current == null ? 0 : Hero.MainHero?.Level ?? 0;

        public int PlayerPartySize => Campaign.Current == null ? 0 : MobileParty.MainParty?.MemberRoster?.TotalManCount ?? 0;

        public (int Ready, int TypicalTier) PlayerFightingForce
        {
            get
            {
                var roster = Campaign.Current == null ? null : MobileParty.MainParty?.MemberRoster;
                if (roster == null)
                {
                    return (0, 1);
                }

                var ready = roster.TotalHealthyCount;
                var tiers = roster.GetTroopRoster().Where(e => e.Character != null)
                    .Sum(e => Math.Max(0, e.Number - e.WoundedNumber) * Math.Max(1, e.Character.Tier));
                return (ready, ready > 0 ? Math.Max(1, (int)Math.Round(tiers / (double)ready)) : 1);
            }
        }

        public IReadOnlyList<SpawnTroop>? PartyTemplateTroops(string templateId)
        {
            var template = Campaign.Current == null ? null : MBObjectManager.Instance?.GetObject<PartyTemplateObject>(templateId);
            return TemplateTroops(template);
        }

        private static IReadOnlyList<SpawnTroop>? TemplateTroops(PartyTemplateObject? template)
        {
            if (template?.Stacks == null)
            {
                return null;
            }

            return template.Stacks
                .Where(s => s.Character != null && !s.Character.IsHero)
                .Select(s => new SpawnTroop(s.Character.StringId, Math.Max(1, (s.MinValue + s.MaxValue + 1) / 2)))
                .ToList();
        }

        public bool TroopExists(string troopId)
        {
            var troop = Campaign.Current == null || string.IsNullOrEmpty(troopId) ? null : CharacterObject.Find(troopId);
            return troop != null && !troop.IsHero;
        }

        // Pinned 1.5.7 CharacterObject.Tier uses the active CharacterStatsModel. UpgradeTargets contains the actual troop tree.
        public int TroopTier(string troopId) => Campaign.Current == null ? 0 : CharacterObject.Find(troopId)?.Tier ?? 0;

        public IReadOnlyList<string> TroopUpgrades(string troopId) => Campaign.Current == null ? Array.Empty<string>()
            : CharacterObject.Find(troopId)?.UpgradeTargets.Where(t => t != null && !t.IsHero).Select(t => t.StringId).ToArray()
                ?? Array.Empty<string>();

        public bool BanditClanExists(string clanId) => FindBanditClan(clanId) != null;

        public MapPoint AccessiblePoint(MapPoint point)
        {
            var scene = Campaign.Current?.MapSceneWrapper;
            if (scene == null)
            {
                return point;
            }

            var position = ToVec(point);
            return ToPoint(scene.GetAccessiblePointNearPosition(in position, 1f));
        }

        /// <summary>
        /// Batch 3: whether the point's navigation face takes land parties. Checked against refs/1.5.7:
        /// NavigationHelper.IsPositionValidForNavigationType(CampaignVec2, MobileParty.NavigationType.Default), which
        /// asks the party navigation model about the face's terrain (CoastalSea and OpenSea are naval only).
        /// </summary>
        public bool IsLand(MapPoint point)
        {
            if (Campaign.Current?.MapSceneWrapper == null)
            {
                return true;
            }

            return NavigationHelper.IsPositionValidForNavigationType(ToVec(point), MobileParty.NavigationType.Default);
        }

        public float DistanceToNearestSettlement(MapPoint point)
        {
            var nearest = float.MaxValue;
            if (Campaign.Current == null)
            {
                return nearest;
            }

            // Every kind, hideouts included: a party standing inside any settlement's footprint can't be reached.
            foreach (var settlement in Settlement.All)
            {
                if (settlement != null)
                {
                    nearest = Math.Min(nearest, point.DistanceTo(ToPoint(settlement.Position)));
                }
            }

            return nearest;
        }

        public string? NearestTown(MapPoint point)
        {
            if (Campaign.Current == null)
            {
                return null;
            }

            var position = ToVec(point);
            return SettlementHelper.FindNearestSettlementToPoint(in position, s => s.IsTown && s.IsActive)?.StringId;
        }

        public string? NearestHostileTown(MapPoint point)
        {
            var faction = Campaign.Current == null ? null : Clan.PlayerClan?.MapFaction;
            if (faction == null)
            {
                return null;
            }

            var position = ToVec(point);
            return SettlementHelper.FindNearestSettlementToPoint(in position, s => s.IsTown && s.IsActive
                && s.MapFaction != null && FactionManager.IsAtWarAgainstFaction(faction, s.MapFaction))?.StringId;
        }

        public MapPoint? SettlementPosition(string settlementId)
        {
            var settlement = FindSettlement(settlementId);
            return settlement == null ? null : ToPoint(settlement.GatePosition);
        }

        public string? CreateBanditParty(PartyOrder order, out string? error)
        {
            error = null;
            var clan = FindBanditClan(order.ClanId);
            if (clan == null)
            {
                error = $"no bandit clan {order.ClanId}";
                return null;
            }

            var main = MobileParty.MainParty;
            var hideout = main == null ? null : SettlementHelper.FindNearestHideoutToMobileParty(main, Land);
            if (hideout == null)
            {
                error = "the map has no hideout for a bandit party to belong to";
                return null;
            }

            var troops = Troops(order, out error);
            if (troops == null)
            {
                return null;
            }

            var party = BanditPartyComponent.CreateBanditParty(order.IdBase, clan, hideout, false, clan.DefaultPartyTemplate, ToVec(order.Position));
            if (party == null)
            {
                error = "CreateBanditParty returned nothing";
                return null;
            }

            return Finish(party, order, troops, bandit: true);
        }

        /// <summary>
        /// A party of the settlement owner clan, led by nobody and owned by the clan leader, as the guards' party in
        /// refs/1.5.7 Issues/GangLeaderNeedsWeaponsIssueQuestBehavior.cs (CustomPartyComponent.CreateCustomPartyWithTroopRoster
        /// with Settlement.OwnerClan and OwnerClan.Leader, TroopRoster.CreateDummyTroopRoster). The game picks the id
        /// ("quest_party_template_N"), so it doesn't carry LOA's prefix; the registry tracks it by that id.
        /// </summary>
        public string? CreateFactionParty(PartyOrder order, string settlementId, out string? error)
        {
            error = null;
            var settlement = FindSettlement(settlementId);
            var clan = settlement?.OwnerClan;
            if (settlement == null || clan == null || clan.IsEliminated || clan.Leader == null)
            {
                error = $"{settlementId} has no owner clan with a leader to send the party";
                return null;
            }

            var troops = Troops(order, out error);
            if (troops == null)
            {
                return null;
            }

            var name = new TextObject(order.Name ?? "{=loa_spawn_faction_patrol_name}Patrol");
            var party = CustomPartyComponent.CreateCustomPartyWithTroopRoster(ToVec(order.Position), 1f, settlement, name, clan,
                TroopRoster.CreateDummyTroopRoster(), TroopRoster.CreateDummyTroopRoster(), clan.Leader);
            if (party == null)
            {
                error = "CreateCustomPartyWithTroopRoster returned nothing";
                return null;
            }

            return Finish(party, order, troops, bandit: false);
        }

        public IReadOnlyList<SpawnTroop>? SettlementCultureTroops(string settlementId)
        {
            var culture = FindSettlement(settlementId)?.Culture;
            if (culture == null)
            {
                return null;
            }

            var troops = new List<SpawnTroop>();
            if (culture.BasicTroop != null)
            {
                troops.Add(new SpawnTroop(culture.BasicTroop.StringId, 3));
            }

            if (culture.EliteBasicTroop != null)
            {
                troops.Add(new SpawnTroop(culture.EliteBasicTroop.StringId, 1));
            }

            return troops;
        }

        // CaravanHelper.cs selects land templates by ShipHulls.Count. CultureObject.cs exposes the rosters.
        public IReadOnlyList<SpawnTroop>? SettlementCaravanTroops(string settlementId)
        {
            var culture = FindSettlement(settlementId)?.Culture;
            var troops = TemplateTroops(culture?.CaravanPartyTemplates?.FirstOrDefault(template => template.ShipHulls.Count == 0));
            if (troops?.Count > 0)
            {
                return troops;
            }

            return culture?.CaravanGuard is CharacterObject guard
                ? new[] { new SpawnTroop(guard.StringId, 1) }
                : null;
        }

        private static List<(CharacterObject Troop, int Count)>? Troops(PartyOrder order, out string? error)
        {
            error = null;
            var troops = order.Troops
                .Select(t => (Troop: CharacterObject.Find(t.Key), Count: t.Value))
                .Where(t => t.Troop != null && !t.Troop.IsHero && t.Count > 0)
                .ToList();
            if (troops.Count == 0)
            {
                error = "none of the rolled troops exist";
                return null;
            }

            return troops;
        }

        private string Finish(MobileParty party, PartyOrder order, List<(CharacterObject Troop, int Count)> troops, bool bandit)
        {
            try
            {
                if (order.Name != null)
                {
                    party.Party.SetCustomName(new TextObject(order.Name));
                }

                party.MemberRoster.Clear();
                foreach (var (troop, count) in troops)
                {
                    party.MemberRoster.AddToCounts(troop, count);
                }

                MobileParty.UpdateLocator(party);
                party.SetPartyUsedByQuest(true);
                party.Ai.SetDoNotMakeNewDecisions(true);
                if (bandit)
                {
                    // A faction patrol is there to fight bandits, so only bandit parties are left alone by the AI.
                    party.IgnoreByOtherPartiesTill(CampaignTime.DaysFromNow((float)Math.Max(0, order.IgnoredUntilDay - CampaignTime.Now.ToDays)));
                    party.InitializePartyTrade(BanditQuestGold(party));
                }

                switch (order.Behaviour)
                {
                    case SpawnBehaviour.Ambush:
                    case SpawnBehaviour.Hunt:
                        party.Aggressiveness = 1f;
                        break;
                    case SpawnBehaviour.Flee:
                        party.Aggressiveness = 0f;
                        break;
                }

                if (order.Tracked)
                {
                    Campaign.Current.VisualTrackerManager?.RegisterObject(party);
                }
            }
            catch (Exception)
            {
                // A half-made party mustn't stay on the map.
                Destroy(party);
                throw;
            }

            _cache[party.StringId] = party;
            return party.StringId;
        }

        public bool PartyExists(string partyId) => Find(partyId) != null;

        public MapPoint? PartyPosition(string partyId)
        {
            var party = Find(partyId);
            return party == null ? null : ToPoint(party.Position);
        }

        public bool IsInBattle(string partyId)
        {
            var party = Find(partyId);
            return party != null && (party.MapEvent != null || party.SiegeEvent != null);
        }

        public void Patrol(string partyId, MapPoint point) => Find(partyId)?.SetMovePatrolAroundPoint(ToVec(point), Land);

        public void Hold(string partyId) => Find(partyId)?.SetMoveModeHold();

        public bool AttackPlayerNow(string partyId)
        {
            EngagePlayer(partyId);
            return Find(partyId) != null && LOA.Integration.PlayerAttacks.Add(partyId);
        }

        public void EngagePlayer(string partyId)
        {
            var main = MobileParty.MainParty;
            if (main != null)
            {
                Find(partyId)?.SetMoveEngageParty(main, Land);
            }
        }

        public void EngageParty(string partyId, string targetPartyId)
        {
            var party = Find(partyId);
            var target = Find(targetPartyId);
            if (party != null && target != null)
            {
                SetPartyAiAction.GetActionForEngagingParty(party, target, Land, isFromPort: false);
            }
        }

        public void GoTo(string partyId, MapPoint point)
        {
            var party = Find(partyId);
            if (party != null)
            {
                party.Ai.SetInitiative(0f, 1f, 2f);
                party.SetMoveGoToPoint(ToVec(point), Land);
            }
        }

        public void GoToSettlement(string partyId, string settlementId)
        {
            var settlement = FindSettlement(settlementId);
            if (settlement != null)
            {
                Find(partyId)?.SetMoveGoToSettlement(settlement, Land, false);
            }
        }

        public void Destroy(string partyId)
        {
            var party = Find(partyId);
            _cache.Remove(partyId);
            if (party != null)
            {
                Destroy(party);
            }
        }

        public IReadOnlyList<string> PartiesWithPrefix(string prefix)
        {
            if (Campaign.Current == null)
            {
                return Array.Empty<string>();
            }

            return MobileParty.All.Where(p => p != null && p.IsActive && p.StringId != null && p.StringId.StartsWith(prefix, StringComparison.Ordinal))
                .Select(p => p.StringId)
                .ToList();
        }

        private static void Destroy(MobileParty party)
        {
            Campaign.Current?.VisualTrackerManager?.RemoveTrackedObject(party, true);
            if (party.IsActive)
            {
                DestroyPartyAction.Apply(null, party);
            }
        }

        private MobileParty? Find(string partyId)
        {
            if (Campaign.Current == null || string.IsNullOrEmpty(partyId))
            {
                return null;
            }

            if (_cache.TryGetValue(partyId, out var cached) && cached.IsActive && cached.StringId == partyId)
            {
                return cached;
            }

            var party = MobileParty.All.FirstOrDefault(p => p != null && p.IsActive && p.StringId == partyId);
            if (party == null)
            {
                _cache.Remove(partyId);
                return null;
            }

            _cache[partyId] = party;
            return party;
        }

        private static Clan? FindBanditClan(string clanId) =>
            Campaign.Current == null ? null : Clan.BanditFactions.FirstOrDefault(c => c.StringId == clanId);

        private static Settlement? FindSettlement(string settlementId) =>
            Campaign.Current == null || string.IsNullOrEmpty(settlementId) ? null : Settlement.Find(settlementId);

        // QuestHelper.CalculateInitialGoldForBanditQuestParty is gone in 1.4.x; this is its 1.5 formula.
        private static int BanditQuestGold(MobileParty party) =>
#if GAME_1_4
            (int)(1f * TaleWorlds.Core.MBRandom.RandomFloat * 20f * party.Party.CalculateCurrentStrength() + 50f);
#else
            QuestHelper.CalculateInitialGoldForBanditQuestParty(party);
#endif

        private static MapPoint ToPoint(CampaignVec2 position)
        {
            var vec = position.ToVec2();
            return new MapPoint(vec.x, vec.y);
        }

        private static CampaignVec2 ToVec(MapPoint point) => new CampaignVec2(new Vec2(point.X, point.Y), true);
    }
}
