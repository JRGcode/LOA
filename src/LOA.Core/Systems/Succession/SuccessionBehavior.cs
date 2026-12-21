using System;
using LOA.Services;
using LOA.Services.Scripting;
using LOA.UI.Events;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace LOA.Systems.Succession
{
    /// <summary>
    /// Heirs in game (batch 6). Saves the named heir (loa_named_heir, State/SaveIds.md). As the player dies it brings
    /// the named heir into the player's party: OnBeforeMainCharacterDied runs vanilla's HeirSelectionCampaignBehavior
    /// first (SandBox's behaviours are added before LOA's), which opens the heir choice, and the choice is applied only
    /// when the player confirms it (OnHeirSelectionOver, ApplyHeirSelectionAction). An heir in the player's party keeps
    /// the party, so ChangePlayerCharacterAction leaves the camp's men and bands where they are. Checked against
    /// refs/1.5.7 SandBox/SandBox.CampaignBehaviors/HeirSelectionCampaignBehavior.cs, Actions/ApplyHeirSelectionAction.cs
    /// and Actions/ChangePlayerCharacterAction.cs. Nothing here throws into the game.
    /// </summary>
    internal sealed class SuccessionBehavior : CampaignBehaviorBase
    {
        private const string SystemName = SuccessionService.SystemName;
        private const string HeirKey = "loa_named_heir";

        private string? _saved;

        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, OnSessionLaunched);
            CampaignEvents.OnBeforeMainCharacterDiedEvent.AddNonSerializedListener(this, OnBeforeMainCharacterDied);
            CampaignEvents.OnPlayerCharacterChangedEvent.AddNonSerializedListener(this, OnPlayerCharacterChanged);
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                if (dataStore.IsSaving)
                {
                    _saved = LoaServices.SuccessionState.Save();
                }

                dataStore.SyncData(HeirKey, ref _saved);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to save or load the named heir", ex);
            }
        }

        /// <summary>Shows a succession message in the message log.</summary>
        public static void Notify(ScriptLine line)
        {
            try
            {
                var colour = line.IsGood ? Color.FromUint(0xFF8CDBB5) : Color.FromUint(0xFFE07A6A);
                InformationManager.DisplayMessage(new InformationMessage(ScriptLineText.Render(line, null), colour));
            }
            catch (Exception ex)
            {
                LoaLog.Warn(SystemName, $"Could not show {line.Template}: {ex.Message}");
            }
        }

        private void OnSessionLaunched(CampaignGameStarter starter)
        {
            try
            {
                LoaServices.SuccessionState.Load(_saved);
                _saved = null;
                var restored = LOA.Adapters.CampaignHeirs.RepairStrandedCompanions();
                if (restored > 0)
                {
                    LoaLog.Info(SystemName, $"Restored {restored} companion(s) a failed oath had left outside the clan");
                }

                var heir = LoaServices.SuccessionOrNull?.NamedHeir;
                LoaLog.Info(SystemName, heir == null
                    ? $"No heir named{(LoaServices.SuccessionState.NamedHeirId != null ? $" ({LoaServices.SuccessionState.NamedHeirId} can no longer inherit)" : string.Empty)}"
                    : $"Named heir: {heir.Name} ({heir.Id})");
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to load the named heir", ex);
            }
        }

        private static void OnBeforeMainCharacterDied(Hero victim, Hero killer, KillCharacterAction.KillCharacterActionDetail detail, bool showNotification)
        {
            try
            {
                var succession = LoaServices.SuccessionOrNull;
                if (succession == null)
                {
                    return;
                }

                var join = succession.OnPlayerDying(out var message);
                LoaLog.Info(SystemName, $"The player is dying ({detail}): {join}, {message}");
                if (join == HeirJoin.Joined)
                {
                    PartyBase.MainParty?.SetVisualAsDirty();
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to bring the named heir to the camp", ex);
            }
        }

        private static void OnPlayerCharacterChanged(Hero oldPlayer, Hero newPlayer, MobileParty newMainParty, bool isMainPartyChanged)
        {
            try
            {
                var succession = LoaServices.SuccessionOrNull;
                if (succession == null || newPlayer == null)
                {
                    return;
                }

                var wasHeir = succession.OnPlayerChanged(newPlayer.StringId);
                LoaLog.Info(SystemName, $"The player is now {newPlayer.Name} ({newPlayer.StringId}){(wasHeir ? ", the named heir" : string.Empty)}; "
                    + (isMainPartyChanged ? "a different party, so the camp's men stay with the old one" : "the same party and camp"));
                if (!isMainPartyChanged)
                {
                    Notify(new ScriptLine("{=loa_heir_inherits}{HEIR} takes up the company. The camp, the bands and the men are theirs now.", true,
                        ("HEIR", newPlayer.Name?.ToString() ?? newPlayer.StringId)));
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Failed to follow the new player", ex);
            }
        }
    }
}
