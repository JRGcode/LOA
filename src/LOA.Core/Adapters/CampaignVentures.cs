using System.Linq;
using LOA.Systems.Contracts;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace LOA.Adapters
{
    /// <summary>
    /// Checked against refs/1.5.7: ItemObject.IsCraftedByPlayer, Tier and WeaponComponent; Settlement.Alleys and
    /// Alley.State and Owner (AlleyCampaignBehavior).
    /// </summary>
    internal sealed partial class CampaignContracts : IContractVentures
    {
        public bool HasForgedWeapon(string kind, int minTier) => ForgedWeapon(kind, minTier) != null;

        public bool TakeForgedWeapon(string kind, int minTier)
        {
            var item = ForgedWeapon(kind, minTier);
            if (item == null)
            {
                return false;
            }

            MobileParty.MainParty.ItemRoster.AddToCounts(item.Value.EquipmentElement, -1);
            return true;
        }

        public bool AlleyForTaking(string townId)
        {
            var alleys = FindSettlement(townId)?.Alleys;
            return alleys != null && alleys.All(a => a.Owner != Hero.MainHero)
                && alleys.Any(a => a.State == Alley.AreaState.OccupiedByGangLeader);
        }

        private static ItemRosterElement? ForgedWeapon(string kind, int minTier) => MobileParty.MainParty?.ItemRoster
            .Where(element => element.Amount > 0 && element.EquipmentElement.Item is { IsCraftedByPlayer: true } item
                && (int)item.Tier + 1 >= minTier && item.PrimaryWeapon != null && IsKind(item.PrimaryWeapon.WeaponClass, kind))
            .OrderBy(element => element.EquipmentElement.Item.Value)
            .Select(element => (ItemRosterElement?)element)
            .FirstOrDefault();

        private static bool IsKind(WeaponClass weapon, string kind) => kind switch
        {
            "sword" => weapon == WeaponClass.OneHandedSword,
            "great_sword" => weapon == WeaponClass.TwoHandedSword,
            "axe" => weapon == WeaponClass.OneHandedAxe || weapon == WeaponClass.TwoHandedAxe,
            _ => weapon == WeaponClass.OneHandedPolearm || weapon == WeaponClass.TwoHandedPolearm || weapon == WeaponClass.LowGripPolearm,
        };
    }
}
