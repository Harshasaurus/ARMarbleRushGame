using System;

namespace MarbleCraft.Sim
{
    /// <summary>Compact immutable placement record stored in TrackData, GridWorld, and TrackCodeCodec.</summary>
    public readonly struct PlacedPieceRecord : IEquatable<PlacedPieceRecord>
    {
        /// <summary>Palette index referencing PieceRegistrySO / PieceSpec[].</summary>
        public readonly ushort PaletteIndex;

        /// <summary>Grid X origin coordinate [0..15].</summary>
        public readonly byte X;

        /// <summary>Grid Y origin coordinate [0..7].</summary>
        public readonly byte Y;

        /// <summary>Grid Z origin coordinate [0..9].</summary>
        public readonly byte Z;

        /// <summary>90-degree Y-axis rotation steps [0..3].</summary>
        public readonly byte RotStepsY;

        /// <summary>Slot owning this piece (0 = Preset, 1 = Player A, 2 = Player B).</summary>
        public readonly byte OwnerSlot;

        /// <summary>Variant or link channel bits (e.g., portal link ID or splitter state).</summary>
        public readonly byte Flags;

        /// <summary>Origin grid coordinate helper.</summary>
        public GridCoord Origin => new GridCoord(X, Y, Z);

        /// <summary>Creates a compact placed piece record.</summary>
        public PlacedPieceRecord(
            ushort paletteIndex,
            byte x,
            byte y,
            byte z,
            byte rotStepsY,
            byte ownerSlot,
            byte flags = 0)
        {
            PaletteIndex = paletteIndex;
            X = x;
            Y = y;
            Z = z;
            RotStepsY = (byte)(rotStepsY & 3);
            OwnerSlot = ownerSlot;
            Flags = flags;
        }

        /// <summary>Returns a copy with updated Y rotation steps.</summary>
        public PlacedPieceRecord WithRotation(byte rotStepsY)
            => new PlacedPieceRecord(PaletteIndex, X, Y, Z, rotStepsY, OwnerSlot, Flags);

        /// <inheritdoc />
        public bool Equals(PlacedPieceRecord other)
        {
            return PaletteIndex == other.PaletteIndex
                && X == other.X
                && Y == other.Y
                && Z == other.Z
                && RotStepsY == other.RotStepsY
                && OwnerSlot == other.OwnerSlot
                && Flags == other.Flags;
        }

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is PlacedPieceRecord other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode()
        {
            unchecked
            {
                int hash = PaletteIndex;
                hash = (hash * 397) ^ X;
                hash = (hash * 397) ^ Y;
                hash = (hash * 397) ^ Z;
                hash = (hash * 397) ^ RotStepsY;
                hash = (hash * 397) ^ OwnerSlot;
                hash = (hash * 397) ^ Flags;
                return hash;
            }
        }
    }
}
