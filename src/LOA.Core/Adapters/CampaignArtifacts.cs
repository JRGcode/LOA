using System;
using System.Collections.Generic;
using System.Linq;
using Helpers;
using LOA.Services.Content;
using LOA.Systems.Artifacts;
using LOA.Systems.Bands;
using LOA.UI.Camp;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Core.ImageIdentifiers;
using TaleWorlds.Localization;
using TaleWorlds.ObjectSystem;

namespace LOA.Adapters
{
    /// <summary>
    /// The game calls artifacts need (C12). Checked in refs/1.5.7: MobileParty.cs (MainParty, CurrentSettlement,
    /// ItemRoster), Settlement.cs (IsTown), Hero.cs (IsPrisoner), ItemRoster.cs (AddToCounts(ItemObject, int))
    /// and MBObjectManager.GetObject&lt;ItemObject&gt;, as CampaignContracts.FindItem uses it.
    /// </summary>
    internal sealed class CampaignArtifacts : IArtifactWorld, IArtifactForgeWorld, IArtifactSmithWorld, IArtifactLocation
    {
        // HeroHelper.GetClosestSettlement checks the current settlement and the party’s map position.
        public string? LocalCultureId => Hero.MainHero == null ? null : HeroHelper.GetClosestSettlement(Hero.MainHero)?.Culture?.StringId;

        public string? ForgeTownId => InTown() ? MobileParty.MainParty.CurrentSettlement.StringId : null;

        // PlayerTownVisitCampaignBehavior.game_menu_craft_item_on_condition uses the same settlement action.
        public string? AvailableSmithTown
        {
            get
            {
                if (!InTown())
                {
                    return null;
                }

                var settlement = MobileParty.MainParty.CurrentSettlement;
                return Campaign.Current.Models.SettlementAccessModel.CanMainHeroDoSettlementAction(
                    settlement, SettlementAccessModel.SettlementAction.Craft, out var disabled, out _) && !disabled
                    ? settlement.StringId : null;
            }
        }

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

        public string TownName(string townId) => CampaignContracts.FindSettlement(townId)?.Name?.ToString() ?? townId;

        public string? ForgedItemName(string itemId, ArtifactRarity rarity)
        {
            var item = FindItem(itemId);
            return item == null ? null : ForgeEquipment(item, rarity).GetModifiedItemName().ToString();
        }

        public bool GiveForgedItem(string itemId, ArtifactRarity rarity)
        {
            var item = FindItem(itemId);
            if (item == null || MobileParty.MainParty == null)
            {
                return false;
            }

            MobileParty.MainParty.ItemRoster.AddToCounts(ForgeEquipment(item, rarity), 1);
            return true;
        }

        public bool PickForge(IReadOnlyList<ArtifactForgeQuote> quotes, ArtifactService artifacts, int gold, Func<ArtifactForgeQuote, bool> place)
        {
            var elements = quotes.Select(quote =>
            {
                var name = new TextObject(artifacts.NameOf(quote.Artifact));
                var detail = new TextObject("{=loa_forge_picker_details}{ITEM}\n{COST} denars · {DAYS} days")
                    .SetTextVariable("ITEM", quote.ItemName).SetTextVariable("COST", quote.Cost).SetTextVariable("DAYS", quote.Days);
                var item = FindItem(quote.ItemId);
                return new InquiryElement(quote, name.ToString(), item == null ? null : new ItemImageIdentifier(item),
                    quote.Cost <= gold, detail.ToString());
            }).ToList();
            var inquiry = new MultiSelectionInquiryData(new TextObject("{=loa_forge_picker_title}Commission a smith").ToString(),
                new TextObject("{=loa_forge_picker_text}Choose an artifact for the smith to copy. You keep the original. Return to this town to collect the finished equipment.").ToString(),
                elements, true, 1, 1, new TextObject("{=loa_forge_order_confirm}Place order").ToString(),
                new TextObject("{=loa_forge_picker_cancel}Cancel").ToString(),
                picked => CampMenu.Guard(() =>
                {
                    if (picked.FirstOrDefault()?.Identifier is ArtifactForgeQuote quote)
                    {
                        CampMenu.Message(place(quote)
                            ? new TextObject("{=loa_forge_order_placed}{ITEM} will be ready in {DAYS} days.")
                                .SetTextVariable("ITEM", quote.ItemName).SetTextVariable("DAYS", quote.Days)
                            : new TextObject("{=loa_forge_order_unavailable}The smith cannot take this order now."));
                        CampScreenView.RefreshOpen();
                    }
                }), null);
            MBInformationManager.ShowMultiSelectionInquiry(inquiry, pauseGameActiveState: true);
            return true;
        }

        private static ItemObject? FindItem(string id) => MBObjectManager.Instance?.GetObject<ItemObject>(id);

        private static EquipmentElement ForgeEquipment(ItemObject item, ArtifactRarity rarity)
        {
            var quality = rarity switch
            {
                ArtifactRarity.Masterwork => ItemQuality.Fine,
                ArtifactRarity.Famed => ItemQuality.Masterwork,
                ArtifactRarity.Illustrious => ItemQuality.Legendary,
                _ => ItemQuality.Common,
            };
            var modifier = item.ItemComponent?.ItemModifierGroup?.ItemModifiers
                .Where(m => m.ItemQuality > ItemQuality.Common && m.ItemQuality <= quality)
                .OrderByDescending(m => m.ItemQuality).ThenByDescending(m => m.PriceMultiplier).FirstOrDefault();
            return new EquipmentElement(item, modifier);
        }
    }
}
