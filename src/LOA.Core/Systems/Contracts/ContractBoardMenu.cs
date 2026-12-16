using System.Collections.Generic;
using System.Linq;
using System.Text;
using LOA.Integration;
using LOA.Services;
using LOA.Systems.Bands;
using LOA.UI.Contracts;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace LOA.Systems.Contracts
{
    /// <summary>
    /// The contract board in the town menu (added by ContractsBehavior) and the contract lines and "Abandon a contract" in the camp menu (C07).
    /// Adventurers only, like the camp. Uses the "town" and "castle" menus as PlayerTownVisitCampaignBehavior does in refs/1.5.7,
    /// and MultiSelectionInquiryData and InquiryData (TaleWorlds.Core) for the lists, as the camp menu does.
    /// </summary>
    internal static class ContractBoardMenu
    {
        private const string TownMenuId = "town";
        private const string CastleMenuId = "castle";

        public static void Add(CampaignGameStarter starter)
        {
            starter.AddGameMenuOption(TownMenuId, "loa_town_contract_board", "{=loa_contract_board_option}{LOA_CONTRACT_BOARD}",
                args => CampMenu.Guard(() => BoardCondition(args)),
                args => CampMenu.Guard(ShowBoard),
                index: 5);
            starter.AddGameMenuOption(TownMenuId, "loa_town_contract_deliver", "{=loa_contract_deliver_label}{LOA_CONTRACT_DELIVER}",
                args => CampMenu.Guard(() => DeliverCondition(args)),
                args => CampMenu.Guard(DeliverAll),
                index: 6);
            starter.AddGameMenuOption(CastleMenuId, "loa_castle_contract_deliver", "{=loa_contract_deliver_label}{LOA_CONTRACT_DELIVER}",
                args => CampMenu.Guard(() => DeliverCondition(args)),
                args => CampMenu.Guard(DeliverAll),
                index: 2);
            starter.AddGameMenuOption(TownMenuId, "loa_town_contract_harder", "{=loa_contract_harder_option}{LOA_CONTRACT_HARDER}",
                args => CampMenu.Guard(() => HarderCondition(args)),
                args => CampMenu.Guard(AskHarder),
                index: 6);
        }

        /// <summary>The camp menu's contract options. CampMenu.Add calls it, before "Break camp".</summary>
        public static void AddCampOptions(CampaignGameStarter starter, string menuId)
        {
            starter.AddGameMenuOption(menuId, "loa_camp_abandon_contract", "{=loa_contract_abandon_option}Abandon a contract",
                args => CampMenu.Guard(() => AbandonCondition(args)),
                args => CampMenu.Guard(ShowAbandonList));
        }

        /// <summary>True when the player can deal in contracts: an adventurer with Contracts and the spawner on.</summary>
        public static bool Applies() =>
            ContractsBehavior.Running && LoaServices.IsReady && Clan.PlayerClan != null && GameClans.IsAdventurer(Clan.PlayerClan);

        /// <summary>The camp header's Prestige and contract lines, or null when contracts don't apply.</summary>
        public static string? HeaderLines()
        {
            if (!LoaServices.IsReady || Clan.PlayerClan == null || !GameClans.IsAdventurer(Clan.PlayerClan))
            {
                return null;
            }

            var text = new StringBuilder();
            text.Append(ContractTexts.PrestigeLine(LoaServices.Prestige.Whole));
            if (!ContractsBehavior.Running)
            {
                return text.ToString();
            }

            var service = LoaServices.Contracts;
            var now = LoaServices.Clock.Now;
            text.Append(' ').Append(ContractTexts.ContractsLine(service.State.Active.Count, ContractService.MaxActive));
            foreach (var contract in service.State.Active)
            {
                text.Append('\n').Append(ContractTexts.ContractLine(contract, service.Template(contract.TemplateId), now));
            }

            return text.ToString();
        }

        // ---- The town board ----

        /// <summary>The town or castle the player is in, where deliveries are handed over.</summary>
        private static Settlement? CurrentFief()
        {
            var settlement = Settlement.CurrentSettlement;
            return settlement != null && (settlement.IsTown || settlement.IsCastle) ? settlement : null;
        }

        private static Settlement? CurrentTown()
        {
            var settlement = Settlement.CurrentSettlement;
            return settlement != null && settlement.IsTown ? settlement : null;
        }

        private static bool BoardCondition(MenuCallbackArgs args)
        {
            if (!Applies() || CurrentTown() is not Settlement town)
            {
                return false;
            }

            args.optionLeaveType = GameMenuOption.LeaveType.Submenu;
            var service = LoaServices.Contracts;
            var offers = service.Board(town.StringId);
            MBTextManager.SetTextVariable("LOA_CONTRACT_BOARD", new TextObject("{=loa_contract_board}Contract board ({COUNT} posted)")
                .SetTextVariable("COUNT", offers.Count));
            if (service.CanAccept() == AcceptBlock.TooMany)
            {
                args.IsEnabled = false;
                args.Tooltip = new TextObject("{=loa_contract_board_full}You already hold {MAX} contracts. Finish or abandon one first.")
                    .SetTextVariable("MAX", ContractService.MaxActive);
            }
            else if (offers.Count == 0)
            {
                args.IsEnabled = false;
                args.Tooltip = new TextObject("{=loa_contract_board_none}No one here has work for your company now. Work is rare: look for it in other towns.");
            }
            else
            {
                args.Tooltip = new TextObject("{=loa_contract_board_tooltip_c08}The town's notables and its lord post work when the town needs it, for gold, Prestige and their favour. The pay depends on how powerful or wealthy the giver is.");
            }

            return true;
        }

        // Batch 2 note 9: Prestige buys harder, better-paid work than the player's renown opens.
        private static bool HarderCondition(MenuCallbackArgs args)
        {
            if (!Applies() || CurrentTown() is not Settlement town)
            {
                return false;
            }

            var service = LoaServices.Contracts;
            var level = service.HarderWorkLevel();
            if (level == 0)
            {
                return false;
            }

            var cost = service.HarderWorkCost();
            MBTextManager.SetTextVariable("LOA_CONTRACT_HARDER", new TextObject("{=loa_contract_harder}Call on your name for harder work ({PRESTIGE} Prestige)")
                .SetTextVariable("PRESTIGE", cost));
            switch (service.CanAskHarderWork(town.StringId))
            {
                case HarderWorkBlock.BoardFull:
                    args.IsEnabled = false;
                    args.Tooltip = new TextObject("{=loa_contract_harder_full}The board here is full. Take or let lapse some of its work first.");
                    break;
                case HarderWorkBlock.NotEnoughPrestige:
                    args.IsEnabled = false;
                    args.Tooltip = new TextObject("{=loa_contract_harder_prestige}You need {PRESTIGE} Prestige. You have {HAVE}.")
                        .SetTextVariable("PRESTIGE", cost).SetTextVariable("HAVE", LoaServices.Prestige.Whole);
                    break;
                case HarderWorkBlock.Cooldown:
                    args.IsEnabled = false;
                    args.Tooltip = new TextObject("{=loa_contract_harder_cooldown}Your name was called on too recently. You can call on it again in {DAYS} day(s), in any town.")
                        .SetTextVariable("DAYS", service.HarderWorkDaysLeft());
                    break;
                case HarderWorkBlock.NoWork:
                    return false;
                default:
                    args.Tooltip = new TextObject("{=loa_contract_harder_tooltip}Spend {PRESTIGE} Prestige to have the town's great men post a level {LEVEL} contract: harder than your renown has earned yet, with bigger enemies and better pay. You can do this once every {DAYS} days, across the map.")
                        .SetTextVariable("PRESTIGE", cost).SetTextVariable("LEVEL", level).SetTextVariable("DAYS", ContractService.HarderWorkCooldownDays);
                    break;
            }

            return true;
        }

        private static void AskHarder()
        {
            if (CurrentTown() is not Settlement town)
            {
                return;
            }

            var cost = LoaServices.Contracts.HarderWorkCost();
            if (LoaServices.Contracts.AskHarderWork(town.StringId, out _) == null)
            {
                CampMenu.Message(new TextObject("{=loa_contract_harder_failed}No one here has harder work to give. Try another town."));
                return;
            }

            CampMenu.Message(new TextObject("{=loa_contract_harder_done}You spend {PRESTIGE} Prestige letting the town know who you are. Harder work goes up on the board.")
                .SetTextVariable("PRESTIGE", cost));
            ShowBoard();
        }

        private static void ShowBoard()
        {
            if (CurrentTown() is not Settlement town)
            {
                return;
            }

            var service = LoaServices.Contracts;
            var elements = new List<InquiryElement>();
            var entries = new List<ContractBoardEntry>();
            var board = service.Board(town.StringId);

            service.State.MarkSeen(board.Select(o => o.Id));
            foreach (var offer in board)
            {
                var quote = service.Quote(offer);
                if (quote != null)
                {
                    entries.Add(new ContractBoardEntry(offer, quote));
                    var label = ContractTexts.OfferLine(offer, quote);
                    if (quote.AddsCrime)
                    {
                        label = new TextObject("{=loa_contract_board_criminal_row}[{CRIMINAL}] {OFFER}")
                            .SetTextVariable("CRIMINAL", ContractTexts.CriminalLabel).SetTextVariable("OFFER", label).ToString();
                    }

                    elements.Add(new InquiryElement(offer.Id, label, null, !quote.NeedsBoat, ContractTexts.OfferHint(offer, quote)));
                }
            }

            if (elements.Count == 0)
            {
                CampMenu.Message(new TextObject("{=loa_contract_board_none}No one here has work for your company now. Work is rare: look for it in other towns."));
                return;
            }

            // The notes batch after C25: the CK3-style board window. The list below is the fallback if it can't open.
            var canTake = service.CanAccept() == AcceptBlock.None;
            var blocked = canTake ? null : new TextObject("{=loa_contract_board_full}You already hold {MAX} contracts. Finish or abandon one first.")
                .SetTextVariable("MAX", ContractService.MaxActive).ToString();
            if (ContractBoardView.TryOpen(new ContractBoardRequest(town.Name.ToString(), entries, canTake, blocked,
                id => CampMenu.Guard(() => AcceptOffer(id)), () => { })))
            {
                return;
            }

            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                new TextObject("{=loa_contract_board_title}Contract board").ToString(),
                new TextObject("{=loa_contract_board_text_c08}Work posted by the town's notables and its lord. Hover over a notice to see what it pays, what it does for the town, the time and the danger.").ToString(),
                elements,
                isExitShown: true,
                minSelectableOptionCount: 1,
                maxSelectableOptionCount: 1,
                affirmativeText: new TextObject("{=loa_contract_board_accept}Take the contract").ToString(),
                negativeText: new TextObject("{=loa_camp_cancel}Cancel").ToString(),
                affirmativeAction: selected => CampMenu.Guard(() => Accept(selected)),
                negativeAction: _ => { }));
        }

        private static void Accept(List<InquiryElement> selected)
        {
            if (selected.FirstOrDefault()?.Identifier is string offerId)
            {
                AcceptOffer(offerId);
            }
        }

        private static void AcceptOffer(string offerId)
        {
            var service = LoaServices.Contracts;
            var result = service.Accept(offerId);
            if (result.Contract is not ActiveContract contract)
            {
                LoaLog.Warn(ContractService.SystemName, $"Could not take {offerId}: {result.Error}");
                CampMenu.Message(new TextObject("{=loa_contract_accept_failed}The contract can't be taken now. Try again later."));
                return;
            }

            LoaLog.Info(ContractService.SystemName, $"Took {contract.Id} ({contract.TemplateId} tier {contract.Tier}) from {contract.GiverId} in {contract.TownId}");
            InformationManager.DisplayMessage(new InformationMessage(
                ContractTexts.Accepted(contract, service.Template(contract.TemplateId)).ToString(), Colors.Green));
            if (Campaign.Current?.CurrentMenuContext?.GameMenu?.StringId == TownMenuId)
            {
                GameMenu.SwitchToMenu(TownMenuId);
            }
        }

        // ---- Handing over deliveries ----

        private static bool DeliverCondition(MenuCallbackArgs args)
        {
            if (!Applies() || CurrentFief() is not Settlement town)
            {
                return false;
            }

            var service = LoaServices.Contracts;
            var deliveries = service.DeliveriesIn(town.StringId);
            var orders = service.SmithOrdersIn(town.StringId);
            if (deliveries.Count + orders.Count == 0)
            {
                return false;
            }

            args.optionLeaveType = GameMenuOption.LeaveType.Trade;
            MBTextManager.SetTextVariable("LOA_CONTRACT_DELIVER", ContractTexts.DeliverOption(deliveries.Count + orders.Count));
            var hint = new StringBuilder();
            var ready = false;
            foreach (var contract in deliveries)
            {
                var have = service.Carried(contract);
                ready |= have >= contract.Parties;
                hint.Append(hint.Length > 0 ? "\n" : string.Empty).Append(ContractTexts.DeliverNeed(contract, service.Template(contract.TemplateId), have));
            }

            foreach (var contract in orders)
            {
                ready |= service.CanHandOverSmithOrder(contract);
                hint.Append(hint.Length > 0 ? "\n" : string.Empty).Append(ContractTexts.Task(contract, service.Template(contract.TemplateId)).ToString());
            }

            args.IsEnabled = ready;
            args.Tooltip = new TextObject(hint.ToString());
            return true;
        }

        private static void DeliverAll()
        {
            if (CurrentFief() is not Settlement town)
            {
                return;
            }

            var service = LoaServices.Contracts;
            foreach (var contract in service.DeliveriesIn(town.StringId))
            {
                var error = service.Deliver(contract.Id);
                if (error != null)
                {
                    LoaLog.Info(ContractService.SystemName, $"Could not hand over {contract.Id}: {error}");
                }
            }

            foreach (var contract in service.SmithOrdersIn(town.StringId))
            {
                service.HandOverSmithOrder(contract.Id);
            }

            var menu = Campaign.Current?.CurrentMenuContext?.GameMenu?.StringId;
            if (menu == TownMenuId || menu == CastleMenuId)
            {
                GameMenu.SwitchToMenu(menu);
            }
        }

        // ---- Abandoning in camp ----

        private static bool AbandonCondition(MenuCallbackArgs args)
        {
            if (!Applies() || LoaServices.ContractState.Active.Count == 0)
            {
                return false;
            }

            args.optionLeaveType = GameMenuOption.LeaveType.Surrender;
            args.Tooltip = new TextObject("{=loa_contract_abandon_tooltip}Give up a contract. It counts as a failure: the giver thinks less of you.");
            return true;
        }

        private static void ShowAbandonList()
        {
            var service = LoaServices.Contracts;
            var now = LoaServices.Clock.Now;
            var elements = service.State.Active
                .Select(c => new InquiryElement(c.Id, ContractTexts.ContractLine(c, service.Template(c.TemplateId), now).ToString(), null, true,
                    new TextObject("{=loa_contract_abandon_hint}Abandoning it costs {RELATION} relation with {GIVER}.")
                        .SetTextVariable("RELATION", c.FailRelation)
                        .SetTextVariable("GIVER", ContractTexts.HeroName(c.GiverId)).ToString()))
                .ToList();

            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                new TextObject("{=loa_contract_abandon_title}Abandon a contract").ToString(),
                new TextObject("{=loa_contract_abandon_text}Which contract do you give up?").ToString(),
                elements,
                isExitShown: true,
                minSelectableOptionCount: 1,
                maxSelectableOptionCount: 1,
                affirmativeText: new TextObject("{=loa_contract_abandon_confirm}Abandon it").ToString(),
                negativeText: new TextObject("{=loa_camp_cancel}Cancel").ToString(),
                affirmativeAction: selected => CampMenu.Guard(() => Abandon(selected)),
                negativeAction: _ => { }));
        }

        private static void Abandon(List<InquiryElement> selected)
        {
            if (selected.FirstOrDefault()?.Identifier is string contractId && LoaServices.Contracts.Abandon(contractId))
            {
                CampMenu.Refresh();
            }
        }
    }
}
