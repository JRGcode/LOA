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

        public int PlayerPartySize => Campaign.Current == null ? 0 : MobileParty.MainParty?.MemberRoster?.TotalManCount ?? 0;

        public IReadOnlyList<SpawnTroop>? PartyTemplateTroops(string templateId)
        {
            var template = Campaign.Current == null ? null : MBObjectManager.Instance?.GetObject<PartyTemplateObject>(templateId);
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

            var troops = order.Troops
                .Select(t => (Troop: CharacterObject.Find(t.Key), Count: t.Value))
                .Where(t => t.Troop != null && !t.Troop.IsHero && t.Count > 0)
                .ToList();
            if (troops.Count == 0)
            {
                error = "none of the rolled troops exist";
                return null;
            }

            var party = BanditPartyComponent.CreateBanditParty(order.IdBase, clan, hideout, false, clan.DefaultPartyTemplate, ToVec(order.Position));
            if (party == null)
            {
                error = "CreateBanditParty returned nothing";
                return null;
            }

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
                party.IgnoreByOtherPartiesTill(CampaignTime.DaysFromNow((float)Math.Max(0, order.IgnoredUntilDay - CampaignTime.Now.ToDays)));
                party.Ai.SetDoNotMakeNewDecisions(true);
                party.InitializePartyTrade(QuestHelper.CalculateInitialGoldForBanditQuestParty(party));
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

        public void EngagePlayer(string partyId)
        {
            var main = MobileParty.MainParty;
            if (main != null)
            {
                Find(partyId)?.SetMoveEngageParty(main, Land);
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

        private static MapPoint ToPoint(CampaignVec2 position)
        {
            var vec = position.ToVec2();
            return new MapPoint(vec.x, vec.y);
        }

        private static CampaignVec2 ToVec(MapPoint point) => new CampaignVec2(new Vec2(point.X, point.Y), true);
    }
}
