using System;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace LOA.Adapters
{
    internal static class CampaignTroopAmmunition
    {
        // The 1.5.7 SandboxAgentStatCalculateModel uses SetAmountOfSlot with overflow for extra quiver capacity.
        internal static void Add(Agent agent, int extra)
        {
            if (extra <= 0)
            {
                return;
            }

            var equipment = agent.Equipment;
            for (var index = 0; index < (int)EquipmentIndex.NumAllWeaponSlots; index++)
            {
                var slot = (EquipmentIndex)index;
                var weapon = equipment[slot];
                if (!weapon.IsEmpty && weapon.CurrentUsageItem is { IsConsumable: true } usage
                    && ArtifactWeaponUsage.Family(usage.WeaponClass) != null)
                {
                    var amount = (short)Math.Min(short.MaxValue, weapon.Amount + extra);
                    equipment.SetAmountOfSlot(slot, amount, addOverflowToMaxAmount: true);
                    return;
                }
            }
        }
    }
}
