using System.Collections.Generic;
using System.Linq;
using LOA.Integration;
using LOA.Services;
using LOA.Systems.Bands;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.Systems.Camp
{
    /// <summary>
    /// The camp upgrade and purpose lines and options in the loa_camp menu (C05). CampMenu calls in here
    /// for its header and to add these options before "Break camp". Lists use MultiSelectionInquiryData, as
    /// the band lists do. With the Camp switch off, none of it shows.
    /// </summary>
    internal static class CampUpgradeMenu
    {
        private const string SystemName = "Camp";

        /// <summary>True when the camp's upgrades and purpose apply: the switch on, a campaign, an adventurer.</summary>
        public static bool Applies() =>
            LoaServices.Settings.CampEnabled && LoaServices.IsReady && Clan.PlayerClan != null && GameClans.IsAdventurer(Clan.PlayerClan);

        /// <summary>The camp's lines for the menu header, or null when the camp doesn't apply.</summary>
        public static string? HeaderLines() => Applies() ? CampTexts.HeaderLines(LoaServices.Camp) : null;

        public static void AddOptions(CampaignGameStarter starter, string menuId)
        {
            starter.AddGameMenuOption(menuId, "loa_camp_build", "{=loa_camp_build}Build an upgrade",
                args => CampMenu.Guard(() => BuildCondition(args)),
                args => CampMenu.Guard(ShowUpgradeList));

            starter.AddGameMenuOption(menuId, "loa_camp_cancel_build", "{=loa_camp_cancel_build_option}{LOA_CAMP_CANCEL_BUILD}",
                args => CampMenu.Guard(() => CancelCondition(args)),
                args => CampMenu.Guard(ConfirmCancel));

            starter.AddGameMenuOption(menuId, "loa_camp_purpose", "{=loa_camp_purpose_option}{LOA_CAMP_PURPOSE}",
                args => CampMenu.Guard(() => PurposeCondition(args)),
                args => CampMenu.Guard(ShowPurposeList));
        }

        // ---- Building ----

        private static bool BuildCondition(MenuCallbackArgs args)
        {
            if (!Applies())
            {
                return false;
            }

            args.optionLeaveType = GameMenuOption.LeaveType.Manage;
            var camp = LoaServices.Camp;
            if (camp.Upgrades.Count == 0)
            {
                args.IsEnabled = false;
                args.Tooltip = new TextObject("{=loa_camp_build_none}No camp upgrades are loaded.");
            }
            else if (camp.State.Build != null)
            {
                args.IsEnabled = false;
                args.Tooltip = CampTexts.Failure(CampFailure.BuildInProgress);
            }
            else if (camp.UpgradeChoices().All(c => c.Failure == CampFailure.MaxTier))
            {
                args.IsEnabled = false;
                args.Tooltip = new TextObject("{=loa_camp_build_all_done}Every upgrade is fully built.");
            }

            return true;
        }

        private static void ShowUpgradeList()
        {
            var elements = new List<InquiryElement>();
            foreach (var choice in LoaServices.Camp.UpgradeChoices())
            {
                elements.Add(new InquiryElement(choice.Template.Id, CampTexts.UpgradeTitle(choice), null, choice.CanBuild, CampTexts.UpgradeHint(choice)));
            }

            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                new TextObject("{=loa_camp_build_title}Build an upgrade").ToString(),
                new TextObject("{=loa_camp_build_text}Pay now, and the work goes on wherever you march. One upgrade at a time; cancelling returns every denar.").ToString(),
                elements,
                isExitShown: true,
                minSelectableOptionCount: 1,
                maxSelectableOptionCount: 1,
                affirmativeText: new TextObject("{=loa_camp_build_confirm}Build").ToString(),
                negativeText: new TextObject("{=loa_camp_cancel}Cancel").ToString(),
                affirmativeAction: selected => CampMenu.Guard(() => Build(selected)),
                negativeAction: _ => { }));
        }

        private static void Build(List<InquiryElement> selected)
        {
            if (selected == null || selected.Count == 0 || !(selected[0].Identifier is string id))
            {
                return;
            }

            var camp = LoaServices.Camp;
            var result = camp.StartBuild(id);
            if (!result.Ok)
            {
                CampMenu.Message(CampTexts.Failure(result.Failure));
            }
            else if (result.Finished)
            {
                LoaLog.Info(SystemName, $"Built {id} tier {result.Tier} at once for {result.Gold} gold");
                CampMenu.Message(Finished(camp, id, result.Tier));
            }
            else
            {
                LoaLog.Info(SystemName, $"Started building {id} tier {result.Tier} for {result.Gold} gold");
                CampMenu.Message(new TextObject("{=loa_camp_build_started}You pay {GOLD} denars and work begins on {UPGRADE}, tier {TIER}. It will take {DAYS} day(s).")
                    .SetTextVariable("GOLD", result.Gold)
                    .SetTextVariable("UPGRADE", CampTexts.NameOfUpgrade(id, camp))
                    .SetTextVariable("TIER", result.Tier)
                    .SetTextVariable("DAYS", camp.State.Build?.DaysLeft ?? 0));
            }

            CampMenu.Refresh();
        }

        public static TextObject Finished(CampService camp, string upgradeId, int tier) =>
            new TextObject("{=loa_camp_build_finished}Your camp finishes {UPGRADE}, tier {TIER}.")
                .SetTextVariable("UPGRADE", CampTexts.NameOfUpgrade(upgradeId, camp))
                .SetTextVariable("TIER", tier);

        private static bool CancelCondition(MenuCallbackArgs args)
        {
            if (!Applies())
            {
                return false;
            }

            var camp = LoaServices.Camp;
            var build = camp.State.Build;
            if (build == null)
            {
                return false;
            }

            args.optionLeaveType = GameMenuOption.LeaveType.Manage;
            MBTextManager.SetTextVariable("LOA_CAMP_CANCEL_BUILD", new TextObject("{=loa_camp_cancel_build}Stop building {UPGRADE} ({GOLD} denars back)")
                .SetTextVariable("UPGRADE", CampTexts.NameOfUpgrade(build.UpgradeId, camp))
                .SetTextVariable("GOLD", build.GoldPaid));
            return true;
        }

        private static void ConfirmCancel()
        {
            var camp = LoaServices.Camp;
            var build = camp.State.Build;
            if (build == null)
            {
                CampMenu.Refresh();
                return;
            }

            var text = new TextObject("{=loa_camp_cancel_build_confirm}Stop building {UPGRADE}? The work so far is lost, and your {GOLD} denars are returned.")
                .SetTextVariable("UPGRADE", CampTexts.NameOfUpgrade(build.UpgradeId, camp))
                .SetTextVariable("GOLD", build.GoldPaid);
            InformationManager.ShowInquiry(new InquiryData(
                new TextObject("{=loa_camp_cancel_build_title}Stop building").ToString(),
                text.ToString(),
                isAffirmativeOptionShown: true,
                isNegativeOptionShown: true,
                affirmativeText: new TextObject("{=loa_camp_cancel_build_yes}Stop building").ToString(),
                negativeText: new TextObject("{=loa_camp_cancel}Cancel").ToString(),
                affirmativeAction: () => CampMenu.Guard(() => Cancel(build.UpgradeId)),
                negativeAction: () => { }));
        }

        private static void Cancel(string upgradeId)
        {
            var camp = LoaServices.Camp;
            if (camp.State.Build?.UpgradeId != upgradeId)
            {
                CampMenu.Refresh();
                return;
            }

            var result = camp.CancelBuild();
            if (result.Ok)
            {
                LoaLog.Info(SystemName, $"Cancelled building {upgradeId} tier {result.Tier}; refunded {result.Gold} gold");
                CampMenu.Message(new TextObject("{=loa_camp_build_cancelled}Work on {UPGRADE} stops. {GOLD} denars are returned to you.")
                    .SetTextVariable("UPGRADE", CampTexts.NameOfUpgrade(upgradeId, camp))
                    .SetTextVariable("GOLD", result.Gold));
            }

            CampMenu.Refresh();
        }

        // ---- Purpose ----

        private static bool PurposeCondition(MenuCallbackArgs args)
        {
            if (!Applies())
            {
                return false;
            }

            args.optionLeaveType = GameMenuOption.LeaveType.Manage;
            var camp = LoaServices.Camp;
            MBTextManager.SetTextVariable("LOA_CAMP_PURPOSE", CampTexts.PurposeOption(camp));
            if (camp.Purposes.Count == 0)
            {
                args.IsEnabled = false;
                args.Tooltip = new TextObject("{=loa_camp_purpose_none_loaded}No purposes are loaded.");
            }
            else if (camp.PurposeCooldownLeft > 0)
            {
                args.IsEnabled = false;
                args.Tooltip = CampTexts.PurposeFailure(CampFailure.PurposeCooldown, camp);
            }

            return true;
        }

        private static void ShowPurposeList()
        {
            var camp = LoaServices.Camp;
            var elements = new List<InquiryElement>();
            foreach (var purpose in camp.Purposes)
            {
                var current = camp.State.PurposeId == purpose.Id;
                elements.Add(new InquiryElement(purpose.Id, CampTexts.PurposeTitle(purpose, current), null,
                    camp.WhyNotPurpose(purpose.Id) == CampFailure.None, CampTexts.PurposeHint(purpose, camp)));
            }

            var text = camp.State.PurposeId == null
                ? new TextObject("{=loa_camp_purpose_text_first}What is your company for? It shapes the bonuses you keep and the contracts that find you. This first choice is free; after that, a change costs {GOLD} denars and can be made once a year.")
                : new TextObject("{=loa_camp_purpose_text_change}A change of purpose costs {GOLD} denars, and your company can't change again for a year.");
            text.SetTextVariable("GOLD", CampService.PurposeChangeGold);

            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                new TextObject("{=loa_camp_purpose_title}Your company's purpose").ToString(),
                text.ToString(),
                elements,
                isExitShown: true,
                minSelectableOptionCount: 1,
                maxSelectableOptionCount: 1,
                affirmativeText: new TextObject("{=loa_camp_purpose_confirm}Choose").ToString(),
                negativeText: new TextObject("{=loa_camp_cancel}Cancel").ToString(),
                affirmativeAction: selected => CampMenu.Guard(() => ChoosePurpose(selected)),
                negativeAction: _ => { }));
        }

        private static void ChoosePurpose(List<InquiryElement> selected)
        {
            if (selected == null || selected.Count == 0 || !(selected[0].Identifier is string id))
            {
                return;
            }

            var camp = LoaServices.Camp;
            var result = camp.ChoosePurpose(id);
            if (result.Ok)
            {
                LoaLog.Info(SystemName, $"Purpose is now {id} (paid {result.Gold} gold)");
                var purpose = camp.FindPurpose(id);
                CampMenu.Message(new TextObject("{=loa_camp_purpose_chosen}Your company is now {PURPOSE}.")
                    .SetTextVariable("PURPOSE", purpose == null ? id : CampTexts.NameOf(purpose)));
            }
            else
            {
                CampMenu.Message(CampTexts.PurposeFailure(result.Failure, camp));
            }

            CampMenu.Refresh();
        }
    }
}
