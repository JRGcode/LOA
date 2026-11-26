using System;
using System.Collections.Generic;
using System.Linq;
using Helpers;
using LOA.Services;
using LOA.Services.Spawning;
using LOA.Systems.Contracts;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.Core;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TaleWorlds.ObjectSystem;

namespace LOA.Adapters
{
    /// <summary>
    /// The campaign behind contracts. Checked against refs/1.5.7: Settlement.cs (Find, IsTown, Notables,
    /// BoundVillages, IsRaided, IsUnderRaid, GatePosition), Village.cs (VillageState), Hero.cs (Find, IsAlive,
    /// GetRelationWithPlayer), Clan.cs (PlayerClan.Renown), ChangeRelationAction.ApplyPlayerRelation and
    /// GiveGoldAction.ApplyBetweenCharacters. C08 adds: Town.AllTowns, Settlement.OwnerClan, Clan.Leader and
    /// Clan.Gold (the leader's gold), Hero.IsLord, IsPrisoner, IsNotable and Power, FactionManager.IsAtWarAgainstFaction,
    /// MBObjectManager.GetObject&lt;ItemObject&gt;, and ItemRoster.GetItemNumber and AddToCounts (as Give10GrainCheat uses).
    /// C10 adds: Hero.AllAliveHeroes, GetCampaignPosition (CampaignVec2.Invalid when unknown), IsClanLeader, IsActive,
    /// IsChild, MapFaction, Clan.IsNoble, IsMinorFaction, IsEliminated, MobileParty.MainParty.Position and
    /// SettlementHelper.FindNearestSettlementToPoint.
    /// </summary>
    internal sealed class CampaignContracts : IContractWorld
    {
        public bool IsTown(string settlementId) => FindSettlement(settlementId)?.IsTown == true;

        public IReadOnlyList<string> TownNotables(string townId)
        {
            var town = FindSettlement(townId);
            return town?.Notables == null
                ? Array.Empty<string>()
                : town.Notables.Where(h => h != null && h.IsAlive).Select(h => h.StringId).OrderBy(id => id, StringComparer.Ordinal).ToList();
        }

        public IReadOnlyList<string> TownVillages(string townId)
        {
            var town = FindSettlement(townId);
            return town?.BoundVillages == null
                ? Array.Empty<string>()
                : town.BoundVillages
                    .Where(v => v?.Settlement != null && v.VillageState == Village.VillageStates.Normal && !v.Settlement.IsUnderRaid && !v.Settlement.IsRaided)
                    .Select(v => v.Settlement.StringId)
                    .OrderBy(id => id, StringComparer.Ordinal)
                    .ToList();
        }

        public bool HeroAlive(string heroId) => FindHero(heroId)?.IsAlive == true;

        public int RelationWithPlayer(string heroId)
        {
            var hero = FindHero(heroId);
            return hero == null || Hero.MainHero == null ? 0 : (int)Math.Round(hero.GetRelationWithPlayer());
        }

        public void ChangeRelationWithPlayer(string heroId, int change)
        {
            var hero = FindHero(heroId);
            if (hero != null && hero.IsAlive && change != 0 && Hero.MainHero != null)
            {
                ChangeRelationAction.ApplyPlayerRelation(hero, change, affectRelatives: false, showQuickNotification: true);
            }
        }

        public float PlayerRenown => Campaign.Current == null ? 0f : Clan.PlayerClan?.Renown ?? 0f;

        public int PlayerPartySize => Campaign.Current == null ? 0 : MobileParty.MainParty?.MemberRoster?.TotalManCount ?? 0;

        public void GivePlayerGold(int amount)
        {
            if (amount > 0 && Hero.MainHero != null)
            {
                GiveGoldAction.ApplyBetweenCharacters(null, Hero.MainHero, amount);
            }
        }

        public MapPoint? SettlementPosition(string settlementId)
        {
            var settlement = FindSettlement(settlementId);
            return settlement == null ? (MapPoint?)null : ToPoint(settlement.GatePosition);
        }

        public IReadOnlyList<string> AllTowns() =>
            Campaign.Current == null || Town.AllTowns == null
                ? (IReadOnlyList<string>)Array.Empty<string>()
                : Town.AllTowns.Where(t => t?.Settlement != null).Select(t => t.Settlement.StringId).OrderBy(id => id, StringComparer.Ordinal).ToList();

        public string? TownLord(string townId)
        {
            var settlement = FindSettlement(townId);
            var clan = settlement?.OwnerClan;
            var lord = clan?.Leader;
            if (lord == null || clan!.IsEliminated || !lord.IsAlive || lord.IsPrisoner || lord == Hero.MainHero || clan == Clan.PlayerClan)
            {
                return null;
            }

            var playerFaction = Clan.PlayerClan?.MapFaction;
            if (playerFaction != null && settlement!.MapFaction != null && FactionManager.IsAtWarAgainstFaction(playerFaction, settlement.MapFaction))
            {
                return null;
            }

            return lord.StringId;
        }

        public bool IsLord(string heroId) => FindHero(heroId)?.IsLord == true;

        public float HeroPower(string heroId)
        {
            var hero = FindHero(heroId);
            return hero != null && hero.IsNotable ? Math.Max(0f, hero.Power) : 0f;
        }

        public int ClanGold(string heroId) => Math.Max(0, FindHero(heroId)?.Clan?.Gold ?? 0);

        public bool ItemExists(string itemId) => FindItem(itemId) != null;

        public int PlayerItemCount(string itemId)
        {
            var item = FindItem(itemId);
            var roster = MobileParty.MainParty?.ItemRoster;
            return item == null || roster == null ? 0 : roster.GetItemNumber(item);
        }

        public bool TakePlayerItems(string itemId, int amount)
        {
            var item = FindItem(itemId);
            var roster = MobileParty.MainParty?.ItemRoster;
            if (item == null || roster == null || amount <= 0 || roster.GetItemNumber(item) < amount)
            {
                return false;
            }

            roster.AddToCounts(item, -amount);
            return true;
        }

        public MapPoint? PlayerPosition =>
            Campaign.Current == null || MobileParty.MainParty == null ? (MapPoint?)null : ToPoint(MobileParty.MainParty.Position);

        public MapPoint? PartyPosition(string partyId)
        {
            try
            {
                return LoaServices.Parties.PartyPosition(partyId);
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }

        public MapPoint? HeroPosition(string heroId)
        {
            var hero = FindHero(heroId);
            if (hero == null || !hero.IsAlive)
            {
                return null;
            }

            var position = hero.GetCampaignPosition();
            return position.IsValid() ? ToPoint(position) : (MapPoint?)null;
        }

        public string? NearestSettlement(MapPoint point)
        {
            if (Campaign.Current == null)
            {
                return null;
            }

            var position = new CampaignVec2(new Vec2(point.X, point.Y), true);
            return SettlementHelper.FindNearestSettlementToPoint(in position, s => s.IsTown || s.IsCastle || s.IsVillage)?.StringId;
        }

        public bool HostileToPlayer(string settlementId)
        {
            var settlement = FindSettlement(settlementId);
            var playerFaction = Clan.PlayerClan?.MapFaction;
            return settlement?.MapFaction != null && playerFaction != null && FactionManager.IsAtWarAgainstFaction(playerFaction, settlement.MapFaction);
        }

        public IReadOnlyList<string> MissiveRecipients()
        {
            if (Campaign.Current == null || Hero.AllAliveHeroes == null)
            {
                return Array.Empty<string>();
            }

            var playerFaction = Clan.PlayerClan?.MapFaction;
            return Hero.AllAliveHeroes
                .Where(h => h != null && h != Hero.MainHero && h.IsLord && h.IsClanLeader && h.IsActive && !h.IsPrisoner && !h.IsChild
                    && h.Clan != null && h.Clan != Clan.PlayerClan && h.Clan.IsNoble && !h.Clan.IsMinorFaction && !h.Clan.IsEliminated
                    && (playerFaction == null || h.MapFaction == null || !FactionManager.IsAtWarAgainstFaction(playerFaction, h.MapFaction)))
                .Select(h => h.StringId)
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>The item's name, for contract texts. Null if the game has no such item.</summary>
        internal static TaleWorlds.Localization.TextObject? ItemName(string? itemId) => itemId == null ? null : FindItem(itemId)?.Name;

        private static ItemObject? FindItem(string itemId) =>
            Campaign.Current == null || string.IsNullOrEmpty(itemId) || MBObjectManager.Instance == null
                ? null
                : MBObjectManager.Instance.GetObject<ItemObject>(itemId);

        private static MapPoint ToPoint(CampaignVec2 position)
        {
            var vec = position.ToVec2();
            return new MapPoint(vec.x, vec.y);
        }

        /// <summary>The town the player is in, else the nearest town to the player's party (Town.AllTowns), for the console.</summary>
        internal static string? PlayerTownId()
        {
            if (Campaign.Current == null || MobileParty.MainParty == null)
            {
                return null;
            }

            var here = Settlement.CurrentSettlement;
            if (here != null && here.IsTown)
            {
                return here.StringId;
            }

            var position = MobileParty.MainParty.Position;
            return Town.AllTowns?
                .Where(t => t?.Settlement != null)
                .OrderBy(t => t.Settlement.GatePosition.Distance(position))
                .Select(t => t.Settlement.StringId)
                .FirstOrDefault();
        }

        internal static Settlement? FindSettlement(string id) =>
            Campaign.Current == null || string.IsNullOrEmpty(id) ? null : Settlement.Find(id);

        internal static Hero? FindHero(string id) =>
            Campaign.Current == null || string.IsNullOrEmpty(id) ? null : Hero.Find(id);
    }
}
