using System;

namespace MarbleCraft.Sim
{
    /// <summary>Immutable integer offset relative to a piece origin cell at RotY = 0.</summary>
    public readonly struct GridOffset : IEquatable<GridOffset>
    {
        /// <summary>Local X offset.</summary>
        public readonly sbyte X;

        /// <summary>Local Y offset.</summary>
        public readonly sbyte Y;

        /// <summary>Local Z offset.</summary>
        public readonly sbyte Z;

        /// <summary>Creates an integer cell offset.</summary>
        public GridOffset(int x, int y, int z)
        {
            X = (sbyte)x;
            Y = (sbyte)y;
            Z = (sbyte)z;
        }

        /// <inheritdoc />
        public bool Equals(GridOffset other) => X == other.X && Y == other.Y && Z == other.Z;

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is GridOffset other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => (X * 397) ^ (Y * 31) ^ Z;

        /// <summary>Returns true when two offsets are equal.</summary>
        public static bool operator ==(GridOffset left, GridOffset right) => left.Equals(right);

        /// <summary>Returns true when two offsets differ.</summary>
        public static bool operator !=(GridOffset left, GridOffset right) => !left.Equals(right);
    }
}
