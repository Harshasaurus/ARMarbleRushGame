using System;
using MarbleCraft.Data;
using MarbleCraft.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace MarbleCraft.UI
{
    /// <summary>Overlay controller handling MR1- clipboard copy/paste, live QR rendering, JSON save/load, and 5 Puzzle Gauntlet presets.</summary>
    public sealed class TrackCodeModalController : IDisposable
    {
        private readonly VisualElement _overlay;
        private readonly PieceSpec[] _specs;
        private readonly Func<TrackData> _exportBoard;
        private readonly Func<TrackData, bool> _applyTrackData;
        private readonly Action _afterTrackLoaded;

        private readonly Label _statusLabel;
        private readonly TextField _codeField;
        private readonly TextField _nameField;
        private readonly VisualElement _qrBox;
        private readonly ScrollView _savedScroll;
        private readonly VisualElement _puzzlesRow;

        private readonly Button _closeBtn;
        private readonly Button _copyBtn;
        private readonly Button _importBtn;
        private readonly Button _refreshBtn;
        private readonly Button _saveJsonBtn;
        private readonly Button _loadJsonBtn;

        private Texture2D _qrTexture;

        /// <summary>Initializes the modal controls inside MatchHud.uxml and binds all buttons cleanly.</summary>
        public TrackCodeModalController(
            VisualElement root,
            PieceSpec[] specs,
            Func<TrackData> exportBoard,
            Func<TrackData, bool> applyTrackData,
            Action afterTrackLoaded = null)
        {
            _specs = specs;
            _exportBoard = exportBoard;
            _applyTrackData = applyTrackData;
            _afterTrackLoaded = afterTrackLoaded;

            _overlay = root.Q<VisualElement>("code-modal-overlay");
            _statusLabel = root.Q<Label>("lbl-modal-status");
            _codeField = root.Q<TextField>("txt-track-code");
            _nameField = root.Q<TextField>("txt-track-name");
            _qrBox = root.Q<VisualElement>("img-qr");
            _savedScroll = root.Q<ScrollView>("saved-tracks-scroll");
            _puzzlesRow = root.Q<VisualElement>("puzzles-row");

            _closeBtn = root.Q<Button>("btn-modal-close");
            _copyBtn = root.Q<Button>("btn-modal-copy");
            _importBtn = root.Q<Button>("btn-modal-import");
            _refreshBtn = root.Q<Button>("btn-modal-refresh");
            _saveJsonBtn = root.Q<Button>("btn-json-save");
            _loadJsonBtn = root.Q<Button>("btn-json-load");

            if (_overlay != null)
            {
                _overlay.style.display = DisplayStyle.None;
            }

            BindButtons();
            PopulatePuzzleButtons();
        }

        /// <summary>True while the Track Code / QR / Puzzle modal overlay is open.</summary>
        public bool IsOpen => _overlay != null && _overlay.style.display == DisplayStyle.Flex;

        /// <summary>Opens the overlay, encodes current board state into MR1-, updates QR preview, and refreshes saved JSON files.</summary>
        public void Open(bool focusPuzzles = false)
        {
            if (_overlay == null)
            {
                return;
            }

            RefreshFromBoard();
            RefreshSavedTrackChips();
            if (_statusLabel != null && focusPuzzles)
            {
                _statusLabel.text = "Select any Puzzle Gauntlet below to load onto the desk and edit or Test Drop.";
            }

            _overlay.style.display = DisplayStyle.Flex;
        }

        /// <summary>Closes the modal overlay.</summary>
        public void Close()
        {
            if (_overlay != null)
            {
                _overlay.style.display = DisplayStyle.None;
            }
        }

        /// <summary>Copies the current board's MR1- Track Code straight to OS clipboard without opening the modal.</summary>
        public string CopyCurrentBoardToClipboard()
        {
            TrackData data = _exportBoard?.Invoke();
            if (data == null)
            {
                return string.Empty;
            }

            string code = TrackCodeCodec.Encode(data);
            GUIUtility.systemCopyBuffer = code;
            return code;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            UnbindButtons();
            if (_qrTexture != null)
            {
                UnityEngine.Object.Destroy(_qrTexture);
                _qrTexture = null;
            }
        }

        private void RefreshFromBoard()
        {
            TrackData data = _exportBoard?.Invoke();
            if (data == null)
            {
                return;
            }

            string code = TrackCodeCodec.Encode(data);
            if (_codeField != null)
            {
                _codeField.value = code;
            }

            UpdateQrPreview(code);
        }

        private void UpdateQrPreview(string code)
        {
            if (_qrBox == null)
            {
                return;
            }

            if (_qrTexture != null)
            {
                UnityEngine.Object.Destroy(_qrTexture);
                _qrTexture = null;
            }

            _qrTexture = QrTextureHelper.CreateTexture(code, 4);
            _qrBox.style.backgroundImage = _qrTexture != null ? new StyleBackground(_qrTexture) : StyleKeyword.None;
        }

        private void PopulatePuzzleButtons()
        {
            if (_puzzlesRow == null || _specs == null)
            {
                return;
            }

            _puzzlesRow.Clear();
            PuzzleGauntletPreset[] presets = PuzzleGauntletCatalog.GetPresets(_specs);
            for (int i = 0; i < presets.Length; i++)
            {
                PuzzleGauntletPreset preset = presets[i];
                var btn = new Button(() => LoadCodeIntoBoard(preset.TrackCode, $"Loaded Puzzle: {preset.Title} ({preset.PieceCount} pcs)"))
                {
                    text = preset.Title
                };
                btn.AddToClassList("mc-btn-amber");
                btn.AddToClassList("puzzle-btn");
                _puzzlesRow.Add(btn);
            }
        }

        private void RefreshSavedTrackChips()
        {
            if (_savedScroll == null)
            {
                return;
            }

            _savedScroll.Clear();
            string[] saved = TrackJsonStorage.ListSavedTracks();
            for (int i = 0; i < saved.Length; i++)
            {
                string trackName = saved[i];
                var chip = new Button(() =>
                {
                    if (_nameField != null)
                    {
                        _nameField.value = trackName;
                    }

                    OnLoadJson();
                })
                {
                    text = trackName
                };
                chip.AddToClassList("hud-cat-tab");
                _savedScroll.Add(chip);
            }
        }

        private void LoadCodeIntoBoard(string code, string okMessage)
        {
            if (_specs == null || _applyTrackData == null)
            {
                return;
            }

            TrackDecodeResult res = TrackCodeCodec.Decode(code, _specs);
            if (!res.IsSuccess)
            {
                SetStatus($"Decode rejected: {res.Status} - {res.Message}");
                return;
            }

            if (_applyTrackData(res.Track))
            {
                if (_codeField != null)
                {
                    _codeField.value = code;
                }

                UpdateQrPreview(code);
                SetStatus(okMessage);
                _afterTrackLoaded?.Invoke();
                Close();
            }
            else
            {
                SetStatus("Failed applying track pieces to grid world.");
            }
        }

        private void OnCopyCode()
        {
            string code = _codeField != null && !string.IsNullOrWhiteSpace(_codeField.value)
                ? _codeField.value.Trim()
                : CopyCurrentBoardToClipboard();
            GUIUtility.systemCopyBuffer = code;
            UpdateQrPreview(code);
            SetStatus($"Copied {code.Length}-char MR1- Track Code to clipboard.");
        }

        private void OnImportCode()
        {
            string raw = _codeField != null ? _codeField.value?.Trim() : string.Empty;
            if (string.IsNullOrEmpty(raw))
            {
                raw = GUIUtility.systemCopyBuffer?.Trim();
            }

            LoadCodeIntoBoard(raw, "Loaded MR1- Track Code cleanly onto the board.");
        }

        private void OnSaveJson()
        {
            TrackData data = _exportBoard?.Invoke();
            if (data == null)
            {
                return;
            }

            string trackName = _nameField != null && !string.IsNullOrWhiteSpace(_nameField.value)
                ? _nameField.value.Trim()
                : "CustomTrack";
            string savedPath = TrackJsonStorage.SaveJson(trackName, data);
            RefreshSavedTrackChips();
            SetStatus($"Saved JSON track to {savedPath}");
        }

        private void OnLoadJson()
        {
            string trackName = _nameField != null ? _nameField.value?.Trim() : string.Empty;
            if (!TrackJsonStorage.TryLoadJson(trackName, out TrackData loaded))
            {
                SetStatus($"Track JSON '{trackName}' not found.");
                return;
            }

            if (_applyTrackData != null && _applyTrackData(loaded))
            {
                RefreshFromBoard();
                SetStatus($"Loaded JSON track '{trackName}' ({loaded.Pieces.Length} pieces).");
                _afterTrackLoaded?.Invoke();
                Close();
            }
            else
            {
                SetStatus($"JSON '{trackName}' failed board placement rules.");
            }
        }

        private void SetStatus(string msg)
        {
            if (_statusLabel != null)
            {
                _statusLabel.text = msg;
            }
        }

        private void BindButtons()
        {
            if (_closeBtn != null) _closeBtn.clicked += Close;
            if (_copyBtn != null) _copyBtn.clicked += OnCopyCode;
            if (_importBtn != null) _importBtn.clicked += OnImportCode;
            if (_refreshBtn != null) _refreshBtn.clicked += RefreshFromBoard;
            if (_saveJsonBtn != null) _saveJsonBtn.clicked += OnSaveJson;
            if (_loadJsonBtn != null) _loadJsonBtn.clicked += OnLoadJson;
        }

        private void UnbindButtons()
        {
            if (_closeBtn != null) _closeBtn.clicked -= Close;
            if (_copyBtn != null) _copyBtn.clicked -= OnCopyCode;
            if (_importBtn != null) _importBtn.clicked -= OnImportCode;
            if (_refreshBtn != null) _refreshBtn.clicked -= RefreshFromBoard;
            if (_saveJsonBtn != null) _saveJsonBtn.clicked -= OnSaveJson;
            if (_loadJsonBtn != null) _loadJsonBtn.clicked -= OnLoadJson;
        }
    }
}
