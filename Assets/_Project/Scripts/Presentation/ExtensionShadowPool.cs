using System.Collections.Generic;
using MarbleCraft.Data;
using MarbleCraft.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace MarbleCraft.Presentation
{
    /// <summary>Renders translucent silhouette shadow previews for open-end track piece extensions and supports tap raycasting.</summary>
    public sealed class ExtensionShadowPool
    {
        public const int MaxShadowSlots = 8;

        private readonly ArenaMapper _mapper;
        private readonly Transform _parent;
        private readonly Material _idleMaterial;
        private readonly Material _highlightMaterial;

        private PieceRegistrySO _registry;
        private VisualHitPart[][] _hitBoxesByPalette;
        private Stack<GameObject>[] _pools;

        private readonly ExtensionCandidate[] _activeCandidates = new ExtensionCandidate[MaxShadowSlots];
        private readonly GameObject[] _activeInstances = new GameObject[MaxShadowSlots];
        private int _activeCount;
        private int _highlightedIndex = -1;

        /// <summary>Number of currently visible open-end extension shadow previews.</summary>
        public int ActiveCount => _activeCount;

        /// <summary>Creates an extension shadow pool under parent ArenaRoot.</summary>
        public ExtensionShadowPool(ArenaMapper mapper, Transform parent)
        {
            _mapper = mapper;
            _parent = parent;
            _idleMaterial = CreateTranslucentMaterial(new Color(0.18f, 0.86f, 0.98f, 0.34f));
            _highlightMaterial = CreateTranslucentMaterial(new Color(0.14f, 0.96f, 0.72f, 0.58f));
        }

        /// <summary>Initializes per-palette hit boxes and prewarms shadow pools.</summary>
        public void Initialize(PieceRegistrySO registry, int prewarmPerPiece = 1)
        {
            HideAll();
            _registry = registry;
            if (registry == null || registry.Pieces == null)
            {
                _pools = System.Array.Empty<Stack<GameObject>>();
                _hitBoxesByPalette = System.Array.Empty<VisualHitPart[]>();
                return;
            }

            _pools = new Stack<GameObject>[registry.Pieces.Length];
            _hitBoxesByPalette = new VisualHitPart[registry.Pieces.Length][];

            for (int i = 0; i < registry.Pieces.Length; i++)
            {
                _pools[i] = new Stack<GameObject>(prewarmPerPiece);
                PieceDefinitionSO def = registry.Pieces[i];
                if (def == null || def.VisualPrefab == null)
                {
                    _hitBoxesByPalette[i] = System.Array.Empty<VisualHitPart>();
                    continue;
                }

                _hitBoxesByPalette[i] = VisualRaycaster.BuildHitParts(def.VisualPrefab);
                for (int k = 0; k < prewarmPerPiece; k++)
                {
                    GameObject go = CreateShadowInstance(def.VisualPrefab);
                    go.SetActive(false);
                    _pools[i].Push(go);
                }
            }
        }

        /// <summary>Updates visible shadow previews to match candidates[0..count-1].</summary>
        public void SetCandidates(ExtensionCandidate[] candidates, int count, int highlightedIndex = -1)
        {
            HideAll();
            if (candidates == null || count <= 0)
            {
                return;
            }

            int limit = Mathf.Min(count, MaxShadowSlots);
            for (int i = 0; i < limit; i++)
            {
                ExtensionCandidate cand = candidates[i];
                GameObject go = Rent(cand.PaletteIndex);
                if (go == null)
                {
                    continue;
                }

                Vector3 simOrigin = _mapper.GridOriginToSim(cand.Origin);
                go.transform.localPosition = _mapper.SimToArenaLocal(simOrigin);
                go.transform.localRotation = Quaternion.Euler(0f, cand.RotStepsY * 90f, 0f);
                go.transform.localScale = Vector3.one;
                ApplyMaterial(go, i == highlightedIndex ? _highlightMaterial : _idleMaterial);
                go.SetActive(true);

                _activeCandidates[_activeCount] = cand;
                _activeInstances[_activeCount] = go;
                _activeCount++;
            }

            _highlightedIndex = highlightedIndex;
        }

        /// <summary>Highlights a specific active shadow preview index without reallocating instances.</summary>
        public void SetHighlighted(int candidateIndex)
        {
            if (candidateIndex == _highlightedIndex)
            {
                return;
            }

            _highlightedIndex = candidateIndex;
            for (int i = 0; i < _activeCount; i++)
            {
                if (_activeInstances[i] != null)
                {
                    ApplyMaterial(_activeInstances[i], i == candidateIndex ? _highlightMaterial : _idleMaterial);
                }
            }
        }

        /// <summary>Returns candidate at index if valid.</summary>
        public bool TryGetCandidate(int index, out ExtensionCandidate candidate)
        {
            if (index >= 0 && index < _activeCount)
            {
                candidate = _activeCandidates[index];
                return true;
            }

            candidate = default;
            return false;
        }

        /// <summary>Hides and returns all active shadow instances to pools.</summary>
        public void HideAll()
        {
            for (int i = 0; i < _activeCount; i++)
            {
                ReturnToPool(_activeCandidates[i].PaletteIndex, _activeInstances[i]);
                _activeInstances[i] = null;
                _activeCandidates[i] = default;
            }

            _activeCount = 0;
            _highlightedIndex = -1;
        }

        /// <summary>Zero-allocation raycast against currently shown open-end extension shadow previews.</summary>
        public bool TryRaycastShadow(Ray worldRay, out int candidateIndex, out float hitDistance)
        {
            candidateIndex = -1;
            hitDistance = float.PositiveInfinity;
            if (_activeCount <= 0 || _hitBoxesByPalette == null)
            {
                return false;
            }

            for (int i = 0; i < _activeCount; i++)
            {
                GameObject go = _activeInstances[i];
                ushort palette = _activeCandidates[i].PaletteIndex;
                if (go == null || !go.activeInHierarchy || palette >= _hitBoxesByPalette.Length)
                {
                    continue;
                }

                if (VisualRaycaster.TryIntersectInstance(worldRay, go.transform, _hitBoxesByPalette[palette], ref hitDistance))
                {
                    candidateIndex = i;
                }
            }

            return candidateIndex >= 0;
        }

        private GameObject Rent(ushort paletteIndex)
        {
            if (_pools == null || paletteIndex >= _pools.Length)
            {
                return null;
            }

            if (_pools[paletteIndex].Count > 0)
            {
                return _pools[paletteIndex].Pop();
            }

            PieceDefinitionSO def = _registry.Pieces[paletteIndex];
            return def != null && def.VisualPrefab != null ? CreateShadowInstance(def.VisualPrefab) : null;
        }

        private void ReturnToPool(ushort paletteIndex, GameObject go)
        {
            if (go == null)
            {
                return;
            }

            go.SetActive(false);
            if (_pools != null && paletteIndex < _pools.Length)
            {
                _pools[paletteIndex].Push(go);
            }
            else
            {
                Object.Destroy(go);
            }
        }

        private GameObject CreateShadowInstance(GameObject visualPrefab)
        {
            GameObject go = Object.Instantiate(visualPrefab, _parent, false);
            go.name = $"{visualPrefab.name}_Shadow";
            ApplyMaterial(go, _idleMaterial);
            return go;
        }

        private static void ApplyMaterial(GameObject root, Material mat)
        {
            if (root == null || mat == null)
            {
                return;
            }

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].sharedMaterial = mat;
                renderers[i].shadowCastingMode = ShadowCastingMode.Off;
                renderers[i].receiveShadows = false;
            }
        }

        private static Material CreateTranslucentMaterial(Color color)
        {
            GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Renderer r = tmp.GetComponent<Renderer>();
            Shader fallback = r != null && r.sharedMaterial != null ? r.sharedMaterial.shader : null;
            Object.DestroyImmediate(tmp);

            Shader shader = Shader.Find("MarbleCraft/URP/TrackPieceLit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Sprites/Default")
                ?? fallback;

            Material mat = shader != null ? new Material(shader) : new Material(fallback);
            if (mat.HasProperty("_GhostMode"))
            {
                mat.SetFloat("_GhostMode", 1f);
                mat.SetColor("_GhostColor", color);
                mat.SetFloat("_GhostPulseSpeed", 3.6f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.SetShaderPassEnabled("ShadowCaster", false);
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            else if (mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.renderQueue = (int)RenderQueue.Transparent;
            }

            mat.color = color;
            return mat;
        }
    }
}
