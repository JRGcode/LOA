using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using LOA.Adapters;
using LOA.Integration;
using LOA.Services;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.Systems.Bands
{
    /// <summary>
    /// The camp menu, loa_camp: recruit, refill and disband bands from anywhere on the map. The Bands system
    /// registers it for now; the Camp system takes it over when it is built, and the Gauntlet camp screen
    /// replaces it later. Opened from the map with the camp hotkey (Integration/CampHotkey) or loa.camp, and
    /// left with GameMenu.ExitToLast, as BattleWreckageCampaignBehavior does in refs/1.5.7. Lists use
    /// MultiSelectionInquiryData and InquiryElement (TaleWorlds.Core), as PrisonBreakCampaignBehavior does.
    /// </summary>
    internal static class CampMenu
    {
        public const string MenuId = "loa_camp";

        private const string SystemName = "Bands";

        public static void Add(CampaignGameStarter starter)
        {
            starter.AddGameMenu(MenuId, "{=loa_camp_menu}{LOA_CAMP_TEXT}", args => Guard(SetText));

            starter.AddGameMenuOption(MenuId, "loa_camp_recruit", "{=loa_camp_recruit}Recruit a band",
                args => Guard(() => RecruitCondition(args)),
                args => Guard(ShowRecruitList));

            starter.AddGameMenuOption(MenuId, "loa_camp_refill", "{=loa_camp_refill_option}{LOA_CAMP_REFILL}",
                args => Guard(() => RefillCondition(args)),
                args => Guard(RefillAll));

            starter.AddGameMenuOption(MenuId, "loa_camp_disband", "{=loa_camp_disband}Disband a band",
                args => Guard(() => DisbandCondition(args)),
                args => Guard(ShowDisbandList));

            starter.AddGameMenuOption(MenuId, "loa_camp_leave", "{=loa_camp_leave}Break camp",
                args => Guard(() =>
                {
                    args.optionLeaveType = GameMenuOption.LeaveType.Leave;
                    return true;
                }),
                args => Guard(GameMenu.ExitToLast),
                isLeave: true);
        }

        /// <summary>Why the camp can't open now, or null if it can: on the map, free, with Bands on.</summary>
        public static string? WhyClosed()
        {
            if (!LoaServices.Settings.BandsEnabled)
            {
                return "Bands are switched off in Mod Options.";
            }

            if (!LoaServices.IsReady || Campaign.Current == null || Hero.MainHero == null || MobileParty.MainParty == null)
            {
                return "No campaign is running.";
            }

            if (!GameClans.IsAdventurer(Clan.PlayerClan))
            {
                return "Only adventurers make camp.";
            }

            if (Hero.MainHero.IsPrisoner)
            {
                return "You are a prisoner.";
            }

            if (MobileParty.MainParty.MapEvent != null || MobileParty.MainParty.SiegeEvent != null)
            {
                return "You are in a battle or a siege.";
            }

            if (Campaign.Current.CurrentMenuContext != null)
            {
                return "Another menu is open. Leave it first.";
            }

            return null;
        }

        /// <summary>Opens the camp menu if it can open. Returns why not, or null once it is open.</summary>
        public static string? TryOpen()
        {
            var reason = WhyClosed();
            if (reason != null)
            {
                return reason;
            }

            GameMenu.ActivateGameMenu(MenuId);
            return null;
        }

        // ---- The header ----

        private static void SetText()
        {
            var service = LoaServices.Bands;
            service.Reconcile();
            var ledger = service.Ledger;

            var text = new StringBuilder();
            text.Append(new TextObject("{=loa_camp_header}Your company makes camp. Here you take on new bands, send for men to fill the gaps in your old ones, and send away bands you no longer need."));
            text.Append("\n\n").Append(new TextObject("{=loa_camp_capacity}Bands in your company: {COUNT} of {CAPACITY}.")
                .SetTextVariable("COUNT", ledger.Count)
                .SetTextVariable("CAPACITY", service.Capacity));
            var sources = BandTexts.CapacitySources(service.CapacityBreakdown);
            if (sources.Length > 0)
            {
                text.Append(' ').Append(new TextObject("{=loa_camp_capacity_sources}({SOURCES})").SetTextVariable("SOURCES", sources));
            }

            foreach (var band in ledger.Bands)
            {
                text.Append('\n').Append(BandTexts.BandLine(band));
            }

            if (ledger.Count > 0)
            {
                text.Append("\n\n").Append(BandTexts.CompanyFactorLine(service.CompanyFactor, ledger.Count, ledger.TotalFullSize));
            }

            MBTextManager.SetTextVariable("LOA_CAMP_TEXT", text.ToString());
        }

        // ---- Recruiting ----

        private static bool RecruitCondition(MenuCallbackArgs args)
        {
            if (!LoaServices.Settings.BandsEnabled)
            {
                return false;
            }

            args.optionLeaveType = GameMenuOption.LeaveType.Recruit;
            var service = LoaServices.Bands;
            if (!service.HasRoom)
            {
                args.IsEnabled = false;
                args.Tooltip = BandTexts.Failure(BandFailure.OverCapacity);
            }
            else if (LoaServices.Recruitment.Choices().Count == 0)
            {
                args.IsEnabled = false;
                args.Tooltip = new TextObject("{=loa_camp_recruit_none}No bands are open to you.");
            }

            return true;
        }

        private static void ShowRecruitList()
        {
            var choices = LoaServices.Recruitment.Choices();
            var elements = new List<InquiryElement>();
            foreach (var choice in choices)
            {
                var title = new TextObject("{=loa_camp_recruit_item}{BAND} (tier {TIER}, {MEN} men): {PRICE} denars")
                    .SetTextVariable("BAND", BandTexts.NameOf(choice.Template.Id, choice.Template.TroopId))
                    .SetTextVariable("TIER", choice.Troop.Tier)
                    .SetTextVariable("MEN", choice.Template.Size)
                    .SetTextVariable("PRICE", choice.Quote.Total);
                elements.Add(new InquiryElement(choice.Template.Id, title.ToString(), CampaignTroops.ImageOf(choice.Template.TroopId),
                    choice.CanRecruit, BandTexts.ChoiceHint(choice).ToString()));
            }

            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                new TextObject("{=loa_camp_recruit_title}Recruit a band").ToString(),
                new TextObject("{=loa_camp_recruit_text}Bands of your own people are always willing to march with you. Others come only when something wins them to your banner.").ToString(),
                elements,
                isExitShown: true,
                minSelectableOptionCount: 1,
                maxSelectableOptionCount: 1,
                affirmativeText: new TextObject("{=loa_camp_recruit_confirm}Recruit").ToString(),
                negativeText: new TextObject("{=loa_camp_cancel}Cancel").ToString(),
                affirmativeAction: selected => Guard(() => Recruit(selected)),
                negativeAction: _ => { }));
        }

        private static void Recruit(List<InquiryElement> selected)
        {
            if (selected.FirstOrDefault()?.Identifier is not string templateId)
            {
                return;
            }

            var result = LoaServices.Recruitment.Recruit(templateId);
            if (result.Ok)
            {
                LoaLog.Info(SystemName, $"Recruited band #{result.Band!.Number} ({result.Band.TemplateId}) at camp for {result.Gold} gold");
                Message(new TextObject("{=loa_camp_recruited}{BAND} join your company: {MEN} men for {GOLD}{GOLD_ICON}.")
                    .SetTextVariable("BAND", BandTexts.NameOf(result.Band))
                    .SetTextVariable("MEN", result.Men)
                    .SetTextVariable("GOLD", result.Gold)
                    .SetTextVariable("GOLD_ICON", BandTexts.GoldIcon));
            }
            else
            {
                Message(BandTexts.Failure(result.Failure));
            }

            Refresh();
        }

        // ---- Refilling ----

        private static bool RefillCondition(MenuCallbackArgs args)
        {
            if (!LoaServices.Settings.BandsEnabled || LoaServices.BandLedger.Count == 0)
            {
                return false;
            }

            args.optionLeaveType = GameMenuOption.LeaveType.Recruit;
            var service = LoaServices.Bands;
            var cost = service.QuoteRefillAll(out var men);
            if (men <= 0)
            {
                MBTextManager.SetTextVariable("LOA_CAMP_REFILL", new TextObject("{=loa_camp_refill_none}Refill your bands"));
                args.IsEnabled = false;
                args.Tooltip = new TextObject("{=loa_camp_refill_full}Every band is at full strength.");
                return true;
            }

            MBTextManager.SetTextVariable("LOA_CAMP_REFILL", new TextObject("{=loa_camp_refill}Refill your bands: {MEN} men for {COST}{GOLD_ICON}")
                .SetTextVariable("MEN", men)
                .SetTextVariable("COST", cost)
                .SetTextVariable("GOLD_ICON", BandTexts.GoldIcon));

            var lines = new StringBuilder();
            var cheapest = int.MaxValue;
            foreach (var band in service.Ledger.Bands.Where(b => !b.IsFull))
            {
                var quote = service.QuoteRefill(band);
                cheapest = Math.Min(cheapest, quote.Total);
                if (lines.Length > 0)
                {
                    lines.Append("\n\n");
                }

                lines.Append(new TextObject("{=loa_camp_refill_band}{BAND}, {MISSING} missing:").SetTextVariable("BAND", BandTexts.NameOf(band)).SetTextVariable("MISSING", band.Missing))
                    .Append('\n').Append(BandTexts.PriceTooltip(quote));
            }

            var gold = LoaServices.World.MainHeroId is string hero ? LoaServices.World.GetGold(hero) : 0;
            if (gold < cheapest)
            {
                args.IsEnabled = false;
                args.Tooltip = BandTexts.Failure(BandFailure.NotEnoughGold);
            }
            else
            {
                args.Tooltip = new TextObject("{=loa_camp_refill_tooltip}Bands are refilled in order while your gold lasts.\n\n{LINES}").SetTextVariable("LINES", lines.ToString());
            }

            return true;
        }

        private static void RefillAll()
        {
            var results = LoaServices.Bands.RefillAll();
            var men = results.Where(r => r.Ok).Sum(r => r.Men);
            var gold = results.Where(r => r.Ok).Sum(r => r.Gold);
            if (men > 0)
            {
                LoaLog.Info(SystemName, $"Refilled {results.Count(r => r.Ok)} band(s) at camp: {men} men for {gold} gold");
                Message(new TextObject("{=loa_camp_refilled}{MEN} men join your bands for {GOLD}{GOLD_ICON}.").SetTextVariable("MEN", men).SetTextVariable("GOLD", gold).SetTextVariable("GOLD_ICON", BandTexts.GoldIcon));
            }

            var failed = results.FirstOrDefault(r => !r.Ok && r.Failure != BandFailure.AlreadyFull);
            if (failed != null)
            {
                Message(BandTexts.Failure(failed.Failure));
            }

            Refresh();
        }

        // ---- Disbanding ----

        private static bool DisbandCondition(MenuCallbackArgs args)
        {
            if (!LoaServices.Settings.BandsEnabled)
            {
                return false;
            }

            args.optionLeaveType = GameMenuOption.LeaveType.DonateTroops;
            if (LoaServices.BandLedger.Count == 0)
            {
                args.IsEnabled = false;
                args.Tooltip = new TextObject("{=loa_camp_disband_none}You have no bands.");
            }

            return true;
        }

        private static void ShowDisbandList()
        {
            var service = LoaServices.Bands;
            service.Reconcile();
            var elements = service.Ledger.Bands
                .Select(band => new InquiryElement(band.Number, BandTexts.BandLine(band).ToString(), CampaignTroops.ImageOf(band.TroopId)))
                .ToList();

            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                new TextObject("{=loa_camp_disband_title}Disband a band").ToString(),
                new TextObject("{=loa_camp_disband_text}A disbanded band leaves your company for good, with any men it has left. Its place is free for a new band.").ToString(),
                elements,
                isExitShown: true,
                minSelectableOptionCount: 1,
                maxSelectableOptionCount: 1,
                affirmativeText: new TextObject("{=loa_camp_disband_pick}Disband").ToString(),
                negativeText: new TextObject("{=loa_camp_cancel}Cancel").ToString(),
                affirmativeAction: selected => Guard(() => ConfirmDisband(selected)),
                negativeAction: _ => { }));
        }

        private static void ConfirmDisband(List<InquiryElement> selected)
        {
            if (selected.FirstOrDefault()?.Identifier is not int number)
            {
                return;
            }

            var band = LoaServices.BandLedger.Find(number);
            if (band == null)
            {
                return;
            }

            var text = new TextObject("{=loa_camp_disband_confirm}Disband {BAND}? Its {MEN} men leave your company. This can't be undone.")
                .SetTextVariable("BAND", BandTexts.NameOf(band))
                .SetTextVariable("MEN", band.Current);
            InformationManager.ShowInquiry(new InquiryData(
                new TextObject("{=loa_camp_disband_title}Disband a band").ToString(),
                text.ToString(),
                isAffirmativeOptionShown: true,
                isNegativeOptionShown: true,
                affirmativeText: new TextObject("{=loa_camp_disband_yes}Disband").ToString(),
                negativeText: new TextObject("{=loa_camp_cancel}Cancel").ToString(),
                affirmativeAction: () => Guard(() => Disband(band.Number, band.TemplateId)),
                negativeAction: () => { }));
        }

        private static void Disband(int number, string templateId)
        {
            var band = LoaServices.BandLedger.Find(number);
            if (band == null || band.TemplateId != templateId)
            {
                // The ledger changed while the question was open.
                Message(BandTexts.Failure(BandFailure.NotFound));
                Refresh();
                return;
            }

            var name = BandTexts.NameOf(band);
            var result = LoaServices.Bands.Dismiss(number);
            if (result.Ok)
            {
                LoaLog.Info(SystemName, $"Disbanded band #{number} ({templateId}) at camp: {result.Men} men left");
                Message(new TextObject("{=loa_camp_disbanded}You disband {BAND}. {MEN} men leave your company.")
                    .SetTextVariable("BAND", name)
                    .SetTextVariable("MEN", result.Men));
            }
            else
            {
                Message(BandTexts.Failure(result.Failure));
            }

            Refresh();
        }

        // ---- Helpers ----

        /// <summary>Re-runs the menu's init and conditions, so the header and options show the new state.</summary>
        private static void Refresh()
        {
            if (Campaign.Current?.CurrentMenuContext?.GameMenu?.StringId == MenuId)
            {
                GameMenu.SwitchToMenu(MenuId);
            }
        }

        private static void Message(TextObject text) => InformationManager.DisplayMessage(new InformationMessage(text.ToString()));

        private static bool Guard(Func<bool> check)
        {
            try
            {
                return check();
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "A camp menu check failed", ex);
                return false;
            }
        }

        private static void Guard(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "A camp menu action failed", ex);
            }
        }
    }
}
