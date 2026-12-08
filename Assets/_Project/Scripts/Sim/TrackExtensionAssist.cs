namespace MarbleCraft.Sim
{
    /// <summary>Represents a validated same-piece open-end extension placement anchored from an existing piece.</summary>
    public readonly struct ExtensionCandidate
    {
        public readonly ushort PaletteIndex;
        public readonly GridCoord Origin;
        public readonly byte RotStepsY;
        public readonly byte Flags;
        public readonly bool IsForwardExit;

        public ExtensionCandidate(ushort paletteIndex, GridCoord origin, byte rotStepsY, byte flags, bool isForwardExit)
        {
            PaletteIndex = paletteIndex;
            Origin = origin;
            RotStepsY = GridRotation.NormalizeSteps(rotStepsY);
            Flags = flags;
            IsForwardExit = isForwardExit;
        }
    }

    /// <summary>Zero-allocation solver finding valid open-end extensions that attach a candidate piece onto an anchor piece.</summary>
    public static class TrackExtensionAssist
    {
        private static readonly SocketMask[] CardinalFaces =
        {
            SocketMask.PosX,
            SocketMask.NegX,
            SocketMask.PosZ,
            SocketMask.NegZ
        };

        /// <summary>Populates outCandidates with up to outCandidates.Length unique valid open-end same-piece extensions, forward exits first.</summary>
        public static int CollectSamePieceExtensions(
            GridWorld world,
            PlacementValidator validator,
            PieceSpec[] specs,
            PlacedPieceRecord anchor,
            byte ownerSlot,
            ExtensionCandidate[] outCandidates)
        {
            return CollectExtensionsForPiece(
                world,
                validator,
                specs,
                anchor,
                anchor.PaletteIndex,
                anchor.Flags,
                ownerSlot,
                outCandidates);
        }

        /// <summary>Populates outCandidates with valid open-end placements of candidatePaletteIndex attached to anchor.</summary>
        public static int CollectExtensionsForPiece(
            GridWorld world,
            PlacementValidator validator,
            PieceSpec[] specs,
            PlacedPieceRecord anchor,
            ushort candidatePaletteIndex,
            byte candidateFlags,
            byte ownerSlot,
            ExtensionCandidate[] outCandidates)
        {
            if (world == null || validator == null || specs == null || outCandidates == null || outCandidates.Length == 0)
            {
                return 0;
            }

            if (anchor.PaletteIndex >= specs.Length || !specs[anchor.PaletteIndex].IsValid ||
                candidatePaletteIndex >= specs.Length || !specs[candidatePaletteIndex].IsValid)
            {
                return 0;
            }

            PieceSpec anchorSpec = specs[anchor.PaletteIndex];
            PieceSpec candSpec = specs[candidatePaletteIndex];
            int count = 0;

            // Socketless anchor (e.g. riser_pillar) extends directly upward on top with the selected piece
            if (anchorSpec.Sockets == null || anchorSpec.Sockets.Length == 0)
            {
                int maxLocalY = 0;
                GridOffset[] offsets = anchorSpec.OccupiedOffsets;
                for (int i = 0; i < offsets.Length; i++)
                {
                    if (offsets[i].Y > maxLocalY) maxLocalY = offsets[i].Y;
                }

                var topOrigin = new GridCoord(anchor.X, anchor.Y + maxLocalY + 1, anchor.Z);
                TryAppendUnique(validator, candidatePaletteIndex, candidateFlags, topOrigin, anchor.RotStepsY, ownerSlot, true, outCandidates, ref count);
                return count;
            }

            bool candIsSocketless = candSpec.Sockets == null || candSpec.Sockets.Length == 0;

            // Pass 1: Open exit sockets -> extend forward downstream with candidatePaletteIndex
            for (int i = 0; i < anchorSpec.Sockets.Length && count < outCandidates.Length; i++)
            {
                SocketDef exitSock = anchorSpec.Sockets[i];
                if (exitSock.IsEntry)
                {
                    continue;
                }

                GridCoord exitCell = GridRotation.LocalToWorld(anchor.Origin, exitSock.CellOffset, anchor.RotStepsY);
                int exitDeltaY = exitSock.DeltaY != 0
                    ? exitSock.DeltaY
                    : (IsDownhillDropEntry(candSpec.PieceId) ? -1 : 0);

                if (exitSock.Face == SocketMask.None)
                {
                    if (exitDeltaY != 0)
                    {
                        var dropEntryCell = new GridCoord(exitCell.X, exitCell.Y + exitDeltaY, exitCell.Z);
                        if (dropEntryCell.IsInBounds() && !world.IsOccupied(dropEntryCell))
                        {
                            if (candIsSocketless)
                            {
                                TryAppendUnique(validator, candidatePaletteIndex, candidateFlags, dropEntryCell, anchor.RotStepsY, ownerSlot, true, outCandidates, ref count);
                            }
                            else
                            {
                                TryAddAlignedEntryCandidate(
                                    validator, candSpec, candidatePaletteIndex, candidateFlags, anchor.RotStepsY, ownerSlot,
                                    dropEntryCell, SocketMask.None, isForwardExit: true,
                                    outCandidates, ref count);
                            }
                        }
                    }

                    continue;
                }

                SocketMask worldExitMask = GridRotation.RotateMask(exitSock.Face, anchor.RotStepsY);
                for (int f = 0; f < CardinalFaces.Length && count < outCandidates.Length; f++)
                {
                    SocketMask dir = CardinalFaces[f];
                    if ((worldExitMask & dir) == 0)
                    {
                        continue;
                    }

                    GridOffset step = GridRotation.FaceToDelta(dir);
                    var nextEntryCell = new GridCoord(exitCell.X + step.X, exitCell.Y + exitDeltaY, exitCell.Z + step.Z);
                    if (!nextEntryCell.IsInBounds() || world.IsOccupied(nextEntryCell))
                    {
                        continue;
                    }

                    if (candIsSocketless)
                    {
                        TryAppendUnique(validator, candidatePaletteIndex, candidateFlags, nextEntryCell, anchor.RotStepsY, ownerSlot, true, outCandidates, ref count);
                    }
                    else
                    {
                        TryAddAlignedEntryCandidate(
                            validator, candSpec, candidatePaletteIndex, candidateFlags, anchor.RotStepsY, ownerSlot,
                            nextEntryCell, GridRotation.OppositeFace(dir), isForwardExit: true,
                            outCandidates, ref count);
                    }
                }
            }

            // Pass 2: Open entry sockets -> extend backward upstream with candidatePaletteIndex
            int anchorEntryStep = IsDownhillDropEntry(anchorSpec.PieceId) ? 1 : 0;
            int candPrimaryExitDelta = candIsSocketless ? 0 : GetPrimaryExitDeltaY(candSpec);

            for (int i = 0; i < anchorSpec.Sockets.Length && count < outCandidates.Length; i++)
            {
                SocketDef entrySock = anchorSpec.Sockets[i];
                if (!entrySock.IsEntry)
                {
                    continue;
                }

                GridCoord entryCell = GridRotation.LocalToWorld(anchor.Origin, entrySock.CellOffset, anchor.RotStepsY);
                SocketMask worldEntryMask = GridRotation.RotateMask(entrySock.Face, anchor.RotStepsY);

                for (int f = 0; f < CardinalFaces.Length && count < outCandidates.Length; f++)
                {
                    SocketMask dir = CardinalFaces[f];
                    if ((worldEntryMask & dir) == 0)
                    {
                        continue;
                    }

                    GridOffset step = GridRotation.FaceToDelta(dir);
                    var prevExitCell = new GridCoord(
                        entryCell.X + step.X,
                        entryCell.Y + anchorEntryStep - candPrimaryExitDelta,
                        entryCell.Z + step.Z);
                    if (!prevExitCell.IsInBounds() || world.IsOccupied(prevExitCell))
                    {
                        continue;
                    }

                    if (candIsSocketless)
                    {
                        TryAppendUnique(validator, candidatePaletteIndex, candidateFlags, prevExitCell, anchor.RotStepsY, ownerSlot, false, outCandidates, ref count);
                    }
                    else
                    {
                        TryAddAlignedExitCandidate(
                            validator, candSpec, candidatePaletteIndex, candidateFlags, anchor.RotStepsY, ownerSlot,
                            prevExitCell, GridRotation.OppositeFace(dir), isForwardExit: false,
                            outCandidates, ref count);
                    }
                }
            }

            return count;
        }

        private static void TryAddAlignedEntryCandidate(
            PlacementValidator validator,
            PieceSpec candSpec,
            ushort candidatePaletteIndex,
            byte candidateFlags,
            byte preferredRotStepsY,
            byte ownerSlot,
            GridCoord targetEntryCell,
            SocketMask neededEntryFace,
            bool isForwardExit,
            ExtensionCandidate[] outCandidates,
            ref int count)
        {
            if (count >= outCandidates.Length)
            {
                return;
            }

            for (int r = 0; r < 4; r++)
            {
                byte rot = GridRotation.NormalizeSteps(preferredRotStepsY + r);
                for (int s = 0; s < candSpec.Sockets.Length; s++)
                {
                    SocketDef candSock = candSpec.Sockets[s];
                    if (!candSock.IsEntry)
                    {
                        continue;
                    }

                    bool faceOk = neededEntryFace == SocketMask.None
                        ? candSock.AcceptsDropIn
                        : (GridRotation.RotateMask(candSock.Face, rot) & neededEntryFace) != 0;
                    if (!faceOk)
                    {
                        continue;
                    }

                    GridOffset rotOff = GridRotation.RotateOffset(candSock.CellOffset, rot);
                    var origin = new GridCoord(
                        targetEntryCell.X - rotOff.X,
                        targetEntryCell.Y - rotOff.Y,
                        targetEntryCell.Z - rotOff.Z);

                    if (TryAppendUnique(validator, candidatePaletteIndex, candidateFlags, origin, rot, ownerSlot, isForwardExit, outCandidates, ref count))
                    {
                        return;
                    }
                }
            }
        }

        private static void TryAddAlignedExitCandidate(
            PlacementValidator validator,
            PieceSpec candSpec,
            ushort candidatePaletteIndex,
            byte candidateFlags,
            byte preferredRotStepsY,
            byte ownerSlot,
            GridCoord targetExitCell,
            SocketMask neededExitFace,
            bool isForwardExit,
            ExtensionCandidate[] outCandidates,
            ref int count)
        {
            if (count >= outCandidates.Length)
            {
                return;
            }

            for (int r = 0; r < 4; r++)
            {
                byte rot = GridRotation.NormalizeSteps(preferredRotStepsY + r);
                for (int s = 0; s < candSpec.Sockets.Length; s++)
                {
                    SocketDef candSock = candSpec.Sockets[s];
                    if (candSock.IsEntry)
                    {
                        continue;
                    }

                    if ((GridRotation.RotateMask(candSock.Face, rot) & neededExitFace) == 0)
                    {
                        continue;
                    }

                    GridOffset rotOff = GridRotation.RotateOffset(candSock.CellOffset, rot);
                    var origin = new GridCoord(
                        targetExitCell.X - rotOff.X,
                        targetExitCell.Y - rotOff.Y,
                        targetExitCell.Z - rotOff.Z);

                    if (TryAppendUnique(validator, candidatePaletteIndex, candidateFlags, origin, rot, ownerSlot, isForwardExit, outCandidates, ref count))
                    {
                        return;
                    }
                }
            }
        }

        private static bool TryAppendUnique(
            PlacementValidator validator,
            ushort candidatePaletteIndex,
            byte candidateFlags,
            GridCoord origin,
            byte rot,
            byte ownerSlot,
            bool isForwardExit,
            ExtensionCandidate[] outCandidates,
            ref int count)
        {
            if (count >= outCandidates.Length)
            {
                return false;
            }

            for (int i = 0; i < count; i++)
            {
                if (outCandidates[i].Origin.Equals(origin) &&
                    outCandidates[i].RotStepsY == rot &&
                    outCandidates[i].PaletteIndex == candidatePaletteIndex)
                {
                    return false;
                }
            }

            if (validator.PreviewPlacement(candidatePaletteIndex, origin, rot, ownerSlot) != RejectReason.None)
            {
                return false;
            }

            outCandidates[count++] = new ExtensionCandidate(candidatePaletteIndex, origin, rot, candidateFlags, isForwardExit);
            return true;
        }

        private static bool IsDownhillDropEntry(string pieceId)
            => pieceId == "ramp_gentle" || pieceId == "ramp_steep";

        private static sbyte GetPrimaryExitDeltaY(in PieceSpec spec)
        {
            for (int i = 0; i < spec.Sockets.Length; i++)
            {
                if (!spec.Sockets[i].IsEntry)
                {
                    return spec.Sockets[i].DeltaY;
                }
            }

            return 0;
        }
    }
}
