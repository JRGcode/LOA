using System;
using System.Collections.Generic;
using LOA.Services;
using LOA.Systems.Contracts;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TaleWorlds.MountAndBlade.View;
using TaleWorlds.ScreenSystem;

namespace LOA.UI.Contracts
{
    /// <summary>What the contract board window needs: the town, its offers, whether taking is allowed, and what taking and closing do.</summary>
    public sealed class ContractBoardRequest
    {
        public ContractBoardRequest(string townName, IReadOnlyList<ContractBoardEntry> entries, bool canTake, string? blockedText, Action<string> take, Action closed)
        {
            TownName = townName;
            Entries = entries;
            CanTake = canTake;
            BlockedText = blockedText;
            Take = take;
            Closed = closed;
        }

        public string TownName { get; }

        public IReadOnlyList<ContractBoardEntry> Entries { get; }

        public bool CanTake { get; }

        /// <summary>Why taking is not allowed, for the Take Contract tooltip, or null when it is.</summary>
        public string? BlockedText { get; }

        /// <summary>Called with the offer's id after the window has closed.</summary>
        public Action<string> Take { get; }

        /// <summary>Called once when the window goes, whether or not a contract was taken.</summary>
        public Action Closed { get; }
    }

    /// <summary>
    /// The contract board window over the town menu (the notes batch after C25). A map view with its own Gauntlet layer,
    /// built as EventScreenView is: MapScreen.AddMapView passes the request to the constructor (refs/1.5.7
    /// SandBox.View/MapScreen.cs and SandBoxViewCreator.cs). Time stops while it is open, and Esc closes it.
    /// </summary>
    public sealed class ContractBoardView : MapView
    {
        private const string MovieName = "LoaContractBoard";

        private readonly ContractBoardRequest? _request;
        private ContractBoardVM? _dataSource;
        private GauntletLayer? _layer;
        private GauntletMovieIdentifier? _movie;
        private CampaignTimeControlMode _previousTimeMode;
        private bool _closing;
        private bool _closedCalled;
        private string? _taken;

        /// <summary>For the new() constraint on AddMapView. Never used: the window always has a request.</summary>
        public ContractBoardView()
        {
        }

        public ContractBoardView(ContractBoardRequest request)
        {
            _request = request;
        }

        /// <summary>Opens the window over the map. False if the map isn't showing or the window failed to build.</summary>
        public static bool TryOpen(ContractBoardRequest request)
        {
            try
            {
                if (!(ScreenManager.TopScreen is MapScreen map) || map.GetMapView<ContractBoardView>() != null)
                {
                    return false;
                }

                var view = map.AddMapView<ContractBoardView>(request) as ContractBoardView;
                return view != null && view._dataSource != null;
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Could not open the contract board window", ex);
                return false;
            }
        }

        protected override void CreateLayout()
        {
            base.CreateLayout();
            try
            {
                if (_request == null)
                {
                    Close();
                    return;
                }

                _dataSource = new ContractBoardVM(_request.TownName, _request.Entries, _request.CanTake, _request.BlockedText, id => _taken = id, Close);
                _layer = new GauntletLayer("LoaContractBoard", 204);
                Layer = _layer;
                _layer.Input.RegisterHotKeyCategory(HotKeyManager.GetCategory("GenericPanelGameKeyCategory"));
                _layer.InputRestrictions.SetInputRestrictions();
                _layer.IsFocusLayer = true;
                ScreenManager.TrySetFocus(_layer);
                _movie = _layer.LoadMovie(MovieName, _dataSource);
                MapScreen.AddLayer(_layer);

                _previousTimeMode = Campaign.Current.TimeControlMode;
                Campaign.Current.TimeControlMode = CampaignTimeControlMode.Stop;
                Campaign.Current.SetTimeControlModeLock(true);
                LoaLog.Info(ContractService.SystemName, $"Opened the contract board window with {_request.Entries.Count} offers");
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "The contract board window failed to build; closing it", ex);
                _dataSource = null;
                Close();
            }
        }

        protected override void OnFrameTick(float dt)
        {
            base.OnFrameTick(dt);
            HandleInput();
        }

        protected override void OnMenuModeTick(float dt)
        {
            base.OnMenuModeTick(dt);
            HandleInput();
        }

        protected override void OnIdleTick(float dt)
        {
            base.OnIdleTick(dt);
            HandleInput();
        }

        protected override bool IsEscaped()
        {
            Close();
            return true;
        }

        protected override bool IsOpeningEscapeMenuOnFocusChangeAllowed() => false;

        protected override void OnFinalize()
        {
            try
            {
                if (_layer != null)
                {
                    if (_movie != null)
                    {
                        _layer.ReleaseMovie(_movie);
                    }

                    _layer.IsFocusLayer = false;
                    ScreenManager.TryLoseFocus(_layer);
                    MapScreen.RemoveLayer(_layer);
                    if (Campaign.Current != null)
                    {
                        Campaign.Current.SetTimeControlModeLock(false);
                        Campaign.Current.TimeControlMode = _previousTimeMode;
                    }
                }

                _dataSource?.OnFinalize();
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "The contract board window failed to close cleanly", ex);
            }

            _movie = null;
            _dataSource = null;
            _layer = null;
            Layer = null;
            Finish();
            base.OnFinalize();
        }

        private void HandleInput()
        {
            try
            {
                if (_layer != null && !_closing && _layer.Input.IsHotKeyReleased("Exit"))
                {
                    UISoundsHelper.PlayUISound("event:/ui/default");
                    Close();
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "The contract board window's input check failed; closing it", ex);
                Close();
            }
        }

        /// <summary>Takes the chosen contract, if any, once the window is gone, then calls the close handler.</summary>
        private void Finish()
        {
            if (_closedCalled || _request == null)
            {
                return;
            }

            _closedCalled = true;
            try
            {
                if (_taken != null)
                {
                    _request.Take(_taken);
                }
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, $"Taking {_taken} from the board window failed", ex);
            }

            try
            {
                _request.Closed();
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "The contract board window's close handler failed", ex);
            }
        }

        private void Close()
        {
            if (_closing)
            {
                return;
            }

            _closing = true;
            try
            {
                MapScreen.RemoveMapView(this);
            }
            catch (Exception ex)
            {
                LoaLog.Error(ContractService.SystemName, "Could not remove the contract board window", ex);
                Finish();
            }
        }
    }
}
