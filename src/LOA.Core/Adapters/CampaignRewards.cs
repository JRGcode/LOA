using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Systems.Rewards;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Extensions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.ObjectSystem;

namespace LOA.Adapters
{
    /// <summary>
    /// The player's development for reward picks (C11). Checked in refs/1.5.7:
    /// TaleWorlds.CampaignSystem.CharacterDevelopment/HeroDeveloper.cs (ChangeSkillLevel, which adds the xp
    /// for whole levels; UnspentAttributePoints and UnspentFocusPoints, public setters), Hero.cs (MainHero,
    /// HeroDeveloper) and Extensions/Skills.cs (Skills.All). Gear: TaleWorlds.Core ItemObject.cs (ItemType, Tier,
    /// NotMerchandise, IsCraftedByPlayer, IsUniqueItem, MultiplayerItem, HorseComponent.IsPackAnimal), checked in refs/1.5.7.
    /// </summary>
    internal sealed class CampaignRewards : IRewardWorld, IGearWorld
    {
        public IReadOnlyList<string> GearIds(string slot, int tier) =>
            MBObjectManager.Instance.GetObjectTypeList<ItemObject>()
                .Where(i => !i.NotMerchandise && !i.IsCraftedByPlayer && !i.IsUniqueItem && !i.MultiplayerItem
                    && (int)i.Tier == tier - 1 && SlotOf(i) is { } own && GearSlots.Fits(slot, own))
                .Select(i => i.StringId)
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList();

        public string? ItemName(string itemId) => MBObjectManager.Instance.GetObject<ItemObject>(itemId)?.Name.ToString();

        public bool GiveItem(string itemId, int count)
        {
            var item = MBObjectManager.Instance.GetObject<ItemObject>(itemId);
            if (item == null || count <= 0 || MobileParty.MainParty == null)
            {
                return false;
            }

            MobileParty.MainParty.ItemRoster.AddToCounts(item, count);
            InformationManager.DisplayMessage(new InformationMessage(new TextObject("{=loa_gear_received}{ITEM} added to your inventory.")
                .SetTextVariable("ITEM", item.Name).ToString()));
            return true;
        }

        // ItemModifier is an MBObjectBase loaded from the game's item_modifiers XML, and EquipmentElement takes one
        // (refs/1.5.7 TaleWorlds.Core ItemModifier.cs, EquipmentElement.cs).
        public bool GiveModifiedItem(string itemId, string modifierId, int count)
        {
            var item = MBObjectManager.Instance.GetObject<ItemObject>(itemId);
            var modifier = MBObjectManager.Instance.GetObject<ItemModifier>(modifierId);
            if (item == null || modifier == null || count <= 0 || MobileParty.MainParty == null)
            {
                return false;
            }

            var element = new EquipmentElement(item, modifier);
            MobileParty.MainParty.ItemRoster.AddToCounts(element, count);
            InformationManager.DisplayMessage(new InformationMessage(new TextObject("{=loa_gear_received}{ITEM} added to your inventory.")
                .SetTextVariable("ITEM", element.GetModifiedItemName()).ToString()));
            return true;
        }

        private static string? SlotOf(ItemObject item)
        {
            switch (item.ItemType)
            {
                case ItemObject.ItemTypeEnum.HeadArmor: return "helm";
                case ItemObject.ItemTypeEnum.BodyArmor: return "body";
                case ItemObject.ItemTypeEnum.HandArmor: return "gloves";
                case ItemObject.ItemTypeEnum.LegArmor: return "legs";
                case ItemObject.ItemTypeEnum.Cape: return "cape";
                case ItemObject.ItemTypeEnum.OneHandedWeapon: return "one_handed";
                case ItemObject.ItemTypeEnum.TwoHandedWeapon: return "two_handed";
                case ItemObject.ItemTypeEnum.Polearm: return "polearm";
                case ItemObject.ItemTypeEnum.Bow: return "bow";
                case ItemObject.ItemTypeEnum.Crossbow: return "crossbow";
                case ItemObject.ItemTypeEnum.Thrown: return "thrown";
                case ItemObject.ItemTypeEnum.Shield: return "shield";
                case ItemObject.ItemTypeEnum.Horse: return item.HorseComponent?.IsPackAnimal == false ? "horse" : null;
                case ItemObject.ItemTypeEnum.HorseHarness: return "harness";
                default: return null;
            }
        }

        public IReadOnlyList<string> SkillIds() => Skills.All.Select(s => s.StringId).ToList();

        public bool RaiseSkill(string skillId, int levels)
        {
            var developer = Developer();
            var skill = Skills.All.FirstOrDefault(s => string.Equals(s.StringId, skillId, StringComparison.OrdinalIgnoreCase));
            if (developer == null || skill == null || levels <= 0)
            {
                return false;
            }

            developer.ChangeSkillLevel(skill, levels, true);
            return true;
        }

        public bool AddAttributePoints(int points)
        {
            var developer = Developer();
            if (developer == null || points <= 0)
            {
                return false;
            }

            developer.UnspentAttributePoints += points;
            return true;
        }

        public bool AddFocusPoints(int points)
        {
            var developer = Developer();
            if (developer == null || points <= 0)
            {
                return false;
            }

            developer.UnspentFocusPoints += points;
            return true;
        }

        private static TaleWorlds.CampaignSystem.CharacterDevelopment.HeroDeveloper? Developer() =>
            Campaign.Current == null ? null : Hero.MainHero?.HeroDeveloper;
    }
}
