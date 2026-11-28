using LOA.Systems.Artifacts;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace LOA.Adapters
{
    /// <summary>
    /// The game calls artifacts need (C12). Checked in refs/1.5.7: MobileParty.cs (MainParty, CurrentSettlement,
    /// ItemRoster), Settlement.cs (IsTown), Hero.cs (IsPrisoner), ItemRoster.cs (AddToCounts(ItemObject, int))
    /// and MBObjectManager.GetObject&lt;ItemObject&gt;, as CampaignContracts.FindItem uses it.
    /// </summary>
    internal sealed class CampaignArtifacts : IArtifactWorld
    {
        public bool InTown()
        {
            if (Campaign.Current == null || MobileParty.MainParty == null || Hero.MainHero == null || Hero.MainHero.IsPrisoner)
            {
                return false;
            }

            return MobileParty.MainParty.CurrentSettlement?.IsTown == true;
        }

        public bool GiveItem(string itemId)
        {
            if (Campaign.Current == null || MobileParty.MainParty == null || string.IsNullOrEmpty(itemId) || MBObjectManager.Instance == null)
            {
                return false;
            }

            var item = MBObjectManager.Instance.GetObject<ItemObject>(itemId);
            if (item == null)
            {
                return false;
            }

            MobileParty.MainParty.ItemRoster.AddToCounts(item, 1);
            return true;
        }
    }
}
