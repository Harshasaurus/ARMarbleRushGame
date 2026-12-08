using MarbleCraft.Sim;
using UnityEngine;

namespace MarbleCraft.Data
{
    /// <summary>Authoring asset defining a single modular MarbleCraft piece and its separated prefabs.</summary>
    [CreateAssetMenu(menuName = "MarbleCraft/Piece Definition")]
    public sealed class PieceDefinitionSO : ScriptableObject
    {
        /// <summary>Immutable slug ID used across persistence and Track Codes.</summary>
        [Tooltip("Immutable slug ID. Never rename or reuse once shipped.")]
        public string PieceId;

        /// <summary>Player-facing name shown in palette cards and tooltips.</summary>
        public string DisplayName;

        /// <summary>Palette tab category for this piece.</summary>
        public PieceCategory Category;

        /// <summary>Kinetic Point placement cost (must be >= 1).</summary>
        [Min(1)]
        public byte KpCost = 5;

        /// <summary>Per-player active limit (0 = unlimited up to board cap).</summary>
        public byte MaxPerPlayer;

        /// <summary>Local voxel cells occupied relative to origin at RotY = 0.</summary>
        [Header("Grid Footprint (Local, RotY = 0)")]
        public Vector3Int[] OccupiedOffsets = { Vector3Int.zero };

        /// <summary>Entry and exit connectivity ports relative to origin at RotY = 0.</summary>
        public SocketAuthoring[] Sockets = System.Array.Empty<SocketAuthoring>();

        /// <summary>Canonical physics collider prefab (must contain zero MeshRenderer or AudioSource components).</summary>
        [Header("Prefabs & Presentation")]
        public GameObject PhysicsColliderPrefab;

        /// <summary>Visual presentation prefab (must contain zero active Collider components).</summary>
        public GameObject VisualPrefab;

        /// <summary>Optional palette card sprite.</summary>
        public Sprite PaletteIcon;

        /// <summary>Optional audio cue triggered on placement.</summary>
        public AudioClip PlaceSfx;
    }
}
