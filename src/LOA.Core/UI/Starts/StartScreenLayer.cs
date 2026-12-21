using System;
using LOA.Integration.Content;
using LOA.Services;
using LOA.Systems.Starts;
using SandBox;
#if !GAME_1_4
using SandBox.AdvancedStartOptions;
#endif
using TaleWorlds.CampaignSystem;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.GauntletUI;
using TaleWorlds.ScreenSystem;

namespace LOA.UI.Starts
{
    /// <summary>
    /// The start screen as a layer over the main menu (C19), built as vanilla's starting options screen is
    /// (refs/1.5.7 SandBox.GauntletUI/GauntletCampaignStartingOptionsView: a GlobalLayer with its own GauntletLayer at
    /// order 11, focus taken each tick, the GenericPanelGameKeyCategory hot keys, and closing when the initial screen
    /// is no longer on top). Begin queues the start and then starts the game as vanilla's SandBox button does
    /// (SandBoxViewSubModule.StartGame), but without vanilla's Default/Advanced starting options screen: the game
    /// starts with those options' defaults (AdvancedStartOptions.GetChangedOptions of a fresh set).
    /// </summary>
    public sealed class StartScreenLayer : GlobalLayer
    {
        private const string SystemName = StartService.SystemName;
        private const string MovieName = "LoaStartScreen";

        private StartScreenVM? _dataSource;
        private bool _closed;

        private StartScreenLayer(StartService service)
        {
            _dataSource = new StartScreenVM(service, Begin, Close);
            var layer = new GauntletLayer("LoaStartScreen", 11);
            layer.LoadMovie(MovieName, _dataSource);
            Layer = layer;
            Layer.IsFocusLayer = true;
            Layer.InputRestrictions.SetInputRestrictions();
            layer.Input.RegisterHotKeyCategory(HotKeyManager.GetCategory("GenericPanelGameKeyCategory"));
        }

        /// <summary>The main-menu button's action: loads LOA's content and opens the screen.</summary>
        public static void Open()
        {
            try
            {
                var content = ContentStartup.Reload(checkTroops: false);
                ScreenManager.AddGlobalLayer(new StartScreenLayer(new StartService(content, LoaServices.TroopCulture, LoaServices.SkillExists)), isFocusable: true);
            }
            catch (Exception ex)
            {
                LoaLog.Error(SystemName, "Could not open the start screen", ex);
                InformationManager.DisplayMessage(new InformationMessage(
                    new TextObject("{=loa_start_screen_failed}Life of Adventure could not open its start screen. See LOA.log.").ToString()));
            }
        }

        protected override void OnTick(float dt)
        {
            base.OnTick(dt);
            if (_dataSource == null || _closed)
            {
                return;
            }

            if (!(ScreenManager.TopScreen is GauntletInitialScreen))
            {
                Close();
                return;
            }

            ScreenManager.TrySetFocus(Layer);
            if (Layer.Input.IsHotKeyReleased("Confirm"))
            {
                _dataSource.ExecuteBegin();
            }
            else if (Layer.Input.IsHotKeyReleased("Exit"))
            {
                Close();
            }
        }

        private void Begin(PendingStart start)
        {
            try
            {
                LoaServices.QueueStart(start);
                LoaLog.Info(SystemName, $"Start {start.Template.Id} chosen on the main menu");
                Close();

                // Vanilla's Default/Advanced starting options are skipped: the game starts with their defaults.
#if GAME_1_4
                MBGameManager.StartNewGame(new SandBoxGameManager(() => new Campaign(CampaignGameMode.Campaign)));
#else
                var options = AdvancedStartOptionsManager.CreateCampaignStartOptions();
                MBGameManager.StartNewGame(new SandBoxGameManager(() => new Campaign(CampaignGameMode.Campaign, options.GetChangedOptions())));
#endif
            }
            catch (Exception ex)
            {
                LoaServices.QueueStart(null);
                LoaLog.Error(SystemName, $"Could not begin start {start.Template.Id}", ex);
            }
        }

        private void Close()
        {
            if (_closed)
            {
                return;
            }

            _closed = true;
            ScreenManager.RemoveGlobalLayer(this);
            _dataSource?.OnFinalize();
            _dataSource = null;
        }
    }
}
