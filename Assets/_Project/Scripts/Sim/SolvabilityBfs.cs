using System;

namespace MarbleCraft.Sim
{
    /// <summary>Zero-allocation 3D voxel BFS verifying Start Gates can still reach Finish Goal entries.</summary>
    public sealed class SolvabilityBfs
    {
        private static readonly int[] StepDx = { 1, -1, 0, 0 };
        private static readonly int[] StepDz = { 0, 0, 1, -1 };

        private readonly int[] _queue = new int[SimConstants.TotalCells];
        private readonly uint[] _visitedWords = new uint[(SimConstants.TotalCells + 31) / 32];

        /// <summary>Returns true when active Start Gate exits can traverse air drops and connected piece sockets to Finish.</summary>
        public bool CanReachFinish(GridWorld world, PieceSpec[] specs)
        {
            if (!CanStartReachFinish(world, specs, 0, 6, 2))
            {
                return false;
            }

            if (world.Mode != GameMode.SoloPuzzle && !CanStartReachFinish(world, specs, 0, 6, 7))
            {
                return false;
            }

            return true;
        }

        private bool CanStartReachFinish(GridWorld world, PieceSpec[] specs, int startX, int startY, int startZ)
        {
            Array.Clear(_visitedWords, 0, _visitedWords.Length);

            int head = 0;
            int tail = 0;

            TrySeedCell(world, startX, startY, startZ, ref tail);
            TrySeedCell(world, startX + 1, startY, startZ, ref tail);

            while (head < tail)
            {
                int currentIdx = _queue[head++];
                DecodeIndex(currentIdx, out int cx, out int cy, out int cz);

                if (IsFinishCell(cx, cy, cz))
                {
                    return true;
                }

                CellOccupant occ = world.GetCellUnsafe(cx, cy, cz);
                if (occ.IsOccupied)
                {
                    EnqueueSocketExits(world, specs, occ, ref tail);
                    continue;
                }

                if (cy > 0)
                {
                    TryEnqueueStep(world, specs, cx, cy - 1, cz, SocketMask.None, ref tail);

                    for (int i = 0; i < 4; i++)
                    {
                        int nx = cx + StepDx[i];
                        int ny = cy - 1;
                        int nz = cz + StepDz[i];
                        if (InBounds(nx, ny, nz) && !world.IsOccupied(nx, ny, nz))
                        {
                            MarkAndEnqueue(nx, ny, nz, ref tail);
                        }
                    }
                }

                bool isSupported = cy == 0 || world.IsOccupied(cx, cy - 1, cz);
                if (isSupported)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        int dx = StepDx[i];
                        int dz = StepDz[i];
                        int nx = cx + dx;
                        int nz = cz + dz;
                        SocketMask incoming = GridRotation.StepToIncomingFace(dx, 0, dz);
                        TryEnqueueStep(world, specs, nx, cy, nz, incoming, ref tail);
                    }
                }
            }

            return false;
        }

        private void EnqueueSocketExits(GridWorld world, PieceSpec[] specs, CellOccupant occ, ref int tail)
        {
            if (occ.PaletteIndex >= specs.Length)
            {
                return;
            }

            PieceSpec spec = specs[occ.PaletteIndex];
            if (spec.Sockets == null || !world.IsRecordSlotActive(occ.RecordIndex))
            {
                return;
            }

            PlacedPieceRecord record = world.GetRecordAtSlot(occ.RecordIndex);
            GridCoord origin = record.Origin;
            SocketDef[] sockets = spec.Sockets;

            for (int i = 0; i < sockets.Length; i++)
            {
                SocketDef s = sockets[i];
                if (s.IsEntry)
                {
                    continue;
                }

                GridCoord localExitCell = GridRotation.LocalToWorld(origin, s.CellOffset, record.RotStepsY);
                if (!localExitCell.IsInBounds())
                {
                    continue;
                }

                SocketMask worldExitFace = GridRotation.RotateMask(s.Face, record.RotStepsY);
                if (worldExitFace == SocketMask.None)
                {
                    TryEnqueueStep(world, specs, localExitCell.X, localExitCell.Y + s.DeltaY, localExitCell.Z, SocketMask.None, ref tail);
                    continue;
                }

                if ((worldExitFace & SocketMask.PosX) != 0)
                {
                    TryEnqueueStep(world, specs, localExitCell.X + 1, localExitCell.Y + s.DeltaY, localExitCell.Z, SocketMask.NegX, ref tail);
                }

                if ((worldExitFace & SocketMask.NegX) != 0)
                {
                    TryEnqueueStep(world, specs, localExitCell.X - 1, localExitCell.Y + s.DeltaY, localExitCell.Z, SocketMask.PosX, ref tail);
                }

                if ((worldExitFace & SocketMask.PosZ) != 0)
                {
                    TryEnqueueStep(world, specs, localExitCell.X, localExitCell.Y + s.DeltaY, localExitCell.Z + 1, SocketMask.NegZ, ref tail);
                }

                if ((worldExitFace & SocketMask.NegZ) != 0)
                {
                    TryEnqueueStep(world, specs, localExitCell.X, localExitCell.Y + s.DeltaY, localExitCell.Z - 1, SocketMask.PosZ, ref tail);
                }
            }

            if (spec.PieceId == "portal_pair")
            {
                for (int r = 0; r < SimConstants.MaxBoardPieces; r++)
                {
                    if (r == occ.RecordIndex || !world.IsRecordSlotActive(r))
                    {
                        continue;
                    }

                    PlacedPieceRecord candidate = world.GetRecordAtSlot(r);
                    if (candidate.PaletteIndex == occ.PaletteIndex && candidate.Flags == record.Flags)
                    {
                        if (InBounds(candidate.X, candidate.Y, candidate.Z))
                        {
                            MarkAndEnqueue(candidate.X, candidate.Y, candidate.Z, ref tail);
                        }
                    }
                }
            }
        }

        private void TryEnqueueStep(GridWorld world, PieceSpec[] specs, int nx, int ny, int nz, SocketMask incomingFace, ref int tail)
        {
            if (!InBounds(nx, ny, nz))
            {
                return;
            }

            CellOccupant target = world.GetCellUnsafe(nx, ny, nz);
            if (!target.IsOccupied)
            {
                MarkAndEnqueue(nx, ny, nz, ref tail);
                return;
            }

            if (CanEnterPiece(world, specs, target, nx, ny, nz, incomingFace))
            {
                MarkAndEnqueue(nx, ny, nz, ref tail);
            }
        }

        private static bool CanEnterPiece(GridWorld world, PieceSpec[] specs, CellOccupant target, int x, int y, int z, SocketMask incomingFace)
        {
            if (target.PaletteIndex >= specs.Length || !world.IsRecordSlotActive(target.RecordIndex))
            {
                return false;
            }

            PieceSpec spec = specs[target.PaletteIndex];
            if (spec.Sockets == null)
            {
                return false;
            }

            PlacedPieceRecord record = world.GetRecordAtSlot(target.RecordIndex);
            GridCoord origin = record.Origin;
            SocketDef[] sockets = spec.Sockets;

            for (int i = 0; i < sockets.Length; i++)
            {
                SocketDef s = sockets[i];
                if (!s.IsEntry)
                {
                    continue;
                }

                GridCoord socketWorldCell = GridRotation.LocalToWorld(origin, s.CellOffset, record.RotStepsY);
                if (socketWorldCell.X != x || socketWorldCell.Y != y || socketWorldCell.Z != z)
                {
                    continue;
                }

                if (incomingFace == SocketMask.None)
                {
                    if (s.AcceptsDropIn)
                    {
                        return true;
                    }

                    continue;
                }

                SocketMask rotatedEntryFace = GridRotation.RotateMask(s.Face, record.RotStepsY);
                if ((rotatedEntryFace & incomingFace) != 0 || s.AcceptsDropIn)
                {
                    return true;
                }
            }

            return false;
        }

        private void TrySeedCell(GridWorld world, int x, int y, int z, ref int tail)
        {
            if (InBounds(x, y, z) && !world.IsOccupied(x, y, z))
            {
                MarkAndEnqueue(x, y, z, ref tail);
            }
        }

        private void MarkAndEnqueue(int x, int y, int z, ref int tail)
        {
            int idx = GridWorld.CellToIndex(x, y, z);
            int word = idx >> 5;
            uint bit = 1u << (idx & 31);
            if ((_visitedWords[word] & bit) == 0)
            {
                _visitedWords[word] |= bit;
                _queue[tail++] = idx;
            }
        }

        private static bool IsFinishCell(int x, int y, int z)
            => x >= 14 && x <= 15 && y >= 0 && y <= 1 && z >= 4 && z <= 5;

        private static bool InBounds(int x, int y, int z)
            => x >= 0 && x < SimConstants.GridX
            && y >= 0 && y < SimConstants.GridY
            && z >= 0 && z < SimConstants.GridZ;

        private static void DecodeIndex(int idx, out int x, out int y, out int z)
        {
            x = idx % SimConstants.GridX;
            int rem = idx / SimConstants.GridX;
            z = rem % SimConstants.GridZ;
            y = rem / SimConstants.GridZ;
        }
    }
}
