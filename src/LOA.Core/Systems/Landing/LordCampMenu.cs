using System;
using System.Linq;
using LOA.Integration;
using LOA.Services;
using LOA.Services.Scripting;
using LOA.UI.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.Systems.Landing
{
    /// <summary>
    /// Batch 4 note 1: the camp key for a landed lord. The adventurer's camp is closed to a landed clan, so the key (or
    /// loa.camp) opens this small menu instead, with one way back to the adventurer's life: give up every holding and
    /// take to the road again as an adventurer company. That runs the loa:abandon_realm decision, so its conditions and
    /// its cooldown apply as they do on the camp screen; with Decisions off, the abandon_realm effect's own checks apply.
    /// Menus as CampMenu builds them (CampaignGameStarter.AddGameMenu and AddGameMenuOption in refs/1.5.7).
    /// </summary>
    internal static class LordCampMenu
    {
        public const string MenuId = "loa_lord_camp";

        public const string AbandonDecisionId = "loa:abandon_realm";

        private const string SystemName = LandingService.SystemName;

        public static void Add(CampaignGameStarter starter)
        {
            starter.AddGameMenu(MenuId, "{=loa_lord_camp_menu}{LOA_LORD_CAMP_TEXT}", args => Guard(() =>
            {
                SetText();
                // Without a mesh the game shows its "temp" placeholder. SettlementComponent.WaitMeshName and
                // MenuContext.SetBackgroundMeshName, as PrisonBreakCampaignBehavior uses them (refs/1.5.7).
                if (HomeMesh() is string mesh)
                {
                    args.MenuContext.SetBackgroundMeshName(mesh);
                }
            }));

            starter.AddGameMenuOption(MenuId, "loa_lord_camp_abandon", "{=loa_lord_camp_abandon}Give up your holdings and take to the road again",
                args => Guard(() => AbandonCondition(args)),
                args => Guard(ConfirmAbandon));

            starter.AddGameMenuOption(MenuId, "loa_lord_camp_leave", "{=loa_lord_camp_leave}Leave",
                args => Guard(() =>
                {
                    args.optionLeaveType = GameMenuOption.LeaveType.Leave;
                    return true;
                }),
                args => Guard(GameMenu.ExitToLast),
                isLeave: true);
        }

        /// <summary>Why the lord's camp can't open now, or null if it can: Landing on, a landed clan, free on the map, no other menu.</summary>
        public static string? WhyClosed()
        {
            if (!LoaServices.IsReady || Campaign.Current == null || Hero.MainHero == null || MobileParty.MainParty == null)
            {
                return "No campaign is running.";
            }

            if (!LoaServices.Settings.LandingEnabled)
            {
                return "Landing is switched off in Mod Options.";
            }

            if (GameClans.IsAdventurer(Clan.PlayerClan))
            {
                return "Only a landed clan opens the lord's camp.";
            }

            if (Hero.MainHero.IsPrisoner)
            {
                return "You are a prisoner.";
            }

            if (MobileParty.MainParty.MapEvent != null || MobileParty.MainParty.SiegeEvent != null)
            {
                return "You are in a battle or a siege.";
            }

            return Campaign.Current.CurrentMenuContext != null ? "Another menu is open. Leave it first." : null;
        }

        /// <summary>Opens the lord's camp if it can open. Returns why not, or null once it is open.</summary>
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

        /// <summary>The picture of the clan's seat: a town or castle it holds, else its home settlement.</summary>
        private static string? HomeMesh() =>
            (Clan.PlayerClan?.Fiefs.FirstOrDefault()?.Settlement ?? Clan.PlayerClan?.HomeSettlement)?.SettlementComponent?.WaitMeshName;

        private static void SetText()
        {
            MBTextManager.SetTextVariable("LOA_LORD_CAMP_TEXT", new TextObject(
                "{=loa_lord_camp_header}You answer to a lord's duties now, as a vassal or a ruler, and the adventurer's camp is behind you. If the halls and the summons weigh on you, you can give it all up: your towns and castles go to others, men without a band leave, and you ride on as an adventurer company with your bands, companions, artifacts and gold.").ToString());
        }

        private static bool AbandonCondition(MenuCallbackArgs args)
        {
            args.optionLeaveType = GameMenuOption.LeaveType.Escape;
            var blocked = WhyCantAbandon();
            if (blocked != null)
            {
                args.IsEnabled = false;
                args.Tooltip = new TextObject("{=!}" + blocked);
            }
            else
            {
                args.Tooltip = new TextObject("{=loa_lord_camp_abandon_hint}Leave the kingdom and give away every town and castle. You play as an adventurer company again.");
            }

            return true;
        }

        /// <summary>Why the player can't give up their holdings now, rendered for a tooltip, or null if they can.</summary>
        private static string? WhyCantAbandon()
        {
            var decisions = LoaServices.Settings.DecisionsEnabled ? LoaServices.Decisions : null;
            var view = decisions?.ViewOf(AbandonDecisionId);
            if (view != null)
            {
                return view.Enabled ? null : string.Join("\n", view.Reasons.Select(r => ScriptLineText.Render(r, null)));
            }

            var landing = LoaServices.LandingOrNull;
            var block = landing?.CanAbandon() ?? LandingBlock.NoGame;
            return block == LandingBlock.None ? null : ScriptLineText.Render(LandingService.Line(block), null);
        }

        private static void ConfirmAbandon()
        {
            InformationManager.ShowInquiry(new InquiryData(
                new TextObject("{=loa_lord_camp_abandon_title}Take to the road again").ToString(),
                new TextObject("{=loa_lord_camp_abandon_confirm}Give up your lands, your titles and your place in the realm? Your towns and castles go to others, and men without a band leave the company. This can't be undone, though you could found a realm again one day.").ToString(),
                isAffirmativeOptionShown: true,
                isNegativeOptionShown: true,
                affirmativeText: new TextObject("{=loa_lord_camp_abandon_yes}Give it all up").ToString(),
                negativeText: new TextObject("{=loa_camp_cancel}Cancel").ToString(),
                affirmativeAction: () => Guard(Abandon),
                negativeAction: null));
        }

        private static void Abandon()
        {
            var decisions = LoaServices.Settings.DecisionsEnabled ? LoaServices.Decisions : null;
            string message;
            bool done;
            if (decisions?.Find(AbandonDecisionId) != null)
            {
                done = decisions.Take(AbandonDecisionId, false, out message, out _);
            }
            else
            {
                var result = LoaServices.LandingOrNull?.Abandon();
                done = result != null && result.Applied;
                message = result?.Message ?? "Landing is not set up";
            }

            // A decision is taken even when its effect is skipped, so check the flag itself.
            done = done && GameClans.IsAdventurer(Clan.PlayerClan);
            LoaLog.Info(SystemName, $"Lord's camp: give up holdings: {(done ? "done" : "not done")} ({message})");
            if (!done)
            {
                InformationManager.DisplayMessage(new InformationMessage(
                    new TextObject("{=loa_lord_camp_abandon_failed}You can't give up your holdings now: {REASON}").SetTextVariable("REASON", message).ToString()));
                return;
            }

            if (Campaign.Current?.CurrentMenuContext?.GameMenu?.StringId == MenuId)
            {
                GameMenu.ExitToLast();
            }
        }

        private static bool Guard(Func<bool> check)
        {
            try
            {
                return check();
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "A lord's camp check failed", ex);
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
                LoaLog.Error(SystemName, "A lord's camp action failed", ex);
            }
        }
    }
}
