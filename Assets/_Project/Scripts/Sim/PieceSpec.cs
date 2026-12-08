namespace MarbleCraft.Sim
{
    /// <summary>Pure-C# immutable piece specification consumed by MarbleCraft.Sim.</summary>
    public readonly struct PieceSpec
    {
        /// <summary>Sorted index matching PieceRegistrySO and binary Track Codes.</summary>
        public readonly ushort PaletteIndex;

        /// <summary>Immutable slug identifier (for example, ramp_gentle).</summary>
        public readonly string PieceId;

        /// <summary>Palette category for UI filtering.</summary>
        public readonly PieceCategory Category;

        /// <summary>Kinetic Point placement cost (100% refunded on owned removal).</summary>
        public readonly byte KpCost;

        /// <summary>Maximum instances allowed per player (0 = unlimited up to board/player cap).</summary>
        public readonly byte MaxPerPlayer;

        /// <summary>Cells occupied relative to origin at RotY = 0.</summary>
        public readonly GridOffset[] OccupiedOffsets;

        /// <summary>Entry and exit ports relative to origin at RotY = 0.</summary>
        public readonly SocketDef[] Sockets;

        /// <summary>True when this specification contains valid required fields.</summary>
        public bool IsValid => !string.IsNullOrWhiteSpace(PieceId)
            && KpCost > 0
            && OccupiedOffsets != null
            && OccupiedOffsets.Length > 0;

        /// <summary>Creates a pure-simulation piece specification.</summary>
        public PieceSpec(
            ushort paletteIndex,
            string pieceId,
            PieceCategory category,
            byte kpCost,
            byte maxPerPlayer,
            GridOffset[] occupiedOffsets,
            SocketDef[] sockets)
        {
            PaletteIndex = paletteIndex;
            PieceId = pieceId;
            Category = category;
            KpCost = kpCost;
            MaxPerPlayer = maxPerPlayer;
            OccupiedOffsets = occupiedOffsets;
            Sockets = sockets;
        }
    }
}
