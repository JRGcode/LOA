using System;
using System.Collections.Generic;
using System.Linq;
using LOA.Integration;
using LOA.Services;
using LOA.Services.Content;
using LOA.Systems.Bands;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Party;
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

        /// <summary>
        /// Batch 7 note 4: the camp is on but the clan is landed, so the camp is kept and its bonuses fade
        /// (CampService.FadeDays).
        /// </summary>
        public static bool Fades() =>
            LoaServices.Settings.CampEnabled && LoaServices.IsReady && Clan.PlayerClan != null && !GameClans.IsAdventurer(Clan.PlayerClan);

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
            if (selected != null && selected.Count > 0 && selected[0].Identifier is string id)
            {
                Build(id);
            }
        }

        /// <summary>Starts building an upgrade, with the message and log line. The camp screen calls it too.</summary>
        internal static void Build(string id)
        {
            var camp = LoaServices.Camp;
            var result = camp.StartBuild(id);
            if (!result.Ok)
            {
                CampMenu.Message(CampTexts.Failure(result.Failure));
            }
            else if (result.Finished)
            {
                LoaLog.Info(SystemName, $"Built {id} tier {result.Tier} at once for {result.Gold} gold");
                CampMenu.Message(Finished(camp, new CampBuild(id, result.Tier, 0, result.Gold)));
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

        public static TextObject Finished(CampService camp, CampBuild build) => build.IsAttachment
            ? new TextObject("{=loa_camp_att_finished}Your camp finishes {ATTACHMENT} at the {UPGRADE}.")
                .SetTextVariable("ATTACHMENT", CampTexts.NameOfAttachment(build.AttachmentId!, camp))
                .SetTextVariable("UPGRADE", CampTexts.NameOfUpgrade(build.UpgradeId, camp))
            : new TextObject("{=loa_camp_build_finished}Your camp finishes {UPGRADE}, tier {TIER}.")
                .SetTextVariable("UPGRADE", CampTexts.NameOfUpgrade(build.UpgradeId, camp))
                .SetTextVariable("TIER", build.Tier);

        // ---- Attachments (U01) ----

        /// <summary>Starts building an attachment, with the message and log line. The camp screen and loa.build_attachment call it.</summary>
        internal static void BuildAttachment(string id)
        {
            var camp = LoaServices.Camp;
            var result = camp.StartAttachment(id);
            if (!result.Ok)
            {
                CampMenu.Message(CampTexts.AttachmentFailure(result.Failure, camp.FindAttachment(id), camp));
            }
            else if (result.Finished)
            {
                LoaLog.Info(SystemName, $"Built attachment {id} at once for {result.Gold} gold");
                var attachment = camp.FindAttachment(id);
                CampMenu.Message(Finished(camp, new CampBuild(attachment?.UpgradeId ?? id, 0, 0, result.Gold, id)));
            }
            else
            {
                LoaLog.Info(SystemName, $"Started building attachment {id} for {result.Gold} gold");
                CampMenu.Message(new TextObject("{=loa_camp_att_started}You pay {GOLD} denars and work begins on {ATTACHMENT}. It will take {DAYS} day(s).")
                    .SetTextVariable("GOLD", result.Gold)
                    .SetTextVariable("ATTACHMENT", CampTexts.NameOfAttachment(id, camp))
                    .SetTextVariable("DAYS", camp.State.Build?.DaysLeft ?? 0));
            }

            CampMenu.Refresh();
        }

        /// <summary>Asks, then takes down a built attachment for half its price back. <paramref name="after"/> runs once settled.</summary>
        internal static void ConfirmTakeDown(string id, System.Action? after)
        {
            var camp = LoaServices.Camp;
            var attachment = camp.FindAttachment(id);
            if (attachment == null || !camp.IsAttachmentBuilt(id))
            {
                after?.Invoke();
                return;
            }

            var post = attachment.Officer == null ? null : camp.FindOfficer(attachment.Officer);
            var text = new TextObject("{=loa_camp_att_take_down_text}Take down {ATTACHMENT}? You get {GOLD} denars back, half what it cost, and its place is free for another.")
                .SetTextVariable("ATTACHMENT", CampTexts.NameOf(attachment))
                .SetTextVariable("GOLD", CampService.TakeDownRefund(attachment));
            if (post != null && camp.OfficerOf(post.Id) != null)
            {
                text = new TextObject("{=loa_camp_att_take_down_officer}{TEXT} Unless something else opens it, the {POST} post closes and its officer stands down.")
                    .SetTextVariable("TEXT", text.ToString())
                    .SetTextVariable("POST", CampTexts.NameOf(post));
            }

            InformationManager.ShowInquiry(new InquiryData(
                new TextObject("{=loa_camp_att_take_down_title}Take down").ToString(),
                text.ToString(),
                isAffirmativeOptionShown: true,
                isNegativeOptionShown: true,
                affirmativeText: new TextObject("{=loa_camp_att_take_down_yes}Take it down").ToString(),
                negativeText: new TextObject("{=loa_camp_cancel}Cancel").ToString(),
                affirmativeAction: () => CampMenu.Guard(() =>
                {
                    TakeDown(id);
                    after?.Invoke();
                }),
                negativeAction: () => CampMenu.Guard(() => after?.Invoke())));
        }

        /// <summary>Takes down an attachment now, with the message and log line.</summary>
        internal static void TakeDown(string id)
        {
            var camp = LoaServices.Camp;
            var result = camp.TakeDownAttachment(id);
            if (result.Ok)
            {
                LoaLog.Info(SystemName, $"Took down attachment {id}; refunded {result.Gold} gold");
                CampMenu.Message(new TextObject("{=loa_camp_att_taken_down}{ATTACHMENT} is taken down. {GOLD} denars are returned to you.")
                    .SetTextVariable("ATTACHMENT", CampTexts.NameOfAttachment(id, camp))
                    .SetTextVariable("GOLD", result.Gold));
            }
            else
            {
                CampMenu.Message(CampTexts.AttachmentFailure(result.Failure, camp.FindAttachment(id), camp));
            }

            CampMenu.Refresh();
        }

        // ---- Officers (U01) ----

        /// <summary>Puts a hero in a post, with the message and log line. The camp screen and loa.assign_officer call it.</summary>
        internal static void AssignOfficer(string postId, string heroId)
        {
            var camp = LoaServices.Camp;
            var post = camp.FindOfficer(postId);
            var result = camp.AssignOfficer(postId, heroId);
            if (result.Ok && post != null)
            {
                var aptitude = camp.Aptitude(post, heroId);
                LoaLog.Info(SystemName, $"{heroId} is now {postId}, aptitude {aptitude.Total}");
                CampMenu.Message(new TextObject("{=loa_camp_officer_assigned}{HERO} is now your {POST} (aptitude {APTITUDE}).")
                    .SetTextVariable("HERO", camp.Heroes?.NameOf(heroId) ?? heroId)
                    .SetTextVariable("POST", CampTexts.NameOf(post))
                    .SetTextVariable("APTITUDE", aptitude.Total));
            }
            else
            {
                CampMenu.Message(CampTexts.OfficerFailure(result.Failure, post, camp));
            }

            CampMenu.Refresh();
        }

        /// <summary>Empties a post, with the message and log line.</summary>
        internal static void RemoveOfficer(string postId)
        {
            var camp = LoaServices.Camp;
            var post = camp.FindOfficer(postId);
            var hero = camp.OfficerOf(postId);
            var result = camp.RemoveOfficer(postId);
            if (result.Ok && hero != null)
            {
                LoaLog.Info(SystemName, $"{hero} stood down as {postId}");
                CampMenu.Message(new TextObject("{=loa_camp_officer_removed}{HERO} stands down as {POST}.")
                    .SetTextVariable("HERO", camp.Heroes?.NameOf(hero) ?? hero)
                    .SetTextVariable("POST", post == null ? postId : CampTexts.NameOf(post)));
            }
            else
            {
                CampMenu.Message(CampTexts.OfficerFailure(result.Failure, post, camp));
            }

            CampMenu.Refresh();
        }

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
                .SetTextVariable("UPGRADE", CampTexts.NameOfBuild(build, camp))
                .SetTextVariable("GOLD", build.GoldPaid));
            return true;
        }

        private static void ConfirmCancel() => ConfirmCancel(null);

        /// <summary>Asks before stopping the build. <paramref name="after"/> runs once the answer is in.</summary>
        internal static void ConfirmCancel(System.Action? after)
        {
            var camp = LoaServices.Camp;
            var build = camp.State.Build;
            if (build == null)
            {
                CampMenu.Refresh();
                return;
            }

            var text = new TextObject("{=loa_camp_cancel_build_confirm}Stop building {UPGRADE}? The work so far is lost, and your {GOLD} denars are returned.")
                .SetTextVariable("UPGRADE", CampTexts.NameOfBuild(build, camp))
                .SetTextVariable("GOLD", build.GoldPaid);
            InformationManager.ShowInquiry(new InquiryData(
                new TextObject("{=loa_camp_cancel_build_title}Stop building").ToString(),
                text.ToString(),
                isAffirmativeOptionShown: true,
                isNegativeOptionShown: true,
                affirmativeText: new TextObject("{=loa_camp_cancel_build_yes}Stop building").ToString(),
                negativeText: new TextObject("{=loa_camp_cancel}Cancel").ToString(),
                affirmativeAction: () => CampMenu.Guard(() =>
                {
                    Cancel(build);
                    after?.Invoke();
                }),
                negativeAction: () => CampMenu.Guard(() => after?.Invoke())));
        }

        private static void Cancel(CampBuild asked)
        {
            var camp = LoaServices.Camp;
            var build = camp.State.Build;
            if (build == null || build.UpgradeId != asked.UpgradeId || build.AttachmentId != asked.AttachmentId)
            {
                CampMenu.Refresh();
                return;
            }

            var result = camp.CancelBuild();
            if (result.Ok)
            {
                LoaLog.Info(SystemName, $"Cancelled building {build.AttachmentId ?? build.UpgradeId} tier {result.Tier}; refunded {result.Gold} gold");
                CampMenu.Message(new TextObject("{=loa_camp_build_cancelled}Work on {UPGRADE} stops. {GOLD} denars are returned to you.")
                    .SetTextVariable("UPGRADE", CampTexts.NameOfBuild(build, camp))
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
                ? new TextObject("{=loa_camp_purpose_text_first}What will the company gather beneath its banner to do? Its purpose determines its bonuses and the contracts most likely to reach you. The first choice is free. Later changes cost {GOLD} denars and can be made once a year.")
                : new TextObject("{=loa_camp_purpose_text_change}Directing your company toward a new purpose costs {GOLD} denars. It must keep that purpose for a year before choosing another.");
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
            if (selected != null && selected.Count > 0 && selected[0].Identifier is string id)
            {
                ChoosePurpose(id);
            }
        }

        /// <summary>
        /// The camp screen's purpose button: asks first when the change costs gold, as one click should not spend
        /// it unasked. A free first choice goes straight through. <paramref name="after"/> runs once it is settled.
        /// </summary>
        internal static void ConfirmPurpose(string id, System.Action? after)
        {
            var camp = LoaServices.Camp;
            var purpose = camp.FindPurpose(id);
            if (purpose == null || camp.State.PurposeId == null || camp.PurposeCost <= 0)
            {
                ChoosePurpose(id);
                after?.Invoke();
                return;
            }

            var text = new TextObject("{=loa_camp_purpose_confirm_text}Adopt {PURPOSE} as the purpose of your company? This costs {GOLD} denars and commits your company to that purpose for a year.")
                .SetTextVariable("PURPOSE", CampTexts.NameOf(purpose))
                .SetTextVariable("GOLD", camp.PurposeCost);
            InformationManager.ShowInquiry(new InquiryData(
                new TextObject("{=loa_camp_purpose_title}Your company's purpose").ToString(),
                text.ToString(),
                isAffirmativeOptionShown: true,
                isNegativeOptionShown: true,
                affirmativeText: new TextObject("{=loa_camp_purpose_confirm}Choose").ToString(),
                negativeText: new TextObject("{=loa_camp_cancel}Cancel").ToString(),
                affirmativeAction: () => CampMenu.Guard(() =>
                {
                    ChoosePurpose(id);
                    after?.Invoke();
                }),
                negativeAction: () => CampMenu.Guard(() => after?.Invoke())));
        }

        /// <summary>
        /// Names the company after its new purpose, such as "The Royal Banner", unless the player has named it
        /// themselves. The name is set as plain text, like a rename on the camp screen.
        /// </summary>
        private static void GiveThemedName(CampPurposeTemplate? purpose)
        {
            var party = MobileParty.MainParty;
            var state = LoaServices.CampState;
            if (party?.Party == null || CompanyName.IsPlayerChosen(party.Party.CustomName?.ToString(), state.GivenName))
            {
                return;
            }

            GiveName(CompanyName.PickThemed(purpose, LoaServices.Random), message: true);
        }

        /// <summary>
        /// Gives a company with no name yet a first name themed on the main hero's culture (Hero.Culture.StringId,
        /// refs/1.5.7 Hero.cs and MBObjectBase), such as "The Grey Wolves". True if it had no name and now has one.
        /// </summary>
        internal static bool GiveCultureName()
        {
            var party = MobileParty.MainParty;
            var state = LoaServices.CampState;
            var hero = Hero.MainHero;
            if (party?.Party == null || hero?.Culture == null || !string.IsNullOrEmpty(state.GivenName)
                || CompanyName.Clean(party.Party.CustomName?.ToString()).Length > 0)
            {
                return false;
            }

            var names = LoaServices.Content?.CampCultureNames.Entries.Select(e => e.Value);
            return GiveName(CompanyName.PickForCulture(names, hero.Culture.StringId, LoaServices.Random), message: false);
        }

        private static bool GiveName(Tuple<string, string>? words, bool message)
        {
            if (words == null)
            {
                return false;
            }

            var name = CompanyName.Clean(new TextObject("{=loa_camp_name_pattern}The {FIRST} {SECOND}")
                .SetTextVariable("FIRST", new TextObject(words.Item1))
                .SetTextVariable("SECOND", new TextObject(words.Item2))
                .ToString());
            if (CompanyName.Check(name) != CompanyNameFailure.None)
            {
                LoaLog.Warn(SystemName, $"Skipped the themed name \"{name}\": it isn't a valid company name");
                return false;
            }

            MobileParty.MainParty.Party.SetCustomName(new TextObject("{=!}" + name));
            LoaServices.CampState.GivenName = name;
            LoaLog.Info(SystemName, $"The company takes the name \"{name}\"");
            if (message)
            {
                CampMenu.Message(new TextObject("{=loa_camp_name_given}Your company takes the name {NAME}.").SetTextVariable("NAME", name));
            }

            return true;
        }

        /// <summary>Sets the purpose, with the message and log line.</summary>
        internal static void ChoosePurpose(string id)
        {
            var camp = LoaServices.Camp;
            var result = camp.ChoosePurpose(id);
            if (result.Ok)
            {
                LoaLog.Info(SystemName, $"Purpose is now {id} (paid {result.Gold} gold)");
                var purpose = camp.FindPurpose(id);
                CampMenu.Message(new TextObject("{=loa_camp_purpose_chosen}Your company has adopted the {PURPOSE} purpose.")
                    .SetTextVariable("PURPOSE", purpose == null ? id : CampTexts.NameOf(purpose)));
                GiveThemedName(purpose);
            }
            else
            {
                CampMenu.Message(CampTexts.PurposeFailure(result.Failure, camp));
            }

            CampMenu.Refresh();
        }
    }
}
