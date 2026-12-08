namespace MarbleCraft.Sim
{
    /// <summary>Compact cell occupancy metadata stored per grid voxel.</summary>
    public readonly struct CellOccupant
    {
        /// <summary>Empty occupant sentinel value.</summary>
        public static readonly CellOccupant Empty = new CellOccupant(false, -1, 0, 0, 0);

        /// <summary>True when a piece covers this voxel.</summary>
        public readonly bool IsOccupied;

        /// <summary>Index inside GridWorld active record array, or -1 if empty.</summary>
        public readonly int RecordIndex;

        /// <summary>Palette index of the occupying piece.</summary>
        public readonly ushort PaletteIndex;

        /// <summary>Owner slot (0 = Preset, 1 = Player A, 2 = Player B).</summary>
        public readonly byte OwnerSlot;

        /// <summary>90-degree Y rotation steps of the occupying piece.</summary>
        public readonly byte RotStepsY;

        /// <summary>Creates a cell occupant snapshot.</summary>
        public CellOccupant(bool isOccupied, int recordIndex, ushort paletteIndex, byte ownerSlot, byte rotStepsY)
        {
            IsOccupied = isOccupied;
            RecordIndex = recordIndex;
            PaletteIndex = paletteIndex;
            OwnerSlot = ownerSlot;
            RotStepsY = rotStepsY;
        }
    }
}
