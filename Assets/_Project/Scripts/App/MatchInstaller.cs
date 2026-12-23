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
using UnityEngine.XR.ARFoundation;

namespace MarbleCraft.App
{
    /// <summary>M4 AR Composition Root for Match_AR: coordinates Calibration, TrackingMonitor, LightEstimation, Occlusion, and Walk-Around Build/Race.</summary>
    public sealed class MatchInstaller : MonoBehaviour
    {
        [Header("AR Foundation")]
        [SerializeField] private ARPlaneManager _planeManager;
        [SerializeField] private ARRaycastManager _raycastManager;
        [SerializeField] private ARAnchorManager _anchorManager;
        [SerializeField] private ARTrackedImageManager _trackedImageManager;
        [SerializeField] private ARCameraManager _cameraManager;
        [SerializeField] private AROcclusionManager _occlusionManager;
        [SerializeField] private Light _directionalLight;
        [SerializeField] private Camera _arCamera;

        [Header("AR Components")]
        [SerializeField] private PlaneTapOrigin _planeOrigin;
        [SerializeField] private MarkerSharedOrigin _markerOrigin;
        [SerializeField] private TrackingMonitor _trackingMonitor;
        [SerializeField] private MarbleCraft.AR.LightEstimation _lightEstimation;
        [SerializeField] private OcclusionController _occlusionController;
        [SerializeField] private ArenaWireBoxVisualizer _wireBoxVisualizer;

        [Header("Match & Presentation")]
        [SerializeField] private PieceRegistrySO _registry;
        [SerializeField] private MatchConfigSO _matchConfig;
        [SerializeField] private Transform _arenaRoot;
        [SerializeField] private Transform _wireFrameTransform;
        [SerializeField] private UIDocument _calibrationUiDocument;
        [SerializeField] private UIDocument _matchHudDocument;
        [SerializeField] private string _mainMenuSceneName = "MainMenu";
        [SerializeField] private string _virtualDeskSceneName = "Match_Flat";

        private readonly PlacedPieceRecord[] _recordScratch = new PlacedPieceRecord[SimConstants.MaxBoardPieces];
        private readonly Vector3[] _peekSamples = new Vector3[PeekTrajectoryView.MaxDots];
        private readonly BuildTouchInput _touchInput = new BuildTouchInput();

        private IArenaOrigin _activeOrigin;
        private ArenaMapper _mapper;
        private PieceViewPool _piecePool;
        private MarbleViewPool _marblePool;
        private GhostPreview _ghost;
        private PeekTrajectoryView _peekView;
        private ExtensionController _extensionController;
        private readonly SnapshotFxTracker _snapshotFx = new SnapshotFxTracker();
        private ISettingsService _settings;
        private MatchAudioService _audio;
        private HapticsService _haptics;
        private MatchVfxPool _vfx;
        private TutorialController _tutorial;
        private PhotoFinishSlowMo _slowMo;
        private IMatchSession _matchLink;
        private bool _ownsSession;
        private CalibrationOverlayPresenter _calibPresenter;
        private MatchHudPresenter _hud;
        private TrackCodeModalController _codeModal;

        private bool _useMarkerOrigin;
        private bool _isLocked;
        private int _activeLayerY;
        private byte _activeRotStepsY;
        private byte _portalChannel = 1;
        private bool _autoSnapEnabled = true;
        private bool _peekEnabled;
        private bool _eraseMode;
        private bool _dirtyVisualSync = true;
        private bool _isLoadingScene;

        private void OnEnable()
        {
            if (_registry == null || _arenaRoot == null || _arCamera == null)
            {
                Log.Error("MatchAR", "Missing required MatchInstaller scene references.");
                return;
            }

            if (_planeOrigin != null)
            {
                _planeOrigin.Initialize(_planeManager, _raycastManager, _anchorManager, _arenaRoot, IsPointerOverAnyUi);
                _planeOrigin.StateChanged += HandleOriginStateChanged;
                _planeOrigin.PlaneCountChanged += HandlePlaneCountChanged;
                _planeOrigin.ScaleChanged += HandleOriginScaleChanged;
            }

            if (_markerOrigin != null)
            {
                _markerOrigin.Initialize(_trackedImageManager, _anchorManager, _arenaRoot);
                _markerOrigin.StateChanged += HandleOriginStateChanged;
            }

            _lightEstimation?.Initialize(_cameraManager, _directionalLight);
            _occlusionController?.Initialize(_occlusionManager, startEnabled: false);
            if (_occlusionController != null)
            {
                _occlusionController.OcclusionStateChanged += HandleOcclusionStateChanged;
                _occlusionController.AutoDisabledOnLowFps += HandleOcclusionAutoDisabled;
            }

            _trackingMonitor?.Initialize(
                () => _planeOrigin != null ? _planeOrigin.DetectedPlaneCount : 0,
                () => !_isLocked);
            if (_trackingMonitor != null)
            {
                _trackingMonitor.QualityChanged += HandleTrackingQualityChanged;
                _trackingMonitor.HintChanged += HandleTrackingHintChanged;
                _trackingMonitor.PauseThresholdReached += HandleTrackingPauseThreshold;
                _trackingMonitor.TrackingRecovered += HandleTrackingRecovered;
                _trackingMonitor.UnsupportedDetected += HandleArUnsupported;
                _trackingMonitor.NoPlaneCoachingTriggered += HandleNoPlaneCoaching;
            }

            _settings = new SettingsService();
            QualityTierController.Apply(_settings.Quality, _directionalLight, _occlusionController, enableOcclusionInHigh: true);
            ISettingsService settings = _settings;
            float initialScale = Mathf.Clamp(settings.RenderScale, 0.035f, 0.065f);
            _mapper = new ArenaMapper(_arenaRoot, initialScale);
            _wireBoxVisualizer?.ApplyRenderScale(initialScale);

            _piecePool = new PieceViewPool(_mapper, _arenaRoot);
            _piecePool.Initialize(_registry, prewarmPerPiece: 4);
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

            if (MultiplayerSessionContext.HasActiveSession)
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

            if (_calibrationUiDocument != null && _calibrationUiDocument.rootVisualElement != null)
            {
                _calibPresenter = new CalibrationOverlayPresenter(_calibrationUiDocument.rootVisualElement);
                _calibPresenter.LockRequested += HandleLockTableRequested;
                _calibPresenter.ResetRequested += HandleResetOriginRequested;
                _calibPresenter.MenuRequested += HandleMenuRequested;
                _calibPresenter.VirtualDeskRequested += HandleVirtualDeskRequested;
                _calibPresenter.OriginModeToggled += HandleOriginModeToggle;
                _calibPresenter.RotateRequested += HandleCandidateRotate;
                _calibPresenter.ScaleChanged += HandleCalibrationScaleChanged;
                _calibPresenter.SetScaleReadout(initialScale);
            }

            if (_matchHudDocument != null && _matchHudDocument.rootVisualElement != null)
            {
                _hud = new MatchHudPresenter(_matchHudDocument.rootVisualElement, _registry, isTrackEditorMode: false, isArMode: true);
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
                _hud.ChannelCycled += HandleChannelCycle;
                _hud.CodeModalRequested += HandleOpenCodeModal;
                _hud.CopyCodeRequested += HandleCopyCodeToClipboard;
                _hud.ExportQrRequested += HandleOpenCodeModal;
                _hud.OcclusionToggled += HandleOcclusionToggle;
                _hud.ReanchorRequested += HandleReanchorRequested;
                _hud.AudioToggleRequested += HandleAudioToggle;
                _hud.SetAudioMuted(_settings.AudioMuted);
                _tutorial = new TutorialController(_matchHudDocument.rootVisualElement, _ownsSession ? _settings : null, forceStart: false);
                if (!_ownsSession) _tutorial.Skip();

                _codeModal = new TrackCodeModalController(
                    _matchHudDocument.rootVisualElement,
                    _matchLink.Specs,
                    () => _matchLink.ExportTrackData(),
                    data => _matchLink.LoadTrackData(data, out _),
                    HandleExternalTrackLoaded);

                _hud.SetHudVisible(false);
                _hud.SetExtendAvailable(false);
                _hud.SetOcclusionActive(false);
            }

            if (_ownsSession)
            {
                _matchLink.StartCalibrationMatch(GameMode.SoloPuzzle, loadStarterRamp: true);
                _matchLink.SetUnlimitedBudget(true);
            }

            bool isUnlimited = _matchLink.UnlimitedBudget;
            _hud?.SetUnlimitedBudget(isUnlimited);
            _hud?.SetKp(_matchLink.World.GetOwnerKp(_matchLink.LocalOwnerSlot), isUnlimited);
            ActivateOriginMode(useMarker: false);
            _dirtyVisualSync = true;
        }

        private void OnDisable()
        {
            if (_planeOrigin != null)
            {
                _planeOrigin.StateChanged -= HandleOriginStateChanged;
                _planeOrigin.PlaneCountChanged -= HandlePlaneCountChanged;
                _planeOrigin.ScaleChanged -= HandleOriginScaleChanged;
            }

            if (_markerOrigin != null)
            {
                _markerOrigin.StateChanged -= HandleOriginStateChanged;
            }

            if (_occlusionController != null)
            {
                _occlusionController.OcclusionStateChanged -= HandleOcclusionStateChanged;
                _occlusionController.AutoDisabledOnLowFps -= HandleOcclusionAutoDisabled;
            }

            if (_trackingMonitor != null)
            {
                _trackingMonitor.QualityChanged -= HandleTrackingQualityChanged;
                _trackingMonitor.HintChanged -= HandleTrackingHintChanged;
                _trackingMonitor.PauseThresholdReached -= HandleTrackingPauseThreshold;
                _trackingMonitor.TrackingRecovered -= HandleTrackingRecovered;
                _trackingMonitor.UnsupportedDetected -= HandleArUnsupported;
                _trackingMonitor.NoPlaneCoachingTriggered -= HandleNoPlaneCoaching;
            }

            if (_calibPresenter != null)
            {
                _calibPresenter.LockRequested -= HandleLockTableRequested;
                _calibPresenter.ResetRequested -= HandleResetOriginRequested;
                _calibPresenter.MenuRequested -= HandleMenuRequested;
                _calibPresenter.VirtualDeskRequested -= HandleVirtualDeskRequested;
                _calibPresenter.OriginModeToggled -= HandleOriginModeToggle;
                _calibPresenter.RotateRequested -= HandleCandidateRotate;
                _calibPresenter.ScaleChanged -= HandleCalibrationScaleChanged;
                _calibPresenter.Dispose();
                _calibPresenter = null;
            }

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
                _hud.ChannelCycled -= HandleChannelCycle;
                _hud.CodeModalRequested -= HandleOpenCodeModal;
                _hud.CopyCodeRequested -= HandleCopyCodeToClipboard;
                _hud.ExportQrRequested -= HandleOpenCodeModal;
                _hud.OcclusionToggled -= HandleOcclusionToggle;
                _hud.ReanchorRequested -= HandleReanchorRequested;
                _hud.AudioToggleRequested -= HandleAudioToggle;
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
            if (_wireBoxVisualizer != null && _wireFrameTransform != null)
            {
                _wireBoxVisualizer.SyncTransform(_arenaRoot);
            }

            if (_matchLink == null)
            {
                return;
            }

            float dt = Mathf.Min(Time.deltaTime, 0.1f);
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
                bool buildNow = _isLocked && (_matchLink.StateRunner.Phase == MatchPhase.BuildPhase || _matchLink.StateRunner.Phase == MatchPhase.UpgradeBuildPhase);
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
            _hud?.UpdatePhaseAndTimer(phase, timerValue, dt);

            bool isBuild = _isLocked && (phase == MatchPhase.BuildPhase || phase == MatchPhase.UpgradeBuildPhase);
            if (!isBuild && _peekEnabled)
            {
                _peekView?.Hide();
            }

            UpdateArBuildAimAndTap(isBuild);
        }

        private void UpdateArBuildAimAndTap(bool isBuild)
        {
            if (!isBuild || (_codeModal != null && _codeModal.IsOpen))
            {
                _extensionController?.Refresh(_matchLink, _hud, allowVisible: false);
                _ghost.SetPose(default, 0, visible: false, GhostState.CyanValidStandalone);
                return;
            }

            bool hasPointer = _touchInput.ReadPointer(null, IsPointerOverAnyUi, out Vector2 pointerPos, out bool hasTap);
            Vector2 aimScreenPos = (hasPointer && !IsPointerOverAnyUi(pointerPos))
                ? pointerPos
                : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

            Ray ray = _arCamera.ScreenPointToRay(aimScreenPos);
            BuildPlacementHelper.ExecuteBuildAtRay(
                ray,
                hasTap,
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

        private void ActivateOriginMode(bool useMarker)
        {
            _useMarkerOrigin = useMarker && _markerOrigin != null;
            if (_planeOrigin != null) _planeOrigin.enabled = !_useMarkerOrigin;
            if (_markerOrigin != null) _markerOrigin.enabled = _useMarkerOrigin;
            _activeOrigin = _useMarkerOrigin ? (IArenaOrigin)_markerOrigin : _planeOrigin;
            _calibPresenter?.SetOriginModeLabel(_useMarkerOrigin);
            _activeOrigin?.BeginSearch();
        }

        private void HandleOriginStateChanged(OriginState state)
        {
            _wireBoxVisualizer?.ApplyStateColor(state);
            _isLocked = state == OriginState.Locked;
            _calibPresenter?.UpdateOriginStatus(state == OriginState.Candidate, _isLocked);
            _calibPresenter?.SetVisible(!_isLocked);
            _hud?.SetHudVisible(_isLocked);

            if (_isLocked)
            {
                _matchLink?.ConfirmArOriginLocked();
                _dirtyVisualSync = true;
            }
        }

        private void HandlePlaneCountChanged(int count) => _calibPresenter?.UpdatePlaneCount(count);

        private void HandleOriginScaleChanged(float scale)
        {
            _mapper.SetRenderScale(scale);
            _wireBoxVisualizer?.ApplyRenderScale(scale);
            _calibPresenter?.SetScaleReadout(scale);
        }

        private void HandleCalibrationScaleChanged(float scale)
        {
            _planeOrigin?.SetScale(scale);
            _markerOrigin?.SetScale(scale);
            _mapper.SetRenderScale(scale);
            _wireBoxVisualizer?.ApplyRenderScale(scale);
            _calibPresenter?.SetScaleReadout(scale);
        }

        private void HandleOriginModeToggle() => ActivateOriginMode(!_useMarkerOrigin);

        private void HandleCandidateRotate(float deltaDeg)
        {
            if (_useMarkerOrigin) _markerOrigin?.RotateCandidateYaw(deltaDeg);
            else _planeOrigin?.RotateCandidateYaw(deltaDeg);
        }

        private void HandleLockTableRequested() => _activeOrigin?.ConfirmCandidate();
        private void HandleResetOriginRequested() => _activeOrigin?.ResetOrigin();

        private void HandleReanchorRequested()
        {
            _marblePool?.HideAll();
            _peekView?.Hide();
            _matchLink?.ReturnToCalibration();
            _activeOrigin?.ResetOrigin();
        }

        private void HandleTrackingQualityChanged(TrackingQuality quality) => RefreshTrackingBanner();
        private void HandleTrackingHintChanged(TrackingHint hint) => RefreshTrackingBanner();

        private void HandleTrackingPauseThreshold()
        {
            _matchLink?.SetTrackingPaused(true);
            RefreshTrackingBanner();
        }

        private void HandleTrackingRecovered()
        {
            _matchLink?.SetTrackingPaused(false);
            RefreshTrackingBanner();
        }

        private void HandleArUnsupported()
        {
            _calibPresenter?.ShowCoachingMessage("AR Core unsupported on this device — tap VIRTUAL DESK to play now.");
            _hud?.SetTrackingBanner("AR UNSUPPORTED — SWITCH TO VIRTUAL DESK", true);
        }

        private void HandleNoPlaneCoaching()
        {
            _calibPresenter?.ShowCoachingMessage("Aim at a well-lit, textured table surface (avoid glass or solid white).");
        }

        private void RefreshTrackingBanner()
        {
            if (_hud == null || _trackingMonitor == null)
            {
                return;
            }

            if (_trackingMonitor.IsPausedForTrackingLoss)
            {
                _hud.SetTrackingBanner("TRACKING LOST (>=5s) — MATCH PAUSED", true);
                return;
            }

            if (_trackingMonitor.Quality == TrackingQuality.Good)
            {
                _hud.SetTrackingBanner(string.Empty, false);
                return;
            }

            string msg = _trackingMonitor.Hint switch
            {
                TrackingHint.TooDark => "TOO DARK — TURN ON A LIGHT",
                TrackingHint.MoveSlower => "MOVE PHONE SLOWER",
                TrackingHint.NeedTexture => "AIM AT TEXTURED SURFACE",
                _ => "RELOCALIZING — POINT AT TABLE"
            };
            _hud.SetTrackingBanner(msg, true);
        }

        private void HandleOcclusionToggle()
        {
            if (_occlusionController != null)
            {
                _occlusionController.SetOcclusionEnabled(!_occlusionController.IsOcclusionEnabled);
            }
        }

        private void HandleOcclusionStateChanged(bool enabled) => _hud?.SetOcclusionActive(enabled);

        private void HandleOcclusionAutoDisabled()
        {
            _hud?.SetOcclusionActive(false);
            _hud?.ShowToastMessage("DEPTH OCCLUSION AUTO-DISABLED (LOW FPS)", 2.5f);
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
                        RefreshTrackingBanner();
                    }
                    else if (evt.Phase == MatchPhase.RacePhase)
                    {
                        _tutorial?.NotifyRaceStarted();
                        RefreshTrackingBanner();
                    }
                    else if (evt.Phase == MatchPhase.Paused && (_trackingMonitor == null || !_trackingMonitor.IsPausedForTrackingLoss))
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
            _calibPresenter?.ShowCoachingMessage(message);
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

        private void HandlePieceSelected(ushort paletteIndex)
        {
            _audio?.PlayHoverSnap(_activeLayerY);
            _haptics?.Tick();
            _tutorial?.NotifyPieceSelected();
            _hud?.SetPortalChannel(_portalChannel, IsPortalSelected(paletteIndex));
            bool buildPhase = _isLocked && _matchLink != null && (_matchLink.StateRunner.Phase == MatchPhase.BuildPhase || _matchLink.StateRunner.Phase == MatchPhase.UpgradeBuildPhase);
            _extensionController?.Refresh(_matchLink, _hud, buildPhase && !_eraseMode && (_codeModal == null || !_codeModal.IsOpen), paletteIndex);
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

        private void HandleSnapToggle()
        {
            _autoSnapEnabled = !_autoSnapEnabled;
            _hud?.SetAutoSnap(_autoSnapEnabled);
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
        }

        private void HandleReady()
        {
            _tutorial?.NotifyRaceStarted();
            _matchLink?.SendReadyToggle(_matchLink.LocalOwnerSlot, true);
        }
        private void HandleUndo() => _matchLink?.SendUndo();
        private void HandleRedo() => _matchLink?.SendRedo();
        private void HandleClearBoard()
        {
            _matchLink?.SendClearBoard();
            _extensionController?.ClearAnchor(_hud);
        }

        private void HandleResetMatch()
        {
            _slowMo?.ResetNow();
            _snapshotFx.Reset();
            _marblePool?.HideAll();
            bool wasUnlimited = _matchLink == null || _matchLink.UnlimitedBudget;
            GameMode modeToStart = _ownsSession || _matchLink == null ? GameMode.SoloPuzzle : _matchLink.StateRunner.Mode;
            _matchLink?.StartCalibrationMatch(modeToStart, loadStarterRamp: true);
            if (_matchLink != null)
            {
                _matchLink.SetUnlimitedBudget(wasUnlimited);
                _hud?.SetKp(_matchLink.World.GetOwnerKp(_matchLink.LocalOwnerSlot), wasUnlimited);
            }
            if (_isLocked)
            {
                _matchLink?.ConfirmArOriginLocked();
            }

            _dirtyVisualSync = true;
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

        private void RefreshPeekSamples()
        {
            if (_matchLink == null || _peekView == null) return;
            int count = _matchLink.ComputePeekTrajectory(_peekSamples);
            _peekView.ShowSamples(_peekSamples, count);
        }

        private void HandleChannelCycle()
        {
            _portalChannel = (byte)((_portalChannel & 3) + 1);
            _hud?.SetPortalChannel(_portalChannel, true);
            _extensionController?.SetPortalChannel(_portalChannel);
            bool buildPhase = _isLocked && _matchLink != null && (_matchLink.StateRunner.Phase == MatchPhase.BuildPhase || _matchLink.StateRunner.Phase == MatchPhase.UpgradeBuildPhase);
            _extensionController?.Refresh(_matchLink, _hud, buildPhase && !_eraseMode && (_codeModal == null || !_codeModal.IsOpen));
        }

        private void HandleOpenCodeModal() => _codeModal?.Open(focusPuzzles: false);

        private void HandleCopyCodeToClipboard()
        {
            string code = _codeModal?.CopyCurrentBoardToClipboard();
            if (!string.IsNullOrEmpty(code))
            {
                _hud?.ShowToastMessage($"COPIED MR1- ({code.Length} CHARS)");
            }
        }

        private void HandleExternalTrackLoaded() => _dirtyVisualSync = true;

        private bool IsPortalSelected(ushort paletteIndex)
        {
            PieceSpec[] specs = _matchLink?.Specs;
            return specs != null && paletteIndex < specs.Length && specs[paletteIndex].PieceId == "portal_pair";
        }

        private bool IsPointerOverAnyUi(Vector2 screenPos)
        {
            return IsPointerOverDoc(_calibrationUiDocument, screenPos) || IsPointerOverDoc(_matchHudDocument, screenPos);
        }

        private static bool IsPointerOverDoc(UIDocument doc, Vector2 screenPos)
        {
            if (doc == null || doc.rootVisualElement == null || doc.rootVisualElement.panel == null)
            {
                return false;
            }

            if (doc.rootVisualElement.style.display == DisplayStyle.None)
            {
                return false;
            }

            Vector2 panelPos = RuntimePanelUtils.ScreenToPanel(doc.rootVisualElement.panel, new Vector2(screenPos.x, Screen.height - screenPos.y));
            VisualElement picked = doc.rootVisualElement.panel.Pick(panelPos);
            return picked != null && picked.pickingMode == PickingMode.Position && !(picked is SafeAreaContainer);
        }

        private void HandleMenuRequested()
        {
            if (!_ownsSession || MultiplayerSessionContext.HasActiveSession)
            {
                MultiplayerSessionContext.ClearAndDispose();
            }

            LoadSceneOnce(_mainMenuSceneName);
        }

        private void HandleVirtualDeskRequested()
        {
            if (!_ownsSession && _matchLink != null)
            {
                _matchLink.ConfirmArOriginLocked();
            }

            LoadSceneOnce(_virtualDeskSceneName);
        }

        private async void LoadSceneOnce(string sceneName)
        {
            if (_isLoadingScene)
            {
                return;
            }

            _isLoadingScene = true;
            await SceneManager.LoadSceneAsync(sceneName);
        }
    }
}
