using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using LOA.Adapters;
using LOA.Integration;
using LOA.Services;
using LOA.Systems.Camp;
using LOA.Systems.Contracts;
using LOA.Systems.Provisions;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.Systems.Bands
{
    /// <summary>
    /// The camp menu, loa_camp: recruit, refill and disband bands from anywhere on the map, and (C05) build
    /// upgrades and choose the purpose through Systems/Camp/CampUpgradeMenu. The Bands system registers it
    /// for now; U01 adds the Gauntlet camp screen (UI/Camp) as an option here, and this menu stays as its fallback. Opened from the map with the camp hotkey (Integration/CampHotkey) or loa.camp, and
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
                args => Guard(() => RefillCondition(args, RefillPayment.Gold)),
                args => Guard(() => RefillAll(RefillPayment.Gold)));

            starter.AddGameMenuOption(MenuId, "loa_camp_refill_provisions", "{=loa_camp_refill_provisions_option}{LOA_CAMP_REFILL_PROVISIONS}",
                args => Guard(() => RefillCondition(args, RefillPayment.Provisions)),
                args => Guard(() => RefillAll(RefillPayment.Provisions)));

            starter.AddGameMenuOption(MenuId, "loa_camp_disband", "{=loa_camp_disband}Disband a band",
                args => Guard(() => DisbandCondition(args)),
                args => Guard(ShowDisbandList));

            // U01: the Gauntlet camp screen, the same actions in one window.
            starter.AddGameMenuOption(MenuId, "loa_camp_screen", "{=loa_camp_screen_option}Manage your bands and camp",
                args => Guard(() => ScreenCondition(args)),
                args => Guard(() => UI.Camp.CampScreenView.TryOpen()));

            // Camp upgrades and purpose (C05), before "Break camp".
            CampUpgradeMenu.AddOptions(starter, MenuId);

            // Contracts (C07).
            ContractBoardMenu.AddCampOptions(starter, MenuId);

            starter.AddGameMenuOption(MenuId, "loa_camp_leave", "{=loa_camp_leave}Break camp",
                args => Guard(() =>
                {
                    args.optionLeaveType = GameMenuOption.LeaveType.Leave;
                    return true;
                }),
                args => Guard(GameMenu.ExitToLast),
                isLeave: true);
        }

        /// <summary>WhyClosed's last reason, checked after every other one. The camp screen allows the camp menu.</summary>
        internal const string OtherMenuOpen = "Another menu is open. Leave it first.";

        /// <summary>WhyClosed's reason for a landed clan, which opens the lord's camp instead when Landing is on (batch 4).</summary>
        internal const string NotAdventurer = "Your company is landed. The camp is kept as it stands and can't be changed.";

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
                return NotAdventurer;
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
                return OtherMenuOpen;
            }

            return null;
        }

        /// <summary>Opens the camp menu if it can open. Returns why not, or null once it is open.</summary>
        public static string? TryOpen()
        {
            var reason = WhyClosed();
            if (reason == NotAdventurer && LOA.Systems.Landing.LordCampMenu.WhyClosed() == null)
            {
                // Batch 4 note 1: a landed lord gets the lord's camp, with the way back to the road.
                return LOA.Systems.Landing.LordCampMenu.TryOpen();
            }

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
            text.Append("\n\n").Append(LOA.Systems.Prestige.PrestigeTexts.Line(LoaServices.Prestige, LoaServices.Modifiers));
            text.Append('\n').Append(new TextObject("{=loa_camp_capacity}Bands in your company: {COUNT} of {CAPACITY}.")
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

            if (Upkeep.ProvisionsApplyToPlayer())
            {
                text.Append("\n\n").Append(ProvisionTexts.CampLine(LoaServices.Provisions));
            }

            var camp = CampUpgradeMenu.HeaderLines();
            if (camp != null)
            {
                text.Append("\n\n").Append(camp);
            }

            var contracts = ContractBoardMenu.HeaderLines();
            if (contracts != null)
            {
                text.Append("\n\n").Append(contracts);
            }

            MBTextManager.SetTextVariable("LOA_CAMP_TEXT", text.ToString());
        }

        private static bool ScreenCondition(MenuCallbackArgs args)
        {
            if (!LoaServices.Settings.BandsEnabled || !LoaServices.Settings.CampScreenEnabled)
            {
                return false;
            }

            args.optionLeaveType = GameMenuOption.LeaveType.Manage;
            return true;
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
            if (selected.FirstOrDefault()?.Identifier is string templateId)
            {
                RecruitBand(templateId);
            }
        }

        /// <summary>Recruits one band by template id, with the message and log line. The camp screen calls it too.</summary>
        internal static void RecruitBand(string templateId)
        {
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

        private static bool RefillCondition(MenuCallbackArgs args, RefillPayment payment)
        {
            var inProvisions = payment == RefillPayment.Provisions;
            if (!LoaServices.Settings.BandsEnabled || LoaServices.BandLedger.Count == 0 || (inProvisions && !Upkeep.ProvisionsApplyToPlayer()))
            {
                return false;
            }

            var variable = inProvisions ? "LOA_CAMP_REFILL_PROVISIONS" : "LOA_CAMP_REFILL";
            args.optionLeaveType = GameMenuOption.LeaveType.Recruit;
            var service = LoaServices.Bands;
            var cost = service.QuoteRefillAll(payment, out var men);
            if (men <= 0)
            {
                MBTextManager.SetTextVariable(variable, inProvisions
                    ? new TextObject("{=loa_camp_refill_provisions_none}Refill your bands with provisions")
                    : new TextObject("{=loa_camp_refill_none}Refill your bands"));
                args.IsEnabled = false;
                args.Tooltip = new TextObject("{=loa_camp_refill_full}Every band is at full strength.");
                return true;
            }

            MBTextManager.SetTextVariable(variable, inProvisions
                ? new TextObject("{=loa_camp_refill_provisions}Refill your bands with provisions: {MEN} men for {COST} provisions")
                    .SetTextVariable("MEN", men)
                    .SetTextVariable("COST", cost)
                : new TextObject("{=loa_camp_refill}Refill your bands: {MEN} men for {COST}{GOLD_ICON}")
                    .SetTextVariable("MEN", men)
                    .SetTextVariable("COST", cost)
                    .SetTextVariable("GOLD_ICON", BandTexts.GoldIcon));

            var lines = new StringBuilder();
            var cheapest = int.MaxValue;
            foreach (var band in service.Ledger.Bands.Where(b => !b.IsFull))
            {
                var quote = service.QuoteRefill(band, payment);
                cheapest = Math.Min(cheapest, quote.Total);
                if (lines.Length > 0)
                {
                    lines.Append("\n\n");
                }

                lines.Append(new TextObject("{=loa_camp_refill_band}{BAND}, {MISSING} missing:").SetTextVariable("BAND", BandTexts.NameOf(band)).SetTextVariable("MISSING", band.Missing))
                    .Append('\n').Append(BandTexts.PriceSummary(quote, inProvisions));
            }

            var funds = inProvisions
                ? LoaServices.ProvisionStore.Whole
                : LoaServices.World.MainHeroId is string hero ? LoaServices.World.GetGold(hero) : 0;
            if (funds < cheapest)
            {
                args.IsEnabled = false;
                args.Tooltip = BandTexts.Failure(inProvisions ? BandFailure.NotEnoughProvisions : BandFailure.NotEnoughGold);
            }
            else
            {
                args.Tooltip = (inProvisions
                        ? new TextObject("{=loa_camp_refill_provisions_tooltip}Bands are refilled in order while your provisions last. Provisions spent here are not there for the march.\n\n{LINES}")
                        : new TextObject("{=loa_camp_refill_tooltip}Bands are refilled in order while your gold lasts.\n\n{LINES}"))
                    .SetTextVariable("LINES", lines.ToString());
            }

            return true;
        }

        /// <summary>Refills one band, with the message and log line. Used by the camp screen's per-band buttons.</summary>
        internal static void RefillBand(int number, RefillPayment payment)
        {
            var band = LoaServices.BandLedger.Find(number);
            var name = band == null ? string.Empty : BandTexts.NameOf(band);
            var result = LoaServices.Bands.Refill(number, payment);
            if (result.Ok && payment == RefillPayment.Provisions)
            {
                LoaLog.Info(SystemName, $"Refilled band #{number} at camp: {result.Men} men for {result.Provisions} provisions");
                Message(new TextObject("{=loa_camp_refilled_band_provisions}{MEN} men join {BAND} for {PROVISIONS} provisions.")
                    .SetTextVariable("MEN", result.Men)
                    .SetTextVariable("BAND", name)
                    .SetTextVariable("PROVISIONS", result.Provisions));
            }
            else if (result.Ok)
            {
                LoaLog.Info(SystemName, $"Refilled band #{number} at camp: {result.Men} men for {result.Gold} gold");
                Message(new TextObject("{=loa_camp_refilled_band}{MEN} men join {BAND} for {GOLD}{GOLD_ICON}.")
                    .SetTextVariable("MEN", result.Men)
                    .SetTextVariable("BAND", name)
                    .SetTextVariable("GOLD", result.Gold)
                    .SetTextVariable("GOLD_ICON", BandTexts.GoldIcon));
            }
            else
            {
                Message(BandTexts.Failure(result.Failure));
            }

            Refresh();
        }

        /// <summary>Grows one band by its base size for a fee. Its new places are then filled with a refill.</summary>
        internal static void GrowBand(int number)
        {
            var band = LoaServices.BandLedger.Find(number);
            var name = band == null ? string.Empty : BandTexts.NameOf(band);
            var result = LoaServices.Bands.Grow(number);
            if (result.Ok)
            {
                LoaLog.Info(SystemName, $"Grew band #{number} by {result.Men} places to {result.Band!.FullSize} for {result.Gold} gold");
                Message(new TextObject("{=loa_camp_grew_band}{BAND} can now hold {FULL} men, for {GOLD}{GOLD_ICON}. Refill it to fill the {MEN} new places.")
                    .SetTextVariable("BAND", name)
                    .SetTextVariable("FULL", result.Band.FullSize)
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

        /// <summary>
        /// Asks which rank to promote a band to (a list, as the upgrade list is), then promotes the whole band. The
        /// shared experience pool, gold and Prestige are in each line; ranks that can't be afforded are greyed out.
        /// </summary>
        internal static void PromoteBand(int number, Action? after = null)
        {
            var band = LoaServices.BandLedger.Find(number);
            if (band == null)
            {
                Message(BandTexts.Failure(BandFailure.NotFound));
                after?.Invoke();
                return;
            }

            var options = LoaServices.Promotion.OptionsFor(band);
            if (options.Count == 0)
            {
                Message(BandTexts.Failure(BandFailure.NoPromotion));
                after?.Invoke();
                return;
            }

            var elements = options.Select(o => new InquiryElement(o.TargetId, BandTexts.PromotionLine(o), CampaignTroops.ImageOf(o.TargetId), o.CanPromote,
                o.CanPromote ? new TextObject("{=loa_band_promote_ready}Promote the whole band. Experience beyond what it needs goes with the men.").ToString() : BandTexts.Failure(o.Failure).ToString())).ToList();
            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                new TextObject("{=loa_band_promote_title}Promote a band").ToString(),
                new TextObject("{=loa_band_promote_text}The whole band moves up at once. It costs the gold of the new rank for each man, and Prestige of 25 for each tier of it. Their shared experience pays for the training.").ToString(),
                elements,
                isExitShown: true,
                minSelectableOptionCount: 1,
                maxSelectableOptionCount: 1,
                affirmativeText: new TextObject("{=loa_band_promote_confirm}Promote").ToString(),
                negativeText: new TextObject("{=loa_camp_cancel}Cancel").ToString(),
                affirmativeAction: selected => Guard(() =>
                {
                    if (selected != null && selected.Count > 0 && selected[0].Identifier is string target)
                    {
                        Promote(number, target);
                    }

                    after?.Invoke();
                }),
                negativeAction: _ => { }));
        }

        /// <summary>Promotes a band to a troop type, with the message and log line. The console calls it too.</summary>
        internal static void Promote(int number, string targetId)
        {
            var band = LoaServices.BandLedger.Find(number);
            var name = band == null ? string.Empty : BandTexts.NameOf(band);
            var result = LoaServices.Promotion.Promote(number, targetId);
            if (result.Ok)
            {
                LoaLog.Info(SystemName, $"Promoted band #{number} to {targetId}: {result.Men} men, {result.Gold} gold");
                Message(new TextObject("{=loa_band_promoted}{BAND} is promoted: {MEN} men are now {TARGET}, for {GOLD}{GOLD_ICON}.")
                    .SetTextVariable("BAND", name)
                    .SetTextVariable("MEN", result.Men)
                    .SetTextVariable("TARGET", LoaServices.Troops.GetTroop(targetId)?.Name ?? targetId)
                    .SetTextVariable("GOLD", result.Gold)
                    .SetTextVariable("GOLD_ICON", BandTexts.GoldIcon));
            }
            else
            {
                Message(BandTexts.Failure(result.Failure));
            }

            Refresh();
        }

        internal static void ShrinkBand(int number)
        {
            var band = LoaServices.BandLedger.Find(number);
            var name = band == null ? string.Empty : BandTexts.NameOf(band);
            var result = LoaServices.Bands.Shrink(number);
            if (result.Ok)
            {
                LoaLog.Info(SystemName, $"Shrank band #{number} to {result.Band!.FullSize}; {result.Men} men left");
                Message(new TextObject("{=loa_camp_shrank_band}{BAND} now holds {FULL} men. {MEN} men left the company.")
                    .SetTextVariable("BAND", name)
                    .SetTextVariable("FULL", result.Band.FullSize)
                    .SetTextVariable("MEN", result.Men));
            }
            else
            {
                Message(BandTexts.Failure(result.Failure));
            }

            Refresh();
        }

        internal static void RefillAll(RefillPayment payment)
        {
            var results = LoaServices.Bands.RefillAll(payment);
            var men = results.Where(r => r.Ok).Sum(r => r.Men);
            if (men > 0 && payment == RefillPayment.Provisions)
            {
                var provisions = results.Where(r => r.Ok).Sum(r => r.Provisions);
                LoaLog.Info(SystemName, $"Refilled {results.Count(r => r.Ok)} band(s) at camp: {men} men for {provisions} provisions");
                Message(new TextObject("{=loa_camp_refilled_provisions}{MEN} men join your bands for {PROVISIONS} provisions.")
                    .SetTextVariable("MEN", men)
                    .SetTextVariable("PROVISIONS", provisions));
            }
            else if (men > 0)
            {
                var gold = results.Where(r => r.Ok).Sum(r => r.Gold);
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
            if (selected.FirstOrDefault()?.Identifier is int number)
            {
                ConfirmDisband(number);
            }
        }

        /// <summary>Asks before disbanding a band. <paramref name="after"/> runs once the answer is in (the camp screen refreshes).</summary>
        internal static void ConfirmDisband(int number, Action? after = null)
        {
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
                affirmativeAction: () => Guard(() =>
                {
                    Disband(band.Number, band.TemplateId);
                    after?.Invoke();
                }),
                negativeAction: () => Guard(() => after?.Invoke())));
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
        internal static void Refresh()
        {
            if (Campaign.Current?.CurrentMenuContext?.GameMenu?.StringId == MenuId)
            {
                GameMenu.SwitchToMenu(MenuId);
            }
        }

        internal static void Message(TextObject text) => InformationManager.DisplayMessage(new InformationMessage(text.ToString()));

        internal static bool Guard(Func<bool> check)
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

        internal static void Guard(Action action)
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
