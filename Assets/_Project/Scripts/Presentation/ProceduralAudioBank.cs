using System;
using UnityEngine;

namespace MarbleCraft.Presentation
{
    /// <summary>Zero-dependency procedural PCM synthesizer creating all M6 SFX and 2-layer dynamic music loops once on startup.</summary>
    public sealed class ProceduralAudioBank : IDisposable
    {
        private const int SampleRate = 22050;

        public readonly AudioClip HoverTick;
        public readonly AudioClip PlaceClack;
        public readonly AudioClip RemoveWhoosh;
        public readonly AudioClip RejectBuzz;
        public readonly AudioClip BoostSweep;
        public readonly AudioClip SpringBoing;
        public readonly AudioClip PortalWarp;
        public readonly AudioClip BumperPing;
        public readonly AudioClip FinishChime;
        public readonly AudioClip RollLoop;
        public readonly AudioClip MusicBuildLoop;
        public readonly AudioClip MusicRaceLoop;

        public ProceduralAudioBank()
        {
            HoverTick = CreateToneBurst("MC_HoverTick", 0.045f, 880f, 1120f, 0.25f, noiseMix: 0.15f);
            PlaceClack = CreateAcrylicClack("MC_PlaceClack");
            RemoveWhoosh = CreateToneBurst("MC_RemoveWhoosh", 0.14f, 640f, 180f, 0.24f, noiseMix: 0.45f);
            RejectBuzz = CreateDoubleBuzz("MC_RejectBuzz");
            BoostSweep = CreateToneBurst("MC_BoostSweep", 0.28f, 260f, 1080f, 0.30f, noiseMix: 0.12f);
            SpringBoing = CreateVibratoTone("MC_SpringBoing", 0.26f, 220f, 440f, 22f, 0.28f);
            PortalWarp = CreateVibratoTone("MC_PortalWarp", 0.34f, 680f, 1320f, 14f, 0.26f);
            BumperPing = CreateToneBurst("MC_BumperPing", 0.15f, 1240f, 820f, 0.28f, noiseMix: 0.05f);
            FinishChime = CreateFinishFanfare("MC_FinishChime");
            RollLoop = CreateRollLoop("MC_RollLoop", 1.2f);
            MusicBuildLoop = CreateBuildMusicLoop("MC_MusicBuild", 4.0f);
            MusicRaceLoop = CreateRaceMusicLoop("MC_MusicRace", 4.0f);
        }

        private static AudioClip CreateToneBurst(string name, float duration, float fStart, float fEnd, float gain, float noiseMix)
        {
            int samples = Mathf.Max(64, Mathf.RoundToInt(SampleRate * duration));
            var data = new float[samples];
            float phase = 0f;
            uint rng = 1234567u;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float freq = Mathf.Lerp(fStart, fEnd, t);
                phase += (2f * Mathf.PI * freq) / SampleRate;
                float env = Mathf.Sin(Mathf.Min(1f, t * 14f) * Mathf.PI * 0.5f) * (1f - t) * (1f - t);
                float noise = NextNoise(ref rng);
                data[i] = Mathf.Clamp((Mathf.Sin(phase) * (1f - noiseMix) + noise * noiseMix) * env * gain, -1f, 1f);
            }

            return BuildClip(name, data);
        }

        private static AudioClip CreateAcrylicClack(string name)
        {
            int samples = Mathf.RoundToInt(SampleRate * 0.11f);
            var data = new float[samples];
            uint rng = 777123u;
            float p1 = 0f, p2 = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                p1 += (2f * Mathf.PI * Mathf.Lerp(520f, 240f, t)) / SampleRate;
                p2 += (2f * Mathf.PI * 1680f) / SampleRate;
                float body = Mathf.Sin(p1) * Mathf.Exp(-t * 18f);
                float click = (Mathf.Sin(p2) * 0.6f + NextNoise(ref rng) * 0.4f) * Mathf.Exp(-t * 52f);
                data[i] = Mathf.Clamp((body * 0.42f + click * 0.35f), -1f, 1f);
            }

            return BuildClip(name, data);
        }

        private static AudioClip CreateDoubleBuzz(string name)
        {
            int samples = Mathf.RoundToInt(SampleRate * 0.24f);
            var data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float sec = i / (float)SampleRate;
                bool active = (sec < 0.09f) || (sec >= 0.13f && sec < 0.22f);
                if (!active) continue;
                phase += (2f * Mathf.PI * 150f) / SampleRate;
                float sq = Mathf.Sin(phase) >= 0f ? 0.55f : -0.55f;
                data[i] = (sq * 0.5f + Mathf.Sin(phase * 1.02f) * 0.5f) * 0.28f;
            }

            return BuildClip(name, data);
        }

        private static AudioClip CreateVibratoTone(string name, float duration, float fStart, float fEnd, float vibHz, float gain)
        {
            int samples = Mathf.RoundToInt(SampleRate * duration);
            var data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float sec = i / (float)SampleRate;
                float freq = Mathf.Lerp(fStart, fEnd, t) + Mathf.Sin(sec * 2f * Mathf.PI * vibHz) * 38f;
                phase += (2f * Mathf.PI * freq) / SampleRate;
                float env = (1f - t) * Mathf.Clamp01(t * 20f);
                data[i] = Mathf.Sin(phase) * env * gain;
            }

            return BuildClip(name, data);
        }

        private static AudioClip CreateFinishFanfare(string name)
        {
            int samples = Mathf.RoundToInt(SampleRate * 0.65f);
            var data = new float[samples];
            float[] freqs = { 523.25f, 659.25f, 783.99f, 1046.5f }; // C5-E5-G5-C6
            float[] starts = { 0f, 0.08f, 0.16f, 0.26f };

            for (int n = 0; n < freqs.Length; n++)
            {
                float phase = 0f;
                int s0 = Mathf.RoundToInt(starts[n] * SampleRate);
                for (int i = s0; i < samples; i++)
                {
                    float localSec = (i - s0) / (float)SampleRate;
                    phase += (2f * Mathf.PI * freqs[n]) / SampleRate;
                    float env = Mathf.Exp(-localSec * 5.2f) * Mathf.Clamp01(localSec * 60f);
                    data[i] += (Mathf.Sin(phase) + 0.25f * Mathf.Sin(phase * 2f)) * env * 0.18f;
                }
            }

            for (int i = 0; i < samples; i++) data[i] = Mathf.Clamp(data[i], -1f, 1f);
            return BuildClip(name, data);
        }

        private static AudioClip CreateRollLoop(string name, float duration)
        {
            int samples = Mathf.RoundToInt(SampleRate * duration);
            var data = new float[samples];
            uint rng = 424242u;
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float n = NextNoise(ref rng);
                lp += (n - lp) * 0.14f;
                float rumble = Mathf.Sin(i * 2f * Mathf.PI * 62f / SampleRate) * 0.12f;
                data[i] = Mathf.Clamp((lp * 0.35f + rumble) * 0.65f, -1f, 1f);
            }

            return BuildClip(name, data);
        }

        private static AudioClip CreateBuildMusicLoop(string name, float duration)
        {
            int samples = Mathf.RoundToInt(SampleRate * duration);
            var data = new float[samples];
            float[] chord = { 220f, 261.63f, 329.63f, 392f }; // Am7 warm ambient bed
            for (int i = 0; i < samples; i++)
            {
                float sec = i / (float)SampleRate;
                float pulse = 0.65f + 0.35f * Mathf.Sin(sec * Mathf.PI * 1.0f);
                float sum = 0f;
                for (int c = 0; c < chord.Length; c++)
                {
                    sum += Mathf.Sin(2f * Mathf.PI * chord[c] * sec) * 0.032f;
                }

                data[i] = sum * pulse;
            }

            return BuildClip(name, data);
        }

        private static AudioClip CreateRaceMusicLoop(string name, float duration)
        {
            int samples = Mathf.RoundToInt(SampleRate * duration);
            var data = new float[samples];
            float[] arp = { 220f, 261.63f, 329.63f, 440f, 329.63f, 392f, 493.88f, 392f };
            float stepDur = 0.25f;
            for (int i = 0; i < samples; i++)
            {
                float sec = i / (float)SampleRate;
                int step = Mathf.FloorToInt(sec / stepDur) % arp.Length;
                float local = sec % stepDur;
                float env = Mathf.Exp(-local * 8.5f);
                float lead = Mathf.Sin(2f * Mathf.PI * arp[step] * sec) * env * 0.075f;
                float bassBeat = (local < 0.12f) ? Mathf.Sin(2f * Mathf.PI * 110f * sec) * (1f - local / 0.12f) * 0.06f : 0f;
                data[i] = Mathf.Clamp(lead + bassBeat, -1f, 1f);
            }

            return BuildClip(name, data);
        }

        private static float NextNoise(ref uint state)
        {
            state = state * 1664525u + 1013904223u;
            return ((state & 0xFFFFu) / 32767.5f) - 1f;
        }

        private static AudioClip BuildClip(string name, float[] samples)
        {
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        public void Dispose()
        {
            DestroyClip(HoverTick);
            DestroyClip(PlaceClack);
            DestroyClip(RemoveWhoosh);
            DestroyClip(RejectBuzz);
            DestroyClip(BoostSweep);
            DestroyClip(SpringBoing);
            DestroyClip(PortalWarp);
            DestroyClip(BumperPing);
            DestroyClip(FinishChime);
            DestroyClip(RollLoop);
            DestroyClip(MusicBuildLoop);
            DestroyClip(MusicRaceLoop);
        }

        private static void DestroyClip(AudioClip clip)
        {
            if (clip == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(clip);
            else UnityEngine.Object.DestroyImmediate(clip);
        }
    }
}
