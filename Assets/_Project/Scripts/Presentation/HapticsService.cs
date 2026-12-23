using UnityEngine;

namespace MarbleCraft.Presentation
{
    /// <summary>Mobile haptics helper dispatching Android VibrationEffect pulses with clean Editor/desktop no-op fallback.</summary>
    public sealed class HapticsService
    {
        public bool Enabled { get; set; }

        public HapticsService(bool enabled = true)
        {
            Enabled = enabled;
        }

        public void Tick() => VibrateMs(12, 80);
        public void LightPulse() => VibrateMs(22, 110);
        public void MediumPulse() => VibrateMs(38, 175);

        public void DoubleBuzz()
        {
            if (!Enabled) return;
            VibratePattern(new long[] { 0, 28, 40, 28 });
        }

        public void FinishPattern()
        {
            if (!Enabled) return;
            VibratePattern(new long[] { 0, 45, 50, 75, 50, 120 });
        }

        private void VibrateMs(long ms, int amplitude)
        {
            if (!Enabled) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                using var vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                if (vibrator == null) return;
                using var version = new AndroidJavaClass("android.os.Build$VERSION");
                int sdk = version.GetStatic<int>("SDK_INT");
                if (sdk >= 26)
                {
                    using var effectClass = new AndroidJavaClass("android.os.VibrationEffect");
                    using var effect = effectClass.CallStatic<AndroidJavaObject>("createOneShot", ms, Mathf.Clamp(amplitude, 1, 255));
                    vibrator.Call("vibrate", effect);
                }
                else
                {
                    vibrator.Call("vibrate", ms);
                }
            }
            catch
            {
                // Ignore if device lacks vibrator motor
            }
#endif
        }

        private void VibratePattern(long[] timings)
        {
            if (!Enabled) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                using var vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                if (vibrator == null) return;
                using var version = new AndroidJavaClass("android.os.Build$VERSION");
                int sdk = version.GetStatic<int>("SDK_INT");
                if (sdk >= 26)
                {
                    using var effectClass = new AndroidJavaClass("android.os.VibrationEffect");
                    using var effect = effectClass.CallStatic<AndroidJavaObject>("createWaveform", timings, -1);
                    vibrator.Call("vibrate", effect);
                }
                else
                {
                    vibrator.Call("vibrate", timings, -1);
                }
            }
            catch
            {
                // Ignore
            }
#endif
        }
    }
}
