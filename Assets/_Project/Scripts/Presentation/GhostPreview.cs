using MarbleCraft.Sim;
using UnityEngine;

namespace MarbleCraft.Presentation
{
    /// <summary>Holographic cell cursor preview rendered at Arena-Local coordinates during BuildPhase.</summary>
    public sealed class GhostPreview
    {
        private readonly ArenaMapper _mapper;
        private readonly GameObject _box;
        private readonly Material _material;

        private static readonly Color MintValidColor = new Color(0.10f, 0.92f, 0.74f, 0.48f);
        private static readonly Color CyanStandaloneColor = new Color(0.15f, 0.85f, 0.96f, 0.44f);
        private static readonly Color AmberWarningColor = new Color(1.00f, 0.68f, 0.14f, 0.50f);
        private static readonly Color InvalidColor = new Color(1.00f, 0.29f, 0.23f, 0.52f);

        private GhostState _lastState = (GhostState)255;

        /// <summary>Initializes translucent build cursor visual under parent transform.</summary>
        public GhostPreview(ArenaMapper mapper, Transform parent)
        {
            _mapper = mapper;
            _box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _box.name = "BuildGhostCursor";
            Collider col = _box.GetComponent<Collider>();
            if (col != null)
            {
                Object.Destroy(col);
            }

            _box.transform.SetParent(parent, false);
            _box.transform.localScale = new Vector3(0.94f, 0.30f, 0.94f);

            Renderer boxRenderer = _box.GetComponent<Renderer>();
            Shader fallbackShader = boxRenderer != null && boxRenderer.sharedMaterial != null
                ? boxRenderer.sharedMaterial.shader
                : null;
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Sprites/Default")
                ?? fallbackShader;

            _material = shader != null ? new Material(shader) : new Material(boxRenderer.sharedMaterial);
            _material.color = MintValidColor;
            if (_material.HasProperty("_Surface"))
            {
                _material.SetFloat("_Surface", 1f);
                _material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                _material.SetInt("_ZWrite", 0);
                _material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }

            if (boxRenderer != null)
            {
                boxRenderer.sharedMaterial = _material;
            }

            // Directional exit arrow indicator pointing along local +X so 0/90/180/270 rotations read clearly.
            GameObject arrow = GameObject.CreatePrimitive(PrimitiveType.Cube);
            arrow.name = "ExitDirectionBar";
            Collider arrowCol = arrow.GetComponent<Collider>();
            if (arrowCol != null)
            {
                Object.Destroy(arrowCol);
            }

            arrow.transform.SetParent(_box.transform, false);
            arrow.transform.localPosition = new Vector3(0.32f, 0.35f, 0f);
            arrow.transform.localScale = new Vector3(0.36f, 0.32f, 0.26f);
            arrow.GetComponent<Renderer>().sharedMaterial = _material;

            _box.SetActive(false);
        }

        /// <summary>Updates cursor cell position, rotation, and 4-state GDD color without heap allocations.</summary>
        public void SetPose(GridCoord cell, byte rotStepsY, bool visible, GhostState state)
        {
            if (!visible)
            {
                if (_box.activeSelf)
                {
                    _box.SetActive(false);
                }

                return;
            }

            if (!_box.activeSelf)
            {
                _box.SetActive(true);
            }

            Vector3 simPos = _mapper.GridOriginToSim(cell) + new Vector3(0f, 0.16f, 0f);
            _box.transform.localPosition = _mapper.SimToArenaLocal(simPos);
            _box.transform.localRotation = Quaternion.Euler(0f, GridRotation.NormalizeSteps(rotStepsY) * 90f, 0f);

            if (state != _lastState)
            {
                _lastState = state;
                _material.color = state switch
                {
                    GhostState.MintValidConnected => MintValidColor,
                    GhostState.CyanValidStandalone => CyanStandaloneColor,
                    GhostState.AmberLowSpeedWarning => AmberWarningColor,
                    _ => InvalidColor
                };
            }
        }

        /// <summary>Backwards-compatible binary overload mapping valid -> MintValidConnected, false -> RedInvalid.</summary>
        public void SetPose(GridCoord cell, byte rotStepsY, bool visible, bool valid)
            => SetPose(cell, rotStepsY, visible, valid ? GhostState.MintValidConnected : GhostState.RedInvalid);
    }
}
