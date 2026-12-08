using System;

namespace MarbleCraft.Sim
{
    /// <summary>Bitmask of horizontal voxel cell faces used for socket connectivity.</summary>
    [Flags]
    public enum SocketMask : byte
    {
        None = 0,
        PosX = 1,
        NegX = 2,
        PosZ = 4,
        NegZ = 8
    }
}
