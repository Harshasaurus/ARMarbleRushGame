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

        private readonly PlacedPieceRecord[] _recordScratch = new PlacedPieceRecord[SimConstants.MaxBoardPieces];

        private IArenaOrigin _origin;
        private ArenaMapper _mapper;
        private PieceViewPool _piecePool;
        private MarbleViewPool _marblePool;
        private GhostPreview _ghost;
        private LocalMatchLink _matchLink;
        private MatchHudPresenter _hud;

        private int _activeLayerY;
        private byte _activeRotStepsY;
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

            _matchLink = new LocalMatchLink(_registry, _matchConfig);
            _matchLink.EventReceived += HandleMatchEvent;
            _matchLink.BuildStateReceived += HandleBuildState;
            _matchLink.SnapshotReceived += HandleRaceSnapshots;

            _hud = new MatchHudPresenter(_uiDocument.rootVisualElement, _registry);
            _hud.LayerDeltaRequested += HandleLayerDelta;
            _hud.RotateRequested += HandleRotate;
            _hud.EraseToggled += HandleEraseToggle;
            _hud.ReadyRequested += HandleReady;
            _hud.ResetRequested += HandleResetMatch;
            _hud.MenuRequested += HandleMenuRequested;

            _matchLink.StartLocalMatch(GameMode.SoloPuzzle, loadStarterRamp: true);
            _dirtyVisualSync = true;
        }

        private void OnDisable()
        {
            if (_hud != null)
            {
                _hud.LayerDeltaRequested -= HandleLayerDelta;
                _hud.RotateRequested -= HandleRotate;
                _hud.EraseToggled -= HandleEraseToggle;
                _hud.ReadyRequested -= HandleReady;
                _hud.ResetRequested -= HandleResetMatch;
                _hud.MenuRequested -= HandleMenuRequested;
                _hud.Dispose();
                _hud = null;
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
            }

            MatchPhase phase = _matchLink.StateRunner.Phase;
            float timerValue = phase == MatchPhase.RacePhase
                ? _matchLink.PhysicsRunner.ElapsedRaceTimeSec
                : _matchLink.StateRunner.PhaseTimeRemaining;
            _hud.UpdatePhaseAndTimer(phase, timerValue, dt);

            bool isBuild = phase == MatchPhase.BuildPhase || phase == MatchPhase.UpgradeBuildPhase;
            UpdateBuildPointer(isBuild);
        }

        private void UpdateBuildPointer(bool isBuild)
        {
            if (!isBuild)
            {
                _ghost.SetPose(default, 0, visible: false, valid: true);
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return;
            }

            Vector2 screenPos = mouse.position.ReadValue();
            if (IsPointerOverUi(screenPos))
            {
                _ghost.SetPose(default, 0, visible: false, valid: true);
                return;
            }

            Ray ray = _mainCamera.ScreenPointToRay(screenPos);
            if (!_mapper.TryRaycastLayerPlane(ray, _activeLayerY, out GridCoord cell))
            {
                _ghost.SetPose(default, 0, visible: false, valid: true);
                return;
            }

            bool cellFree = !_matchLink.World.IsOccupied(cell) && !GridWorld.IsProtectedHalo(cell);
            bool validCursor = _eraseMode ? _matchLink.World.IsOccupied(cell) : cellFree;
            _ghost.SetPose(cell, _activeRotStepsY, visible: true, valid: validCursor);

            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (_eraseMode)
                {
                    _matchLink.SendRemovePiece((byte)cell.X, (byte)cell.Y, (byte)cell.Z, 1);
                }
                else
                {
                    var cmd = new PlacePieceCommand(
                        _hud.SelectedPaletteIndex,
                        (byte)cell.X,
                        (byte)cell.Y,
                        (byte)cell.Z,
                        _activeRotStepsY,
                        1);
                    _matchLink.SendPlacePiece(cmd);
                }
            }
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
            _hud?.SetKp(sync.KpPlayerA);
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
            _matchLink?.StartLocalMatch(GameMode.SoloPuzzle, loadStarterRamp: true);
            _dirtyVisualSync = true;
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
