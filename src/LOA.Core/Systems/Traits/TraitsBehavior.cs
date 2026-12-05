using System;
using System.Collections.Generic;
using LOA.Services;
using LOA.Systems.Contracts;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Party;

namespace LOA.Systems.Traits
{
    /// <summary>
    /// Trait bonuses in game (C23). Puts the bonuses for the player's trait levels into the modifier service when a
    /// session starts (after ModifierBehavior has restored the saved modifiers, so it is registered after it), when a
    /// trait level changes, and once a day, which also picks up loa.reload and the MCM switch.
    /// Leveled trait XP and contract counters are saved by hero. Checked in refs/1.5.7: CampaignEvents.cs
    /// (OnSessionLaunchedEvent, DailyTickEvent, PlayerTraitChangedEvent as IMbEvent&lt;TraitObject, int&gt;).
    /// Nothing here throws into the game.
    /// </summary>
    internal sealed class TraitsBehavior : CampaignBehaviorBase
    {
        public const string SystemName = "Traits";
        private const string SaveKey = "loa_leveled_traits";

        private bool _loggedFailure;
        private List<string>? _saved = new List<string>();
        private ContractState? _contracts;

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, Refresh);
            CampaignEvents.PlayerTraitChangedEvent.AddNonSerializedListener(this, OnPlayerTraitChanged);
            CampaignEvents.OnPlayerCharacterChangedEvent.AddNonSerializedListener(this, OnPlayerChanged);
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                if (dataStore.IsSaving)
                {
                    _saved = LoaServices.LeveledTraitState.Save();
                }

                dataStore.SyncData(SaveKey, ref _saved);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to save or load leveled traits", ex);
            }
        }

        /// <summary>
        /// Puts the trait bonuses in when trait bonuses are on, or takes them out when off. Returns the number of
        /// modifiers in effect, or -1 when LOA isn't ready. Also called by the console commands.
        /// </summary>
        public static int Reapply()
        {
            var service = LoaServices.TraitBonusesOrNull;
            if (service == null)
            {
                return -1;
            }

            var leveledCount = LoaServices.LeveledTraitsOrNull?.Apply() ?? 0;
            if (!LoaServices.Settings.TraitBonusesEnabled)
            {
                service.Clear();
                return 0;
            }

            return service.Apply() + leveledCount;
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            var skipped = LoaServices.LeveledTraitState.Load(_saved);
            if (skipped > 0)
            {
                LoaLog.Warn(SystemName, $"Skipped {skipped} damaged leveled trait line(s) in the save");
            }

            if (_contracts != null)
            {
                _contracts.Ended -= OnContractEnded;
            }

            _contracts = LoaServices.ContractState;
            _contracts.Ended += OnContractEnded;
            Refresh();
        }

        private void OnContractEnded(ContractEnd end)
        {
            if (end.Outcome == ContractOutcome.Succeeded && LoaServices.Content?.Contracts.Find(end.Contract.TemplateId) is { } template)
            {
                LoaServices.LeveledTraitsOrNull?.RecordContract(template.Type);
            }
        }

        private void OnPlayerChanged(Hero previous, Hero current, MobileParty party, bool partyChanged) => Refresh();
        private void OnPlayerTraitChanged(TraitObject trait, int previousLevel) => Refresh();

        private void Refresh()
        {
            try
            {
                Reapply();
            }
            catch (Exception ex)
            {
                if (!_loggedFailure)
                {
                    _loggedFailure = true;
                    LoaLog.Error(SystemName, "Failed to apply trait bonuses", ex);
                }
            }
        }
    }
}
