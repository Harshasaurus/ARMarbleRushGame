using MarbleCraft.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MarbleCraft.App
{
    /// <summary>Boot scene entrypoint: configures mobile landscape constraints, services, and opens MainMenu.</summary>
    public sealed class Boot : MonoBehaviour
    {
        [SerializeField] private string _mainMenuSceneName = "MainMenu";

        private async Awaitable Start()
        {
            ConfigureDisplay();

            var registry = new ServiceRegistry();
            var eventBus = new EventBus();
            var settings = new SettingsService();

            registry.Register<IEventBus>(eventBus);
            registry.Register<ISettingsService>(settings);
            QualityTierController.Apply(settings.Quality);

            Log.Info("Boot", $"Initialized M7 services (RenderScale={settings.RenderScale:0.000}, Quality={settings.Quality}).");
            await SceneManager.LoadSceneAsync(_mainMenuSceneName);
        }

        private static void ConfigureDisplay()
        {
            Application.targetFrameRate = 60;
            Screen.orientation = ScreenOrientation.AutoRotation;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
        }
    }
}
