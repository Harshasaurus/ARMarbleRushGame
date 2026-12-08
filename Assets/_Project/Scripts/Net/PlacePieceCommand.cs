namespace MarbleCraft.Net
{
    /// <summary>Compact command payload requesting placement of a piece at an integer grid cell.</summary>
    public readonly struct PlacePieceCommand
    {
        public readonly ushort PaletteIndex;
        public readonly byte X;
        public readonly byte Y;
        public readonly byte Z;
        public readonly byte RotStepsY;
        public readonly byte OwnerSlot;
        public readonly byte Flags;

        /// <summary>Creates a build placement command.</summary>
        public PlacePieceCommand(ushort paletteIndex, byte x, byte y, byte z, byte rotStepsY, byte ownerSlot, byte flags = 0)
        {
            PaletteIndex = paletteIndex;
            X = x;
            Y = y;
            Z = z;
            RotStepsY = rotStepsY;
            OwnerSlot = ownerSlot;
            Flags = flags;
        }
    }
}
