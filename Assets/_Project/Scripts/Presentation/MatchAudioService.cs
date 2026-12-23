using System;
using MarbleCraft.Core;
using MarbleCraft.Sim;
using UnityEngine;

namespace MarbleCraft.Presentation
{
    /// <summary>Manages M6 procedural SFX, Y-scaled hover ticks, speed-mapped rolling audio, and 2-layer dynamic music.</summary>
    public sealed class MatchAudioService : IDisposable
    {
        private readonly GameObject _root;
        private readonly ProceduralAudioBank _bank;
        private readonly AudioSource _sfxSource;
        private readonly AudioSource _rollSource;
        private readonly AudioLowPassFilter _rollFilter;
        private readonly AudioSource _musicBuildSource;
        private readonly AudioSource _musicRaceSource;

        private bool _muted;
        private float _raceMusicBlend;
        private float _targetRaceBlend;
        private float _targetRollVol;

        public bool IsMuted => _muted;
        public ProceduralAudioBank Bank => _bank;

        public MatchAudioService(Transform parent, bool startMuted = false)
        {
            _muted = startMuted;
            _bank = new ProceduralAudioBank();
            _root = new GameObject("MatchAudioService");
            if (parent != null)
            {
                _root.transform.SetParent(parent, false);
            }

            _sfxSource = _root.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            var rollGo = new GameObject("MarbleRollLoop");
            rollGo.transform.SetParent(_root.transform, false);
            _rollSource = rollGo.AddComponent<AudioSource>();
            _rollSource.clip = _bank.RollLoop;
            _rollSource.loop = true;
            _rollSource.volume = 0f;
            _rollSource.playOnAwake = false;
            _rollFilter = rollGo.AddComponent<AudioLowPassFilter>();
            _rollFilter.cutoffFrequency = 420f;
            _rollSource.Play();

            var buildGo = new GameObject("MusicBuildLayer");
            buildGo.transform.SetParent(_root.transform, false);
            _musicBuildSource = buildGo.AddComponent<AudioSource>();
            _musicBuildSource.clip = _bank.MusicBuildLoop;
            _musicBuildSource.loop = true;
            _musicBuildSource.volume = _muted ? 0f : 0.20f;
            _musicBuildSource.playOnAwake = false;
            _musicBuildSource.Play();

            var raceGo = new GameObject("MusicRaceLayer");
            raceGo.transform.SetParent(_root.transform, false);
            _musicRaceSource = raceGo.AddComponent<AudioSource>();
            _musicRaceSource.clip = _bank.MusicRaceLoop;
            _musicRaceSource.loop = true;
            _musicRaceSource.volume = 0f;
            _musicRaceSource.playOnAwake = false;
            _musicRaceSource.Play();
        }

        public void SetMuted(bool muted)
        {
            _muted = muted;
            if (muted)
            {
                _rollSource.volume = 0f;
                _musicBuildSource.volume = 0f;
                _musicRaceSource.volume = 0f;
            }
        }

        public void Tick(float deltaTime, MatchPhase phase, float fastestMarbleSpeed)
        {
            _targetRaceBlend = phase == MatchPhase.RacePhase ? 1f : 0f;
            _raceMusicBlend = Mathf.MoveTowards(_raceMusicBlend, _targetRaceBlend, deltaTime * 2.2f);

            if (_muted)
            {
                _rollSource.volume = 0f;
                _musicBuildSource.volume = 0f;
                _musicRaceSource.volume = 0f;
                return;
            }

            float musicDuck = phase == MatchPhase.Paused ? 0.25f : 1f;
            _musicBuildSource.volume = (1f - _raceMusicBlend * 0.5f) * 0.18f * musicDuck;
            _musicRaceSource.volume = _raceMusicBlend * 0.22f * musicDuck;

            if (phase == MatchPhase.RacePhase && fastestMarbleSpeed > 0.2f)
            {
                float norm = Mathf.Clamp01(fastestMarbleSpeed / 12f);
                _targetRollVol = Mathf.Lerp(0.04f, 0.34f, norm);
                _rollSource.pitch = Mathf.Lerp(0.75f, 1.85f, norm);
                _rollFilter.cutoffFrequency = Mathf.Lerp(360f, 3600f, norm);
            }
            else
            {
                _targetRollVol = 0f;
            }

            _rollSource.volume = Mathf.MoveTowards(_rollSource.volume, _targetRollVol, deltaTime * 3.5f);
        }

        public void PlayHoverSnap(int layerY)
        {
            if (_muted || _bank.HoverTick == null) return;
            _sfxSource.pitch = 0.85f + Mathf.Clamp(layerY, 0, SimConstants.GridY - 1) * 0.08f;
            _sfxSource.PlayOneShot(_bank.HoverTick, 0.35f);
        }

        public void PlayPlaced() => PlayOneShot(_bank.PlaceClack, 0.72f, 1.0f);
        public void PlayRemoved() => PlayOneShot(_bank.RemoveWhoosh, 0.62f, 1.0f);
        public void PlayRejected() => PlayOneShot(_bank.RejectBuzz, 0.65f, 1.0f);
        public void PlayBoost() => PlayOneShot(_bank.BoostSweep, 0.70f, 1.05f);
        public void PlaySpring() => PlayOneShot(_bank.SpringBoing, 0.68f, 1.0f);
        public void PlayPortal() => PlayOneShot(_bank.PortalWarp, 0.72f, 1.0f);
        public void PlayBumper() => PlayOneShot(_bank.BumperPing, 0.58f, UnityEngine.Random.Range(0.95f, 1.12f));
        public void PlayFinish() => PlayOneShot(_bank.FinishChime, 0.85f, 1.0f);

        private void PlayOneShot(AudioClip clip, float volume, float pitch)
        {
            if (_muted || clip == null) return;
            _sfxSource.pitch = pitch;
            _sfxSource.PlayOneShot(clip, volume);
        }

        public void Dispose()
        {
            _bank?.Dispose();
            if (_root != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(_root);
                else UnityEngine.Object.DestroyImmediate(_root);
            }
        }
    }
}
