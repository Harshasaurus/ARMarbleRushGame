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
        private readonly Button _piecesButton;
        private readonly Label _scaleLabel;

        /// <summary>Raised when the player requests launching Virtual Desk (Match_Flat) mode.</summary>
        public event Action PlayFlatRequested;

        /// <summary>Raised when the player requests launching the Match_AR plane spike scene.</summary>
        public event Action PlayARRequested;

        /// <summary>Binds UI Toolkit elements and populates initial settings labels.</summary>
        public MainMenuPresenter(VisualElement root, ISettingsService settings)
        {
            _root = root ?? throw new ArgumentNullException(nameof(root));
            _playFlatButton = _root.Q<Button>("btn-play-flat");
            _playArButton = _root.Q<Button>("btn-play-ar");
            _spikeTabButton = _root.Q<Button>("dock-build");
            _lobbyButton = _root.Q<Button>("btn-lobby");
            _piecesButton = _root.Q<Button>("btn-pieces");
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
                _lobbyButton.SetEnabled(false);
            }

            if (_piecesButton != null)
            {
                _piecesButton.SetEnabled(false);
            }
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
        }

        private void OnPlayFlatClicked() => PlayFlatRequested?.Invoke();

        private void OnPlayARClicked() => PlayARRequested?.Invoke();
    }
}
