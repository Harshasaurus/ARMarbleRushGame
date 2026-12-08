using UnityEngine;

namespace MarbleCraft.Presentation
{
    /// <summary>Zero-allocation pool rendering up to 4 marbles inside Arena-Local space from canonical sim poses.</summary>
    public sealed class MarbleViewPool
    {
        private readonly ArenaMapper _mapper;
        private readonly GameObject[] _views = new GameObject[4];
        private readonly Material[] _mats = new Material[4];
        private readonly Renderer[] _renderers = new Renderer[4];

        /// <summary>Pre-allocates 4 visual marble spheres beneath parent transform.</summary>
        public MarbleViewPool(ArenaMapper mapper, Transform parent, Shader litShader = null)
        {
            _mapper = mapper;
            Shader shader = litShader != null ? litShader : (Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));

            Color[] colors =
            {
                new Color(0.14f, 0.88f, 0.96f, 1f),
                new Color(1.00f, 0.44f, 0.24f, 1f),
                new Color(0.28f, 0.95f, 0.62f, 1f),
                new Color(1.00f, 0.80f, 0.20f, 1f)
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
                r.sharedMaterial = mat;
                sphere.SetActive(false);

                _views[i] = sphere;
                _mats[i] = mat;
                _renderers[i] = r;
            }
        }

        /// <summary>Updates marble slot visual transform and boost/respawn state zero-alloc.</summary>
        public void UpdateMarble(int index, Vector3 simPos, Quaternion simRot, bool active, bool boosting, bool respawning)
        {
            if (index < 0 || index >= _views.Length || _views[index] == null)
            {
                return;
            }

            GameObject go = _views[index];
            if (!active)
            {
                if (go.activeSelf)
                {
                    go.SetActive(false);
                }

                return;
            }

            if (!go.activeSelf)
            {
                go.SetActive(true);
            }

            go.transform.localPosition = _mapper.SimToArenaLocal(simPos);
            go.transform.localRotation = simRot;
            float pulse = boosting ? 0.58f : (respawning ? 0.36f : 0.52f);
            go.transform.localScale = Vector3.one * pulse;
        }

        /// <summary>Hides all marble views cleanly when returning to BuildPhase.</summary>
        public void HideAll()
        {
            for (int i = 0; i < _views.Length; i++)
            {
                if (_views[i] != null && _views[i].activeSelf)
                {
                    _views[i].SetActive(false);
                }
            }
        }
    }
}
