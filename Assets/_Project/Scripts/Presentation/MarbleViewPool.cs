using UnityEngine;
using UnityEngine.Rendering;

namespace MarbleCraft.Presentation
{
    /// <summary>Zero-allocation pool rendering up to 4 marbles with clear-coat shader, team TrailRenderers, and colorblind-safe crests.</summary>
    public sealed class MarbleViewPool
    {
        private readonly ArenaMapper _mapper;
        private readonly GameObject[] _views = new GameObject[4];
        private readonly Material[] _mats = new Material[4];
        private readonly Renderer[] _renderers = new Renderer[4];
        private readonly TrailRenderer[] _trails = new TrailRenderer[4];
        private readonly Material[] _trailMats = new Material[4];
        private readonly GameObject[] _crests = new GameObject[4];
        private readonly Vector3[] _lastLocalPos = new Vector3[4];
        private readonly bool[] _hadPos = new bool[4];

        /// <summary>Pre-allocates 4 visual marble spheres beneath parent transform.</summary>
        public MarbleViewPool(ArenaMapper mapper, Transform parent, Shader litShader = null)
        {
            _mapper = mapper;
            Shader shader = litShader != null
                ? litShader
                : (Shader.Find("MarbleCraft/URP/TrackPieceLit")
                   ?? Shader.Find("Universal Render Pipeline/Lit")
                   ?? Shader.Find("Standard"));
            Shader trailShader = Shader.Find("Sprites/Default")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? shader;

            Color[] colors =
            {
                new Color(0.18f, 0.56f, 1.00f, 1f), // P1 Azure
                new Color(0.95f, 0.30f, 0.25f, 1f), // P2 Coral
                new Color(0.28f, 0.95f, 0.62f, 1f), // Slot 3 Mint
                new Color(1.00f, 0.80f, 0.20f, 1f)  // Slot 4 Amber
            };

            Color[] rimColors =
            {
                new Color(0.45f, 0.95f, 1.00f, 1f),
                new Color(1.00f, 0.72f, 0.56f, 1f),
                new Color(0.65f, 1.00f, 0.82f, 1f),
                new Color(1.00f, 0.95f, 0.55f, 1f)
            };

            for (int i = 0; i < _views.Length; i++)
            {
                GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.name = $"MarbleView_{i}";
                Collider col = sphere.GetComponent<Collider>();
                if (col != null)
                {
                    Object.Destroy(col);
                }

                sphere.transform.SetParent(parent, false);
                sphere.transform.localScale = Vector3.one * 0.52f;
                Renderer r = sphere.GetComponent<Renderer>();
                Shader resolved = shader ?? r.sharedMaterial?.shader;
                var mat = resolved != null ? new Material(resolved) : new Material(r.sharedMaterial);
                mat.color = colors[i];
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", colors[i]);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.94f);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.32f);
                if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", rimColors[i]);
                if (mat.HasProperty("_RimPower")) mat.SetFloat("_RimPower", 2.4f);
                if (mat.HasProperty("_RimIntensity")) mat.SetFloat("_RimIntensity", 0.78f);
                r.sharedMaterial = mat;

                // Pooled team-colored TrailRenderer
                var trail = sphere.AddComponent<TrailRenderer>();
                trail.time = 0.28f;
                trail.minVertexDistance = 0.04f;
                trail.startWidth = 0.022f;
                trail.endWidth = 0.002f;
                trail.shadowCastingMode = ShadowCastingMode.Off;
                trail.receiveShadows = false;
                if (trailShader != null)
                {
                    var tMat = new Material(trailShader);
                    Color tc = colors[i];
                    tc.a = 0.85f;
                    tMat.color = tc;
                    trail.sharedMaterial = tMat;
                    _trailMats[i] = tMat;
                }

                var grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(rimColors[i], 0f), new GradientColorKey(colors[i], 0.55f), new GradientColorKey(colors[i], 1f) },
                    new[] { new GradientAlphaKey(0.88f, 0f), new GradientAlphaKey(0.42f, 0.5f), new GradientAlphaKey(0f, 1f) });
                trail.colorGradient = grad;

                // Accessibility trim crest (even slots = flat hexagonal halo ring; odd slots = rotated diamond stripe)
                GameObject crest = CreateAccessibilityCrest(i, rimColors[i], trailShader);
                crest.transform.SetParent(sphere.transform, false);
                _crests[i] = crest;

                sphere.SetActive(false);

                _views[i] = sphere;
                _mats[i] = mat;
                _renderers[i] = r;
                _trails[i] = trail;
            }
        }

        /// <summary>Updates marble slot visual transform, trail boost pulse, and respawn trail reset zero-alloc.</summary>
        public void UpdateMarble(int index, Vector3 simPos, Quaternion simRot, bool active, bool boosting, bool respawning)
        {
            if (index < 0 || index >= _views.Length || _views[index] == null)
            {
                return;
            }

            GameObject go = _views[index];
            TrailRenderer trail = _trails[index];
            if (!active)
            {
                if (go.activeSelf)
                {
                    trail?.Clear();
                    go.SetActive(false);
                }

                _hadPos[index] = false;
                return;
            }

            Vector3 newLocalPos = _mapper.SimToArenaLocal(simPos);
            bool teleported = _hadPos[index] && Vector3.Distance(newLocalPos, _lastLocalPos[index]) > 1.4f;

            if (!go.activeSelf)
            {
                go.transform.localPosition = newLocalPos;
                go.transform.localRotation = simRot;
                trail?.Clear();
                go.SetActive(true);
            }
            else
            {
                go.transform.localPosition = newLocalPos;
                go.transform.localRotation = simRot;
                if (teleported || respawning)
                {
                    trail?.Clear();
                }
            }

            _lastLocalPos[index] = newLocalPos;
            _hadPos[index] = true;

            float pulse = boosting ? 0.58f : (respawning ? 0.36f : 0.52f);
            go.transform.localScale = Vector3.one * pulse;

            if (trail != null)
            {
                float renderScale = Mathf.Max(0.02f, _mapper.RenderScale);
                float baseWidth = renderScale * 0.42f;
                trail.startWidth = boosting ? baseWidth * 1.65f : baseWidth;
                trail.time = boosting ? 0.44f : 0.24f;
                trail.emitting = !respawning;
            }

            if (_mats[index] != null && _mats[index].HasProperty("_RimIntensity"))
            {
                _mats[index].SetFloat("_RimIntensity", boosting ? 1.45f : 0.78f);
            }
        }

        /// <summary>Hides all marble views and clears trails cleanly when returning to BuildPhase.</summary>
        public void HideAll()
        {
            for (int i = 0; i < _views.Length; i++)
            {
                if (_trails[i] != null)
                {
                    _trails[i].Clear();
                }

                if (_views[i] != null && _views[i].activeSelf)
                {
                    _views[i].SetActive(false);
                }

                _hadPos[i] = false;
            }
        }

        private static GameObject CreateAccessibilityCrest(int slotIndex, Color color, Shader shader)
        {
            var go = new GameObject($"AccessibilityCrest_{slotIndex}");
            MeshFilter mf = go.AddComponent<MeshFilter>();
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mf.sharedMesh = slotIndex % 2 == 0
                ? AccessibilityTrimMesh.GetHexRingMesh()
                : AccessibilityTrimMesh.GetDiamondMesh();

            if (shader != null)
            {
                var mat = new Material(shader) { color = color };
                mr.sharedMaterial = mat;
            }

            go.transform.localPosition = slotIndex % 2 == 0 ? Vector3.zero : new Vector3(0f, 0.54f, 0f);
            go.transform.localScale = slotIndex % 2 == 0 ? Vector3.one * 0.62f : Vector3.one * 0.36f;
            return go;
        }
    }
}
