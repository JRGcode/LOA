using System;
using System.Collections.Generic;
using CharacterCreator.Creation;
using SandBox.GauntletUI.BannerEditor;
using SandBox.View.CharacterCreation;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterCreationContent;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.GauntletUI.BodyGenerator;
using TaleWorlds.MountAndBlade.ViewModelCollection.EscapeMenu;
using TaleWorlds.ScreenSystem;
using TaleWorlds.TwoDimension;

namespace CharacterCreator.UI
{
    /// <summary>
    /// Draws the creator's stage. The main screen is one Gauntlet layer; Appearance and Banner swap it for vanilla's
    /// face editor or banner editor, and their Done or Cancel swaps it back. Checked against refs/1.5.7:
    /// CharacterCreationScreen (finds this view by its attribute, makes it with these ten arguments, re-reads
    /// GetLayers when the refresh action runs, ticks it each frame), CharacterCreationStageViewBase,
    /// CharacterCreationCultureStageView (the layer, hotkeys, sprites and escape menu), CharacterCreationFaceGeneratorView
    /// and BodyGeneratorView (Done and Cancel run their action before the editor tidies up, so it is closed on the
    /// next tick), CharacterCreationBannerEditorView and BannerEditorView (it edits the banner it is given in place;
    /// closing is OnDeactivate then OnFinalize).
    /// </summary>
    [CharacterCreationStageView(typeof(CreatorStage))]
    public sealed class CreatorStageView : CharacterCreationStageViewBase
    {
        private enum Mode
        {
            Main,
            Face,
            Banner,
        }

        private enum Closing
        {
            None,
            Done,
            Cancel,
        }

        private readonly CharacterCreationManager _manager;
        private readonly TextObject _doneText;
        private readonly TextObject _cancelText;
        private readonly CreatorSession? _session;
        private readonly SpriteCategory? _creationSprites;
        private GauntletLayer? _layer;
        private CreatorVM? _dataSource;
        private BodyGeneratorView? _face;
        private BannerEditorView? _banner;
        private string? _bannerBefore;
        private bool _faceWasFemale;

        /// <summary>
        /// The face editor builds its first model in its constructor, before its scene is ready, and that model can
        /// stay hidden. Changing the sex rebuilds it and it shows, so the editor is asked to rebuild once its scene
        /// is ready (BodyGeneratorView.ReadyToRender, IFaceGeneratorHandler.RefreshCharacterEntity in refs/1.5.7).
        /// </summary>
        private bool _faceNeedsRebuild;
        private Mode _mode = Mode.Main;
        private Closing _closing = Closing.None;
        private EscapeMenuVM? _escapeMenu;
        private GauntletMovieIdentifier? _escapeMovie;
        private bool _finalized;

        public CreatorStageView(CharacterCreationManager characterCreationManager, ControlCharacterCreationStage affirmativeAction, TextObject affirmativeActionText, ControlCharacterCreationStage negativeAction, TextObject negativeActionText, ControlCharacterCreationStage onRefresh, ControlCharacterCreationStageReturnInt getCurrentStageIndexAction, ControlCharacterCreationStageReturnInt getTotalStageCountAction, ControlCharacterCreationStageReturnInt getFurthestIndexAction, ControlCharacterCreationStageWithInt goToIndexAction)
            : base(affirmativeAction, negativeAction, onRefresh, getCurrentStageIndexAction, getTotalStageCountAction, getFurthestIndexAction, goToIndexAction)
        {
            _manager = characterCreationManager;
            _doneText = new TextObject("{=cc_done}Done");
            _cancelText = new TextObject("{=cc_cancel}Cancel");
            _session = CreatorSession.Current;
            try
            {
                _creationSprites = UIResourceManager.LoadSpriteCategory("ui_charactercreation");
                UIResourceManager.LoadSpriteCategory("ui_bannericons");
                if (_session == null)
                {
                    CreatorLog.Error("The creator's stage opened with no hero being made", null);
                    BuildMainLayer();
                    return;
                }

                _dataSource = new CreatorVM(_session, OpenFace, OpenBanner, PreviousStage, NextStage);
                BuildMainLayer();
            }
            catch (Exception ex)
            {
                CreatorLog.Error("Could not open the creator's screen", ex);
            }
        }

        /// <summary>
        /// Makes the main screen's layer. ScreenBase.RemoveLayer finalizes the layer it removes, and the screen removes
        /// every shown layer on each refresh, so a layer can't come back after an editor: a new one is made each time.
        /// </summary>
        private void BuildMainLayer()
        {
            _layer = new GauntletLayer("CharacterCreator", 1, shouldClear: true) { IsFocusLayer = true };
            _layer.InputRestrictions.SetInputRestrictions();
            _layer.Input.RegisterHotKeyCategory(HotKeyManager.GetCategory("GenericPanelGameKeyCategory"));
            if (_dataSource != null)
            {
                _layer.LoadMovie("CharacterCreatorScreen", _dataSource);
            }

            ScreenManager.TrySetFocus(_layer);
        }

        public override IEnumerable<ScreenLayer> GetLayers()
        {
            switch (_mode)
            {
                case Mode.Face when _face != null:
                    return new List<ScreenLayer> { _face.SceneLayer, _face.GauntletLayer };
                case Mode.Banner when _banner != null:
                    return new List<ScreenLayer> { _banner.SceneLayer, _banner.GauntletLayer };
                default:
                    return _layer == null ? new List<ScreenLayer>() : new List<ScreenLayer> { _layer };
            }
        }

        /// <summary>Begin: the hero is finished and the game moves on to the end of creation.</summary>
        public override void NextStage()
        {
            if (_session == null)
            {
                _affirmativeAction();
                return;
            }

            if (_session.BlockReason() != null)
            {
                return;
            }

            try
            {
                _session.Finish();
            }
            catch (Exception ex)
            {
                CreatorLog.Error("Could not finish the hero", ex);
            }

            _affirmativeAction();
        }

        /// <summary>Back: the creator is the first stage, so this leaves for the main menu, as the culture stage does.</summary>
        public override void PreviousStage()
        {
            try
            {
                _session?.Cancel();
            }
            catch (Exception ex)
            {
                CreatorLog.Error("Could not cancel the panels", ex);
            }

            TaleWorlds.Core.Game.Current.GameStateManager.PopState();
        }

        public override int GetVirtualStageCount() => 1;

        public override void Tick(float dt)
        {
            if (_finalized)
            {
                return;
            }

            try
            {
                if (_closing != Closing.None)
                {
                    CloseEditor();
                    return;
                }

                switch (_mode)
                {
                    case Mode.Face:
                        _face?.OnTick(dt);
                        if (_faceNeedsRebuild && _face != null && _face.ReadyToRender())
                        {
                            _faceNeedsRebuild = false;
                            ((IFaceGeneratorHandler)_face).RefreshCharacterEntity();
                        }

                        break;
                    case Mode.Banner:
                        _banner?.OnTick(dt);
                        if (_closing == Closing.None && _banner != null)
                        {
                            HandleEscapeMenu(this, _banner.SceneLayer);
                        }

                        break;
                    default:
                        if (_layer != null)
                        {
                            _dataSource?.Tick();

                            // Escape closes the town picker or the trait blade before it opens the escape menu.
                            if (_dataSource != null && _dataSource.HasOverlay && _layer.Input.IsHotKeyReleased("ToggleEscapeMenu"))
                            {
                                _dataSource.CloseOverlay();
                            }
                            else
                            {
                                HandleEscapeMenu(this, _layer);
                            }

                            // Enter in a name or search box is typing, not Begin (GauntletSaveLoadScreen guards it the same way).
                            if (_dataSource != null && _escapeMovie == null && !_dataSource.IsTownPickerOpen
                                && !_layer.IsFocusedOnInput() && _layer.Input.IsHotKeyReleased("Confirm"))
                            {
                                _dataSource.ExecuteBegin();
                            }
                        }

                        break;
                }
            }
            catch (Exception ex)
            {
                CreatorLog.Error("The creator's screen failed to tick", ex);
            }
        }

        public override void LoadEscapeMenuMovie()
        {
            var layer = EditorLayer();
            if (layer == null)
            {
                return;
            }

            _escapeMenu = new EscapeMenuVM(GetEscapeMenuItems(this));
            _escapeMovie = layer.LoadMovie("EscapeMenu", _escapeMenu);
        }

        public override void ReleaseEscapeMenuMovie()
        {
            var layer = EditorLayer();
            if (layer != null && _escapeMovie != null)
            {
                layer.ReleaseMovie(_escapeMovie);
            }

            _escapeMenu = null;
            _escapeMovie = null;
        }

        protected override void OnFinalize()
        {
            if (_finalized)
            {
                return;
            }

            _finalized = true;
            try
            {
                FinalizeFace();
                FinalizeBanner();
                _dataSource?.OnFinalize();
                _dataSource = null;
                _layer = null;
                _creationSprites?.Unload();
            }
            catch (Exception ex)
            {
                CreatorLog.Error("Could not close the creator's screen", ex);
            }

            base.OnFinalize();
        }

        private GauntletLayer? EditorLayer()
        {
            switch (_mode)
            {
                case Mode.Face: return _face?.GauntletLayer;
                case Mode.Banner: return _banner?.GauntletLayer;
                default: return _layer;
            }
        }

        private void OpenFace()
        {
            if (_mode != Mode.Main)
            {
                return;
            }

            var player = CharacterObject.PlayerCharacter;
            _faceWasFemale = player.IsFemale;
            var shown = TaleWorlds.Core.Game.Current.ObjectManager.GetObject<MBEquipmentRoster>("player_char_creation_show_" + player.Culture?.StringId)?.DefaultEquipment;

            // The stage delegates are what let the editor change the hero's sex; going to another stage is not offered.
            _face = new BodyGeneratorView(OnFaceDone, _doneText, OnFaceCancel, _cancelText, player, false, null, shown,
                () => 0, () => 1, () => 0, _ => { }, _manager.FaceGenHistory);
            _faceNeedsRebuild = true;
            SwitchTo(Mode.Face);
        }

        private void OpenBanner()
        {
            if (_mode != Mode.Main || Clan.PlayerClan?.Banner == null)
            {
                return;
            }

            _bannerBefore = Clan.PlayerClan.Banner.Serialize();
            _banner = new BannerEditorView(CharacterObject.PlayerCharacter, Clan.PlayerClan.Banner, OnBannerDone, _doneText, OnBannerCancel, _cancelText);
            SwitchTo(Mode.Banner);
        }

        private void OnFaceDone() => _closing = Closing.Done;

        private void OnFaceCancel() => _closing = Closing.Cancel;

        private void OnBannerDone() => _closing = Closing.Done;

        private void OnBannerCancel() => _closing = Closing.Cancel;

        private void CloseEditor()
        {
            var closing = _closing;
            _closing = Closing.None;
            if (_escapeMovie != null)
            {
                ReleaseEscapeMenuMovie();
            }

            if (_mode == Mode.Face)
            {
                FinalizeFace();
                if (closing == Closing.Done)
                {
                    _session?.AfterFaceEditor(_faceWasFemale);
                }
            }
            else if (_mode == Mode.Banner)
            {
                var banner = _banner?.Banner;
                FinalizeBanner();
                if (closing == Closing.Done && banner != null)
                {
                    _session?.ApplyBanner(banner);
                }
                else if (_bannerBefore != null)
                {
                    Clan.PlayerClan?.Banner?.Deserialize(_bannerBefore);
                }

                _bannerBefore = null;
            }

            SwitchTo(Mode.Main);
            _dataSource?.Refresh();
        }

        private void SwitchTo(Mode mode)
        {
            _mode = mode;
            if (mode == Mode.Main && (_layer == null || _layer.IsFinalized))
            {
                BuildMainLayer();
            }

            _refreshAction();
            if (mode == Mode.Main && _layer != null)
            {
                _layer.IsFocusLayer = true;
                ScreenManager.TrySetFocus(_layer);
            }
        }

        private void FinalizeFace()
        {
            if (_face == null)
            {
                return;
            }

            var face = _face;
            _face = null;
            face.OnFinalize();
        }

        private void FinalizeBanner()
        {
            if (_banner == null)
            {
                return;
            }

            var banner = _banner;
            _banner = null;
            banner.OnDeactivate();
            banner.OnFinalize();
        }
    }
}
