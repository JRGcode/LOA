using System.Collections.Generic;
using System.Linq;
using System.Text;
using LOA.Integration;
using LOA.Services;
using LOA.Systems.Bands;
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
    /// Adventurers only, like the camp. Uses the "town" menu as PlayerTownVisitCampaignBehavior does in refs/1.5.7,
    /// and MultiSelectionInquiryData and InquiryData (TaleWorlds.Core) for the lists, as the camp menu does.
    /// </summary>
    internal static class ContractBoardMenu
    {
        private const string TownMenuId = "town";

        public static void Add(CampaignGameStarter starter)
        {
            starter.AddGameMenuOption(TownMenuId, "loa_town_contract_board", "{=loa_contract_board_option}{LOA_CONTRACT_BOARD}",
                args => CampMenu.Guard(() => BoardCondition(args)),
                args => CampMenu.Guard(ShowBoard),
                index: 5);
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
                args.Tooltip = new TextObject("{=loa_contract_board_empty}No one here has work for your company this week.");
            }
            else
            {
                args.Tooltip = new TextObject("{=loa_contract_board_tooltip}The town's notables post work for hired swords: clear raiders off the roads, for gold, Prestige and their favour.");
            }

            return true;
        }

        private static void ShowBoard()
        {
            if (CurrentTown() is not Settlement town)
            {
                return;
            }

            var service = LoaServices.Contracts;
            var elements = new List<InquiryElement>();
            foreach (var offer in service.Board(town.StringId))
            {
                var quote = service.Quote(offer);
                if (quote != null)
                {
                    elements.Add(new InquiryElement(offer.Id, ContractTexts.OfferLine(offer, quote), null, true, ContractTexts.OfferHint(offer, quote)));
                }
            }

            if (elements.Count == 0)
            {
                CampMenu.Message(new TextObject("{=loa_contract_board_empty}No one here has work for your company this week."));
                return;
            }

            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                new TextObject("{=loa_contract_board_title}Contract board").ToString(),
                new TextObject("{=loa_contract_board_text}Notices pinned up by the town's notables. Hover over one to see the pay, the time and the danger.").ToString(),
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
            if (selected.FirstOrDefault()?.Identifier is not string offerId)
            {
                return;
            }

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
