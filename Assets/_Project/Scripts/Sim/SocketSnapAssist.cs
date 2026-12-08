namespace MarbleCraft.Sim
{
    /// <summary>Zero-allocation socket snap assistant auto-aligning candidate pieces to adjacent open track sockets.</summary>
    public static class SocketSnapAssist
    {
        private static readonly SocketMask[] CardinalFaces =
        {
            SocketMask.NegX,
            SocketMask.PosX,
            SocketMask.NegZ,
            SocketMask.PosZ
        };

        /// <summary>Computes optimal rotation and ghost validation state when hovering over aimedCell.</summary>
        public static SocketSnapResult Evaluate(
            GridWorld world,
            PlacementValidator validator,
            PieceSpec[] specs,
            ushort paletteIndex,
            GridCoord aimedCell,
            byte currentRotStepsY,
            byte ownerSlot,
            bool allowAutoRotate)
        {
            byte fallbackRot = GridRotation.NormalizeSteps(currentRotStepsY);
            if (world == null || validator == null || specs == null || paletteIndex >= specs.Length || !specs[paletteIndex].IsValid)
            {
                return new SocketSnapResult(aimedCell, fallbackRot, false, false, RejectReason.InvalidPiece);
            }

            PieceSpec candidate = specs[paletteIndex];
            byte resolvedRot = fallbackRot;
            GridCoord resolvedOrigin = aimedCell;
            bool snapped = false;

            if (allowAutoRotate && TryFindConnectedSnap(world, validator, specs, paletteIndex, aimedCell, ownerSlot, out GridCoord snapOrigin, out byte snapRot))
            {
                resolvedOrigin = snapOrigin;
                resolvedRot = snapRot;
                snapped = true;
            }
            else if (HasDirectEntryMatch(world, specs, candidate, aimedCell, fallbackRot))
            {
                snapped = true;
            }

            RejectReason err = validator.PreviewPlacement(paletteIndex, resolvedOrigin, resolvedRot, ownerSlot);
            bool lowSpeed = err == RejectReason.None && CheckLowSpeedLoopWarning(world, specs, candidate, resolvedOrigin, resolvedRot);
            return new SocketSnapResult(resolvedOrigin, resolvedRot, snapped, lowSpeed, err);
        }

        private static bool TryFindConnectedSnap(
            GridWorld world,
            PlacementValidator validator,
            PieceSpec[] specs,
            ushort paletteIndex,
            GridCoord aimedCell,
            byte ownerSlot,
            out GridCoord bestOrigin,
            out byte bestRot)
        {
            PieceSpec candidate = specs[paletteIndex];
            SocketDef[] candSockets = candidate.Sockets;
            if (candSockets == null || candSockets.Length == 0)
            {
                bestOrigin = aimedCell;
                bestRot = 0;
                return false;
            }

            // Check horizontal neighbors of aimedCell for an open Exit Socket feeding into aimedCell
            for (int f = 0; f < CardinalFaces.Length; f++)
            {
                SocketMask neighborToAimedDir = CardinalFaces[f];
                GridOffset step = GridRotation.FaceToDelta(neighborToAimedDir);
                GridCoord neighborCell = new GridCoord(aimedCell.X - step.X, aimedCell.Y, aimedCell.Z - step.Z);
                if (!neighborCell.IsInBounds())
                {
                    continue;
                }

                // Special Start Gate Chute A/B exit sockets at X=1 -> feeding X=2 at Y=5
                bool isStartExit = (neighborCell.X == 1 && neighborCell.Y == 5 && (neighborCell.Z == 2 || neighborCell.Z == 6) && neighborToAimedDir == SocketMask.PosX);
                bool neighborHasExit = isStartExit || CellHasOpenExitToward(world, specs, neighborCell, neighborToAimedDir);
                if (!neighborHasExit)
                {
                    continue;
                }

                SocketMask neededEntryFace = GridRotation.OppositeFace(neighborToAimedDir);
                for (byte rot = 0; rot < 4; rot++)
                {
                    for (int s = 0; s < candSockets.Length; s++)
                    {
                        SocketDef sock = candSockets[s];
                        if (!sock.IsEntry)
                        {
                            continue;
                        }

                        SocketMask worldFace = GridRotation.RotateMask(sock.Face, rot);
                        if ((worldFace & neededEntryFace) == 0)
                        {
                            continue;
                        }

                        // Align candidate so this entry socket lands directly on aimedCell
                        GridOffset rotatedSockOffset = GridRotation.RotateOffset(sock.CellOffset, rot);
                        GridCoord testOrigin = new GridCoord(
                            aimedCell.X - rotatedSockOffset.X,
                            aimedCell.Y - rotatedSockOffset.Y,
                            aimedCell.Z - rotatedSockOffset.Z);

                        if (validator.PreviewPlacement(paletteIndex, testOrigin, rot, ownerSlot) == RejectReason.None)
                        {
                            bestOrigin = testOrigin;
                            bestRot = rot;
                            return true;
                        }
                    }
                }
            }

            bestOrigin = aimedCell;
            bestRot = 0;
            return false;
        }

        private static bool HasDirectEntryMatch(
            GridWorld world,
            PieceSpec[] specs,
            PieceSpec candidate,
            GridCoord origin,
            byte rotStepsY)
        {
            SocketDef[] sockets = candidate.Sockets;
            if (sockets == null)
            {
                return false;
            }

            for (int i = 0; i < sockets.Length; i++)
            {
                SocketDef sock = sockets[i];
                if (!sock.IsEntry)
                {
                    continue;
                }

                GridCoord sockCell = GridRotation.LocalToWorld(origin, sock.CellOffset, rotStepsY);
                SocketMask worldFace = GridRotation.RotateMask(sock.Face, rotStepsY);
                for (int f = 0; f < CardinalFaces.Length; f++)
                {
                    SocketMask dir = CardinalFaces[f];
                    if ((worldFace & dir) == 0)
                    {
                        continue;
                    }

                    GridOffset delta = GridRotation.FaceToDelta(dir);
                    GridCoord neighborCell = new GridCoord(sockCell.X + delta.X, sockCell.Y, sockCell.Z + delta.Z);
                    if (!neighborCell.IsInBounds())
                    {
                        continue;
                    }

                    bool isStartChute = (neighborCell.X == 1 && neighborCell.Y == 5 && (neighborCell.Z == 2 || neighborCell.Z == 6) && dir == SocketMask.NegX);
                    if (isStartChute || CellHasOpenExitToward(world, specs, neighborCell, GridRotation.OppositeFace(dir)))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool CellHasOpenExitToward(
            GridWorld world,
            PieceSpec[] specs,
            GridCoord cell,
            SocketMask requiredWorldFace)
        {
            CellOccupant occ = world.GetCellUnsafe(cell.X, cell.Y, cell.Z);
            if (!occ.IsOccupied || !world.IsRecordSlotActive(occ.RecordIndex))
            {
                return false;
            }

            PlacedPieceRecord rec = world.GetRecordAtSlot(occ.RecordIndex);
            if (rec.PaletteIndex >= specs.Length)
            {
                return false;
            }

            PieceSpec spec = specs[rec.PaletteIndex];
            SocketDef[] sockets = spec.Sockets;
            if (sockets == null)
            {
                return false;
            }

            for (int i = 0; i < sockets.Length; i++)
            {
                SocketDef s = sockets[i];
                if (s.IsEntry)
                {
                    continue;
                }

                GridCoord sockCell = GridRotation.LocalToWorld(rec.Origin, s.CellOffset, rec.RotStepsY);
                if (!sockCell.Equals(cell))
                {
                    continue;
                }

                SocketMask worldExitFace = GridRotation.RotateMask(s.Face, rec.RotStepsY);
                if ((worldExitFace & requiredWorldFace) != 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool CheckLowSpeedLoopWarning(
            GridWorld world,
            PieceSpec[] specs,
            PieceSpec candidate,
            GridCoord origin,
            byte rotStepsY)
        {
            if (candidate.PieceId != "loop_360" || candidate.Sockets == null || candidate.Sockets.Length == 0)
            {
                return false;
            }

            SocketDef entry = candidate.Sockets[0];
            GridCoord entryCell = GridRotation.LocalToWorld(origin, entry.CellOffset, rotStepsY);
            SocketMask entryFace = GridRotation.RotateMask(entry.Face, rotStepsY);
            GridOffset towardUpstream = GridRotation.FaceToDelta(entryFace);
            if (towardUpstream.X == 0 && towardUpstream.Z == 0)
            {
                return true;
            }

            int steepDropScore = 0;
            int probeY = entryCell.Y;
            for (int step = 1; step <= 4; step++)
            {
                int px = entryCell.X + towardUpstream.X * step;
                int pz = entryCell.Z + towardUpstream.Z * step;
                if (px < 0 || px >= SimConstants.GridX || pz < 0 || pz >= SimConstants.GridZ)
                {
                    break;
                }

                for (int yOff = 0; yOff <= 3 && probeY + yOff < SimConstants.GridY; yOff++)
                {
                    CellOccupant occ = world.GetCellUnsafe(px, probeY + yOff, pz);
                    if (!occ.IsOccupied || occ.PaletteIndex >= specs.Length)
                    {
                        continue;
                    }

                    string upstreamId = specs[occ.PaletteIndex].PieceId;
                    if (upstreamId == "booster_em")
                    {
                        return false;
                    }

                    if (upstreamId == "ramp_steep")
                    {
                        steepDropScore += 2;
                        probeY += yOff + 1;
                        break;
                    }

                    if (upstreamId == "ramp_gentle")
                    {
                        steepDropScore += 1;
                        probeY += yOff;
                        break;
                    }
                }
            }

            return steepDropScore < 4;
        }
    }
}
