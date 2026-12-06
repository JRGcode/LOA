using System;
using System.Linq;
using LOA.Services;
using LOA.Services.Scripting;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace LOA.Adapters
{
    /// <summary>
    /// Settlements for the settlement scripts (C08). Checked against refs/1.5.7: Settlement.cs (Find, Town, Village,
    /// Militia, BoundVillages, IsRaided, IsUnderRaid, MapFaction, GatePosition), Town.cs (Security and Loyalty, kept
    /// 0 to 100 by their setters; Prosperity, kept at 0 or more; FoodStocksUpperLimit), Fief.cs (FoodStocks),
    /// Village.cs (Hearth), MobileParty.AllBanditParties and Position, IFaction.IsAtWarWith, Kingdom.All, and
    /// Hero.cs (IsNotable, Power, AddPower, which doesn't stop at 0). Owners: Settlement.IsFortification, OwnerClan and
    /// SiegeEvent, Clan.FindFirst, Leader and IsEliminated, Hero.Clan and IsAlive, and
    /// ChangeOwnerOfSettlementAction.ApplyByGift, which moves the town's villages with it, gives it a garrison if it has
    /// none, removes its governor and fires OnSettlementOwnerChanged (as CampaignRestoration hands out fiefs).
    /// </summary>
    internal sealed class CampaignSettlements : ISettlementWorld
    {
        public bool SettlementExists(string settlementId) => CampaignContracts.FindSettlement(settlementId) != null;

        public string? TownCultureId(string settlementId)
        {
            var settlement = CampaignContracts.FindSettlement(settlementId);
            return settlement?.IsTown == true ? settlement.Culture?.StringId : null;
        }

        // PlayerTownVisitCampaignBehavior.cs uses the same wait menu for towns and castles in 1.5.7.
        internal static string? WaitingTownId()
        {
            var settlement = MobileParty.MainParty?.CurrentSettlement;
            return settlement?.IsTown == true && !settlement.IsUnderSiege
                && PlayerEncounter.Current?.IsPlayerWaiting == true
                && Campaign.Current?.CurrentMenuContext?.GameMenu?.StringId == "town_wait_menus"
                ? settlement.StringId
                : null;
        }

        public bool TryGetStat(string settlementId, SettlementStat stat, out float value)
        {
            value = 0;
            var settlement = CampaignContracts.FindSettlement(settlementId);
            if (settlement == null)
            {
                return false;
            }

            var town = settlement.Town;
            switch (stat)
            {
                case SettlementStat.Security when town != null:
                    value = town.Security;
                    return true;
                case SettlementStat.Loyalty when town != null:
                    value = town.Loyalty;
                    return true;
                case SettlementStat.Food when town != null:
                    value = town.FoodStocks;
                    return true;
                case SettlementStat.Prosperity when town != null:
                    value = town.Prosperity;
                    return true;
                case SettlementStat.Hearth when settlement.Village != null:
                    value = settlement.Village.Hearth;
                    return true;
                case SettlementStat.Militia:
                    value = settlement.Militia;
                    return true;
                default:
                    return false;
            }
        }

        public bool ChangeStat(string settlementId, SettlementStat stat, float amount, out float after)
        {
            after = 0;
            var settlement = CampaignContracts.FindSettlement(settlementId);
            if (settlement == null || !TryGetStat(settlementId, stat, out var value))
            {
                return false;
            }

            var town = settlement.Town;
            switch (stat)
            {
                case SettlementStat.Security:
                    town.Security = value + amount;
                    after = town.Security;
                    return true;
                case SettlementStat.Loyalty:
                    town.Loyalty = value + amount;
                    after = town.Loyalty;
                    return true;
                case SettlementStat.Food:
                    town.FoodStocks = Math.Max(0, Math.Min(town.FoodStocksUpperLimit(), value + amount));
                    after = town.FoodStocks;
                    return true;
                case SettlementStat.Prosperity:
                    town.Prosperity = value + amount;
                    after = town.Prosperity;
                    return true;
                case SettlementStat.Hearth:
                    settlement.Village.Hearth = Math.Max(0, value + amount);
                    after = settlement.Village.Hearth;
                    return true;
                case SettlementStat.Militia:
                    settlement.Militia = Math.Max(0, value + amount);
                    after = settlement.Militia;
                    return true;
                default:
                    return false;
            }
        }

        public int BanditPartiesNear(string settlementId, float distance)
        {
            var settlement = CampaignContracts.FindSettlement(settlementId);
            if (settlement == null)
            {
                return 0;
            }

            var gate = settlement.GatePosition;
            return MobileParty.AllBanditParties.Count(p => p != null && p.IsActive && p.Position.Distance(gate) <= distance);
        }

        public int RaidedVillages(string settlementId)
        {
            var settlement = CampaignContracts.FindSettlement(settlementId);
            return settlement?.BoundVillages?.Count(v => v?.Settlement != null && (v.Settlement.IsRaided || v.Settlement.IsUnderRaid)) ?? 0;
        }

        public bool AtWar(string settlementId)
        {
            var faction = CampaignContracts.FindSettlement(settlementId)?.MapFaction;
            return faction != null && Kingdom.All.Any(k => k != null && !k.IsEliminated && k != faction && faction.IsAtWarWith(k));
        }

        public float HeroPower(string heroId)
        {
            var hero = CampaignContracts.FindHero(heroId);
            return hero != null && hero.IsNotable ? hero.Power : 0f;
        }

        public bool ChangeHeroPower(string heroId, float amount)
        {
            var hero = CampaignContracts.FindHero(heroId);
            if (hero == null || !hero.IsNotable || !hero.IsAlive)
            {
                return false;
            }

            hero.AddPower(Math.Max(-hero.Power, amount));
            return true;
        }

        public string? OwnerClanId(string settlementId)
        {
            var settlement = CampaignContracts.FindSettlement(settlementId);
            return settlement != null && settlement.IsFortification ? settlement.OwnerClan?.StringId : null;
        }

        public string? ClanLeaderId(string clanId)
        {
            var clan = FindClan(clanId);
            return clan == null || clan.IsEliminated || clan.Leader == null || !clan.Leader.IsAlive ? null : clan.Leader.StringId;
        }

        public bool ChangeOwner(string settlementId, string heroId, out string reason)
        {
            try
            {
                var settlement = CampaignContracts.FindSettlement(settlementId);
                if (settlement == null || !settlement.IsFortification)
                {
                    reason = $"{settlementId} is not a town or castle";
                    return false;
                }

                var hero = CampaignContracts.FindHero(heroId);
                if (hero == null || !hero.IsAlive)
                {
                    reason = $"{heroId} is not a living hero";
                    return false;
                }

                if (hero.Clan == null || hero.Clan.IsEliminated)
                {
                    reason = $"{heroId} has no clan to hold {settlementId}";
                    return false;
                }

                if (settlement.OwnerClan == hero.Clan)
                {
                    reason = $"{hero.Clan.StringId} already holds {settlementId}";
                    return false;
                }

                if (settlement.SiegeEvent != null)
                {
                    reason = $"{settlementId} is under siege";
                    return false;
                }

                var before = settlement.OwnerClan?.StringId ?? "nobody";
                ChangeOwnerOfSettlementAction.ApplyByGift(settlement, hero);
                LoaLog.Info("Scripts", $"{settlementId} passed from {before} to {hero.Clan.StringId} ({heroId})");
                reason = string.Empty;
                return true;
            }
            catch (Exception ex)
            {
                LoaLog.Error("Scripts", $"Could not give {settlementId} to {heroId}", ex);
                reason = ex.Message;
                return false;
            }
        }

        private static Clan? FindClan(string clanId) =>
            Campaign.Current == null || string.IsNullOrEmpty(clanId) ? null : Clan.FindFirst(c => c.StringId == clanId);
    }
}
