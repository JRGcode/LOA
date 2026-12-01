using System;
using CharacterCreator.Creation;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterCreationContent;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CharacterCreator
{
    /// <summary>
    /// Character Creator's entry point. In a new campaign it adds one behaviour, which puts the creator's handler on
    /// character creation. Turning the creator off is not loading the module.
    /// </summary>
    public sealed class CreatorSubModule : MBSubModuleBase
    {
        protected override void OnGameStart(TaleWorlds.Core.Game game, IGameStarter gameStarterObject)
        {
            base.OnGameStart(game, gameStarterObject);
            try
            {
                if (game.GameType is Campaign && gameStarterObject is CampaignGameStarter starter)
                {
                    starter.AddBehavior(new CreatorBehavior());
                }
            }
            catch (Exception ex)
            {
                CreatorLog.Error("Could not start", ex);
            }
        }
    }

    /// <summary>Hooks the creator into character creation. Saves nothing.</summary>
    internal sealed class CreatorBehavior : CampaignBehaviorBase
    {
        public override void RegisterEvents()
        {
            CampaignEvents.OnCharacterCreationInitializedEvent.AddNonSerializedListener(this, OnCharacterCreationInitialized);
        }

        public override void SyncData(IDataStore dataStore)
        {
        }

        private void OnCharacterCreationInitialized(CharacterCreationManager manager)
        {
            try
            {
                CreatorHandler.Register(manager);
            }
            catch (Exception ex)
            {
                CreatorLog.Error("Could not join character creation", ex);
            }
        }
    }
}
