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
using LOA.Systems.Events;
using LOA.Systems.Modifiers;
using LOA.Systems.Prestige;
using LOA.Systems.Provisions;
using LOA.Systems.Recruitment;
using LOA.Systems.Rewards;
using LOA.Systems.Spawning;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.Core;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;

namespace LOA
{
    /// <summary>
    /// LOA's entry point, named in SubModule.xml. It sets up shared services and, in a campaign,
    /// registers each system's behaviour. Systems add their behaviours here as they are built.
    /// </summary>
    public sealed class SubModule : MBSubModuleBase
    {
        public override void OnMissionBehaviorInitialize(Mission mission)
        {
            base.OnMissionBehaviorInitialize(mission);
            if (Campaign.Current != null && LoaServices.IsReady)
            {
                Campaign.Current.GetCampaignBehavior<ContractsBehavior>()?.ConfigureVillaMission(mission);
                LOA.Adapters.StealthEscape.Configure(mission);
                mission.AddMissionBehavior(new LOA.Systems.Traits.TraitMissionBehavior());
            }
        }

        protected override void OnSubModuleLoad()
        {
            base.OnSubModuleLoad();
            LoaLog.Initialize(LoaPaths.LogFile);
            LoaLog.Info("Core", $"Life of Adventure {typeof(SubModule).Assembly.GetName().Version} loaded");
            LoaServices.UseSettings(new McmSettingsSource());

            // Character Creator is a separate, optional module: with it, a custom start's points go on its screen.
            LOA.Integration.Creator.CreatorHookup.TryRegister();

            // C09: the contract map icons are a map view, added when the map screen is pushed. The event fires after
            // the screen is initialised (refs/1.5.7 ScreenManager.PushScreen), so MapScreen.AddMapView can build it.
            TaleWorlds.ScreenSystem.ScreenManager.OnPushScreen += LOA.UI.Contracts.ContractMapIconsView.AttachTo;
            TaleWorlds.ScreenSystem.ScreenManager.OnPushScreen += LOA.UI.Artifacts.CommissionTrackerView.AttachTo;
            TaleWorlds.ScreenSystem.ScreenManager.OnPushScreen += LOA.UI.Activities.ActivityMapView.AttachTo;
            TaleWorlds.ScreenSystem.ScreenManager.OnPushScreen += LOA.UI.Activities.ActivitySiteVisualManager.AttachTo;
            TaleWorlds.ScreenSystem.ScreenManager.OnPushScreen += LOA.UI.Activities.ActivityScreenView.AttachTo;
            TaleWorlds.ScreenSystem.ScreenManager.OnPushScreen += LOA.Integration.CampMapButton.AttachTo;
            LOA.Adapters.MapBarButtons.CheckAtStartup();

            // C19: LOA's own new-game button, next to vanilla's SandBox (order 3, refs/1.5.7 SandBoxViewSubModule),
            // disabled when vanilla's is and hidden when starts are switched off.
            Module.CurrentModule.AddInitialStateOption(new InitialStateOption(
                "LOANewGame",
                new TextObject("{=loa_start_menu}Life of Adventure"),
                4,
                LOA.UI.Starts.StartScreenLayer.Open,
                () => Module.CurrentModule.IsOnlyCoreContentEnabled
                    ? (true, new TextObject("{=loa_start_menu_disabled}Disabled during installation."))
                    : (false, null),
                new TextObject("{=loa_start_menu_hint}Begin a new game as a featured character, a random adventurer or one you make."),
                () => !LoaServices.Settings.StartsEnabled));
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

                // Load the camp screen's art during the loading screen, not on the first open.
                LOA.UI.Camp.LoaArtCache.PreloadAll();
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
                LoaServices.UseEvents(new CampaignHeroes(), new CampaignPlayerParty());
                LoaServices.UseIntrigue(new CampaignIntrigue(), LOA.Systems.Intrigue.IntrigueBehavior.Notify);
                LoaServices.UseRealm(new CampaignRealm(), LOA.Systems.Landing.LandingBehavior.Notify);
                LoaServices.UseHeirs(new CampaignHeirs(), LOA.Systems.Succession.SuccessionBehavior.Notify);
                LoaServices.UseRestoration(new CampaignRestoration(), LOA.Systems.Landing.LandingBehavior.Notify);
                LoaServices.UseNpcAdventurers(new CampaignNpcAdventurers(LoaServices.Random), LOA.Systems.NpcAdventurers.NpcAdventurerBehavior.Notify,
                    LOA.Systems.NpcAdventurers.NpcAdventurerBehavior.OfferName);
                LoaServices.UseActivities(new CampaignActivities(new CampaignParties()), new CampaignActivityEvents(),
                    LOA.Systems.Activities.ActivitiesBehavior.Notify, LOA.UI.Activities.ActivityMapView.RequestPlanning);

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
            EventsBehavior.Tick(dt);
            LOA.Integration.PlayerAttacks.Tick(dt);
            LOA.Systems.Intrigue.IntrigueBehavior.Tick(dt);
            LOA.Systems.Starts.StartsBehavior.Tick(dt);
        }

        private static void RegisterModels(CampaignGameStarter starter)
        {
            // AddModel hands each model the one registered before it as BaseModel, so LOA wraps
            // whatever vanilla or an overhaul set up (CampaignGameStarter.AddModel in refs/1.5.7).
            starter.AddModel<PartySpeedModel>(new LoaPartySpeedModel());
            // Batch 3: troop damage dealt and taken, in field battles and in simulated ones.
            starter.AddModel<TaleWorlds.MountAndBlade.ComponentInterfaces.AgentApplyDamageModel>(new LoaAgentDamageModel());
            starter.AddModel<CombatSimulationModel>(new LoaCombatSimulationModel());
            // Combat officers: troop hit points and horse speed in field battles.
            starter.AddModel<TaleWorlds.MountAndBlade.AgentStatCalculateModel>(new LoaAgentStatModel());
            starter.AddModel<VolunteerModel>(new LoaVolunteerModel());
            starter.AddModel<PrisonerRecruitmentCalculationModel>(new LoaPrisonerRecruitmentModel());
            starter.AddModel<SettlementAccessModel>(new LoaSettlementAccessModel());
            starter.AddModel<MobilePartyFoodConsumptionModel>(new LoaFoodConsumptionModel());
            starter.AddModel<PartyWageModel>(new LoaPartyWageModel());
            starter.AddModel<RaidModel>(new LoaRaidModel());
            starter.AddModel<SiegeEventModel>(new LoaSiegeEventModel());
            starter.AddModel<TroopSacrificeModel>(new LoaTroopSacrificeModel());
            starter.AddModel<PartyMoraleModel>(new LoaPartyMoraleModel());
            starter.AddModel<PartyHealingModel>(new LoaPartyHealingModel());
            starter.AddModel<MapVisibilityModel>(new LoaMapVisibilityModel());
            starter.AddModel<BattleRewardModel>(new LoaBattleRewardModel());
            starter.AddModel<PartySizeLimitModel>(new LoaPartySizeLimitModel());
            starter.AddModel<PartyTroopUpgradeModel>(new LoaNpcBandUpgradeModel());
            starter.AddModel<RansomValueCalculationModel>(new LoaRansomValueModel());
            starter.AddModel<CombatXpModel>(new LoaCombatXpModel());
            starter.AddModel<CharacterStatsModel>(new LoaCharacterStatsModel());
            starter.AddModel<GenericXpModel>(new LoaGenericXpModel());
            starter.AddModel<PersuasionModel>(new LoaPersuasionModel());
            starter.AddModel<CampaignShipDamageModel>(new LoaCampaignShipDamageModel());
            starter.AddModel<DiplomacyModel>(new LoaDiplomacyModel());
            // Batch 4: mercenary offers wait for 50 contracts or 10,000 Prestige.
            starter.AddModel<ClanTierModel>(new LoaClanTierModel());
            // Batch 6: the named heir heads the game's heir choice.
            starter.AddModel<HeirSelectionCalculationModel>(new LoaHeirSelectionModel());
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

            // After contracts, so the contract state it listens to has loaded.
            starter.AddBehavior(new EventsBehavior());
            starter.AddBehavior(new LOA.Systems.Decisions.DecisionsBehavior());
            starter.AddBehavior(new LOA.Systems.Chains.ChainsBehavior());
            starter.AddBehavior(new LOA.Systems.Intrigue.IntrigueBehavior());
            starter.AddBehavior(new ArtifactsBehavior());
            starter.AddBehavior(new LOA.Systems.Starts.StartsBehavior());

            // After AdventurerBehavior, whose session launch loads the flag that landing settles.
            starter.AddBehavior(new LOA.Systems.Landing.LandingBehavior());
            starter.AddBehavior(new LOA.Systems.Succession.SuccessionBehavior());

            // After ModifierBehavior, whose session launch restores the saved modifiers and clears the rest, so the
            // trait bonuses (never saved) go back in after it.
            starter.AddBehavior(new LOA.Systems.Traits.TraitsBehavior());

            // After ContractsBehavior, whose session launch loads the board companies take offers from.
            starter.AddBehavior(new LOA.Systems.NpcAdventurers.NpcAdventurerBehavior());

            // After EventsBehavior, which shows the hunt's events, and CampBehavior, whose kennels and huntsman it reads.
            starter.AddBehavior(new LOA.Systems.Activities.ActivitiesBehavior());
        }
    }
}
