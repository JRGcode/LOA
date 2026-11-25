using System;
using LOA.Services;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;
using TaleWorlds.SaveSystem;

namespace LOA.Systems.Contracts
{
    /// <summary>
    /// A contract in the quest log (C07). It holds no rules: ContractService decides, and this only shows the
    /// contract and tells the service when the game ends the quest itself (it timed out, or the giver died).
    /// It is a "special" quest so QuestManager keeps it after a load: in 1.5.7 QuestManager.OnGameLoaded cancels
    /// any quest with no issue behind it unless IsSpecialQuest. Follows refs/1.5.7 QuestBase.cs and
    /// GangLeaderNeedsWeaponsIssueQuestBehavior.cs. Save id 4 in State/SaveIds.md.
    /// </summary>
    internal sealed class LoaContractQuest : QuestBase
    {
        public const string QuestType = "LoaContract";

        [SaveableField(1)]
        private string _contractId;

        [SaveableField(2)]
        private TextObject _title;

        [SaveableField(3)]
        private JournalLog? _progressLog;

        public LoaContractQuest(string contractId, Hero giver, TextObject title, CampaignTime due)
            : base(contractId, giver, due, 0)
        {
            _contractId = contractId;
            _title = title;
            InitializeQuestOnCreation();
        }

        public string ContractId => _contractId;

        /// <summary>True while the game is ending the quest, so the journal mustn't end it a second time.</summary>
        internal bool Ending { get; private set; }

        public override TextObject Title => _title ?? new TextObject("{=loa_contract_quest_title}Contract");

        public override bool IsRemainingTimeHidden => false;

        public override string SpecialQuestType => QuestType;

        /// <summary>Starts the quest and writes its first log lines.</summary>
        internal void Begin(TextObject description, TextObject task, int parties, Settlement? target)
        {
            StartQuest();
            AddLog(description);
            _progressLog = AddDiscreteLog(task, new TextObject("{=loa_contract_quest_task}Parties beaten"), 0, parties);
            if (target != null)
            {
                AddTrackedObject(target);
            }
        }

        internal void SetProgress(int defeated)
        {
            if (_progressLog != null)
            {
                UpdateQuestTaskStage(_progressLog, defeated);
            }
        }

        protected override void SetDialogs()
        {
            // Contracts are taken at the board, so the quest adds no conversations.
        }

        protected override void InitializeQuestOnGameLoad()
        {
            SetDialogs();
        }

        protected override void OnTimedOut()
        {
            Tell(timedOut: true);
        }

        public override void OnCanceled()
        {
            Tell(timedOut: false);
        }

        /// <summary>
        /// The game ended the quest. If LOA ended it, the contract is already gone and the service does nothing.
        /// </summary>
        private void Tell(bool timedOut)
        {
            Ending = true;
            try
            {
                if (LoaServices.IsReady)
                {
                    LoaServices.Contracts.OnQuestEnded(_contractId, timedOut);
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, $"Failed to handle the game ending quest {_contractId}", ex);
            }
        }
    }
}
