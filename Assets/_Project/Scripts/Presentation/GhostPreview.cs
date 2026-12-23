using MarbleCraft.Sim;
using UnityEngine;

namespace MarbleCraft.Presentation
{
    /// <summary>Holographic cell cursor preview rendered at Arena-Local coordinates during BuildPhase.</summary>
    public sealed class GhostPreview
    {
        private const int MaxPreviewCells = 16;

        private readonly ArenaMapper _mapper;
        private readonly GameObject _box;
        private readonly Material _material;
        private readonly GameObject[] _extraCells = new GameObject[MaxPreviewCells];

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
            Shader shader = Shader.Find("MarbleCraft/URP/TrackPieceLit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Sprites/Default")
                ?? fallbackShader;

            _material = shader != null ? new Material(shader) : new Material(boxRenderer.sharedMaterial);
            ApplyGhostMaterialColor(MintValidColor);
            if (_material.HasProperty("_GhostMode"))
            {
                _material.SetFloat("_GhostMode", 1f);
                _material.SetFloat("_GhostPulseSpeed", 4.6f);
                _material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                _material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                _material.SetFloat("_ZWrite", 0f);
                _material.SetShaderPassEnabled("ShadowCaster", false);
                _material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            else if (_material.HasProperty("_Surface"))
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
                boxRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                boxRenderer.receiveShadows = false;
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

            for (int i = 0; i < MaxPreviewCells; i++)
            {
                GameObject extra = GameObject.CreatePrimitive(PrimitiveType.Cube);
                extra.name = $"BuildGhostCell_{i}";
                Collider extraCol = extra.GetComponent<Collider>();
                if (extraCol != null)
                {
                    Object.Destroy(extraCol);
                }

                extra.transform.SetParent(_box.transform, false);
                extra.transform.localScale = Vector3.one;
                extra.GetComponent<Renderer>().sharedMaterial = _material;
                extra.SetActive(false);
                _extraCells[i] = extra;
            }

            _box.SetActive(false);
        }

        /// <summary>Updates cursor cell position, full multi-cell footprint, rotation, and 4-state GDD color without heap allocations.</summary>
        public void SetPose(in PieceSpec spec, GridCoord cell, byte rotStepsY, bool visible, GhostState state)
        {
            SetPose(cell, rotStepsY, visible, state);
            if (!visible)
            {
                return;
            }

            GridOffset[] offsets = spec.IsValid ? spec.OccupiedOffsets : null;
            int activeExtras = 0;
            if (offsets != null)
            {
                for (int i = 0; i < offsets.Length && activeExtras < MaxPreviewCells; i++)
                {
                    GridOffset off = offsets[i];
                    if (off.X == 0 && off.Y == 0 && off.Z == 0)
                    {
                        continue;
                    }

                    GameObject extra = _extraCells[activeExtras++];
                    // _box has scale (0.94, 0.30, 0.94) so divide offset by box localScale to align cleanly in grid steps
                    extra.transform.localPosition = new Vector3(off.X / 0.94f, off.Y / 0.30f, off.Z / 0.94f);
                    extra.SetActive(true);
                }
            }

            for (int i = activeExtras; i < MaxPreviewCells; i++)
            {
                if (_extraCells[i].activeSelf)
                {
                    _extraCells[i].SetActive(false);
                }
            }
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

                for (int i = 0; i < MaxPreviewCells; i++)
                {
                    if (_extraCells[i].activeSelf)
                    {
                        _extraCells[i].SetActive(false);
                    }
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
                Color target = state switch
                {
                    GhostState.MintValidConnected => MintValidColor,
                    GhostState.CyanValidStandalone => CyanStandaloneColor,
                    GhostState.AmberLowSpeedWarning => AmberWarningColor,
                    _ => InvalidColor
                };
                ApplyGhostMaterialColor(target);
            }
        }

        private void ApplyGhostMaterialColor(Color color)
        {
            if (_material == null)
            {
                return;
            }

            if (_material.HasProperty("_GhostColor"))
            {
                _material.SetColor("_GhostColor", color);
            }

            _material.color = color;
        }

        /// <summary>Backwards-compatible binary overload mapping valid -> MintValidConnected, false -> RedInvalid.</summary>
        public void SetPose(GridCoord cell, byte rotStepsY, bool visible, bool valid)
            => SetPose(cell, rotStepsY, visible, valid ? GhostState.MintValidConnected : GhostState.RedInvalid);
    }
}
