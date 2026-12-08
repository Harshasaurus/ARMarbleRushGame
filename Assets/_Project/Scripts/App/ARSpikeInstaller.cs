using MarbleCraft.AR;
using MarbleCraft.Core;
using MarbleCraft.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using UnityEngine.XR.ARFoundation;

namespace MarbleCraft.App
{
    /// <summary>M0 Composition root for Match_AR spike: wires AR Foundation managers, wire box visualizer, and HUD.</summary>
    public sealed class ARSpikeInstaller : MonoBehaviour
    {
        [SerializeField] private ARPlaneManager _planeManager;
        [SerializeField] private ARRaycastManager _raycastManager;
        [SerializeField] private ARAnchorManager _anchorManager;
        [SerializeField] private PlaneTapOrigin _planeTapOrigin;
        [SerializeField] private Transform _arenaRoot;
        [SerializeField] private ArenaWireBoxVisualizer _wireBoxVisualizer;
        [SerializeField] private UIDocument _uiDocument;
        [SerializeField] private string _mainMenuSceneName = "MainMenu";

        private ARSpikeHudPresenter _hudPresenter;
        private bool _returningToMenu;

        private void OnEnable()
        {
            if (_planeTapOrigin != null)
            {
                _planeTapOrigin.Initialize(_planeManager, _raycastManager, _anchorManager, _arenaRoot);
                _planeTapOrigin.StateChanged += HandleOriginStateChanged;
                _planeTapOrigin.PlaneCountChanged += HandlePlaneCountChanged;
            }

            if (_uiDocument != null && _uiDocument.rootVisualElement != null)
            {
                _hudPresenter = new ARSpikeHudPresenter(_uiDocument.rootVisualElement);
                _hudPresenter.LockRequested += HandleLockRequested;
                _hudPresenter.ResetRequested += HandleResetRequested;
                _hudPresenter.RotateRequested += HandleRotateRequested;
                _hudPresenter.MenuRequested += HandleMenuRequested;
            }

            if (_planeTapOrigin != null)
            {
                _planeTapOrigin.BeginSearch();
                HandleOriginStateChanged(_planeTapOrigin.State);
                HandlePlaneCountChanged(_planeTapOrigin.DetectedPlaneCount);
            }
        }

        private void OnDisable()
        {
            if (_planeTapOrigin != null)
            {
                _planeTapOrigin.StateChanged -= HandleOriginStateChanged;
                _planeTapOrigin.PlaneCountChanged -= HandlePlaneCountChanged;
            }

            if (_hudPresenter != null)
            {
                _hudPresenter.LockRequested -= HandleLockRequested;
                _hudPresenter.ResetRequested -= HandleResetRequested;
                _hudPresenter.RotateRequested -= HandleRotateRequested;
                _hudPresenter.MenuRequested -= HandleMenuRequested;
                _hudPresenter.Dispose();
                _hudPresenter = null;
            }
        }

        private void HandleOriginStateChanged(OriginState state)
        {
            _wireBoxVisualizer?.ApplyStateColor(state);
            _hudPresenter?.UpdateOriginStatus(state == OriginState.Candidate, state == OriginState.Locked);
        }

        private void HandlePlaneCountChanged(int count) => _hudPresenter?.UpdatePlaneCount(count);
        private void HandleLockRequested() => _planeTapOrigin?.ConfirmCandidate();
        private void HandleResetRequested() => _planeTapOrigin?.ResetOrigin();
        private void HandleRotateRequested(float delta) => _planeTapOrigin?.RotateCandidateYaw(delta);

        private async void HandleMenuRequested()
        {
            if (_returningToMenu)
            {
                return;
            }

            _returningToMenu = true;
            await SceneManager.LoadSceneAsync(_mainMenuSceneName);
        }
    }
}
