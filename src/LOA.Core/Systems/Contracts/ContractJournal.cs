using System.Collections.Generic;
using System.Linq;
using LOA.Adapters;
using LOA.Services;
using LOA.Services.Content;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;

namespace LOA.Systems.Contracts
{
    /// <summary>
    /// Contracts in the quest log: one <see cref="LoaContractQuest"/> each. Uses QuestManager.Quests and the
    /// QuestBase lifecycle in refs/1.5.7 (StartQuest, CompleteQuestWithSuccess, CompleteQuestWithFail,
    /// CompleteQuestWithCancel, IsOngoing).
    /// </summary>
    internal sealed class ContractJournal : IContractJournal
    {
        public void Open(ActiveContract contract, ContractTemplate? template)
        {
            if (Find(contract.Id) != null)
            {
                return;
            }

            var giver = CampaignContracts.FindHero(contract.GiverId);
            if (giver == null || Campaign.Current?.QuestManager == null)
            {
                LOA.Services.LoaLog.Warn(ContractService.SystemName, $"No quest for {contract.Id}: the giver {contract.GiverId} or the quest log is missing");
                return;
            }

            var due = CampaignTime.Days((float)contract.DueDay);
            var quest = new LoaContractQuest(contract.Id, giver, ContractTexts.Title(template, contract), due);
            ITrackableCampaignObject? tracked = template?.Target == ContractTarget.Lord
                ? (ITrackableCampaignObject?)CampaignContracts.FindHero(contract.TargetId)
                : CampaignContracts.FindSettlement(contract.TargetId);
            quest.Begin(ContractTexts.Description(template, contract), ContractTexts.Task(contract, template), ContractTexts.ProgressName(template),
                contract.Parties, tracked);
            quest.SetProgress(contract.Defeated);
        }

        public string Title(ActiveContract contract) =>
            ContractTexts.Title(LoaServices.Contracts.Template(contract.TemplateId), contract).ToString();

        public void Progress(ActiveContract contract)
        {
            var quest = Find(contract.Id);
            quest?.SetProgress(contract.Defeated);
        }

        public void Sighted(ActiveContract contract, string settlementId, MapDirection? direction)
        {
            var text = direction == null
                ? new TextObject("{=loa_contract_quest_sighted}Scouts report your quarry was last seen near {SETTLEMENT}.")
                : new TextObject("{=loa_contract_quest_sighted_dir}Scouts report your quarry was last seen {DIRECTION} of {SETTLEMENT}.")
                    .SetTextVariable("DIRECTION", ContractTexts.DirectionName(direction.Value));
            Find(contract.Id)?.AddLog(text.SetTextVariable("SETTLEMENT", ContractTexts.SettlementName(settlementId)));
        }

        public void Close(ActiveContract contract, ContractOutcome outcome)
        {
            var quest = Find(contract.Id);
            if (quest == null)
            {
                return;
            }

            quest.SetProgress(contract.Defeated);
            switch (outcome)
            {
                case ContractOutcome.Succeeded:
                    quest.AddLog(new TextObject("{=loa_contract_quest_done}You did the job, and you are paid."));
                    quest.CompleteQuestWithSuccess();
                    break;
                case ContractOutcome.Failed:
                    quest.CompleteQuestWithFail(new TextObject("{=loa_contract_quest_failed}You failed the contract."));
                    break;
                default:
                    quest.CompleteQuestWithCancel(new TextObject("{=loa_contract_quest_cancelled}The contract was cancelled."));
                    break;
            }
        }

        public IReadOnlyList<string> OpenIds() => Quests().Select(q => q.ContractId).ToList();

        public void CloseOrphan(string contractId)
        {
            Find(contractId)?.CompleteQuestWithCancel(new TextObject("{=loa_contract_quest_cancelled}The contract was cancelled."));
        }

        /// <summary>The contract's open quest, unless the game is already ending it.</summary>
        private static LoaContractQuest? Find(string contractId) => Quests().FirstOrDefault(q => q.ContractId == contractId && !q.Ending);

        private static IEnumerable<LoaContractQuest> Quests() =>
            Campaign.Current?.QuestManager?.Quests?.OfType<LoaContractQuest>().Where(q => q.IsOngoing) ?? Enumerable.Empty<LoaContractQuest>();
    }
}
