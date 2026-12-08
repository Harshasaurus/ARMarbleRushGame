using MarbleCraft.Core;
using MarbleCraft.Net;
using MarbleCraft.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace MarbleCraft.App
{
    /// <summary>Composition root for MainMenu scene; wires UI Toolkit presenter without singletons.</summary>
    public sealed class MainMenuInstaller : MonoBehaviour
    {
        [SerializeField] private UIDocument _uiDocument;
        [SerializeField] private string _flatMatchSceneName = "Match_Flat";
        [SerializeField] private string _arMatchSceneName = "Match_AR";
        [SerializeField] private string _trackEditorSceneName = "TrackEditor";
        [SerializeField] private string _lobbySceneName = "Lobby";

        private MainMenuPresenter _presenter;
        private bool _loading;

        private void OnEnable()
        {
            if (_uiDocument == null || _uiDocument.rootVisualElement == null)
            {
                Log.Error("MainMenu", "UIDocument reference is missing on MainMenuInstaller.");
                return;
            }

            ISettingsService settings = new SettingsService();
            _presenter = new MainMenuPresenter(_uiDocument.rootVisualElement, settings);
            _presenter.PlayFlatRequested += HandlePlayFlatRequested;
            _presenter.PlayARRequested += HandlePlayARRequested;
            _presenter.TrackEditorRequested += HandleTrackEditorRequested;
            _presenter.LobbyRequested += HandleLobbyRequested;
        }

        private void OnDisable()
        {
            if (_presenter != null)
            {
                _presenter.PlayFlatRequested -= HandlePlayFlatRequested;
                _presenter.PlayARRequested -= HandlePlayARRequested;
                _presenter.TrackEditorRequested -= HandleTrackEditorRequested;
                _presenter.LobbyRequested -= HandleLobbyRequested;
                _presenter.Dispose();
                _presenter = null;
            }
        }

        private async void HandlePlayFlatRequested()
        {
            if (_loading)
            {
                return;
            }

            _loading = true;
            await LoadSceneAsync(_flatMatchSceneName);
        }

        private async void HandlePlayARRequested()
        {
            if (_loading)
            {
                return;
            }

            _loading = true;
            await LoadSceneAsync(_arMatchSceneName);
        }

        private async void HandleTrackEditorRequested()
        {
            if (_loading)
            {
                return;
            }

            _loading = true;
            await LoadSceneAsync(_trackEditorSceneName);
        }

        private async void HandleLobbyRequested()
        {
            if (_loading)
            {
                return;
            }

            _loading = true;
            MultiplayerSessionContext.ClearAndDispose();
            await LoadSceneAsync(_lobbySceneName);
        }

        private static async Awaitable LoadSceneAsync(string sceneName)
        {
            await SceneManager.LoadSceneAsync(sceneName);
        }
    }
}
