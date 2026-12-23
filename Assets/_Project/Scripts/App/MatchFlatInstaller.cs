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
        private readonly BuildTouchInput _touchInput = new BuildTouchInput();
        private readonly SnapshotFxTracker _snapshotFx = new SnapshotFxTracker();

        private ISettingsService _settings;
        private MatchAudioService _audio;
        private HapticsService _haptics;
        private MatchVfxPool _vfx;
        private TutorialController _tutorial;
        private PhotoFinishSlowMo _slowMo;

        private IArenaOrigin _origin;
        private ArenaMapper _mapper;
        private PieceViewPool _piecePool;
        private MarbleViewPool _marblePool;
        private GhostPreview _ghost;
        private PeekTrajectoryView _peekView;
        private OrbitCameraRig _orbitRig;
        private LineRenderer _layerSliceOutline;
        private ExtensionController _extensionController;
        private IMatchSession _matchLink;
        private bool _ownsSession;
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

        /// <summary>Exposes LocalMatchLink for automated single-player PlayMode verification tests.</summary>
        public LocalMatchLink MatchLink => _matchLink as LocalMatchLink;

        /// <summary>Exposes active IMatchSession (local solo or networked M5 host/client).</summary>
        public IMatchSession Session => _matchLink;

        private void OnEnable()
        {
            if (_registry == null || _arenaRoot == null || _mainCamera == null || _uiDocument == null)
            {
                Log.Error("MatchFlat", "MatchFlatInstaller references are incomplete.");
                return;
            }

            _settings = new SettingsService();
            QualityTierController.Apply(_settings.Quality);
            ISettingsService settings = _settings;
            _origin = new FixedPoseOrigin();
            _mapper = new ArenaMapper(_arenaRoot, settings.RenderScale);
            _orbitRig = _mainCamera != null ? _mainCamera.GetComponent<OrbitCameraRig>() : null;
            _orbitRig?.SetUiHitTester(IsPointerOverUi);
            _layerSliceOutline = BuildPlacementHelper.CreateLayerSliceOutline(_arenaRoot);
            _piecePool = new PieceViewPool(_mapper, _arenaRoot);
            _piecePool.Initialize(_registry, prewarmPerPiece: 6);
            _marblePool = new MarbleViewPool(_mapper, _arenaRoot);
            _ghost = new GhostPreview(_mapper, _arenaRoot);
            _audio = new MatchAudioService(_arenaRoot, startMuted: _settings.AudioMuted);
            _haptics = new HapticsService(_settings.HapticsEnabled);
            _vfx = new MatchVfxPool(_mapper, _arenaRoot);
            _slowMo = new PhotoFinishSlowMo();

            var peekGo = new GameObject("PeekTrajectoryView");
            peekGo.transform.SetParent(_arenaRoot, false);
            _peekView = peekGo.AddComponent<PeekTrajectoryView>();
            _peekView.Initialize(_mapper);

            if (!_isTrackEditorMode && MultiplayerSessionContext.HasActiveSession)
            {
                _matchLink = MultiplayerSessionContext.ActiveSession;
                _ownsSession = false;
            }
            else
            {
                _matchLink = new LocalMatchLink(_registry, _matchConfig);
                _ownsSession = true;
            }

            _extensionController = new ExtensionController(_mapper, _arenaRoot, _registry);
            _matchLink.EventReceived += HandleMatchEvent;
            _matchLink.BuildStateReceived += HandleBuildState;
            _matchLink.SnapshotReceived += HandleRaceSnapshots;
            _matchLink.PeerDisconnectedNotice += HandlePeerDisconnectedNotice;

            _hud = new MatchHudPresenter(_uiDocument.rootVisualElement, _registry, _isTrackEditorMode);
            _hud.PieceSelected += HandlePieceSelected;
            _hud.LayerDeltaRequested += HandleLayerDelta;
            _hud.RotateRequested += HandleRotate;
            _hud.SnapToggled += HandleSnapToggle;
            _hud.ExtendRequested += HandleExtend;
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

            _hud.AudioToggleRequested += HandleAudioToggle;
            _hud.SetAudioMuted(_settings.AudioMuted);
            bool replayTutorial = TutorialController.ConsumeReplayRequest();
            if (!_isTrackEditorMode && _ownsSession)
            {
                _tutorial = new TutorialController(_uiDocument.rootVisualElement, _settings, forceStart: replayTutorial);
            }
            else
            {
                _tutorial = new TutorialController(_uiDocument.rootVisualElement, null, forceStart: false);
                _tutorial.Skip();
            }

            _codeModal = new TrackCodeModalController(
                _uiDocument.rootVisualElement,
                _matchLink.Specs,
                () => _matchLink.ExportTrackData(),
                data => _matchLink.LoadTrackData(data, out _),
                HandleExternalTrackLoaded);

            if (_ownsSession)
            {
                _matchLink.StartLocalMatch(GameMode.SoloPuzzle, loadStarterRamp: !_isTrackEditorMode);
                _matchLink.SetUnlimitedBudget(true);
            }

            bool isUnlimited = _matchLink.UnlimitedBudget;
            _hud.SetUnlimitedBudget(isUnlimited);
            _hud.SetKp(_matchLink.World.GetOwnerKp(_matchLink.LocalOwnerSlot), isUnlimited);

            _hud.SetAutoSnap(_autoSnapEnabled);
            _hud.SetExtendAvailable(false);
            _hud.SetUndoRedoState(false, false);
            _hud.SetPortalChannel(_portalChannel, IsPortalSelected(_hud.SelectedPaletteIndex));
            _dirtyVisualSync = true;
        }

        private void OnDisable()
        {
            _orbitRig?.SetUiHitTester(null);
            if (_hud != null)
            {
                _hud.PieceSelected -= HandlePieceSelected;
                _hud.LayerDeltaRequested -= HandleLayerDelta;
                _hud.RotateRequested -= HandleRotate;
                _hud.SnapToggled -= HandleSnapToggle;
                _hud.ExtendRequested -= HandleExtend;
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
                _hud.AudioToggleRequested -= HandleAudioToggle;
                _hud.ExportQrRequested -= HandleOpenCodeModal;
                _hud.Dispose();
                _hud = null;
            }

            _tutorial?.Dispose();
            _tutorial = null;
            _slowMo?.Dispose();
            _slowMo = null;
            _vfx?.Dispose();
            _vfx = null;
            _audio?.Dispose();
            _audio = null;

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
                _matchLink.PeerDisconnectedNotice -= HandlePeerDisconnectedNotice;
                if (_ownsSession)
                {
                    _matchLink.Dispose();
                }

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
            _slowMo?.Tick(Time.unscaledDeltaTime);
            _matchLink.Tick(dt);
            _piecePool?.TickAnimations(dt);
            _vfx?.Tick(dt);
            _audio?.Tick(Time.unscaledDeltaTime, _matchLink.StateRunner.Phase, _snapshotFx.FastestMarbleSpeed);

            if (_dirtyVisualSync)
            {
                _dirtyVisualSync = false;
                _piecePool.SyncFromGrid(_matchLink.World, _recordScratch);
                _hud?.SetUndoRedoState(_matchLink.CanUndo, _matchLink.CanRedo);
                bool buildNow = _matchLink.StateRunner.Phase == MatchPhase.BuildPhase || _matchLink.StateRunner.Phase == MatchPhase.UpgradeBuildPhase;
                _extensionController?.RevalidateAfterBoardChange(_matchLink, _hud, buildNow && !_eraseMode && (_codeModal == null || !_codeModal.IsOpen));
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
            BuildPlacementHelper.UpdateLayerSliceOutline(
                _layerSliceOutline,
                _activeLayerY,
                isBuild && (_codeModal == null || !_codeModal.IsOpen));

            if (!isBuild || (_codeModal != null && _codeModal.IsOpen))
            {
                _extensionController?.Refresh(_matchLink, _hud, allowVisible: false);
                _ghost.SetPose(default, 0, visible: false, GhostState.CyanValidStandalone);
                return;
            }

            if (!_touchInput.ReadPointer(_orbitRig, IsPointerOverUi, out Vector2 screenPos, out bool pressedThisFrame))
            {
                _extensionController?.SetHighlightedShadow(-1);
                _ghost.SetPose(default, 0, visible: false, GhostState.CyanValidStandalone);
                return;
            }

            if (IsPointerOverUi(screenPos))
            {
                _extensionController?.SetHighlightedShadow(-1);
                _ghost.SetPose(default, 0, visible: false, GhostState.CyanValidStandalone);
                return;
            }

            Ray ray = _mainCamera.ScreenPointToRay(screenPos);
            BuildPlacementHelper.ExecuteBuildAtRay(
                ray,
                pressedThisFrame,
                _mapper,
                _piecePool,
                _ghost,
                _matchLink,
                _hud,
                _activeLayerY,
                _activeRotStepsY,
                _portalChannel,
                _autoSnapEnabled,
                _eraseMode,
                _extensionController);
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
                    _dirtyVisualSync = true;
                    _audio?.PlayPlaced();
                    _haptics?.MediumPulse();
                    _tutorial?.NotifyPiecePlaced();
                    if (_extensionController != null && _extensionController.HasAnchor)
                    {
                        _vfx?.SpawnPlacePulse(_extensionController.AnchorRecord.Origin);
                    }
                    break;
                case MatchEventKind.PieceRemoved:
                    _dirtyVisualSync = true;
                    _audio?.PlayRemoved();
                    _haptics?.LightPulse();
                    break;
                case MatchEventKind.PieceRotated:
                case MatchEventKind.BoardSynchronized:
                    _dirtyVisualSync = true;
                    break;
                case MatchEventKind.CommandRejected:
                    _hud?.ShowRejectionToast(evt.Reason);
                    _audio?.PlayRejected();
                    _haptics?.DoubleBuzz();
                    break;
                case MatchEventKind.MarbleFinished:
                    _audio?.PlayFinish();
                    _haptics?.FinishPattern();
                    _vfx?.SpawnFinishConfetti(new Vector3(14.8f, 0.8f, 4.5f));
                    _slowMo?.Trigger();
                    break;
                case MatchEventKind.PhaseChanged:
                    if (evt.Phase == MatchPhase.BuildPhase || evt.Phase == MatchPhase.UpgradeBuildPhase)
                    {
                        _slowMo?.ResetNow();
                        _snapshotFx.Reset();
                        _marblePool?.HideAll();
                        _dirtyVisualSync = true;
                        _hud?.SetTrackingBanner(string.Empty, false);
                    }
                    else if (evt.Phase == MatchPhase.RacePhase)
                    {
                        _tutorial?.NotifyRaceStarted();
                        _hud?.SetTrackingBanner(string.Empty, false);
                    }
                    else if (evt.Phase == MatchPhase.Paused)
                    {
                        _hud?.SetTrackingBanner("OPPONENT DISCONNECTED — MATCH PAUSED", true);
                    }
                    break;
                case MatchEventKind.MatchCompleted:
                    _audio?.PlayFinish();
                    _haptics?.FinishPattern();
                    _vfx?.SpawnFinishConfetti(new Vector3(14.8f, 1.0f, 4.5f));
                    _slowMo?.Trigger();
                    _hud?.ShowResult(evt.WinnerSlot, evt.IsPhotoFinishDraw, evt.ElapsedTimeSec);
                    break;
            }
        }

        private void HandlePeerDisconnectedNotice(string message)
        {
            _hud?.SetTrackingBanner(message, true);
            _hud?.ShowToastMessage(message, 4.5f);
        }

        private void HandleBuildState(BuildStateSync sync)
        {
            int ownerKp = _matchLink != null && _matchLink.LocalOwnerSlot == 2 ? sync.KpPlayerB : sync.KpPlayerA;
            _hud?.SetKp(ownerKp, _matchLink != null && _matchLink.UnlimitedBudget);
            _hud?.SetUndoRedoState(_matchLink != null && _matchLink.CanUndo, _matchLink != null && _matchLink.CanRedo);
        }

        private void HandleRaceSnapshots(RaceSnapshotFrame frame)
        {
            _snapshotFx.ProcessFrame(frame, _matchLink != null ? _matchLink.LocalOwnerSlot : (byte)1, _vfx, _audio, _haptics);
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
            _audio?.PlayHoverSnap(_activeLayerY);
            _haptics?.Tick();
            _tutorial?.NotifyRotatedOrLayered();
        }

        private void HandleRotate()
        {
            _activeRotStepsY = (byte)((_activeRotStepsY + 1) & 3);
            _hud?.SetRotation(_activeRotStepsY);
            _audio?.PlayHoverSnap(_activeLayerY);
            _haptics?.Tick();
            _tutorial?.NotifyRotatedOrLayered();
        }

        private void HandleEraseToggle()
        {
            _eraseMode = !_eraseMode;
            _hud?.SetEraseMode(_eraseMode);
            _extensionController?.Refresh(_matchLink, _hud, !_eraseMode);
        }

        private void HandleExtend()
        {
            if (_eraseMode)
            {
                _eraseMode = false;
                _hud?.SetEraseMode(false);
            }

            _extensionController?.TryExtendPrimary(_matchLink, _hud, allowVisible: true);
            _tutorial?.NotifyRotatedOrLayered();
        }

        private void HandleReady()
        {
            _tutorial?.NotifyRaceStarted();
            _matchLink?.SendReadyToggle(_matchLink.LocalOwnerSlot, true);
        }

        private void HandleResetMatch()
        {
            _slowMo?.ResetNow();
            _snapshotFx.Reset();
            _marblePool?.HideAll();
            if (_isTrackEditorMode && _matchLink.StateRunner.Phase != MatchPhase.BuildPhase)
            {
                _matchLink.ReturnToBuildPreservingTrack();
                _dirtyVisualSync = true;
                return;
            }

            bool wasUnlimited = _matchLink != null && _matchLink.UnlimitedBudget;
            GameMode modeToStart = _ownsSession || _matchLink == null ? GameMode.SoloPuzzle : _matchLink.StateRunner.Mode;
            _matchLink?.StartLocalMatch(modeToStart, loadStarterRamp: !_isTrackEditorMode);
            if (_matchLink != null)
            {
                _matchLink.SetUnlimitedBudget(wasUnlimited);
                _hud?.SetKp(_matchLink.World.GetOwnerKp(_matchLink.LocalOwnerSlot), wasUnlimited);
            }

            _dirtyVisualSync = true;
        }

        private void HandlePieceSelected(ushort paletteIndex)
        {
            _audio?.PlayHoverSnap(_activeLayerY);
            _haptics?.Tick();
            _tutorial?.NotifyPieceSelected();
            _hud?.SetPortalChannel(_portalChannel, IsPortalSelected(paletteIndex));
            bool buildPhase = _matchLink != null && (_matchLink.StateRunner.Phase == MatchPhase.BuildPhase || _matchLink.StateRunner.Phase == MatchPhase.UpgradeBuildPhase);
            _extensionController?.Refresh(_matchLink, _hud, buildPhase && !_eraseMode && (_codeModal == null || !_codeModal.IsOpen), paletteIndex);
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
            _extensionController?.ClearAnchor(_hud);
            _peekView?.Hide();
            _hud?.ShowToastMessage("BOARD CLEARED");
        }

        private void HandlePeekToggle()
        {
            _peekEnabled = !_peekEnabled;
            _hud?.SetPeekActive(_peekEnabled);
            if (_peekEnabled)
            {
                _tutorial?.NotifyPeeked();
                RefreshPeekSamples();
            }
            else
            {
                _peekView?.Hide();
            }
        }

        private void HandleAudioToggle()
        {
            if (_audio == null || _settings == null) return;
            bool nextMuted = !_audio.IsMuted;
            _audio.SetMuted(nextMuted);
            _settings.AudioMuted = nextMuted;
            _settings.Save();
            _hud?.SetAudioMuted(nextMuted);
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
            _hud?.SetKp(_matchLink.World.GetOwnerKp(_matchLink.LocalOwnerSlot), next);
        }

        private void HandleChannelCycle()
        {
            _portalChannel = (byte)((_portalChannel & 3) + 1);
            _hud?.SetPortalChannel(_portalChannel, true);
            _extensionController?.SetPortalChannel(_portalChannel);
            bool buildPhase = _matchLink != null && (_matchLink.StateRunner.Phase == MatchPhase.BuildPhase || _matchLink.StateRunner.Phase == MatchPhase.UpgradeBuildPhase);
            _extensionController?.Refresh(_matchLink, _hud, buildPhase && !_eraseMode && (_codeModal == null || !_codeModal.IsOpen));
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
            if (!_ownsSession || MultiplayerSessionContext.HasActiveSession)
            {
                MultiplayerSessionContext.ClearAndDispose();
            }

            await SceneManager.LoadSceneAsync(_mainMenuSceneName);
        }
    }
}
