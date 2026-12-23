using System;
using System.Collections.Generic;
using MarbleCraft.Data;
using MarbleCraft.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace MarbleCraft.UI
{
    /// <summary>Drives MatchHud.uxml via pre-cached labels, dynamic category-filtered palette, and zero-alloc build HUD controls.</summary>
    public sealed class MatchHudPresenter : IDisposable
    {
        private static readonly string[] BuildCountdownStrings = CreateCountdownStrings("BUILD ", 120);
        private static readonly string[] RaceElapsedStrings = CreateCountdownStrings("RACE ", 120);
        private static readonly string[] KpStrings = CreateIntegerStrings(1000);
        private static readonly string[] LayerStrings = { "Y0", "Y1", "Y2", "Y3", "Y4", "Y5", "Y6", "Y7" };
        private static readonly string[] RotStrings = { "0°", "90°", "180°", "270°" };
        private static readonly string[] ChannelStrings = { "CH 1", "CH 2", "CH 3", "CH 4" };

        private readonly VisualElement _root;
        private readonly PieceRegistrySO _registry;
        private readonly bool _isTrackEditorMode;
        private readonly bool _isArMode;

        private readonly Label _kpLabel;
        private readonly Label _layerLabel;
        private readonly Label _rotLabel;
        private readonly Label _phaseLabel;
        private readonly Label _toastLabel;
        private readonly Label _trackingBannerLabel;
        private readonly VisualElement _aimReticle;

        private readonly Button _layerUpBtn;
        private readonly Button _layerDownBtn;
        private readonly Button _rotateBtn;
        private readonly Button _snapBtn;
        private readonly Button _extendBtn;
        private readonly Button _eraseBtn;
        private readonly Button _readyBtn;
        private readonly Button _resetBtn;
        private readonly Button _menuBtn;
        private readonly Button _undoBtn;
        private readonly Button _redoBtn;
        private readonly Button _peekBtn;
        private readonly Button _budgetBtn;
        private readonly Button _clearBtn;
        private readonly Button _codeModalBtn;
        private readonly Button _puzzlesBtn;
        private readonly Button _channelBtn;
        private readonly Button _occlusionBtn;
        private readonly Button _reanchorBtn;
        private readonly Button _sfxBtn;

        private readonly Button _tabAll;
        private readonly Button _tabStruct;
        private readonly Button _tabKinetic;
        private readonly Button _tabTactic;
        private readonly Button _tabUtil;

        private readonly VisualElement _toolRail;
        private readonly VisualElement _paletteDock;
        private readonly VisualElement _paletteScroll;
        private readonly VisualElement _resultOverlay;
        private readonly Label _resultTitleLabel;
        private readonly Label _resultSubLabel;
        private readonly Button _rematchBtn;
        private readonly Button _copyCodeBtn;
        private readonly Button _exportQrBtn;
        private readonly Button _resultMenuBtn;

        private readonly List<Button> _paletteButtons = new List<Button>(16);
        private readonly List<ushort> _paletteIndices = new List<ushort>(16);
        private readonly List<Action> _paletteCallbacks = new List<Action>(16);

        private ushort _selectedPaletteIndex;
        private int _filterCategory = -1; // -1 = All
        private int _lastKp = -1;
        private int _lastLayer = -1;
        private int _lastRot = -1;
        private MatchPhase _lastPhase = (MatchPhase)255;
        private int _lastSec = -1;
        private float _toastTimer;

        public event Action<ushort> PieceSelected;
        public event Action<int> LayerDeltaRequested;
        public event Action RotateRequested;
        public event Action EraseToggled;
        public event Action ReadyRequested;
        public event Action ResetRequested;
        public event Action MenuRequested;
        public event Action UndoRequested;
        public event Action RedoRequested;
        public event Action ClearRequested;
        public event Action PeekToggled;
        public event Action SnapToggled;
        public event Action ExtendRequested;
        public event Action BudgetToggled;
        public event Action ChannelCycled;
        public event Action CodeModalRequested;
        public event Action PuzzlesRequested;
        public event Action CopyCodeRequested;
        public event Action ExportQrRequested;
        public event Action OcclusionToggled;
        public event Action ReanchorRequested;
        public event Action AudioToggleRequested;

        /// <summary>Binds HUD elements and builds all valid registry pieces into the scrollable category palette.</summary>
        public MatchHudPresenter(VisualElement root, PieceRegistrySO registry, bool isTrackEditorMode = false, bool isArMode = false)
        {
            _root = root ?? throw new ArgumentNullException(nameof(root));
            _registry = registry;
            _isTrackEditorMode = isTrackEditorMode;
            _isArMode = isArMode;

            _kpLabel = _root.Q<Label>("lbl-kp");
            _layerLabel = _root.Q<Label>("lbl-layer");
            _rotLabel = _root.Q<Label>("lbl-rot");
            _phaseLabel = _root.Q<Label>("lbl-phase");
            _toastLabel = _root.Q<Label>("lbl-toast");
            _trackingBannerLabel = _root.Q<Label>("lbl-tracking-banner");
            _aimReticle = _root.Q<VisualElement>("aim-reticle");

            _layerUpBtn = _root.Q<Button>("btn-layer-up");
            _layerDownBtn = _root.Q<Button>("btn-layer-down");
            _rotateBtn = _root.Q<Button>("btn-rotate");
            _snapBtn = _root.Q<Button>("btn-snap");
            _extendBtn = _root.Q<Button>("btn-extend");
            _eraseBtn = _root.Q<Button>("btn-erase");
            _readyBtn = _root.Q<Button>("btn-ready");
            _resetBtn = _root.Q<Button>("btn-reset");
            _menuBtn = _root.Q<Button>("btn-menu");
            _undoBtn = _root.Q<Button>("btn-undo");
            _redoBtn = _root.Q<Button>("btn-redo");
            _peekBtn = _root.Q<Button>("btn-peek");
            _budgetBtn = _root.Q<Button>("btn-budget");
            _clearBtn = _root.Q<Button>("btn-clear");
            _codeModalBtn = _root.Q<Button>("btn-code-modal");
            _puzzlesBtn = _root.Q<Button>("btn-puzzles");
            _channelBtn = _root.Q<Button>("btn-channel");
            _occlusionBtn = _root.Q<Button>("btn-occlusion");
            _reanchorBtn = _root.Q<Button>("btn-reanchor");
            _sfxBtn = _root.Q<Button>("btn-sfx");

            _tabAll = _root.Q<Button>("tab-all");
            _tabStruct = _root.Q<Button>("tab-struct");
            _tabKinetic = _root.Q<Button>("tab-kinetic");
            _tabTactic = _root.Q<Button>("tab-tactic");
            _tabUtil = _root.Q<Button>("tab-util");

            _toolRail = _root.Q<VisualElement>("tool-rail");
            _paletteDock = _root.Q<VisualElement>("palette-dock");
            _paletteScroll = _root.Q<VisualElement>("palette-bar");
            _resultOverlay = _root.Q<VisualElement>("result-overlay");
            _resultTitleLabel = _root.Q<Label>("lbl-result-title");
            _resultSubLabel = _root.Q<Label>("lbl-result-sub");
            _rematchBtn = _root.Q<Button>("btn-rematch");
            _copyCodeBtn = _root.Q<Button>("btn-copy-code");
            _exportQrBtn = _root.Q<Button>("btn-export-qr");
            _resultMenuBtn = _root.Q<Button>("btn-result-menu");

            if (_resultOverlay != null) _resultOverlay.style.display = DisplayStyle.None;
            if (_toastLabel != null) _toastLabel.style.display = DisplayStyle.None;
            if (_trackingBannerLabel != null) _trackingBannerLabel.style.display = DisplayStyle.None;
            if (_aimReticle != null) _aimReticle.style.display = DisplayStyle.None;

            ConfigureModeVisibility();
            BuildPaletteButtons();
            BindButtons();
        }

        /// <summary>Currently active palette index selected by the player.</summary>
        public ushort SelectedPaletteIndex => _selectedPaletteIndex;

        /// <summary>Rebuilds the palette buttons from registry cleanly when called after catalog additions.</summary>
        public void RebuildPalette()
        {
            BuildPaletteButtons();
        }

        /// <summary>Updates top-rail KP counter or UNLIM label without steady-state string allocations.</summary>
        public void SetKp(int kp, bool unlimited = false)
        {
            if (_kpLabel == null)
            {
                return;
            }

            if (unlimited)
            {
                _lastKp = -2;
                _kpLabel.text = "UNLIM";
                return;
            }

            int clamped = Mathf.Clamp(kp, 0, KpStrings.Length - 1);
            if (clamped == _lastKp)
            {
                return;
            }

            _lastKp = clamped;
            _kpLabel.text = KpStrings[clamped];
        }

        /// <summary>Updates Unlimited Budget toggle button appearance.</summary>
        public void SetUnlimitedBudget(bool unlimited)
        {
            if (_budgetBtn != null)
            {
                _budgetBtn.text = unlimited ? "UNLIM: ON" : "UNLIM: OFF";
                _budgetBtn.EnableInClassList("hud-erase-active", unlimited);
            }
        }

        /// <summary>Updates Audio SFX/Music button label cleanly.</summary>
        public void SetAudioMuted(bool muted)
        {
            if (_sfxBtn != null)
            {
                _sfxBtn.text = muted ? "SFX: OFF" : "SFX: ON";
                _sfxBtn.EnableInClassList("hud-erase-active", muted);
            }
        }

        /// <summary>Updates Undo/Redo interactable states cleanly.</summary>
        public void SetUndoRedoState(bool canUndo, bool canRedo)
        {
            _undoBtn?.SetEnabled(canUndo);
            _redoBtn?.SetEnabled(canRedo);
        }

        /// <summary>Updates active layer label.</summary>
        public void SetLayer(int layerY)
        {
            int clamped = Mathf.Clamp(layerY, 0, LayerStrings.Length - 1);
            if (clamped == _lastLayer)
            {
                return;
            }

            _lastLayer = clamped;
            if (_layerLabel != null)
            {
                _layerLabel.text = LayerStrings[clamped];
            }
        }

        /// <summary>Updates active rotation indicator.</summary>
        public void SetRotation(byte rotStepsY)
        {
            int idx = rotStepsY & 3;
            if (idx == _lastRot)
            {
                return;
            }

            _lastRot = idx;
            if (_rotLabel != null)
            {
                _rotLabel.text = RotStrings[idx];
            }
        }

        /// <summary>Updates Socket Auto-Snap button text.</summary>
        public void SetAutoSnap(bool enabled)
        {
            if (_snapBtn != null)
            {
                _snapBtn.text = enabled ? "SNAP: AUTO" : "SNAP: MAN";
            }
        }

        /// <summary>Updates open-end Extend button interactable state.</summary>
        public void SetExtendAvailable(bool available)
        {
            if (_extendBtn != null)
            {
                _extendBtn.SetEnabled(available);
            }
        }

        /// <summary>Updates Peek Sim active visual state.</summary>
        public void SetPeekActive(bool active)
        {
            if (_peekBtn != null)
            {
                _peekBtn.text = active ? "PEEK: ON" : "PEEK 2S";
                _peekBtn.EnableInClassList("hud-erase-active", active);
            }
        }

        /// <summary>Shows or hides the portal link channel selector depending on active piece selection.</summary>
        public void SetPortalChannel(byte channel, bool visible)
        {
            if (_channelBtn == null)
            {
                return;
            }

            _channelBtn.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            int idx = Mathf.Clamp(channel - 1, 0, ChannelStrings.Length - 1);
            _channelBtn.text = ChannelStrings[idx];
        }

        /// <summary>Updates erase mode toggle highlight.</summary>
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

            bool isBuild = phase == MatchPhase.BuildPhase || phase == MatchPhase.UpgradeBuildPhase;
            if (_aimReticle != null)
            {
                _aimReticle.style.display = (_isArMode && isBuild) ? DisplayStyle.Flex : DisplayStyle.None;
            }

            if (phase != _lastPhase)
            {
                _lastPhase = phase;
                _lastSec = -1;
                if (_toolRail != null) _toolRail.style.display = isBuild ? DisplayStyle.Flex : DisplayStyle.None;
                if (_paletteDock != null) _paletteDock.style.display = isBuild ? DisplayStyle.Flex : DisplayStyle.None;
                if (_resultOverlay != null && phase != MatchPhase.MatchEnded)
                {
                    _resultOverlay.style.display = DisplayStyle.None;
                }
            }

            if (_phaseLabel == null)
            {
                return;
            }

            if (_isTrackEditorMode && (phase == MatchPhase.BuildPhase || phase == MatchPhase.UpgradeBuildPhase))
            {
                if (_lastSec != -99)
                {
                    _lastSec = -99;
                    _phaseLabel.text = "TRACK EDITOR · SANDBOX";
                }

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
                case MatchPhase.Paused:
                    _phaseLabel.text = "PAUSED · PEER LEFT";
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
            ShowToastMessage(reason switch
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
            });
        }

        /// <summary>Displays an explicit HUD banner toast message.</summary>
        public void ShowToastMessage(string message, float durationSec = 2.0f)
        {
            if (_toastLabel == null || string.IsNullOrEmpty(message))
            {
                return;
            }

            _toastLabel.text = message;
            _toastLabel.style.display = DisplayStyle.Flex;
            _toastTimer = durationSec;
        }

        /// <summary>Shows or hides the entire Match HUD root (e.g. hidden during AR Calibration).</summary>
        public void SetHudVisible(bool visible)
        {
            _root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Updates AR depth occlusion button label cleanly.</summary>
        public void SetOcclusionActive(bool active)
        {
            if (_occlusionBtn != null)
            {
                _occlusionBtn.text = active ? "OCCL: ON" : "OCCL: OFF";
                _occlusionBtn.EnableInClassList("hud-erase-active", active);
            }
        }

        /// <summary>Updates translucent top AR tracking banner per GDD §6 table.</summary>
        public void SetTrackingBanner(string message, bool visible)
        {
            if (_trackingBannerLabel == null)
            {
                return;
            }

            _trackingBannerLabel.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (visible && !string.IsNullOrEmpty(message))
            {
                _trackingBannerLabel.text = message;
            }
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
            ClearPaletteButtons();
        }

        private void ConfigureModeVisibility()
        {
            DisplayStyle editorVis = _isTrackEditorMode ? DisplayStyle.Flex : DisplayStyle.None;
            DisplayStyle arVis = _isArMode ? DisplayStyle.Flex : DisplayStyle.None;
            if (_budgetBtn != null) _budgetBtn.style.display = editorVis;
            if (_clearBtn != null) _clearBtn.style.display = editorVis;
            if (_puzzlesBtn != null) _puzzlesBtn.style.display = editorVis;
            if (_occlusionBtn != null) _occlusionBtn.style.display = arVis;
            if (_reanchorBtn != null) _reanchorBtn.style.display = arVis;
            if (_readyBtn != null) _readyBtn.text = _isTrackEditorMode ? "TEST DROP!" : "RACE!";
            if (_rematchBtn != null) _rematchBtn.text = _isTrackEditorMode ? "BACK TO EDIT" : "BUILD AGAIN";
            if (_channelBtn != null) _channelBtn.style.display = DisplayStyle.None;
        }

        private void BuildPaletteButtons()
        {
            if (_paletteScroll == null || _registry == null || _registry.Pieces == null)
            {
                return;
            }

            ClearPaletteButtons();
            PieceDefinitionSO[] pieces = _registry.Pieces;
            bool selectedStillVisible = false;

            for (int i = 0; i < pieces.Length; i++)
            {
                PieceDefinitionSO def = pieces[i];
                if (def == null)
                {
                    continue;
                }

                if (_filterCategory >= 0 && (int)def.Category != _filterCategory)
                {
                    continue;
                }

                ushort pIdx = (ushort)i;
                int slotIdx = _paletteButtons.Count;
                var btn = new Button();
                btn.AddToClassList("palette-card");
                btn.text = $"{ShortLabel(def.DisplayName)}\n{def.KpCost} KP";
                Action cb = () => SelectPaletteSlot(slotIdx, pIdx);
                btn.clicked += cb;

                _paletteScroll.Add(btn);
                _paletteButtons.Add(btn);
                _paletteIndices.Add(pIdx);
                _paletteCallbacks.Add(cb);

                if (pIdx == _selectedPaletteIndex)
                {
                    selectedStillVisible = true;
                }
            }

            if (_paletteButtons.Count > 0)
            {
                if (!selectedStillVisible)
                {
                    _selectedPaletteIndex = _paletteIndices[0];
                }

                RefreshSelectedPaletteVisual();
            }
        }

        private void ClearPaletteButtons()
        {
            for (int i = 0; i < _paletteButtons.Count; i++)
            {
                if (_paletteButtons[i] != null && _paletteCallbacks[i] != null)
                {
                    _paletteButtons[i].clicked -= _paletteCallbacks[i];
                }
            }

            _paletteButtons.Clear();
            _paletteIndices.Clear();
            _paletteCallbacks.Clear();
            _paletteScroll?.Clear();
        }

        private void SelectPaletteSlot(int slotIndex, ushort paletteIndex)
        {
            _selectedPaletteIndex = paletteIndex;
            RefreshSelectedPaletteVisual();
            PieceSelected?.Invoke(paletteIndex);
        }

        private void RefreshSelectedPaletteVisual()
        {
            for (int i = 0; i < _paletteButtons.Count; i++)
            {
                _paletteButtons[i]?.EnableInClassList("palette-card--selected", _paletteIndices[i] == _selectedPaletteIndex);
            }
        }

        private void SetCategoryFilter(int category)
        {
            if (_filterCategory == category)
            {
                return;
            }

            _filterCategory = category;
            _tabAll?.EnableInClassList("hud-cat-tab--active", category == -1);
            _tabStruct?.EnableInClassList("hud-cat-tab--active", category == (int)PieceCategory.Structural);
            _tabKinetic?.EnableInClassList("hud-cat-tab--active", category == (int)PieceCategory.Kinetic);
            _tabTactic?.EnableInClassList("hud-cat-tab--active", category == (int)PieceCategory.Tactical);
            _tabUtil?.EnableInClassList("hud-cat-tab--active", category == (int)PieceCategory.Utility);

            BuildPaletteButtons();
            PieceSelected?.Invoke(_selectedPaletteIndex);
        }

        private void BindButtons()
        {
            if (_layerUpBtn != null) _layerUpBtn.clicked += OnLayerUp;
            if (_layerDownBtn != null) _layerDownBtn.clicked += OnLayerDown;
            if (_rotateBtn != null) _rotateBtn.clicked += OnRotate;
            if (_snapBtn != null) _snapBtn.clicked += OnSnap;
            if (_extendBtn != null) _extendBtn.clicked += OnExtend;
            if (_eraseBtn != null) _eraseBtn.clicked += OnErase;
            if (_readyBtn != null) _readyBtn.clicked += OnReady;
            if (_resetBtn != null) _resetBtn.clicked += OnReset;
            if (_menuBtn != null) _menuBtn.clicked += OnMenu;
            if (_undoBtn != null) _undoBtn.clicked += OnUndo;
            if (_redoBtn != null) _redoBtn.clicked += OnRedo;
            if (_peekBtn != null) _peekBtn.clicked += OnPeek;
            if (_budgetBtn != null) _budgetBtn.clicked += OnBudget;
            if (_clearBtn != null) _clearBtn.clicked += OnClear;
            if (_codeModalBtn != null) _codeModalBtn.clicked += OnCodeModal;
            if (_puzzlesBtn != null) _puzzlesBtn.clicked += OnPuzzles;
            if (_channelBtn != null) _channelBtn.clicked += OnChannel;
            if (_occlusionBtn != null) _occlusionBtn.clicked += OnOcclusion;
            if (_reanchorBtn != null) _reanchorBtn.clicked += OnReanchor;
            if (_sfxBtn != null) _sfxBtn.clicked += OnAudioToggle;
            if (_rematchBtn != null) _rematchBtn.clicked += OnReset;
            if (_copyCodeBtn != null) _copyCodeBtn.clicked += OnCopyCode;
            if (_exportQrBtn != null) _exportQrBtn.clicked += OnExportQr;
            if (_resultMenuBtn != null) _resultMenuBtn.clicked += OnMenu;

            if (_tabAll != null) _tabAll.clicked += OnTabAll;
            if (_tabStruct != null) _tabStruct.clicked += OnTabStruct;
            if (_tabKinetic != null) _tabKinetic.clicked += OnTabKinetic;
            if (_tabTactic != null) _tabTactic.clicked += OnTabTactic;
            if (_tabUtil != null) _tabUtil.clicked += OnTabUtil;
        }

        private void UnbindButtons()
        {
            if (_layerUpBtn != null) _layerUpBtn.clicked -= OnLayerUp;
            if (_layerDownBtn != null) _layerDownBtn.clicked -= OnLayerDown;
            if (_rotateBtn != null) _rotateBtn.clicked -= OnRotate;
            if (_snapBtn != null) _snapBtn.clicked -= OnSnap;
            if (_extendBtn != null) _extendBtn.clicked -= OnExtend;
            if (_eraseBtn != null) _eraseBtn.clicked -= OnErase;
            if (_readyBtn != null) _readyBtn.clicked -= OnReady;
            if (_resetBtn != null) _resetBtn.clicked -= OnReset;
            if (_menuBtn != null) _menuBtn.clicked -= OnMenu;
            if (_undoBtn != null) _undoBtn.clicked -= OnUndo;
            if (_redoBtn != null) _redoBtn.clicked -= OnRedo;
            if (_peekBtn != null) _peekBtn.clicked -= OnPeek;
            if (_budgetBtn != null) _budgetBtn.clicked -= OnBudget;
            if (_clearBtn != null) _clearBtn.clicked -= OnClear;
            if (_codeModalBtn != null) _codeModalBtn.clicked -= OnCodeModal;
            if (_puzzlesBtn != null) _puzzlesBtn.clicked -= OnPuzzles;
            if (_channelBtn != null) _channelBtn.clicked -= OnChannel;
            if (_occlusionBtn != null) _occlusionBtn.clicked -= OnOcclusion;
            if (_reanchorBtn != null) _reanchorBtn.clicked -= OnReanchor;
            if (_sfxBtn != null) _sfxBtn.clicked -= OnAudioToggle;
            if (_rematchBtn != null) _rematchBtn.clicked -= OnReset;
            if (_copyCodeBtn != null) _copyCodeBtn.clicked -= OnCopyCode;
            if (_exportQrBtn != null) _exportQrBtn.clicked -= OnExportQr;
            if (_resultMenuBtn != null) _resultMenuBtn.clicked -= OnMenu;

            if (_tabAll != null) _tabAll.clicked -= OnTabAll;
            if (_tabStruct != null) _tabStruct.clicked -= OnTabStruct;
            if (_tabKinetic != null) _tabKinetic.clicked -= OnTabKinetic;
            if (_tabTactic != null) _tabTactic.clicked -= OnTabTactic;
            if (_tabUtil != null) _tabUtil.clicked -= OnTabUtil;
        }

        private void OnLayerUp() => LayerDeltaRequested?.Invoke(1);
        private void OnLayerDown() => LayerDeltaRequested?.Invoke(-1);
        private void OnRotate() => RotateRequested?.Invoke();
        private void OnSnap() => SnapToggled?.Invoke();
        private void OnExtend() => ExtendRequested?.Invoke();
        private void OnErase() => EraseToggled?.Invoke();
        private void OnReady() => ReadyRequested?.Invoke();
        private void OnReset() => ResetRequested?.Invoke();
        private void OnMenu() => MenuRequested?.Invoke();
        private void OnUndo() => UndoRequested?.Invoke();
        private void OnRedo() => RedoRequested?.Invoke();
        private void OnClear() => ClearRequested?.Invoke();
        private void OnPeek() => PeekToggled?.Invoke();
        private void OnBudget() => BudgetToggled?.Invoke();
        private void OnCodeModal() => CodeModalRequested?.Invoke();
        private void OnPuzzles() => PuzzlesRequested?.Invoke();
        private void OnChannel() => ChannelCycled?.Invoke();
        private void OnCopyCode() => CopyCodeRequested?.Invoke();
        private void OnExportQr() => ExportQrRequested?.Invoke();
        private void OnOcclusion() => OcclusionToggled?.Invoke();
        private void OnReanchor() => ReanchorRequested?.Invoke();
        private void OnAudioToggle() => AudioToggleRequested?.Invoke();

        private void OnTabAll() => SetCategoryFilter(-1);
        private void OnTabStruct() => SetCategoryFilter((int)PieceCategory.Structural);
        private void OnTabKinetic() => SetCategoryFilter((int)PieceCategory.Kinetic);
        private void OnTabTactic() => SetCategoryFilter((int)PieceCategory.Tactical);
        private void OnTabUtil() => SetCategoryFilter((int)PieceCategory.Utility);

        private static string ShortLabel(string displayName)
            => string.IsNullOrEmpty(displayName) ? "PIECE" : displayName.ToUpperInvariant();

        private static string[] CreateCountdownStrings(string prefix, int max)
        {
            var arr = new string[max];
            for (int i = 0; i < max; i++) arr[i] = $"{prefix}{i}s";
            return arr;
        }

        private static string[] CreateIntegerStrings(int max)
        {
            var arr = new string[max];
            for (int i = 0; i < max; i++) arr[i] = i.ToString();
            return arr;
        }
    }
}
