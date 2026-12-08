namespace MarbleCraft.Sim
{
    /// <summary>Zero-allocation Undo/Redo ring stack for BuildPhase and TrackEditor sandbox mutations.</summary>
    public sealed class TrackUndoHistory
    {
        private const int Capacity = 256;

        private readonly TrackEditAction[] _buffer = new TrackEditAction[Capacity];
        private int _count;
        private int _cursor;

        /// <summary>True when at least one recorded edit can be undone.</summary>
        public bool CanUndo => _cursor > 0;

        /// <summary>True when an undone edit can be re-applied.</summary>
        public bool CanRedo => _cursor < _count;

        /// <summary>Clears all recorded history without allocating.</summary>
        public void Clear()
        {
            _count = 0;
            _cursor = 0;
        }

        /// <summary>Appraises a successful placement/removal/rotation and truncates any stale redo branch.</summary>
        public void Push(in TrackEditAction action)
        {
            if (action.Kind == TrackEditActionKind.None)
            {
                return;
            }

            if (_cursor < Capacity)
            {
                _buffer[_cursor++] = action;
                _count = _cursor;
                return;
            }

            // Shift down by 1 when capacity saturates so most recent 256 edits stay undoable
            for (int i = 1; i < Capacity; i++)
            {
                _buffer[i - 1] = _buffer[i];
            }

            _buffer[Capacity - 1] = action;
            _cursor = Capacity;
            _count = Capacity;
        }

        /// <summary>Undoes the top edit via PlacementValidator without charging rate limit.</summary>
        public PlacementResult TryUndo(PlacementValidator validator, MatchPhase currentPhase)
        {
            if (validator == null || !CanUndo)
            {
                return PlacementResult.Fail(RejectReason.InvalidPiece, 0);
            }

            TrackEditAction action = _buffer[_cursor - 1];
            PlacementResult res;
            switch (action.Kind)
            {
                case TrackEditActionKind.Placed:
                    res = validator.TryRemove(action.Record.Origin, action.Record.OwnerSlot, currentPhase);
                    break;
                case TrackEditActionKind.Removed:
                    res = validator.TryPlace(
                        action.Record.PaletteIndex,
                        action.Record.Origin,
                        action.Record.RotStepsY,
                        action.Record.OwnerSlot,
                        action.Record.Flags,
                        currentPhase);
                    break;
                case TrackEditActionKind.Rotated:
                    res = validator.TryRotate(
                        action.Record.Origin,
                        action.PreviousRotStepsY,
                        action.Record.OwnerSlot,
                        currentPhase);
                    break;
                default:
                    res = PlacementResult.Fail(RejectReason.InvalidPiece, 0);
                    break;
            }

            if (res.Accepted)
            {
                _cursor--;
            }

            return res;
        }

        /// <summary>Re-applies the next undone edit via PlacementValidator without charging rate limit.</summary>
        public PlacementResult TryRedo(PlacementValidator validator, MatchPhase currentPhase)
        {
            if (validator == null || !CanRedo)
            {
                return PlacementResult.Fail(RejectReason.InvalidPiece, 0);
            }

            TrackEditAction action = _buffer[_cursor];
            PlacementResult res;
            switch (action.Kind)
            {
                case TrackEditActionKind.Placed:
                    res = validator.TryPlace(
                        action.Record.PaletteIndex,
                        action.Record.Origin,
                        action.Record.RotStepsY,
                        action.Record.OwnerSlot,
                        action.Record.Flags,
                        currentPhase);
                    break;
                case TrackEditActionKind.Removed:
                    res = validator.TryRemove(action.Record.Origin, action.Record.OwnerSlot, currentPhase);
                    break;
                case TrackEditActionKind.Rotated:
                    res = validator.TryRotate(
                        action.Record.Origin,
                        action.Record.RotStepsY,
                        action.Record.OwnerSlot,
                        currentPhase);
                    break;
                default:
                    res = PlacementResult.Fail(RejectReason.InvalidPiece, 0);
                    break;
            }

            if (res.Accepted)
            {
                _cursor++;
            }

            return res;
        }
    }
}
