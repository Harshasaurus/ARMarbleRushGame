using System;

namespace MarbleCraft.Sim
{
    /// <summary>Immutable integer voxel coordinate inside the 16 x 8 x 10 canonical grid.</summary>
    public readonly struct GridCoord : IEquatable<GridCoord>
    {
        /// <summary>X coordinate along the race direction [0..15].</summary>
        public readonly int X;

        /// <summary>Vertical elevation layer [0..7].</summary>
        public readonly int Y;

        /// <summary>Lateral lane coordinate [0..9].</summary>
        public readonly int Z;

        /// <summary>Creates a canonical voxel coordinate.</summary>
        public GridCoord(int x, int y, int z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        /// <summary>Returns true if this coordinate lies strictly inside the canonical 16 x 8 x 10 grid.</summary>
        public bool IsInBounds()
        {
            return X >= 0 && X < SimConstants.GridX
                && Y >= 0 && Y < SimConstants.GridY
                && Z >= 0 && Z < SimConstants.GridZ;
        }

        /// <summary>Offsets this coordinate by integer cell deltas.</summary>
        public GridCoord Offset(int dx, int dy, int dz) => new GridCoord(X + dx, Y + dy, Z + dz);

        /// <inheritdoc />
        public bool Equals(GridCoord other) => X == other.X && Y == other.Y && Z == other.Z;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is GridCoord other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => (X * 397) ^ (Y * 31) ^ Z;

        /// <summary>Returns formatted grid coordinates.</summary>
        public override string ToString() => $"({X}, {Y}, {Z})";
    }
}
