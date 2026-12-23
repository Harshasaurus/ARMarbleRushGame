using System;
using UnityEngine;

namespace MarbleCraft.App
{
    /// <summary>Triggers a brief photo-finish slow-motion beat on race completion and always restores Time.timeScale cleanly.</summary>
    public sealed class PhotoFinishSlowMo : IDisposable
    {
        private const float SlowScale = 0.28f;
        private const float HoldSec = 0.90f;
        private const float RecoverSec = 0.45f;

        private bool _active;
        private float _elapsedUnscaled;

        public bool IsActive => _active;

        public void Trigger()
        {
            _active = true;
            _elapsedUnscaled = 0f;
            Time.timeScale = SlowScale;
        }

        public void Tick(float unscaledDeltaTime)
        {
            if (!_active) return;
            _elapsedUnscaled += Mathf.Max(0f, unscaledDeltaTime);

            if (_elapsedUnscaled < HoldSec)
            {
                Time.timeScale = SlowScale;
                return;
            }

            float recoverT = (_elapsedUnscaled - HoldSec) / RecoverSec;
            if (recoverT >= 1f)
            {
                ResetNow();
                return;
            }

            Time.timeScale = Mathf.Lerp(SlowScale, 1f, recoverT);
        }

        public void ResetNow()
        {
            _active = false;
            _elapsedUnscaled = 0f;
            Time.timeScale = 1f;
        }

        public void Dispose() => ResetNow();
    }
}
