using System;
using MarbleCraft.Core;
using UnityEngine.UIElements;

namespace MarbleCraft.UI
{
    /// <summary>MVP presenter driving the M0 MainMenu UI Toolkit document.</summary>
    public sealed class MainMenuPresenter : IDisposable
    {
        private readonly VisualElement _root;
        private readonly Button _playFlatButton;
        private readonly Button _playArButton;
        private readonly Button _spikeTabButton;
        private readonly Button _lobbyButton;
        private readonly Button _dockLobbyButton;
        private readonly Button _piecesButton;
        private readonly Button _dockPiecesButton;
        private readonly Button _cupButton;
        private readonly Button _codesButton;
        private readonly Button _guideButton;
        private readonly Button _settingsButton;
        private readonly Label _scaleLabel;

        /// <summary>Raised when the player requests launching Virtual Desk (Match_Flat) mode.</summary>
        public event Action PlayFlatRequested;

        /// <summary>Raised when the player requests launching the Match_AR plane spike scene.</summary>
        public event Action PlayARRequested;

        /// <summary>Raised when the player requests launching the Track Editor / Puzzle Gauntlet scene.</summary>
        public event Action TrackEditorRequested;

        /// <summary>Raised when the player requests opening the M5 Multiplayer Lobby.</summary>
        public event Action LobbyRequested;

        /// <summary>Raised when the player taps GUIDE to replay the 5-step interactive tutorial.</summary>
        public event Action GuideRequested;

        /// <summary>Raised when the player taps CFG to cycle quality tier (High / Medium / Low).</summary>
        public event Action SettingsCycleRequested;

        /// <summary>Binds UI Toolkit elements and populates initial settings labels.</summary>
        public MainMenuPresenter(VisualElement root, ISettingsService settings)
        {
            _root = root ?? throw new ArgumentNullException(nameof(root));
            _playFlatButton = _root.Q<Button>("btn-play-flat");
            _playArButton = _root.Q<Button>("btn-play-ar");
            _spikeTabButton = _root.Q<Button>("dock-build");
            _lobbyButton = _root.Q<Button>("btn-lobby");
            _dockLobbyButton = _root.Q<Button>("dock-lobby");
            _piecesButton = _root.Q<Button>("btn-pieces");
            _dockPiecesButton = _root.Q<Button>("dock-pieces");
            _cupButton = _root.Q<Button>("btn-cup");
            _codesButton = _root.Q<Button>("btn-codes");
            _guideButton = _root.Q<Button>("btn-guide");
            _settingsButton = _root.Q<Button>("btn-settings");
            _scaleLabel = _root.Q<Label>("lbl-scale");

            if (_scaleLabel != null && settings != null)
            {
                _scaleLabel.text = settings.RenderScale.ToString("0.000");
            }

            if (_playFlatButton != null)
            {
                _playFlatButton.clicked += OnPlayFlatClicked;
            }

            if (_playArButton != null)
            {
                _playArButton.clicked += OnPlayARClicked;
            }

            if (_spikeTabButton != null)
            {
                _spikeTabButton.clicked += OnPlayARClicked;
            }

            if (_lobbyButton != null)
            {
                _lobbyButton.SetEnabled(true);
                _lobbyButton.clicked += OnLobbyClicked;
            }

            if (_dockLobbyButton != null)
            {
                _dockLobbyButton.clicked += OnLobbyClicked;
            }

            if (_piecesButton != null) _piecesButton.clicked += OnTrackEditorClicked;
            if (_dockPiecesButton != null) _dockPiecesButton.clicked += OnTrackEditorClicked;
            if (_cupButton != null) _cupButton.clicked += OnTrackEditorClicked;
            if (_codesButton != null) _codesButton.clicked += OnTrackEditorClicked;
            if (_guideButton != null) _guideButton.clicked += OnGuideClicked;
            if (_settingsButton != null) _settingsButton.clicked += OnSettingsClicked;
            UpdateQualityLabel(settings != null ? settings.Quality : QualityTier.High);
        }

        /// <summary>Updates the top-right CFG button text to reflect the active quality tier.</summary>
        public void UpdateQualityLabel(QualityTier tier)
        {
            if (_settingsButton == null) return;
            _settingsButton.text = tier switch
            {
                QualityTier.Low => "LOW",
                QualityTier.Medium => "MED",
                _ => "HIGH"
            };
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_playFlatButton != null)
            {
                _playFlatButton.clicked -= OnPlayFlatClicked;
            }

            if (_playArButton != null)
            {
                _playArButton.clicked -= OnPlayARClicked;
            }

            if (_spikeTabButton != null)
            {
                _spikeTabButton.clicked -= OnPlayARClicked;
            }

            if (_lobbyButton != null) _lobbyButton.clicked -= OnLobbyClicked;
            if (_dockLobbyButton != null) _dockLobbyButton.clicked -= OnLobbyClicked;

            if (_piecesButton != null) _piecesButton.clicked -= OnTrackEditorClicked;
            if (_dockPiecesButton != null) _dockPiecesButton.clicked -= OnTrackEditorClicked;
            if (_cupButton != null) _cupButton.clicked -= OnTrackEditorClicked;
            if (_codesButton != null) _codesButton.clicked -= OnTrackEditorClicked;
            if (_guideButton != null) _guideButton.clicked -= OnGuideClicked;
            if (_settingsButton != null) _settingsButton.clicked -= OnSettingsClicked;
        }

        private void OnPlayFlatClicked() => PlayFlatRequested?.Invoke();

        private void OnPlayARClicked() => PlayARRequested?.Invoke();

        private void OnTrackEditorClicked() => TrackEditorRequested?.Invoke();

        private void OnLobbyClicked() => LobbyRequested?.Invoke();

        private void OnGuideClicked() => GuideRequested?.Invoke();

        private void OnSettingsClicked() => SettingsCycleRequested?.Invoke();
    }
}
