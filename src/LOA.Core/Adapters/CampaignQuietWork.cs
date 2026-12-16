using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LOA.Services;
using LOA.Systems.Contracts;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Locations;
using TaleWorlds.Localization;

namespace LOA.Adapters
{
    /// <summary>
    /// The game behind trade profit runs, army scouting, disguised contacts and house jobs. Checked against refs/1.5.7:
    /// MobileParty.cs (LeaderHero, IsLordParty, IsActive, CurrentSettlement, MapFaction, Position, SeeingRange),
    /// CampaignVec2.Distance, FactionManager.IsAtWarAgainstFaction, EncounterGameMenuBehavior._alreadySneakedSettlements
    /// (its record of towns with a disguise contact, synced in its save), Location.cs (CanBeReserved, IsReserved,
    /// ReserveLocation, RemoveReservation, RemoveAllCharacters), and ProdigalSonIssueBehavior, which reserves a house the same way.
    /// </summary>
    internal sealed partial class CampaignContracts : IContractQuietWork
    {
        /// <summary>The houses a town can lend to a job: the game's own house_1 to house_3 (DefaultSettlementAccessModel).</summary>
        internal static readonly string[] HouseIds = { "house_1", "house_2", "house_3" };

        private static readonly AccessTools.FieldRef<EncounterGameMenuBehavior, List<Settlement>>? SneakedSettlements = FindSneaked();

        public IReadOnlyList<string> ArmyLeaders(string townId)
        {
            var town = FindSettlement(townId);
            if (Campaign.Current == null || town?.MapFaction == null)
            {
                return Array.Empty<string>();
            }

            var here = town.GatePosition;
            return MobileParty.AllLordParties
                .Where(p => IsEnemyLordParty(p, town.MapFaction))
                .OrderBy(p => p.Position.Distance(here))
                .Select(p => p.LeaderHero.StringId)
                .ToList();
        }

        public bool IsArmyLeader(string townId, string heroId)
        {
            var town = FindSettlement(townId);
            var party = FindHero(heroId)?.PartyBelongedTo;
            return town?.MapFaction != null && party != null && party.LeaderHero?.StringId == heroId && IsEnemyLordParty(party, town.MapFaction);
        }

        public bool PlayerShadows(string heroId)
        {
            var main = MobileParty.MainParty;
            var party = FindHero(heroId)?.PartyBelongedTo;
            if (main == null || party == null || !party.IsActive || party.CurrentSettlement != null || main.CurrentSettlement != null)
            {
                return false;
            }

            return party.Position.Distance(main.Position) <= main.SeeingRange;
        }

        public bool DisguiseAvailable => SneakedSettlements != null;

        public bool ContactSet(string townId)
        {
            var behavior = Campaign.Current?.GetCampaignBehavior<EncounterGameMenuBehavior>();
            var town = FindSettlement(townId);
            return behavior != null && town != null && SneakedSettlements != null && SneakedSettlements(behavior)?.Contains(town) == true;
        }

        public bool HouseFree(string townId) => FreeHouse(FindSettlement(townId)) != null;

        public string? ReserveHouse(string townId, string giverId)
        {
            var house = FreeHouse(FindSettlement(townId));
            if (house == null)
            {
                return null;
            }

            var name = new TextObject("{=loa_contract_house_name}The house {GIVER} pointed out")
                .SetTextVariable("GIVER", FindHero(giverId)?.Name ?? new TextObject("{=loa_contract_house_someone}your client"));
            house.ReserveLocation(name, name);
            return house.IsReserved ? house.StringId : null;
        }

        public void ReleaseHouse(string townId, string houseId)
        {
            var house = House(FindSettlement(townId), houseId);
            if (house == null || !house.IsReserved)
            {
                return;
            }

            house.RemoveAllCharacters();
            house.RemoveReservation();
        }

        /// <summary>The town's house with that id, or null.</summary>
        internal static Location? House(Settlement? town, string houseId) =>
            town?.LocationComplex?.GetListOfLocations().FirstOrDefault(l => l != null && l.StringId == houseId && HouseIds.Contains(l.StringId));

        private static Location? FreeHouse(Settlement? town) =>
            town == null || !town.IsTown ? null
                : town.LocationComplex?.GetListOfLocations().FirstOrDefault(l => l != null && HouseIds.Contains(l.StringId) && l.CanBeReserved && !l.IsReserved);

        private static bool IsEnemyLordParty(MobileParty party, IFaction faction) =>
            party != null && party.IsActive && party.IsLordParty && party.LeaderHero is { IsAlive: true, IsPrisoner: false } leader
                && leader != Hero.MainHero && party.MapFaction != null && party.MapFaction != Clan.PlayerClan?.MapFaction
                && ContractState.IsSaveableId(leader.StringId) && FactionManager.IsAtWarAgainstFaction(party.MapFaction, faction);

        private static AccessTools.FieldRef<EncounterGameMenuBehavior, List<Settlement>>? FindSneaked()
        {
            try
            {
                return AccessTools.Field(typeof(EncounterGameMenuBehavior), "_alreadySneakedSettlements") == null
                    ? null
                    : AccessTools.FieldRefAccess<EncounterGameMenuBehavior, List<Settlement>>("_alreadySneakedSettlements");
            }
            catch (Exception ex)
            {
                LoaLog.Warn(ContractService.SystemName, $"Disguised contracts are off: the game's contact record was not found ({ex.Message})");
                return null;
            }
        }
    }
}
