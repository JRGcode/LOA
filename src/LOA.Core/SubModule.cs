using System;
using LOA.Adapters;
using LOA.Integration;
using LOA.Integration.Content;
using LOA.Integration.Models;
using LOA.Integration.Settings;
using LOA.Services;
using LOA.Systems.Adventurer;
using LOA.Systems.Artifacts;
using LOA.Systems.Bands;
using LOA.Systems.Camp;
using LOA.Systems.Contracts;
using LOA.Systems.Modifiers;
using LOA.Systems.Paths;
using LOA.Systems.Prestige;
using LOA.Systems.Provisions;
using LOA.Systems.Recruitment;
using LOA.Systems.Rewards;
using LOA.Systems.Spawning;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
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
            LoaServices.UseSettings(new McmSettingsSource());

            // C09: the contract map icons are a map view, added when the map screen is pushed. The event fires after
            // the screen is initialised (refs/1.5.7 ScreenManager.PushScreen), so MapScreen.AddMapView can build it.
            TaleWorlds.ScreenSystem.ScreenManager.OnPushScreen += LOA.UI.Contracts.ContractMapIconsView.AttachTo;
        }

        public override void OnGameInitializationFinished(Game game)
        {
            base.OnGameInitializationFinished(game);

            // Patches go in once a game exists, not at module load. Patching runs the patched class's static
            // constructor, and CampaignUIHelper's calls GameTexts.FindText, which is null until Game.Initialize
            // (refs/1.5.7: Game.Initialize, GameTexts.Initialize). Patching at load broke that class for the
            // whole session and crashed character creation.
            LOA.Integration.Patches.LoaPatches.Apply();

            // The campaign makes its GameStateManager after OnGameStart (Campaign.OnInitialize calls
            // CreateGameManager after GameManager.OnGameStart, refs/1.5.7), so the party screen listener goes in here.
            if (game.GameType is Campaign && LoaServices.IsReady)
            {
                PartyScreenGuard.Register(game);
            }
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
                LoaServices.Initialize(new MBRandomAdapter(), new CampaignClock());
                LoaServices.UseWorld(new CampaignWorld());
                LoaServices.UsePartyHeroes(new CampaignPartyHeroes());
                LoaServices.UseTroops(new CampaignTroops());
                LoaServices.UseParties(new CampaignParties());
                LoaServices.UseContracts(new CampaignContracts(), new ContractJournal());
                LoaServices.UseSettlements(new CampaignSettlements());
                LoaServices.UseRewards(new CampaignRewards());
                LoaServices.UseArtifacts(new CampaignArtifacts(), new GameArtifactNamer());
                LoaServices.UsePaths(new CampaignPaths());

                // Band troop ids are checked at session launch (BandsBehavior), once the game has loaded its troops.
                ContentStartup.Reload(checkTroops: false);
                RegisterModels(starter);
                RegisterBehaviors(starter);
                LoaLog.Info("Core", "LOA started for this campaign");
                LoaLog.Info("Recruitment", $"Recruitment lockdown: {RecruitmentLockdown.Describe(LoaServices.Settings)}");
            }
            catch (Exception ex)
            {
                // LOA never throws into the game loop: log it and leave LOA switched off.
                LoaLog.Error("Core", "Failed to start LOA for this campaign", ex);
            }
        }

        protected override void OnApplicationTick(float dt)
        {
            base.OnApplicationTick(dt);
            CampHotkey.Tick();
            PurposePrompt.Tick(dt);
        }

        private static void RegisterModels(CampaignGameStarter starter)
        {
            // AddModel hands each model the one registered before it as BaseModel, so LOA wraps
            // whatever vanilla or an overhaul set up (CampaignGameStarter.AddModel in refs/1.5.7).
            starter.AddModel<PartySpeedModel>(new LoaPartySpeedModel());
            starter.AddModel<VolunteerModel>(new LoaVolunteerModel());
            starter.AddModel<PrisonerRecruitmentCalculationModel>(new LoaPrisonerRecruitmentModel());
            starter.AddModel<SettlementAccessModel>(new LoaSettlementAccessModel());
            starter.AddModel<MobilePartyFoodConsumptionModel>(new LoaFoodConsumptionModel());
            starter.AddModel<PartyWageModel>(new LoaPartyWageModel());
            starter.AddModel<PartyMoraleModel>(new LoaPartyMoraleModel());
            starter.AddModel<PartyHealingModel>(new LoaPartyHealingModel());
            starter.AddModel<MapVisibilityModel>(new LoaMapVisibilityModel());
            starter.AddModel<BattleRewardModel>(new LoaBattleRewardModel());
            starter.AddModel<PartySizeLimitModel>(new LoaPartySizeLimitModel());
            starter.AddModel<RansomValueCalculationModel>(new LoaRansomValueModel());
            starter.AddModel<CombatXpModel>(new LoaCombatXpModel());
        }

        private static void RegisterBehaviors(CampaignGameStarter starter)
        {
            // Each system adds its CampaignBehaviorBase here. The recruitment lockdown has no saved state,
            // so it is models only; it reads adventurer state through LoaServices.
            starter.AddBehavior(new AdventurerBehavior());
            starter.AddBehavior(new ModifierBehavior());
            starter.AddBehavior(new BandsBehavior());
            starter.AddBehavior(new ProvisionsBehavior());
            starter.AddBehavior(new CampBehavior());
            starter.AddBehavior(new SpawnBehavior());

            // After the spawner, so its parties are loaded before contracts look for theirs.
            starter.AddBehavior(new PrestigeBehavior());
            starter.AddBehavior(new ContractsBehavior());
            starter.AddBehavior(new RewardsBehavior());
            starter.AddBehavior(new ArtifactsBehavior());
            starter.AddBehavior(new PathsBehavior());
        }
    }
}
