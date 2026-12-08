using System;
using MarbleCraft.Sim;
using UnityEngine;

namespace MarbleCraft.Data
{
    /// <summary>Unity Inspector-friendly socket authoring payload baked to SocketDef.</summary>
    [Serializable]
    public struct SocketAuthoring
    {
        /// <summary>Local cell offset within OccupiedOffsets hosting this socket.</summary>
        public Vector3Int CellOffset;

        /// <summary>Horizontal voxel faces open for entry or exit.</summary>
        public SocketMask Face;

        /// <summary>True for incoming marble port; false for outgoing port.</summary>
        public bool IsEntry;

        /// <summary>Optional vertical exit step delta (-1, 0, +1).</summary>
        public sbyte DeltaY;

        /// <summary>True if vertical drop-in from air above is accepted.</summary>
        public bool AcceptsDropIn;
    }
}
