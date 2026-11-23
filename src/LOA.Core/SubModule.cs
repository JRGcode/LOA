using System;
using LOA.Adapters;
using LOA.Services;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace LOA
{
    /// <summary>
    /// LOA's entry point, named in SubModule.xml. It sets up shared services and, in a campaign,
    /// registers each system's behaviour. Systems add their behaviours here as they are built.
    /// </summary>
    public sealed class SubModule : MBSubModuleBase
    {
        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();
            LoaLog.Initialize(LoaPaths.LogFile);
            LoaLog.Info("Core", $"Life of Adventure {typeof(SubModule).Assembly.GetName().Version} loaded");
        }

        protected override void OnGameStart(Game game, IGameStarter gameStarterObject)
        {
            base.OnGameStart(game, gameStarterObject);
            if (game.GameType is not Campaign || gameStarterObject is not CampaignGameStarter starter)
            {
                return;
            }

            try
            {
                LoaServices.Initialize(new MBRandomAdapter());
                RegisterBehaviors(starter);
            }
            catch (Exception ex)
            {
                // LOA never throws into the game loop: log it and leave LOA switched off.
                LoaLog.Error("Core", "Failed to start LOA for this campaign", ex);
            }
        }

        private static void RegisterBehaviors(CampaignGameStarter starter)
        {
            // Each system adds its CampaignBehaviorBase here, e.g. starter.AddBehavior(new BandsBehavior());
        }
    }
}
