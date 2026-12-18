using System;
using LOA.Systems.Provisions;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace LOA.Adapters
{
    /// <summary>
    /// The game calls behind provisions: the ground under a party, the party's food items, grain prices and
    /// paying a town. Checked against refs/1.5.7: IMapScene.GetFaceTerrainType, Campaign.MapSceneWrapper,
    /// MobileParty.CurrentNavigationFace/IsCurrentlyAtSea/ItemRoster, TaleWorlds.Core.TerrainType,
    /// ItemRoster indexer/AddToCounts(EquipmentElement, int), ItemObject.IsFood, DefaultItems.Grain,
    /// Town.GetItemPrice, GiveGoldAction.ApplyForCharacterToSettlement.
    /// </summary>
    internal static class CampaignProvisions
    {
        /// <summary>How hard a map terrain is on provisions. At sea counts as open ground.</summary>
        public static Ground GroundOf(TerrainType terrain)
        {
            switch (terrain)
            {
                case TerrainType.RuralArea:
                case TerrainType.Bridge:
                    return Ground.Road;
                case TerrainType.Forest:
                case TerrainType.Fording:
                case TerrainType.River:
                case TerrainType.Swamp:
                    return Ground.Rough;
                case TerrainType.Desert:
                case TerrainType.Dune:
                case TerrainType.Mountain:
                case TerrainType.Canyon:
                case TerrainType.Cliff:
                case TerrainType.Snow:
                    return Ground.Hard;
                default:
                    return Ground.Open;
            }
        }

        /// <summary>The ground under a party now.</summary>
        public static Ground GroundUnder(MobileParty party)
        {
            if (party.IsCurrentlyAtSea || Campaign.Current?.MapSceneWrapper == null)
            {
                return Ground.Open;
            }

            return GroundOf(Campaign.Current.MapSceneWrapper.GetFaceTerrainType(party.CurrentNavigationFace));
        }

        /// <summary>Removes every food item from the party's inventory and returns how many there were.</summary>
        public static int TakeAllFood(MobileParty party)
        {
            var roster = party.ItemRoster;
            var total = 0;
            for (var i = roster.Count - 1; i >= 0; i--)
            {
                var element = roster[i];
                if (element.EquipmentElement.Item == null || !element.EquipmentElement.Item.IsFood || element.Amount <= 0)
                {
                    continue;
                }

                total += element.Amount;
                roster.AddToCounts(element.EquipmentElement, -element.Amount);
            }

            return total;
        }

        /// <summary>Adds grain to the party's inventory, for provisions turned back into food. Returns false if there is no grain item.</summary>
        public static bool AddGrain(MobileParty party, int amount)
        {
            var grain = DefaultItems.Grain;
            if (grain == null || amount <= 0)
            {
                return grain != null;
            }

            party.ItemRoster.AddToCounts(grain, amount);
            return true;
        }

        /// <summary>A town's prosperity by its settlement id, or null if no such town exists.</summary>
        public static float? TownProsperity(string settlementId)
        {
            var settlement = Settlement.Find(settlementId);
            return settlement?.Town == null ? (float?)null : settlement.Town.Prosperity;
        }

        /// <summary>The price of one provision in a town: half again the town's grain price, at least ProvisionRules.MinTownPrice.</summary>
        public static int PricePerProvision(Town town)
        {
            var grain = DefaultItems.Grain;
            var price = grain == null ? 0 : town.GetItemPrice(grain, MobileParty.MainParty);
            var modifiers = LOA.Services.LoaServices.IsReady
                ? LOA.Services.LoaServices.Modifiers.Calculate(LOA.Services.Modifiers.StatKeys.ProvisionsPrice)
                : null;
            return ProvisionRules.TownPrice(price, modifiers);
        }

        /// <summary>The main hero pays a settlement, which shows the game's own gold message.</summary>
        public static void PayTown(Settlement settlement, int gold)
        {
            if (gold > 0)
            {
                GiveGoldAction.ApplyForCharacterToSettlement(Hero.MainHero, settlement, gold);
            }
        }
    }
}
