using UnityEngine;

namespace MarbleCraft.AR
{
    /// <summary>Renders the M0 0.80m x 0.40m x 0.50m AR Spike wire bounding box using zero-allocation LineRenderers.</summary>
    public sealed class ArenaWireBoxVisualizer : MonoBehaviour
    {
        [SerializeField] private float _widthMeters = 0.80f;
        [SerializeField] private float _heightMeters = 0.40f;
        [SerializeField] private float _depthMeters = 0.50f;
        [SerializeField] private Color _candidateColor = new Color(0.15f, 0.78f, 0.85f, 0.95f);
        [SerializeField] private Color _lockedColor = new Color(0.18f, 0.90f, 0.62f, 1.0f);

        private LineRenderer _boxEdges;
        private LineRenderer _floorCrossX;
        private LineRenderer _floorCrossZ;
        private Material _lineMat;

        private void Awake()
        {
            Shader s = Shader.Find("Sprites/Default")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Lit");
            if (s != null)
            {
                _lineMat = new Material(s);
            }
            _boxEdges = CreateRenderer("WireBoxEdges", 16, 0.006f);
            _floorCrossX = CreateRenderer("FloorCenterCrossX", 2, 0.004f);
            _floorCrossZ = CreateRenderer("FloorCenterCrossZ", 2, 0.004f);
            RebuildGeometry();
            ApplyStateColor(OriginState.Searching);
        }

        private void OnDestroy()
        {
            if (_lineMat != null)
            {
                Destroy(_lineMat);
            }
        }

        /// <summary>Updates dimensions in meters proportionally from canonical renderScale [0.035..0.065] and rebuilds lines.</summary>
        public void ApplyRenderScale(float renderScale)
        {
            float clamped = Mathf.Clamp(renderScale, 0.035f, 0.065f);
            _widthMeters = 16f * clamped;
            _depthMeters = 10f * clamped;
            _heightMeters = 8f * clamped;
            if (_boxEdges != null)
            {
                RebuildGeometry();
            }
        }

        /// <summary>Synchronizes world position and rotation when mounted on a separate unscaled preview transform.</summary>
        public void SyncTransform(Transform source)
        {
            if (source != null)
            {
                transform.SetPositionAndRotation(source.position, source.rotation);
            }
        }

        /// <summary>Updates wire box visibility and color to match current OriginState.</summary>
        public void ApplyStateColor(OriginState state)
        {
            bool visible = state == OriginState.Candidate || state == OriginState.Locked;
            Color c = state == OriginState.Locked ? _lockedColor : _candidateColor;
            SetLineState(_boxEdges, visible, c);
            SetLineState(_floorCrossX, visible, c);
            SetLineState(_floorCrossZ, visible, c);
        }

        private static void SetLineState(LineRenderer lr, bool visible, Color color)
        {
            if (lr == null)
            {
                return;
            }

            lr.enabled = visible;
            lr.startColor = color;
            lr.endColor = color;
        }

        private LineRenderer CreateRenderer(string childName, int pointCount, float width)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = false;
            lr.positionCount = pointCount;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.material = _lineMat;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        private void RebuildGeometry()
        {
            float hx = _widthMeters * 0.5f;
            float hz = _depthMeters * 0.5f;
            float h = _heightMeters;

            // Single continuous polyline tracing base rectangle, 4 pillars, and top rectangle
            Vector3[] pts =
            {
                new Vector3(-hx, 0f, -hz),
                new Vector3( hx, 0f, -hz),
                new Vector3( hx, 0f,  hz),
                new Vector3(-hx, 0f,  hz),
                new Vector3(-hx, 0f, -hz),
                new Vector3(-hx,  h, -hz),
                new Vector3( hx,  h, -hz),
                new Vector3( hx, 0f, -hz),
                new Vector3( hx,  h, -hz),
                new Vector3( hx,  h,  hz),
                new Vector3( hx, 0f,  hz),
                new Vector3( hx,  h,  hz),
                new Vector3(-hx,  h,  hz),
                new Vector3(-hx, 0f,  hz),
                new Vector3(-hx,  h,  hz),
                new Vector3(-hx,  h, -hz)
            };
            _boxEdges.SetPositions(pts);

            _floorCrossX.SetPositions(new[]
            {
                new Vector3(-hx, 0.002f, 0f),
                new Vector3( hx, 0.002f, 0f)
            });
            _floorCrossZ.SetPositions(new[]
            {
                new Vector3(0f, 0.002f,  hz),
                new Vector3(0f, 0.002f, -hz)
            });
        }
    }
}
