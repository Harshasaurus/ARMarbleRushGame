namespace MarbleCraft.Sim
{
    /// <summary>Immutable socket definition describing an entry or exit port of a track piece.</summary>
    public readonly struct SocketDef
    {
        /// <summary>Local cell offset within OccupiedOffsets containing this socket.</summary>
        public readonly GridOffset CellOffset;

        /// <summary>Horizontal face(s) where a marble enters or exits this cell.</summary>
        public readonly SocketMask Face;

        /// <summary>Optional vertical step offset when traversing out of an exit socket.</summary>
        public readonly sbyte DeltaY;

        /// <summary>True if this port accepts incoming marbles; false if it emits outgoing marbles.</summary>
        public readonly bool IsEntry;

        /// <summary>True if vertical drop-in or all-side open catch is valid for this port.</summary>
        public readonly bool AcceptsDropIn;

        /// <summary>Creates a socket port specification.</summary>
        public SocketDef(GridOffset cellOffset, SocketMask face, bool isEntry, sbyte deltaY = 0, bool acceptsDropIn = false)
        {
            CellOffset = cellOffset;
            Face = face;
            IsEntry = isEntry;
            DeltaY = deltaY;
            AcceptsDropIn = acceptsDropIn;
        }
    }
}
