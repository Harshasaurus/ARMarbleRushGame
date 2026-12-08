using System;

namespace MarbleCraft.Sim
{
    /// <summary>Zero-allocation canonical 16 x 8 x 10 voxel board state and owner budgets.</summary>
    public sealed class GridWorld
    {
        private const int MaxSlots = 4;
        private const int MaxTrackedPaletteEntries = 128;

        private readonly CellOccupant[] _cells = new CellOccupant[SimConstants.TotalCells];
        private readonly PlacedPieceRecord[] _records = new PlacedPieceRecord[SimConstants.MaxBoardPieces];
        private readonly bool[] _recordActive = new bool[SimConstants.MaxBoardPieces];
        private readonly int[] _ownerPieceCount = new int[MaxSlots];
        private readonly int[] _ownerKp = new int[MaxSlots];
        private readonly byte[,] _ownerPaletteCounts = new byte[MaxSlots, MaxTrackedPaletteEntries];

        /// <summary>Active match game mode controlling split-lane boundaries.</summary>
        public GameMode Mode { get; private set; }

        /// <summary>Total number of pieces currently placed on the board.</summary>
        public int TotalPieceCount { get; private set; }

        /// <summary>Creates an empty canonical grid world.</summary>
        public GridWorld(GameMode mode = GameMode.SharedChaos, int startingKp = SimConstants.DefaultStartingKp)
        {
            Reset(mode, startingKp);
        }

        /// <summary>Clears all cells and records and initializes player KP budgets without allocating.</summary>
        public void Reset(GameMode mode, int startingKp)
        {
            Mode = mode;
            TotalPieceCount = 0;

            for (int i = 0; i < _cells.Length; i++)
            {
                _cells[i] = CellOccupant.Empty;
            }

            Array.Clear(_records, 0, _records.Length);
            Array.Clear(_recordActive, 0, _recordActive.Length);
            Array.Clear(_ownerPieceCount, 0, _ownerPieceCount.Length);
            Array.Clear(_ownerPaletteCounts, 0, _ownerPaletteCounts.Length);

            _ownerKp[0] = 0;
            _ownerKp[1] = startingKp;
            _ownerKp[2] = startingKp;
            _ownerKp[3] = startingKp;
        }

        /// <summary>Sets a player slot KP balance directly (e.g., Best-of-3 upgrade round +50 KP).</summary>
        public void SetOwnerKp(byte ownerSlot, int kp)
        {
            if (ownerSlot < MaxSlots)
            {
                _ownerKp[ownerSlot] = kp < 0 ? 0 : kp;
            }
        }

        /// <summary>Adds KP to an owner slot (used for Best-of-3 round bonus).</summary>
        public void AddOwnerKp(byte ownerSlot, int deltaKp)
        {
            if (ownerSlot < MaxSlots)
            {
                int next = _ownerKp[ownerSlot] + deltaKp;
                _ownerKp[ownerSlot] = next < 0 ? 0 : next;
            }
        }

        /// <summary>Gets current remaining KP for an owner slot.</summary>
        public int GetOwnerKp(byte ownerSlot) => ownerSlot < MaxSlots ? _ownerKp[ownerSlot] : 0;

        /// <summary>Gets placed piece count for an owner slot.</summary>
        public int GetOwnerPieceCount(byte ownerSlot) => ownerSlot < MaxSlots ? _ownerPieceCount[ownerSlot] : 0;

        /// <summary>Gets how many copies of a palette piece an owner currently has placed.</summary>
        public int GetOwnerPaletteCount(byte ownerSlot, ushort paletteIndex)
        {
            if (ownerSlot < MaxSlots && paletteIndex < MaxTrackedPaletteEntries)
            {
                return _ownerPaletteCounts[ownerSlot, paletteIndex];
            }

            return CountPaletteSlow(ownerSlot, paletteIndex);
        }

        /// <summary>Returns flat cell index for canonical in-bounds coordinates.</summary>
        public static int CellToIndex(int x, int y, int z)
            => (y * SimConstants.GridZ + z) * SimConstants.GridX + x;

        /// <summary>Returns true if the voxel cell is currently occupied.</summary>
        public bool IsOccupied(GridCoord coord)
            => coord.IsInBounds() && _cells[CellToIndex(coord.X, coord.Y, coord.Z)].IsOccupied;

        /// <summary>Returns true if the voxel cell at (x, y, z) is in bounds and occupied.</summary>
        public bool IsOccupied(int x, int y, int z)
        {
            if (x < 0 || x >= SimConstants.GridX || y < 0 || y >= SimConstants.GridY || z < 0 || z >= SimConstants.GridZ)
            {
                return false;
            }

            return _cells[CellToIndex(x, y, z)].IsOccupied;
        }

        /// <summary>Reads occupant state at valid coordinates.</summary>
        public CellOccupant GetCell(int x, int y, int z)
        {
            if (x < 0 || x >= SimConstants.GridX || y < 0 || y >= SimConstants.GridY || z < 0 || z >= SimConstants.GridZ)
            {
                return CellOccupant.Empty;
            }

            return _cells[CellToIndex(x, y, z)];
        }

        /// <summary>Reads occupant state assuming caller already verified bounds.</summary>
        public CellOccupant GetCellUnsafe(int x, int y, int z) => _cells[CellToIndex(x, y, z)];

        /// <summary>Returns active state of a record slot.</summary>
        public bool IsRecordSlotActive(int slotIndex)
            => slotIndex >= 0 && slotIndex < SimConstants.MaxBoardPieces && _recordActive[slotIndex];

        /// <summary>Returns the placed record stored in the specified slot index.</summary>
        public PlacedPieceRecord GetRecordAtSlot(int slotIndex) => _records[slotIndex];

        /// <summary>Returns true when coordinate belongs to a 2 x 2 x 2 Start or Finish protected gate halo.</summary>
        public static bool IsProtectedHalo(GridCoord c)
        {
            bool startAHalo = c.X >= 0 && c.X <= 1 && c.Y >= 5 && c.Y <= 6 && c.Z >= 2 && c.Z <= 3;
            bool startBHalo = c.X >= 0 && c.X <= 1 && c.Y >= 5 && c.Y <= 6 && c.Z >= 6 && c.Z <= 7;
            bool finishHalo = c.X >= 14 && c.X <= 15 && c.Y >= 0 && c.Y <= 1 && c.Z >= 4 && c.Z <= 5;
            return startAHalo || startBHalo || finishHalo;
        }

        /// <summary>Checks whether ownerSlot is allowed to build inside cell c under the active GameMode.</summary>
        public bool IsOwnerCellAllowed(byte ownerSlot, GridCoord c)
        {
            if (!c.IsInBounds())
            {
                return false;
            }

            if (Mode != GameMode.Duel || ownerSlot == 0)
            {
                return true;
            }

            if (ownerSlot == 1)
            {
                return c.Z <= SimConstants.DuelLaneAMaxZ;
            }

            if (ownerSlot == 2)
            {
                return c.Z >= SimConstants.DuelLaneBMinZ;
            }

            return false;
        }

        /// <summary>Copies all active placed piece records into destination without allocating beyond array capacity.</summary>
        public int CopyActiveRecordsTo(PlacedPieceRecord[] destination)
        {
            int written = 0;
            for (int i = 0; i < _records.Length && written < destination.Length; i++)
            {
                if (_recordActive[i])
                {
                    destination[written++] = _records[i];
                }
            }

            return written;
        }

        /// <summary>Returns an exact snapshot array of all currently active placed pieces (allocates output array).</summary>
        public PlacedPieceRecord[] SnapshotPieces()
        {
            var result = new PlacedPieceRecord[TotalPieceCount];
            CopyActiveRecordsTo(result);
            return result;
        }

        internal int InsertRecordRaw(PlacedPieceRecord record, in PieceSpec spec)
        {
            int slot = FindFreeSlot();
            if (slot < 0)
            {
                return -1;
            }

            _records[slot] = record;
            _recordActive[slot] = true;
            TotalPieceCount++;

            if (record.OwnerSlot < MaxSlots)
            {
                _ownerPieceCount[record.OwnerSlot]++;
                if (record.PaletteIndex < MaxTrackedPaletteEntries)
                {
                    _ownerPaletteCounts[record.OwnerSlot, record.PaletteIndex]++;
                }
            }

            WriteRecordCells(slot, record, spec);
            return slot;
        }

        internal void RemoveRecordRaw(int slot, in PieceSpec spec)
        {
            if (slot < 0 || slot >= _records.Length || !_recordActive[slot])
            {
                return;
            }

            PlacedPieceRecord record = _records[slot];
            ClearRecordCells(record, spec);

            _recordActive[slot] = false;
            _records[slot] = default;
            TotalPieceCount--;

            if (record.OwnerSlot < MaxSlots)
            {
                _ownerPieceCount[record.OwnerSlot]--;
                if (record.PaletteIndex < MaxTrackedPaletteEntries && _ownerPaletteCounts[record.OwnerSlot, record.PaletteIndex] > 0)
                {
                    _ownerPaletteCounts[record.OwnerSlot, record.PaletteIndex]--;
                }
            }
        }

        internal void ClearRecordCells(PlacedPieceRecord record, in PieceSpec spec)
        {
            GridOffset[] offsets = spec.OccupiedOffsets;
            GridCoord origin = record.Origin;
            for (int i = 0; i < offsets.Length; i++)
            {
                GridCoord cell = GridRotation.LocalToWorld(origin, offsets[i], record.RotStepsY);
                if (cell.IsInBounds())
                {
                    _cells[CellToIndex(cell.X, cell.Y, cell.Z)] = CellOccupant.Empty;
                }
            }
        }

        internal void WriteRecordCells(int slot, PlacedPieceRecord record, in PieceSpec spec)
        {
            GridOffset[] offsets = spec.OccupiedOffsets;
            GridCoord origin = record.Origin;
            var occ = new CellOccupant(true, slot, record.PaletteIndex, record.OwnerSlot, record.RotStepsY);
            for (int i = 0; i < offsets.Length; i++)
            {
                GridCoord cell = GridRotation.LocalToWorld(origin, offsets[i], record.RotStepsY);
                if (cell.IsInBounds())
                {
                    _cells[CellToIndex(cell.X, cell.Y, cell.Z)] = occ;
                }
            }
        }

        internal void UpdateRecordRotationRaw(int slot, byte newRotStepsY, in PieceSpec spec)
        {
            PlacedPieceRecord updated = _records[slot].WithRotation(newRotStepsY);
            _records[slot] = updated;
            WriteRecordCells(slot, updated, spec);
        }

        /// <summary>Replaces client-mirror grid state deterministically from an authoritative host sync payload.</summary>
        public void ApplyMirrorSnapshot(
            GameMode mode,
            int kpA,
            int kpB,
            PlacedPieceRecord[] records,
            int count,
            PieceSpec[] specs)
        {
            Reset(mode, kpA);
            _ownerKp[1] = kpA;
            _ownerKp[2] = kpB;

            if (records == null || specs == null || count <= 0)
            {
                return;
            }

            int limit = count < records.Length ? count : records.Length;
            for (int i = 0; i < limit; i++)
            {
                PlacedPieceRecord rec = records[i];
                if (rec.PaletteIndex < specs.Length && specs[rec.PaletteIndex].IsValid)
                {
                    InsertRecordRaw(rec, specs[rec.PaletteIndex]);
                }
            }
        }

        private int FindFreeSlot()
        {
            for (int i = 0; i < _recordActive.Length; i++)
            {
                if (!_recordActive[i])
                {
                    return i;
                }
            }

            return -1;
        }

        private int CountPaletteSlow(byte ownerSlot, ushort paletteIndex)
        {
            int count = 0;
            for (int i = 0; i < _records.Length; i++)
            {
                if (_recordActive[i] && _records[i].OwnerSlot == ownerSlot && _records[i].PaletteIndex == paletteIndex)
                {
                    count++;
                }
            }

            return count;
        }
    }
}
