using System;
using UnityEngine;

namespace MarbleCraft.Presentation
{
    /// <summary>Pooled 3D dotted trajectory marker visualizer for the M3 2-second Peek Sim preview.</summary>
    public sealed class PeekTrajectoryView : MonoBehaviour
    {
        public const int MaxDots = 25;

        private readonly Transform[] _dots = new Transform[MaxDots];
        private ArenaMapper _mapper;
        private Material _dotMaterial;
        private bool _initialized;

        /// <summary>Pre-instantiates pooled sphere markers cleanly under this transform with zero colliders.</summary>
        public void Initialize(ArenaMapper mapper = null)
        {
            _mapper = mapper;
            if (_initialized)
            {
                return;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Sprites/Default");

            for (int i = 0; i < MaxDots; i++)
            {
                GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                dot.name = $"PeekDot_{i:D2}";
                Collider col = dot.GetComponent<Collider>();
                if (col != null)
                {
                    Destroy(col);
                }

                Renderer r = dot.GetComponent<Renderer>();
                if (_dotMaterial == null)
                {
                    Shader resolved = shader ?? r.sharedMaterial?.shader;
                    _dotMaterial = resolved != null ? new Material(resolved) : new Material(r.sharedMaterial);
                    _dotMaterial.color = new Color(0.24f, 0.95f, 0.92f, 0.90f);
                }

                dot.transform.SetParent(transform, false);
                dot.transform.localScale = Vector3.one * 0.14f;
                r.sharedMaterial = _dotMaterial;
                dot.SetActive(false);
                _dots[i] = dot.transform;
            }

            _initialized = true;
        }

        /// <summary>Positions active dots along sampled sim-space coordinates and hides unused dots.</summary>
        public void ShowSamples(Vector3[] simPositions, int count)
        {
            if (!_initialized)
            {
                Initialize(_mapper);
            }

            int clamped = simPositions == null ? 0 : Math.Min(count, MaxDots);
            for (int i = 0; i < MaxDots; i++)
            {
                Transform dot = _dots[i];
                if (i < clamped)
                {
                    dot.localPosition = _mapper != null
                        ? _mapper.SimToArenaLocal(simPositions[i])
                        : simPositions[i];
                    if (!dot.gameObject.activeSelf)
                    {
                        dot.gameObject.SetActive(true);
                    }
                }
                else if (dot.gameObject.activeSelf)
                {
                    dot.gameObject.SetActive(false);
                }
            }
        }

        /// <summary>Hides all peek trajectory markers without allocations.</summary>
        public void Hide()
        {
            if (!_initialized)
            {
                return;
            }

            for (int i = 0; i < MaxDots; i++)
            {
                if (_dots[i] != null && _dots[i].gameObject.activeSelf)
                {
                    _dots[i].gameObject.SetActive(false);
                }
            }
        }

        private void OnDestroy()
        {
            if (_dotMaterial != null)
            {
                Destroy(_dotMaterial);
                _dotMaterial = null;
            }
        }
    }
}
