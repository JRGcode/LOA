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
    /// character creation, and it skips the sandbox's campaign intro video so the creator opens straight after
    /// loading. Turning the creator off is not loading the module.
    /// </summary>
    public sealed class CreatorSubModule : MBSubModuleBase
    {
        private VideoPlaybackState? _skippedIntro;

        /// <summary>
        /// SandBoxGameManager.OnLoadFinished pushes a VideoPlaybackState for Videos/CampaignIntro and opens character
        /// creation from its finished delegate. Finishing it here is what pressing Escape on the video does
        /// (VideoPlaybackScreen.OnFrameTick), so music resumes and creation opens the vanilla way. No patch needed.
        /// </summary>
        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);
            try
            {
                if (GameStateManager.Current?.ActiveState is VideoPlaybackState video && video != _skippedIntro && IsCampaignIntro(video))
                {
                    _skippedIntro = video;
                    CreatorLog.Info("Skipped the campaign intro video");
                    video.OnVideoFinished();
                }
            }
            catch (Exception ex)
            {
                CreatorLog.Error("Could not skip the campaign intro video", ex);
            }
        }

        private static bool IsCampaignIntro(VideoPlaybackState video) =>
            (video.VideoPath ?? string.Empty).Replace('\\', '/').IndexOf("/Videos/CampaignIntro/", StringComparison.OrdinalIgnoreCase) >= 0;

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
