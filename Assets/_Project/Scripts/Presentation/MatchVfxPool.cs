using System;
using MarbleCraft.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace MarbleCraft.Presentation
{
    /// <summary>Zero-allocation pooled VFX for placement rings, booster surges, portal warps, bumper sparks, and finish confetti.</summary>
    public sealed class MatchVfxPool : IDisposable
    {
        private const int MaxRings = 16;
        private const int MaxParticles = 32;

        private struct RingVfx
        {
            public bool Active;
            public GameObject Go;
            public Material Mat;
            public Color Color;
            public float Age;
            public float Duration;
            public float StartScale;
            public float EndScale;
        }

        private struct ParticleVfx
        {
            public bool Active;
            public GameObject Go;
            public Material Mat;
            public Color Color;
            public Vector3 Pos;
            public Vector3 Vel;
            public Vector3 Spin;
            public float Age;
            public float Duration;
            public float Size;
        }

        private readonly ArenaMapper _mapper;
        private readonly GameObject _root;
        private readonly RingVfx[] _rings = new RingVfx[MaxRings];
        private readonly ParticleVfx[] _particles = new ParticleVfx[MaxParticles];

        private static readonly Color[] ConfettiPalette =
        {
            new Color(0.18f, 0.56f, 1.00f, 1f),
            new Color(0.95f, 0.30f, 0.25f, 1f),
            new Color(0.22f, 0.94f, 0.56f, 1f),
            new Color(1.00f, 0.82f, 0.22f, 1f),
            new Color(0.17f, 0.96f, 0.93f, 1f)
        };

        public int ActiveRingCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _rings.Length; i++) if (_rings[i].Active) c++;
                return c;
            }
        }

        public int ActiveParticleCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _particles.Length; i++) if (_particles[i].Active) c++;
                return c;
            }
        }

        public MatchVfxPool(ArenaMapper mapper, Transform parent)
        {
            _mapper = mapper;
            _root = new GameObject("MatchVfxPool");
            if (parent != null)
            {
                _root.transform.SetParent(parent, false);
            }

            Shader shader = Shader.Find("Sprites/Default")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Standard");
            Mesh ringMesh = AccessibilityTrimMesh.GetHexRingMesh();

            for (int i = 0; i < MaxRings; i++)
            {
                var go = new GameObject($"VfxRing_{i}");
                go.transform.SetParent(_root.transform, false);
                MeshFilter mf = go.AddComponent<MeshFilter>();
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mf.sharedMesh = ringMesh;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                var mat = shader != null ? new Material(shader) : new Material(mr.sharedMaterial);
                mr.sharedMaterial = mat;
                go.SetActive(false);
                _rings[i] = new RingVfx { Go = go, Mat = mat };
            }

            for (int i = 0; i < MaxParticles; i++)
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = $"VfxParticle_{i}";
                Collider col = go.GetComponent<Collider>();
                if (col != null)
                {
                    if (Application.isPlaying) UnityEngine.Object.Destroy(col);
                    else UnityEngine.Object.DestroyImmediate(col);
                }

                go.transform.SetParent(_root.transform, false);
                MeshRenderer mr = go.GetComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                var mat = shader != null ? new Material(shader) : new Material(mr.sharedMaterial);
                mr.sharedMaterial = mat;
                go.SetActive(false);
                _particles[i] = new ParticleVfx { Go = go, Mat = mat };
            }
        }

        public void SpawnPlacePulse(GridCoord cell)
            => SpawnRing(_mapper.SimToArenaLocal(_mapper.GridOriginToSim(cell) + new Vector3(0f, 0.14f, 0f)), new Color(0.18f, 0.96f, 0.80f, 0.95f), 0.35f, 1.05f, 0.36f);

        public void SpawnRemovePulse(GridCoord cell)
            => SpawnRing(_mapper.SimToArenaLocal(_mapper.GridOriginToSim(cell) + new Vector3(0f, 0.14f, 0f)), new Color(0.95f, 0.42f, 0.34f, 0.90f), 0.95f, 0.25f, 0.28f);

        public void SpawnBoostBurst(Vector3 simPos)
            => SpawnRing(_mapper.SimToArenaLocal(simPos), new Color(1.00f, 0.82f, 0.22f, 0.98f), 0.28f, 1.35f, 0.32f);

        public void SpawnPortalWarp(Vector3 simPos)
            => SpawnRing(_mapper.SimToArenaLocal(simPos), new Color(0.76f, 0.38f, 1.00f, 0.98f), 0.20f, 1.65f, 0.46f);

        public void SpawnBumperSparks(Vector3 simPos)
        {
            Vector3 localPos = _mapper.SimToArenaLocal(simPos);
            SpawnRing(localPos, new Color(1.00f, 0.65f, 0.20f, 0.92f), 0.22f, 0.92f, 0.22f);
            SpawnBurst(localPos, count: 6, speed: 3.4f, size: 0.16f, duration: 0.35f, useConfettiPalette: false);
        }

        public void SpawnFinishConfetti(Vector3 simPos)
        {
            Vector3 localPos = _mapper.SimToArenaLocal(simPos);
            SpawnRing(localPos, new Color(1.00f, 0.86f, 0.26f, 1.0f), 0.40f, 2.40f, 0.72f);
            SpawnBurst(localPos, count: 24, speed: 4.8f, size: 0.22f, duration: 1.45f, useConfettiPalette: true);
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return;

            for (int i = 0; i < MaxRings; i++)
            {
                if (!_rings[i].Active) continue;
                ref RingVfx r = ref _rings[i];
                r.Age += deltaTime;
                if (r.Age >= r.Duration)
                {
                    r.Active = false;
                    r.Go.SetActive(false);
                    continue;
                }

                float t = r.Age / r.Duration;
                float eased = 1f - (1f - t) * (1f - t);
                float scale = Mathf.Lerp(r.StartScale, r.EndScale, eased);
                r.Go.transform.localScale = Vector3.one * scale;
                Color c = r.Color;
                c.a *= 1f - t;
                r.Mat.color = c;
            }

            for (int i = 0; i < MaxParticles; i++)
            {
                if (!_particles[i].Active) continue;
                ref ParticleVfx p = ref _particles[i];
                p.Age += deltaTime;
                if (p.Age >= p.Duration)
                {
                    p.Active = false;
                    p.Go.SetActive(false);
                    continue;
                }

                p.Vel.y -= 8.2f * deltaTime;
                p.Pos += p.Vel * deltaTime;
                p.Go.transform.localPosition = p.Pos;
                p.Go.transform.Rotate(p.Spin * deltaTime, Space.Self);
                float t = p.Age / p.Duration;
                Color c = p.Color;
                c.a = 1f - t * t;
                p.Mat.color = c;
            }
        }

        private void SpawnRing(Vector3 localPos, Color color, float startScale, float endScale, float duration)
        {
            int slot = -1;
            float oldest = -1f;
            for (int i = 0; i < MaxRings; i++)
            {
                if (!_rings[i].Active)
                {
                    slot = i;
                    break;
                }

                if (_rings[i].Age > oldest)
                {
                    oldest = _rings[i].Age;
                    slot = i;
                }
            }

            if (slot < 0) return;
            ref RingVfx r = ref _rings[slot];
            r.Active = true;
            r.Age = 0f;
            r.Duration = duration;
            r.StartScale = startScale;
            r.EndScale = endScale;
            r.Color = color;
            r.Go.transform.localPosition = localPos;
            r.Go.transform.localScale = Vector3.one * startScale;
            r.Mat.color = color;
            r.Go.SetActive(true);
        }

        private void SpawnBurst(Vector3 localPos, int count, float speed, float size, float duration, bool useConfettiPalette)
        {
            int spawned = 0;
            for (int i = 0; i < MaxParticles && spawned < count; i++)
            {
                if (_particles[i].Active) continue;
                ref ParticleVfx p = ref _particles[i];
                p.Active = true;
                p.Age = 0f;
                p.Duration = duration * UnityEngine.Random.Range(0.75f, 1.15f);
                p.Size = size;
                p.Pos = localPos;
                float angle = (Mathf.PI * 2f * spawned) / Mathf.Max(1, count) + UnityEngine.Random.Range(-0.25f, 0.25f);
                float horiz = speed * UnityEngine.Random.Range(0.45f, 1.0f);
                p.Vel = new Vector3(Mathf.Cos(angle) * horiz, speed * UnityEngine.Random.Range(0.7f, 1.35f), Mathf.Sin(angle) * horiz);
                p.Spin = new Vector3(UnityEngine.Random.Range(-280f, 280f), UnityEngine.Random.Range(-280f, 280f), UnityEngine.Random.Range(-280f, 280f));
                p.Color = useConfettiPalette
                    ? ConfettiPalette[spawned % ConfettiPalette.Length]
                    : new Color(1.00f, 0.72f, 0.25f, 1f);
                p.Go.transform.localPosition = p.Pos;
                p.Go.transform.localScale = Vector3.one * size;
                p.Mat.color = p.Color;
                p.Go.SetActive(true);
                spawned++;
            }
        }

        public void Dispose()
        {
            for (int i = 0; i < MaxRings; i++)
            {
                if (_rings[i].Mat != null) DestroyObj(_rings[i].Mat);
            }

            for (int i = 0; i < MaxParticles; i++)
            {
                if (_particles[i].Mat != null) DestroyObj(_particles[i].Mat);
            }

            if (_root != null) DestroyObj(_root);
        }

        private static void DestroyObj(UnityEngine.Object obj)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }
    }
}
