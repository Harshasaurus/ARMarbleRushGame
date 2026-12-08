namespace MarbleCraft.Sim
{
    /// <summary>Zero-allocation validator enforcing phases, bounds, halos, budgets, ownership, and reachability.</summary>
    public sealed class PlacementValidator
    {
        private readonly GridWorld _world;
        private readonly PieceSpec[] _specs;
        private readonly SolvabilityBfs _bfs;
        private readonly CommandRateLimiter _rateLimiter;
        private bool _unlimitedBudget;

        /// <summary>True when placement skips KP charges and refunds (e.g., Track Editor sandbox).</summary>
        public bool UnlimitedBudget => _unlimitedBudget;

        /// <summary>Enables or disables KP budget charges without mutating existing GridWorld KP counts.</summary>
        public void SetUnlimitedBudget(bool unlimited) => _unlimitedBudget = unlimited;

        /// <summary>Creates a validator bound to a canonical GridWorld and baked PieceSpec lookup.</summary>
        public PlacementValidator(
            GridWorld world,
            PieceSpec[] specs,
            SolvabilityBfs bfs = null,
            CommandRateLimiter rateLimiter = null)
        {
            _world = world;
            _specs = specs;
            _bfs = bfs ?? new SolvabilityBfs();
            _rateLimiter = rateLimiter ?? new CommandRateLimiter();
        }

        /// <summary>Validates and applies a piece placement atomically during an active build phase.</summary>
        public PlacementResult TryPlace(
            ushort paletteIndex,
            GridCoord origin,
            byte rotStepsY,
            byte ownerSlot,
            byte flags,
            MatchPhase currentPhase,
            double nowSec = -1.0)
        {
            int currentKp = _world.GetOwnerKp(ownerSlot);

            if (!IsBuildPhase(currentPhase))
            {
                return PlacementResult.Fail(RejectReason.WrongPhase, currentKp);
            }

            if (_specs == null || paletteIndex >= _specs.Length || !_specs[paletteIndex].IsValid)
            {
                return PlacementResult.Fail(RejectReason.InvalidPiece, currentKp);
            }

            if (nowSec >= 0.0 && !_rateLimiter.TryConsume(ownerSlot, nowSec))
            {
                return PlacementResult.Fail(RejectReason.RateLimited, currentKp);
            }

            PieceSpec spec = _specs[paletteIndex];
            byte normalizedRot = GridRotation.NormalizeSteps(rotStepsY);

            GridOffset[] offsets = spec.OccupiedOffsets;
            for (int i = 0; i < offsets.Length; i++)
            {
                GridCoord cell = GridRotation.LocalToWorld(origin, offsets[i], normalizedRot);
                if (!cell.IsInBounds() || !_world.IsOwnerCellAllowed(ownerSlot, cell))
                {
                    return PlacementResult.Fail(RejectReason.OutOfBounds, currentKp);
                }

                if (GridWorld.IsProtectedHalo(cell))
                {
                    return PlacementResult.Fail(RejectReason.ProtectedHalo, currentKp);
                }

                if (_world.IsOccupied(cell))
                {
                    return PlacementResult.Fail(RejectReason.CellOccupied, currentKp);
                }
            }

            if (_world.TotalPieceCount >= SimConstants.MaxBoardPieces)
            {
                return PlacementResult.Fail(RejectReason.PieceCap, currentKp);
            }

            if (ownerSlot != 0 && _world.GetOwnerPieceCount(ownerSlot) >= SimConstants.MaxPiecesPerPlayer)
            {
                return PlacementResult.Fail(RejectReason.PieceCap, currentKp);
            }

            if (spec.MaxPerPlayer > 0 && _world.GetOwnerPaletteCount(ownerSlot, paletteIndex) >= spec.MaxPerPlayer)
            {
                return PlacementResult.Fail(RejectReason.PieceCap, currentKp);
            }

            if (ownerSlot != 0 && !_unlimitedBudget && currentKp < spec.KpCost)
            {
                return PlacementResult.Fail(RejectReason.InsufficientKP, currentKp);
            }

            var record = new PlacedPieceRecord(
                paletteIndex,
                (byte)origin.X,
                (byte)origin.Y,
                (byte)origin.Z,
                normalizedRot,
                ownerSlot,
                flags);

            int slot = _world.InsertRecordRaw(record, spec);
            if (slot < 0)
            {
                return PlacementResult.Fail(RejectReason.PieceCap, currentKp);
            }

            if (!_bfs.CanReachFinish(_world, _specs))
            {
                _world.RemoveRecordRaw(slot, spec);
                return PlacementResult.Fail(RejectReason.BlocksFinish, currentKp);
            }

            if (ownerSlot != 0 && !_unlimitedBudget)
            {
                _world.AddOwnerKp(ownerSlot, -spec.KpCost);
            }

            return PlacementResult.Success(_world.GetOwnerKp(ownerSlot), slot);
        }

        /// <summary>Evaluates whether placing a piece at origin/rotStepsY would succeed without mutating state or rate limiter.</summary>
        public RejectReason PreviewPlacement(
            ushort paletteIndex,
            GridCoord origin,
            byte rotStepsY,
            byte ownerSlot)
        {
            if (_specs == null || paletteIndex >= _specs.Length || !_specs[paletteIndex].IsValid)
            {
                return RejectReason.InvalidPiece;
            }

            PieceSpec spec = _specs[paletteIndex];
            byte normalizedRot = GridRotation.NormalizeSteps(rotStepsY);
            GridOffset[] offsets = spec.OccupiedOffsets;
            for (int i = 0; i < offsets.Length; i++)
            {
                GridCoord cell = GridRotation.LocalToWorld(origin, offsets[i], normalizedRot);
                if (!cell.IsInBounds() || !_world.IsOwnerCellAllowed(ownerSlot, cell))
                {
                    return RejectReason.OutOfBounds;
                }

                if (GridWorld.IsProtectedHalo(cell))
                {
                    return RejectReason.ProtectedHalo;
                }

                if (_world.IsOccupied(cell))
                {
                    return RejectReason.CellOccupied;
                }
            }

            if (_world.TotalPieceCount >= SimConstants.MaxBoardPieces)
            {
                return RejectReason.PieceCap;
            }

            if (ownerSlot != 0 && _world.GetOwnerPieceCount(ownerSlot) >= SimConstants.MaxPiecesPerPlayer)
            {
                return RejectReason.PieceCap;
            }

            if (spec.MaxPerPlayer > 0 && _world.GetOwnerPaletteCount(ownerSlot, paletteIndex) >= spec.MaxPerPlayer)
            {
                return RejectReason.PieceCap;
            }

            if (ownerSlot != 0 && !_unlimitedBudget && _world.GetOwnerKp(ownerSlot) < spec.KpCost)
            {
                return RejectReason.InsufficientKP;
            }

            return RejectReason.None;
        }

        /// <summary>Validates and removes an owned piece at cellCoord, refunding 100% of KP during build phase.</summary>
        public PlacementResult TryRemove(
            GridCoord cellCoord,
            byte requesterSlot,
            MatchPhase currentPhase,
            double nowSec = -1.0)
        {
            int currentKp = _world.GetOwnerKp(requesterSlot);

            if (!IsBuildPhase(currentPhase))
            {
                return PlacementResult.Fail(RejectReason.WrongPhase, currentKp);
            }

            if (!cellCoord.IsInBounds())
            {
                return PlacementResult.Fail(RejectReason.OutOfBounds, currentKp);
            }

            if (nowSec >= 0.0 && !_rateLimiter.TryConsume(requesterSlot, nowSec))
            {
                return PlacementResult.Fail(RejectReason.RateLimited, currentKp);
            }

            CellOccupant occ = _world.GetCellUnsafe(cellCoord.X, cellCoord.Y, cellCoord.Z);
            if (!occ.IsOccupied || !_world.IsRecordSlotActive(occ.RecordIndex))
            {
                return PlacementResult.Fail(RejectReason.InvalidPiece, currentKp);
            }

            if (occ.OwnerSlot == 0 || occ.OwnerSlot != requesterSlot)
            {
                return PlacementResult.Fail(RejectReason.NotOwner, currentKp);
            }

            PieceSpec spec = _specs[occ.PaletteIndex];
            int removedSlot = occ.RecordIndex;
            _world.RemoveRecordRaw(removedSlot, spec);
            if (!_unlimitedBudget)
            {
                _world.AddOwnerKp(requesterSlot, spec.KpCost);
            }

            return PlacementResult.Success(_world.GetOwnerKp(requesterSlot), removedSlot);
        }

        /// <summary>Validates and updates rotation of an owned piece atomically without charging KP.</summary>
        public PlacementResult TryRotate(
            GridCoord cellCoord,
            byte newRotStepsY,
            byte requesterSlot,
            MatchPhase currentPhase,
            double nowSec = -1.0)
        {
            int currentKp = _world.GetOwnerKp(requesterSlot);

            if (!IsBuildPhase(currentPhase))
            {
                return PlacementResult.Fail(RejectReason.WrongPhase, currentKp);
            }

            if (!cellCoord.IsInBounds())
            {
                return PlacementResult.Fail(RejectReason.OutOfBounds, currentKp);
            }

            if (nowSec >= 0.0 && !_rateLimiter.TryConsume(requesterSlot, nowSec))
            {
                return PlacementResult.Fail(RejectReason.RateLimited, currentKp);
            }

            CellOccupant occ = _world.GetCellUnsafe(cellCoord.X, cellCoord.Y, cellCoord.Z);
            if (!occ.IsOccupied || !_world.IsRecordSlotActive(occ.RecordIndex))
            {
                return PlacementResult.Fail(RejectReason.InvalidPiece, currentKp);
            }

            if (occ.OwnerSlot == 0 || occ.OwnerSlot != requesterSlot)
            {
                return PlacementResult.Fail(RejectReason.NotOwner, currentKp);
            }

            int slot = occ.RecordIndex;
            PlacedPieceRecord oldRecord = _world.GetRecordAtSlot(slot);
            PieceSpec spec = _specs[oldRecord.PaletteIndex];
            byte normalizedRot = GridRotation.NormalizeSteps(newRotStepsY);

            if (normalizedRot == oldRecord.RotStepsY)
            {
                return PlacementResult.Success(currentKp, slot);
            }

            _world.ClearRecordCells(oldRecord, spec);

            GridCoord origin = oldRecord.Origin;
            GridOffset[] offsets = spec.OccupiedOffsets;
            RejectReason failure = RejectReason.None;

            for (int i = 0; i < offsets.Length; i++)
            {
                GridCoord cell = GridRotation.LocalToWorld(origin, offsets[i], normalizedRot);
                if (!cell.IsInBounds() || !_world.IsOwnerCellAllowed(requesterSlot, cell))
                {
                    failure = RejectReason.OutOfBounds;
                    break;
                }

                if (GridWorld.IsProtectedHalo(cell))
                {
                    failure = RejectReason.ProtectedHalo;
                    break;
                }

                if (_world.IsOccupied(cell))
                {
                    failure = RejectReason.CellOccupied;
                    break;
                }
            }

            if (failure != RejectReason.None)
            {
                _world.WriteRecordCells(slot, oldRecord, spec);
                return PlacementResult.Fail(failure, currentKp);
            }

            _world.UpdateRecordRotationRaw(slot, normalizedRot, spec);
            if (!_bfs.CanReachFinish(_world, _specs))
            {
                _world.ClearRecordCells(oldRecord.WithRotation(normalizedRot), spec);
                _world.UpdateRecordRotationRaw(slot, oldRecord.RotStepsY, spec);
                return PlacementResult.Fail(RejectReason.BlocksFinish, currentKp);
            }

            return PlacementResult.Success(currentKp, slot);
        }

        private static bool IsBuildPhase(MatchPhase phase)
            => phase == MatchPhase.BuildPhase || phase == MatchPhase.UpgradeBuildPhase;
    }
}
