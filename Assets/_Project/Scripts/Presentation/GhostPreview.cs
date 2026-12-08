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

        private static readonly Color ValidColor = new Color(0.10f, 0.90f, 0.74f, 0.45f);
        private static readonly Color InvalidColor = new Color(1.00f, 0.29f, 0.23f, 0.48f);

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

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            _material = new Material(shader) { color = ValidColor };
            _box.GetComponent<Renderer>().sharedMaterial = _material;
            _box.SetActive(false);
        }

        /// <summary>Updates cursor cell position, rotation, and valid/invalid tint.</summary>
        public void SetPose(GridCoord cell, byte rotStepsY, bool visible, bool valid)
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
            _box.transform.localRotation = Quaternion.Euler(0f, rotStepsY * 90f, 0f);
            _material.color = valid ? ValidColor : InvalidColor;
        }
    }
}
