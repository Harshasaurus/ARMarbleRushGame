using System;
using MarbleCraft.Data;
using MarbleCraft.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace MarbleCraft.UI
{
    /// <summary>Zero-GC MVP presenter driving MatchHud BuildHUD, RaceHUD, and Result overlay.</summary>
    public sealed class MatchHudPresenter : IDisposable
    {
        private static readonly string[] LayerStrings = { "Y0", "Y1", "Y2", "Y3", "Y4", "Y5", "Y6", "Y7" };
        private static readonly string[] RotStrings = { "0°", "90°", "180°", "270°" };
        private static readonly string[] BuildCountdownStrings = CreateCountdownStrings("BUILD ", 120);
        private static readonly string[] RaceElapsedStrings = CreateCountdownStrings("RACE ", 120);
        private static readonly string[] KpStrings = CreateIntegerStrings(256);

        private readonly VisualElement _root;
        private readonly VisualElement _toolRail;
        private readonly VisualElement _paletteBar;
        private readonly VisualElement _resultOverlay;
        private readonly Label _kpLabel;
        private readonly Label _layerLabel;
        private readonly Label _rotLabel;
        private readonly Label _phaseLabel;
        private readonly Label _toastLabel;
        private readonly Label _resultTitleLabel;
        private readonly Label _resultSubLabel;
        private readonly Button _layerUpBtn;
        private readonly Button _layerDownBtn;
        private readonly Button _rotateBtn;
        private readonly Button _eraseBtn;
        private readonly Button _readyBtn;
        private readonly Button _resetBtn;
        private readonly Button _menuBtn;
        private readonly Button _rematchBtn;
        private readonly Button _resultMenuBtn;
        private readonly Button[] _paletteButtons;
        private readonly ushort[] _paletteIndices;
        private readonly Action[] _paletteCallbacks;

        private int _selectedButtonIdx;
        private int _lastKp = -1;
        private int _lastLayer = -1;
        private int _lastRot = -1;
        private int _lastSec = -1;
        private MatchPhase _lastPhase = (MatchPhase)255;
        private float _toastTimer;

        public event Action<ushort> PieceSelected;
        public event Action<int> LayerDeltaRequested;
        public event Action RotateRequested;
        public event Action EraseToggled;
        public event Action ReadyRequested;
        public event Action ResetRequested;
        public event Action MenuRequested;

        /// <summary>Binds HUD elements and constructs starter piece buttons from PieceRegistrySO.</summary>
        public MatchHudPresenter(VisualElement root, PieceRegistrySO registry, int maxStarterPieces = 7)
        {
            _root = root ?? throw new ArgumentNullException(nameof(root));
            _toolRail = _root.Q<VisualElement>("tool-rail");
            _paletteBar = _root.Q<VisualElement>("palette-bar");
            _resultOverlay = _root.Q<VisualElement>("result-overlay");
            _kpLabel = _root.Q<Label>("lbl-kp");
            _layerLabel = _root.Q<Label>("lbl-layer");
            _rotLabel = _root.Q<Label>("lbl-rot");
            _phaseLabel = _root.Q<Label>("lbl-phase");
            _toastLabel = _root.Q<Label>("lbl-toast");
            _resultTitleLabel = _root.Q<Label>("lbl-result-title");
            _resultSubLabel = _root.Q<Label>("lbl-result-sub");

            _layerUpBtn = _root.Q<Button>("btn-layer-up");
            _layerDownBtn = _root.Q<Button>("btn-layer-down");
            _rotateBtn = _root.Q<Button>("btn-rotate");
            _eraseBtn = _root.Q<Button>("btn-erase");
            _readyBtn = _root.Q<Button>("btn-ready");
            _resetBtn = _root.Q<Button>("btn-reset");
            _menuBtn = _root.Q<Button>("btn-menu");
            _rematchBtn = _root.Q<Button>("btn-rematch");
            _resultMenuBtn = _root.Q<Button>("btn-result-menu");

            if (_toastLabel != null)
            {
                _toastLabel.style.display = DisplayStyle.None;
            }

            if (_resultOverlay != null)
            {
                _resultOverlay.style.display = DisplayStyle.None;
            }

            BindButtons();

            // Populate starter palette cards dynamically (M2 uses indices 0,1,2,3,5,6; skipping pillar unless included)
            int[] starterIndices = { 0, 1, 2, 3, 5, 6 };
            int count = Mathf.Min(starterIndices.Length, maxStarterPieces);
            _paletteButtons = new Button[count];
            _paletteIndices = new ushort[count];
            _paletteCallbacks = new Action[count];

            if (_paletteBar != null && registry != null && registry.Pieces != null)
            {
                for (int i = 0; i < count; i++)
                {
                    int pIdx = starterIndices[i];
                    if (pIdx >= registry.Pieces.Length || registry.Pieces[pIdx] == null)
                    {
                        continue;
                    }

                    PieceDefinitionSO def = registry.Pieces[pIdx];
                    var btn = new Button
                    {
                        name = $"btn-piece-{pIdx}",
                        text = $"{ShortLabel(def.DisplayName)}\n{def.KpCost} KP"
                    };
                    btn.AddToClassList("palette-card");
                    int capturedSlot = i;
                    ushort capturedPalette = (ushort)pIdx;
                    _paletteCallbacks[i] = () => SelectPaletteSlot(capturedSlot, capturedPalette);
                    btn.clicked += _paletteCallbacks[i];

                    _paletteButtons[i] = btn;
                    _paletteIndices[i] = capturedPalette;
                    _paletteBar.Add(btn);
                }
            }

            SetSelectedSlotVisual(0);
            SetLayer(0);
            SetRotation(0);
            SetEraseMode(false);
        }

        /// <summary>Returns the currently selected PaletteIndex for grid placement.</summary>
        public ushort SelectedPaletteIndex =>
            _paletteIndices != null && _paletteIndices.Length > 0 ? _paletteIndices[_selectedButtonIdx] : (ushort)0;

        /// <summary>Updates KP counter using pre-allocated strings for zero steady-state GC allocation.</summary>
        public void SetKp(int kp)
        {
            if (kp == _lastKp || _kpLabel == null)
            {
                return;
            }

            _lastKp = kp;
            _kpLabel.text = kp >= 0 && kp < KpStrings.Length ? KpStrings[kp] : kp.ToString();
        }

        /// <summary>Updates active build Y slice indicator [0..7].</summary>
        public void SetLayer(int layerY)
        {
            int clamped = Mathf.Clamp(layerY, 0, SimConstants.GridY - 1);
            if (clamped == _lastLayer || _layerLabel == null)
            {
                return;
            }

            _lastLayer = clamped;
            _layerLabel.text = LayerStrings[clamped];
        }

        /// <summary>Updates active rotation readout [0..3].</summary>
        public void SetRotation(byte rotStepsY)
        {
            int steps = rotStepsY & 3;
            if (steps == _lastRot || _rotLabel == null)
            {
                return;
            }

            _lastRot = steps;
            _rotLabel.text = RotStrings[steps];
        }

        /// <summary>Toggles Erase button active styling.</summary>
        public void SetEraseMode(bool active)
        {
            if (_eraseBtn == null)
            {
                return;
            }

            _eraseBtn.text = active ? "ERASE: ON" : "ERASE: OFF";
            _eraseBtn.EnableInClassList("hud-erase-active", active);
        }

        /// <summary>Updates HUD visibility and pre-cached phase/timer text without per-frame string allocations.</summary>
        public void UpdatePhaseAndTimer(MatchPhase phase, float timerSec, float dt)
        {
            if (_toastTimer > 0f)
            {
                _toastTimer -= dt;
                if (_toastTimer <= 0f && _toastLabel != null)
                {
                    _toastLabel.style.display = DisplayStyle.None;
                }
            }

            if (phase != _lastPhase)
            {
                _lastPhase = phase;
                _lastSec = -1;
                bool isBuild = phase == MatchPhase.BuildPhase || phase == MatchPhase.UpgradeBuildPhase;
                if (_toolRail != null)
                {
                    _toolRail.style.display = isBuild ? DisplayStyle.Flex : DisplayStyle.None;
                }

                if (_paletteBar != null)
                {
                    _paletteBar.style.display = isBuild ? DisplayStyle.Flex : DisplayStyle.None;
                }

                if (_resultOverlay != null && phase != MatchPhase.MatchEnded)
                {
                    _resultOverlay.style.display = DisplayStyle.None;
                }
            }

            if (_phaseLabel == null)
            {
                return;
            }

            int sec = Mathf.Clamp(Mathf.CeilToInt(timerSec), 0, 119);
            if (sec == _lastSec && (phase == MatchPhase.BuildPhase || phase == MatchPhase.UpgradeBuildPhase || phase == MatchPhase.RacePhase || phase == MatchPhase.Countdown))
            {
                return;
            }

            _lastSec = sec;
            switch (phase)
            {
                case MatchPhase.BuildPhase:
                case MatchPhase.UpgradeBuildPhase:
                    _phaseLabel.text = BuildCountdownStrings[sec];
                    break;
                case MatchPhase.Countdown:
                    _phaseLabel.text = sec <= 1 ? "GO!" : (sec == 2 ? "READY 2" : "READY 3");
                    break;
                case MatchPhase.RacePhase:
                    _phaseLabel.text = RaceElapsedStrings[sec];
                    break;
                case MatchPhase.MatchEnded:
                    _phaseLabel.text = "MATCH ENDED";
                    break;
                default:
                    _phaseLabel.text = "MARBLECRAFT";
                    break;
            }
        }

        /// <summary>Displays brief build rejection feedback banner.</summary>
        public void ShowRejectionToast(RejectReason reason)
        {
            if (_toastLabel == null)
            {
                return;
            }

            _toastLabel.text = reason switch
            {
                RejectReason.InsufficientKP => "NOT ENOUGH KP",
                RejectReason.ProtectedHalo => "GATE HALO PROTECTED",
                RejectReason.CellOccupied => "CELL ALREADY OCCUPIED",
                RejectReason.OutOfBounds => "OUT OF ARENA BOUNDS",
                RejectReason.BlocksFinish => "CANNOT BLOCK FINISH PATH",
                RejectReason.NotOwner => "NOT YOUR PIECE",
                RejectReason.PieceCap => "PIECE LIMIT REACHED",
                RejectReason.RateLimited => "SLOW DOWN PLACEMENT",
                _ => "INVALID PLACEMENT"
            };
            _toastLabel.style.display = DisplayStyle.Flex;
            _toastTimer = 2.0f;
        }

        /// <summary>Displays the MatchEnded summary overlay.</summary>
        public void ShowResult(byte winnerSlot, bool isPhotoFinishDraw, float elapsedSec)
        {
            if (_resultOverlay == null)
            {
                return;
            }

            _resultOverlay.style.display = DisplayStyle.Flex;
            if (_resultTitleLabel != null)
            {
                _resultTitleLabel.text = isPhotoFinishDraw
                    ? "PHOTO-FINISH DRAW!"
                    : (winnerSlot == 1 ? "BLUE RUNNER WINS!" : (winnerSlot == 2 ? "CORAL RUNNER WINS!" : "RUN COMPLETE"));
            }

            if (_resultSubLabel != null)
            {
                _resultSubLabel.text = $"Race Time: {elapsedSec:0.00}s";
            }
        }

        /// <inheritdoc />
        public void Dispose()
        {
            UnbindButtons();
            if (_paletteButtons != null)
            {
                for (int i = 0; i < _paletteButtons.Length; i++)
                {
                    if (_paletteButtons[i] != null && _paletteCallbacks[i] != null)
                    {
                        _paletteButtons[i].clicked -= _paletteCallbacks[i];
                    }
                }
            }
        }

        private void SelectPaletteSlot(int slotIndex, ushort paletteIndex)
        {
            SetSelectedSlotVisual(slotIndex);
            PieceSelected?.Invoke(paletteIndex);
        }

        private void SetSelectedSlotVisual(int slotIndex)
        {
            _selectedButtonIdx = slotIndex;
            if (_paletteButtons == null)
            {
                return;
            }

            for (int i = 0; i < _paletteButtons.Length; i++)
            {
                if (_paletteButtons[i] != null)
                {
                    _paletteButtons[i].EnableInClassList("palette-card--selected", i == slotIndex);
                }
            }
        }

        private void BindButtons()
        {
            if (_layerUpBtn != null) _layerUpBtn.clicked += OnLayerUp;
            if (_layerDownBtn != null) _layerDownBtn.clicked += OnLayerDown;
            if (_rotateBtn != null) _rotateBtn.clicked += OnRotate;
            if (_eraseBtn != null) _eraseBtn.clicked += OnErase;
            if (_readyBtn != null) _readyBtn.clicked += OnReady;
            if (_resetBtn != null) _resetBtn.clicked += OnReset;
            if (_menuBtn != null) _menuBtn.clicked += OnMenu;
            if (_rematchBtn != null) _rematchBtn.clicked += OnReset;
            if (_resultMenuBtn != null) _resultMenuBtn.clicked += OnMenu;
        }

        private void UnbindButtons()
        {
            if (_layerUpBtn != null) _layerUpBtn.clicked -= OnLayerUp;
            if (_layerDownBtn != null) _layerDownBtn.clicked -= OnLayerDown;
            if (_rotateBtn != null) _rotateBtn.clicked -= OnRotate;
            if (_eraseBtn != null) _eraseBtn.clicked -= OnErase;
            if (_readyBtn != null) _readyBtn.clicked -= OnReady;
            if (_resetBtn != null) _resetBtn.clicked -= OnReset;
            if (_menuBtn != null) _menuBtn.clicked -= OnMenu;
            if (_rematchBtn != null) _rematchBtn.clicked -= OnReset;
            if (_resultMenuBtn != null) _resultMenuBtn.clicked -= OnMenu;
        }

        private void OnLayerUp() => LayerDeltaRequested?.Invoke(1);
        private void OnLayerDown() => LayerDeltaRequested?.Invoke(-1);
        private void OnRotate() => RotateRequested?.Invoke();
        private void OnErase() => EraseToggled?.Invoke();
        private void OnReady() => ReadyRequested?.Invoke();
        private void OnReset() => ResetRequested?.Invoke();
        private void OnMenu() => MenuRequested?.Invoke();

        private static string ShortLabel(string displayName)
        {
            if (string.IsNullOrEmpty(displayName))
            {
                return "PIECE";
            }

            return displayName.ToUpperInvariant();
        }

        private static string[] CreateCountdownStrings(string prefix, int max)
        {
            var arr = new string[max];
            for (int i = 0; i < max; i++)
            {
                arr[i] = $"{prefix}{i}s";
            }

            return arr;
        }

        private static string[] CreateIntegerStrings(int max)
        {
            var arr = new string[max];
            for (int i = 0; i < max; i++)
            {
                arr[i] = i.ToString();
            }

            return arr;
        }
    }
}
