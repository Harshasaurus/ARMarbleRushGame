using MarbleCraft.AR;
using MarbleCraft.Core;
using MarbleCraft.Data;
using MarbleCraft.Net;
using MarbleCraft.Physics;
using MarbleCraft.Presentation;
using MarbleCraft.Sim;
using MarbleCraft.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace MarbleCraft.App
{
    /// <summary>Composition root wiring Match_Flat zero-alloc Build -> Race -> Result gameplay.</summary>
    public sealed class MatchFlatInstaller : MonoBehaviour
    {
        [SerializeField] private PieceRegistrySO _registry;
        [SerializeField] private MatchConfigSO _matchConfig;
        [SerializeField] private Transform _arenaRoot;
        [SerializeField] private Camera _mainCamera;
        [SerializeField] private UIDocument _uiDocument;
        [SerializeField] private string _mainMenuSceneName = "MainMenu";
        [SerializeField] private bool _isTrackEditorMode;

        private readonly PlacedPieceRecord[] _recordScratch = new PlacedPieceRecord[SimConstants.MaxBoardPieces];
        private readonly Vector3[] _peekSamples = new Vector3[PeekTrajectoryView.MaxDots];

        private IArenaOrigin _origin;
        private ArenaMapper _mapper;
        private PieceViewPool _piecePool;
        private MarbleViewPool _marblePool;
        private GhostPreview _ghost;
        private PeekTrajectoryView _peekView;
        private LocalMatchLink _matchLink;
        private MatchHudPresenter _hud;
        private TrackCodeModalController _codeModal;

        private int _activeLayerY;
        private byte _activeRotStepsY;
        private byte _portalChannel = 1;
        private bool _autoSnapEnabled = true;
        private bool _peekEnabled;
        private bool _eraseMode;
        private bool _dirtyVisualSync = true;
        private bool _isLoadingScene;

        /// <summary>Exposes LocalMatchLink for automated PlayMode verification tests.</summary>
        public LocalMatchLink MatchLink => _matchLink;

        private void OnEnable()
        {
            if (_registry == null || _arenaRoot == null || _mainCamera == null || _uiDocument == null)
            {
                Log.Error("MatchFlat", "MatchFlatInstaller references are incomplete.");
                return;
            }

            ISettingsService settings = new SettingsService();
            _origin = new FixedPoseOrigin();
            _mapper = new ArenaMapper(_arenaRoot, settings.RenderScale);
            _piecePool = new PieceViewPool(_mapper, _arenaRoot);
            _piecePool.Initialize(_registry, prewarmPerPiece: 6);
            _marblePool = new MarbleViewPool(_mapper, _arenaRoot);
            _ghost = new GhostPreview(_mapper, _arenaRoot);

            var peekGo = new GameObject("PeekTrajectoryView");
            peekGo.transform.SetParent(_arenaRoot, false);
            _peekView = peekGo.AddComponent<PeekTrajectoryView>();
            _peekView.Initialize(_mapper);

            _matchLink = new LocalMatchLink(_registry, _matchConfig);
            _matchLink.EventReceived += HandleMatchEvent;
            _matchLink.BuildStateReceived += HandleBuildState;
            _matchLink.SnapshotReceived += HandleRaceSnapshots;

            _hud = new MatchHudPresenter(_uiDocument.rootVisualElement, _registry, _isTrackEditorMode);
            _hud.PieceSelected += HandlePieceSelected;
            _hud.LayerDeltaRequested += HandleLayerDelta;
            _hud.RotateRequested += HandleRotate;
            _hud.SnapToggled += HandleSnapToggle;
            _hud.EraseToggled += HandleEraseToggle;
            _hud.ReadyRequested += HandleReady;
            _hud.ResetRequested += HandleResetMatch;
            _hud.MenuRequested += HandleMenuRequested;
            _hud.UndoRequested += HandleUndo;
            _hud.RedoRequested += HandleRedo;
            _hud.ClearRequested += HandleClearBoard;
            _hud.PeekToggled += HandlePeekToggle;
            _hud.BudgetToggled += HandleBudgetToggle;
            _hud.ChannelCycled += HandleChannelCycle;
            _hud.CodeModalRequested += HandleOpenCodeModal;
            _hud.PuzzlesRequested += HandleOpenPuzzlesModal;
            _hud.CopyCodeRequested += HandleCopyCodeToClipboard;
            _hud.ExportQrRequested += HandleOpenCodeModal;

            _codeModal = new TrackCodeModalController(
                _uiDocument.rootVisualElement,
                _matchLink.Specs,
                () => _matchLink.ExportTrackData(),
                data => _matchLink.LoadTrackData(data, out _),
                HandleExternalTrackLoaded);

            _matchLink.StartLocalMatch(GameMode.SoloPuzzle, loadStarterRamp: !_isTrackEditorMode);
            if (_isTrackEditorMode)
            {
                _matchLink.SetUnlimitedBudget(true);
                _hud.SetUnlimitedBudget(true);
                _hud.SetKp(0, unlimited: true);
            }

            _hud.SetAutoSnap(_autoSnapEnabled);
            _hud.SetUndoRedoState(false, false);
            _hud.SetPortalChannel(_portalChannel, IsPortalSelected(_hud.SelectedPaletteIndex));
            _dirtyVisualSync = true;
        }

        private void OnDisable()
        {
            if (_hud != null)
            {
                _hud.PieceSelected -= HandlePieceSelected;
                _hud.LayerDeltaRequested -= HandleLayerDelta;
                _hud.RotateRequested -= HandleRotate;
                _hud.SnapToggled -= HandleSnapToggle;
                _hud.EraseToggled -= HandleEraseToggle;
                _hud.ReadyRequested -= HandleReady;
                _hud.ResetRequested -= HandleResetMatch;
                _hud.MenuRequested -= HandleMenuRequested;
                _hud.UndoRequested -= HandleUndo;
                _hud.RedoRequested -= HandleRedo;
                _hud.ClearRequested -= HandleClearBoard;
                _hud.PeekToggled -= HandlePeekToggle;
                _hud.BudgetToggled -= HandleBudgetToggle;
                _hud.ChannelCycled -= HandleChannelCycle;
                _hud.CodeModalRequested -= HandleOpenCodeModal;
                _hud.PuzzlesRequested -= HandleOpenPuzzlesModal;
                _hud.CopyCodeRequested -= HandleCopyCodeToClipboard;
                _hud.ExportQrRequested -= HandleOpenCodeModal;
                _hud.Dispose();
                _hud = null;
            }

            if (_codeModal != null)
            {
                _codeModal.Dispose();
                _codeModal = null;
            }

            if (_matchLink != null)
            {
                _matchLink.EventReceived -= HandleMatchEvent;
                _matchLink.BuildStateReceived -= HandleBuildState;
                _matchLink.SnapshotReceived -= HandleRaceSnapshots;
                _matchLink.Dispose();
                _matchLink = null;
            }
        }

        private void Update()
        {
            if (_matchLink == null || _hud == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            _matchLink.Tick(dt);

            if (_dirtyVisualSync)
            {
                _dirtyVisualSync = false;
                _piecePool.SyncFromGrid(_matchLink.World, _recordScratch);
                _hud?.SetUndoRedoState(_matchLink.CanUndo, _matchLink.CanRedo);
                if (_peekEnabled)
                {
                    RefreshPeekSamples();
                }
            }

            MatchPhase phase = _matchLink.StateRunner.Phase;
            float timerValue = phase == MatchPhase.RacePhase
                ? _matchLink.PhysicsRunner.ElapsedRaceTimeSec
                : _matchLink.StateRunner.PhaseTimeRemaining;
            _hud.UpdatePhaseAndTimer(phase, timerValue, dt);

            bool isBuild = phase == MatchPhase.BuildPhase || phase == MatchPhase.UpgradeBuildPhase;
            if (!isBuild && _peekEnabled)
            {
                _peekView?.Hide();
            }

            HandleBuildHotkeys(isBuild);
            UpdateBuildPointer(isBuild);
        }

        private void UpdateBuildPointer(bool isBuild)
        {
            if (!isBuild || (_codeModal != null && _codeModal.IsOpen))
            {
                _ghost.SetPose(default, 0, visible: false, GhostState.CyanValidStandalone);
                return;
            }

            if (!TryReadPointer(out Vector2 screenPos, out bool pressedThisFrame))
            {
                return;
            }

            if (IsPointerOverUi(screenPos))
            {
                _ghost.SetPose(default, 0, visible: false, GhostState.CyanValidStandalone);
                return;
            }

            Ray ray = _mainCamera.ScreenPointToRay(screenPos);
            if (!_mapper.TryRaycastLayerPlane(ray, _activeLayerY, out GridCoord cell))
            {
                _ghost.SetPose(default, 0, visible: false, GhostState.CyanValidStandalone);
                return;
            }

            if (_eraseMode)
            {
                bool occupied = _matchLink.World.IsOccupied(cell);
                _ghost.SetPose(cell, _activeRotStepsY, visible: true, occupied ? GhostState.MintValidConnected : GhostState.RedInvalid);
                if (pressedThisFrame)
                {
                    _matchLink.SendRemovePiece((byte)cell.X, (byte)cell.Y, (byte)cell.Z, 1);
                }

                return;
            }

            ushort selected = _hud.SelectedPaletteIndex;
            SocketSnapResult snap = SocketSnapAssist.Evaluate(
                _matchLink.World,
                _matchLink.Validator,
                _matchLink.Specs,
                selected,
                cell,
                _activeRotStepsY,
                1,
                _autoSnapEnabled);

            GhostState ghostState = !snap.IsValid
                ? GhostState.RedInvalid
                : (snap.LowSpeedWarning
                    ? GhostState.AmberLowSpeedWarning
                    : (snap.SnappedToSocket ? GhostState.MintValidConnected : GhostState.CyanValidStandalone));

            _ghost.SetPose(snap.Origin, snap.RotStepsY, visible: true, ghostState);

            if (pressedThisFrame)
            {
                byte flags = IsPortalSelected(selected) ? _portalChannel : (byte)0;
                var cmd = new PlacePieceCommand(
                    selected,
                    (byte)snap.Origin.X,
                    (byte)snap.Origin.Y,
                    (byte)snap.Origin.Z,
                    snap.RotStepsY,
                    1,
                    flags);
                _matchLink.SendPlacePiece(cmd);
                if (snap.IsValid && snap.LowSpeedWarning)
                {
                    _hud.ShowToastMessage("LOW-SPEED LOOP WARNING: ADD BOOSTER!", 2.5f);
                }
            }
        }

        private static bool TryReadPointer(out Vector2 screenPos, out bool pressedThisFrame)
        {
            Touchscreen touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.isPressed)
            {
                screenPos = touch.primaryTouch.position.ReadValue();
                pressedThisFrame = touch.primaryTouch.press.wasPressedThisFrame;
                return true;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                screenPos = mouse.position.ReadValue();
                pressedThisFrame = mouse.leftButton.wasPressedThisFrame;
                return true;
            }

            screenPos = default;
            pressedThisFrame = false;
            return false;
        }

        private bool IsPointerOverUi(Vector2 screenPos)
        {
            if (_uiDocument == null || _uiDocument.rootVisualElement == null || _uiDocument.rootVisualElement.panel == null)
            {
                return false;
            }

            Vector2 panelPos = RuntimePanelUtils.ScreenToPanel(_uiDocument.rootVisualElement.panel, new Vector2(screenPos.x, Screen.height - screenPos.y));
            VisualElement picked = _uiDocument.rootVisualElement.panel.Pick(panelPos);
            return picked != null && picked.pickingMode == PickingMode.Position && !(picked is SafeAreaContainer);
        }

        private void HandleMatchEvent(MatchEvent evt)
        {
            switch (evt.Kind)
            {
                case MatchEventKind.PiecePlaced:
                case MatchEventKind.PieceRemoved:
                case MatchEventKind.PieceRotated:
                case MatchEventKind.BoardSynchronized:
                    _dirtyVisualSync = true;
                    break;
                case MatchEventKind.CommandRejected:
                    _hud?.ShowRejectionToast(evt.Reason);
                    break;
                case MatchEventKind.PhaseChanged:
                    if (evt.Phase == MatchPhase.BuildPhase || evt.Phase == MatchPhase.UpgradeBuildPhase)
                    {
                        _marblePool?.HideAll();
                        _dirtyVisualSync = true;
                    }
                    break;
                case MatchEventKind.MatchCompleted:
                    _hud?.ShowResult(evt.WinnerSlot, evt.IsPhotoFinishDraw, evt.ElapsedTimeSec);
                    break;
            }
        }

        private void HandleBuildState(BuildStateSync sync)
        {
            _hud?.SetKp(sync.KpPlayerA, _matchLink != null && _matchLink.UnlimitedBudget);
            _hud?.SetUndoRedoState(_matchLink != null && _matchLink.CanUndo, _matchLink != null && _matchLink.CanRedo);
        }

        private void HandleRaceSnapshots(RaceSnapshotFrame frame)
        {
            for (int i = 0; i < 4; i++)
            {
                if (i < frame.ActiveCount)
                {
                    MarbleSnapshot snap = frame.Marbles[i];
                    bool boosting = (snap.StateFlags & MarbleSnapshot.FlagBoosting) != 0;
                    bool respawning = (snap.StateFlags & MarbleSnapshot.FlagRespawning) != 0;
                    _marblePool.UpdateMarble(i, snap.Position, snap.Rotation, active: true, boosting, respawning);
                }
                else
                {
                    _marblePool.UpdateMarble(i, Vector3.zero, Quaternion.identity, active: false, false, false);
                }
            }
        }

        private void HandleLayerDelta(int delta)
        {
            _activeLayerY = Mathf.Clamp(_activeLayerY + delta, 0, SimConstants.GridY - 1);
            _hud?.SetLayer(_activeLayerY);
        }

        private void HandleRotate()
        {
            _activeRotStepsY = (byte)((_activeRotStepsY + 1) & 3);
            _hud?.SetRotation(_activeRotStepsY);
        }

        private void HandleEraseToggle()
        {
            _eraseMode = !_eraseMode;
            _hud?.SetEraseMode(_eraseMode);
        }

        private void HandleReady() => _matchLink?.SendReadyToggle(1, true);

        private void HandleResetMatch()
        {
            _marblePool?.HideAll();
            if (_isTrackEditorMode && _matchLink.StateRunner.Phase != MatchPhase.BuildPhase)
            {
                _matchLink.ReturnToBuildPreservingTrack();
                _dirtyVisualSync = true;
                return;
            }

            _matchLink?.StartLocalMatch(GameMode.SoloPuzzle, loadStarterRamp: !_isTrackEditorMode);
            if (_isTrackEditorMode && _matchLink != null)
            {
                _matchLink.SetUnlimitedBudget(_matchLink.UnlimitedBudget);
            }

            _dirtyVisualSync = true;
        }

        private void HandlePieceSelected(ushort paletteIndex)
        {
            _hud?.SetPortalChannel(_portalChannel, IsPortalSelected(paletteIndex));
        }

        private void HandleSnapToggle()
        {
            _autoSnapEnabled = !_autoSnapEnabled;
            _hud?.SetAutoSnap(_autoSnapEnabled);
        }

        private void HandleUndo()
        {
            _matchLink?.SendUndo();
        }

        private void HandleRedo()
        {
            _matchLink?.SendRedo();
        }

        private void HandleClearBoard()
        {
            _matchLink?.SendClearBoard();
            _peekView?.Hide();
            _hud?.ShowToastMessage("BOARD CLEARED");
        }

        private void HandlePeekToggle()
        {
            _peekEnabled = !_peekEnabled;
            _hud?.SetPeekActive(_peekEnabled);
            if (_peekEnabled)
            {
                RefreshPeekSamples();
            }
            else
            {
                _peekView?.Hide();
            }
        }

        private void HandleBudgetToggle()
        {
            if (_matchLink == null)
            {
                return;
            }

            bool next = !_matchLink.UnlimitedBudget;
            _matchLink.SetUnlimitedBudget(next);
            _hud?.SetUnlimitedBudget(next);
            _hud?.SetKp(_matchLink.World.GetOwnerKp(1), next);
        }

        private void HandleChannelCycle()
        {
            _portalChannel = (byte)((_portalChannel & 3) + 1);
            _hud?.SetPortalChannel(_portalChannel, true);
        }

        private void HandleOpenCodeModal()
        {
            _codeModal?.Open(focusPuzzles: false);
        }

        private void HandleOpenPuzzlesModal()
        {
            _codeModal?.Open(focusPuzzles: true);
        }

        private void HandleCopyCodeToClipboard()
        {
            string code = _codeModal?.CopyCurrentBoardToClipboard();
            if (!string.IsNullOrEmpty(code))
            {
                _hud?.ShowToastMessage($"COPIED MR1- ({code.Length} CHARS)");
            }
        }

        private void HandleExternalTrackLoaded()
        {
            _dirtyVisualSync = true;
            if (_isTrackEditorMode && _matchLink != null && _matchLink.StateRunner.Phase != MatchPhase.BuildPhase)
            {
                _marblePool?.HideAll();
                _matchLink.ReturnToBuildPreservingTrack();
            }
        }

        private void RefreshPeekSamples()
        {
            if (_matchLink == null || _peekView == null)
            {
                return;
            }

            int count = _matchLink.ComputePeekTrajectory(_peekSamples);
            _peekView.ShowSamples(_peekSamples, count);
        }

        private void HandleBuildHotkeys(bool isBuild)
        {
            if (!isBuild || (_codeModal != null && _codeModal.IsOpen))
            {
                return;
            }

            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return;
            }

            if (kb.rKey.wasPressedThisFrame) HandleRotate();
            if (kb.eKey.wasPressedThisFrame) HandleLayerDelta(1);
            if (kb.qKey.wasPressedThisFrame) HandleLayerDelta(-1);
            if (kb.pKey.wasPressedThisFrame) HandlePeekToggle();
            if (kb.zKey.wasPressedThisFrame) HandleUndo();
            if (kb.yKey.wasPressedThisFrame) HandleRedo();
        }

        private bool IsPortalSelected(ushort paletteIndex)
        {
            PieceSpec[] specs = _matchLink?.Specs;
            return specs != null && paletteIndex < specs.Length && specs[paletteIndex].MaxPerPlayer == 2 && specs[paletteIndex].PieceId == "portal_pair";
        }

        private async void HandleMenuRequested()
        {
            if (_isLoadingScene)
            {
                return;
            }

            _isLoadingScene = true;
            await SceneManager.LoadSceneAsync(_mainMenuSceneName);
        }
    }
}
