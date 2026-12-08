using System.Collections.Generic;
using MarbleCraft.Data;
using MarbleCraft.Sim;
using UnityEngine;

namespace MarbleCraft.Presentation
{
    /// <summary>Zero-churn pool managing Arena-Local visual track piece GameObjects from PieceRegistrySO.</summary>
    public sealed class PieceViewPool
    {
        private readonly ArenaMapper _mapper;
        private readonly Transform _parent;
        private PieceRegistrySO _registry;
        private Stack<GameObject>[] _pools;
        private readonly Dictionary<int, ActivePieceView> _active = new Dictionary<int, ActivePieceView>(SimConstants.MaxBoardPieces);
        private readonly List<int> _keyScratch = new List<int>(SimConstants.MaxBoardPieces);

        private readonly struct ActivePieceView
        {
            public readonly ushort PaletteIndex;
            public readonly GameObject Instance;

            public ActivePieceView(ushort paletteIndex, GameObject instance)
            {
                PaletteIndex = paletteIndex;
                Instance = instance;
            }
        }

        /// <summary>Creates a visual piece pool parenting views beneath ArenaRoot.</summary>
        public PieceViewPool(ArenaMapper mapper, Transform parent)
        {
            _mapper = mapper;
            _parent = parent;
        }

        /// <summary>Initializes pool buckets and optionally prewarms instances to avoid runtime Instantiate spikes.</summary>
        public void Initialize(PieceRegistrySO registry, int prewarmPerPiece = 4)
        {
            ClearActive();
            _registry = registry;
            if (registry == null || registry.Pieces == null)
            {
                _pools = System.Array.Empty<Stack<GameObject>>();
                return;
            }

            _pools = new Stack<GameObject>[registry.Pieces.Length];
            for (int i = 0; i < registry.Pieces.Length; i++)
            {
                _pools[i] = new Stack<GameObject>(prewarmPerPiece);
                PieceDefinitionSO def = registry.Pieces[i];
                if (def == null || def.VisualPrefab == null)
                {
                    continue;
                }

                int warmCount = i <= 6 ? prewarmPerPiece : 0;
                for (int k = 0; k < warmCount; k++)
                {
                    GameObject go = Object.Instantiate(def.VisualPrefab, _parent, false);
                    go.SetActive(false);
                    _pools[i].Push(go);
                }
            }
        }

        /// <summary>Reconciles visual instances deterministically against the current GridWorld state.</summary>
        public void SyncFromGrid(GridWorld world, PlacedPieceRecord[] scratchRecords)
        {
            ClearActive();
            if (world == null || scratchRecords == null)
            {
                return;
            }

            int count = world.CopyActiveRecordsTo(scratchRecords);
            for (int i = 0; i < count; i++)
            {
                PlacedPieceRecord rec = scratchRecords[i];
                int key = GridWorld.CellToIndex(rec.X, rec.Y, rec.Z);
                SpawnOrUpdate(key, rec);
            }
        }

        /// <summary>Spawns or repositions a visual piece instance for recordKey without GC allocation when pooled.</summary>
        public void SpawnOrUpdate(int recordKey, PlacedPieceRecord record)
        {
            if (_active.TryGetValue(recordKey, out ActivePieceView existing))
            {
                if (existing.PaletteIndex == record.PaletteIndex)
                {
                    PositionView(existing.Instance, record);
                    return;
                }

                ReturnToPool(existing.PaletteIndex, existing.Instance);
                _active.Remove(recordKey);
            }

            GameObject go = Rent(record.PaletteIndex);
            if (go == null)
            {
                return;
            }

            PositionView(go, record);
            go.SetActive(true);
            _active[recordKey] = new ActivePieceView(record.PaletteIndex, go);
        }

        /// <summary>Returns all active pieces cleanly back into their pools.</summary>
        public void ClearActive()
        {
            if (_active.Count == 0)
            {
                return;
            }

            _keyScratch.Clear();
            foreach (KeyValuePair<int, ActivePieceView> kvp in _active)
            {
                _keyScratch.Add(kvp.Key);
            }

            for (int i = 0; i < _keyScratch.Count; i++)
            {
                ActivePieceView view = _active[_keyScratch[i]];
                ReturnToPool(view.PaletteIndex, view.Instance);
            }

            _active.Clear();
        }

        private GameObject Rent(ushort paletteIndex)
        {
            if (_pools == null || paletteIndex >= _pools.Length)
            {
                return null;
            }

            Stack<GameObject> bucket = _pools[paletteIndex];
            if (bucket.Count > 0)
            {
                return bucket.Pop();
            }

            PieceDefinitionSO def = _registry.Pieces[paletteIndex];
            if (def == null || def.VisualPrefab == null)
            {
                return null;
            }

            return Object.Instantiate(def.VisualPrefab, _parent, false);
        }

        private void ReturnToPool(ushort paletteIndex, GameObject go)
        {
            if (go == null)
            {
                return;
            }

            go.SetActive(false);
            if (_pools != null && paletteIndex < _pools.Length)
            {
                _pools[paletteIndex].Push(go);
            }
            else
            {
                Object.Destroy(go);
            }
        }

        private void PositionView(GameObject go, PlacedPieceRecord rec)
        {
            Vector3 simOrigin = _mapper.GridOriginToSim(rec.Origin);
            go.transform.localPosition = _mapper.SimToArenaLocal(simOrigin);
            go.transform.localRotation = Quaternion.Euler(0f, rec.RotStepsY * 90f, 0f);
            go.transform.localScale = Vector3.one;
        }
    }
}
