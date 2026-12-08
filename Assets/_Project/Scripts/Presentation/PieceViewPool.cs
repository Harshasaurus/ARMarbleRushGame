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
        private VisualHitPart[][] _hitBoxesByPalette;
        private readonly Dictionary<int, ActivePieceView> _active = new Dictionary<int, ActivePieceView>(SimConstants.MaxBoardPieces);
        private readonly List<int> _keyScratch = new List<int>(SimConstants.MaxBoardPieces);

        private readonly struct VisualHitPart
        {
            public readonly Matrix4x4 PieceToChild;
            public readonly Vector3 BoundsMin;
            public readonly Vector3 BoundsMax;

            public VisualHitPart(Matrix4x4 pieceToChild, Vector3 boundsMin, Vector3 boundsMax)
            {
                PieceToChild = pieceToChild;
                BoundsMin = boundsMin;
                BoundsMax = boundsMax;
            }
        }

        private readonly struct ActivePieceView
        {
            public readonly ushort PaletteIndex;
            public readonly GameObject Instance;
            public readonly PlacedPieceRecord Record;

            public ActivePieceView(ushort paletteIndex, GameObject instance, PlacedPieceRecord record)
            {
                PaletteIndex = paletteIndex;
                Instance = instance;
                Record = record;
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
                _hitBoxesByPalette = System.Array.Empty<VisualHitPart[]>();
                return;
            }

            _pools = new Stack<GameObject>[registry.Pieces.Length];
            _hitBoxesByPalette = new VisualHitPart[registry.Pieces.Length][];
            for (int i = 0; i < registry.Pieces.Length; i++)
            {
                _pools[i] = new Stack<GameObject>(prewarmPerPiece);
                PieceDefinitionSO def = registry.Pieces[i];
                if (def == null || def.VisualPrefab == null)
                {
                    _hitBoxesByPalette[i] = System.Array.Empty<VisualHitPart>();
                    continue;
                }

                _hitBoxesByPalette[i] = BuildVisualHitParts(def.VisualPrefab);

                int warmCount = prewarmPerPiece;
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
                    _active[recordKey] = new ActivePieceView(record.PaletteIndex, existing.Instance, record);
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
            _active[recordKey] = new ActivePieceView(record.PaletteIndex, go, record);
        }

        /// <summary>Zero-allocation raycast against active placed piece visuals, returning hit cell and top-of-stack Y.</summary>
        public bool TryRaycastPlacedPieces(
            Ray worldRay,
            GridWorld world,
            PieceSpec[] specs,
            out PlacedPieceRecord hitRecord,
            out GridCoord hitOccupiedCell,
            out int stackTopY,
            out float hitWorldDistance)
        {
            hitRecord = default;
            hitOccupiedCell = default;
            stackTopY = 0;
            hitWorldDistance = float.PositiveInfinity;

            if (_active.Count == 0 || _hitBoxesByPalette == null || world == null || specs == null || _mapper == null)
            {
                return false;
            }

            bool foundHit = false;
            foreach (KeyValuePair<int, ActivePieceView> kvp in _active)
            {
                ActivePieceView view = kvp.Value;
                if (view.Instance == null || !view.Instance.activeInHierarchy || view.PaletteIndex >= _hitBoxesByPalette.Length)
                {
                    continue;
                }

                VisualHitPart[] parts = _hitBoxesByPalette[view.PaletteIndex];
                if (parts == null || parts.Length == 0)
                {
                    continue;
                }

                Matrix4x4 worldToPiece = view.Instance.transform.worldToLocalMatrix;
                Vector3 pieceOrigin = worldToPiece.MultiplyPoint3x4(worldRay.origin);
                Vector3 pieceDir = worldToPiece.MultiplyVector(worldRay.direction);

                for (int p = 0; p < parts.Length; p++)
                {
                    ref readonly VisualHitPart part = ref parts[p];
                    Vector3 childOrigin = part.PieceToChild.MultiplyPoint3x4(pieceOrigin);
                    Vector3 childDir = part.PieceToChild.MultiplyVector(pieceDir);

                    if (RayIntersectsAabb(childOrigin, childDir, part.BoundsMin, part.BoundsMax, out float t) && t < hitWorldDistance)
                    {
                        hitWorldDistance = t;
                        hitRecord = view.Record;
                        foundHit = true;
                    }
                }
            }

            if (!foundHit)
            {
                return false;
            }

            Vector3 worldHit = worldRay.origin + worldRay.direction * hitWorldDistance;
            Vector3 simHit = _mapper.WorldToSim(worldHit);

            int bestX = hitRecord.X;
            int bestY = hitRecord.Y;
            int bestZ = hitRecord.Z;
            int maxYAtHitXz = hitRecord.Y;

            if (hitRecord.PaletteIndex < specs.Length && specs[hitRecord.PaletteIndex].IsValid)
            {
                GridOffset[] offsets = specs[hitRecord.PaletteIndex].OccupiedOffsets;
                float bestXzDistSq = float.PositiveInfinity;
                for (int i = 0; i < offsets.Length; i++)
                {
                    GridCoord cell = GridRotation.LocalToWorld(hitRecord.Origin, offsets[i], hitRecord.RotStepsY);
                    if (!cell.IsInBounds())
                    {
                        continue;
                    }

                    float dx = (cell.X + 0.5f) - simHit.x;
                    float dz = (cell.Z + 0.5f) - simHit.z;
                    float xzDistSq = dx * dx + dz * dz;
                    if (xzDistSq < bestXzDistSq - 0.0001f || (Mathf.Abs(xzDistSq - bestXzDistSq) <= 0.0001f && cell.Y > bestY))
                    {
                        bestXzDistSq = xzDistSq;
                        bestX = cell.X;
                        bestY = cell.Y;
                        bestZ = cell.Z;
                    }
                }

                // Highest occupied Y of the hit piece at chosen XZ column
                maxYAtHitXz = bestY;
                for (int i = 0; i < offsets.Length; i++)
                {
                    GridCoord cell = GridRotation.LocalToWorld(hitRecord.Origin, offsets[i], hitRecord.RotStepsY);
                    if (cell.X == bestX && cell.Z == bestZ && cell.Y > maxYAtHitXz)
                    {
                        maxYAtHitXz = cell.Y;
                    }
                }
            }

            hitOccupiedCell = new GridCoord(bestX, bestY, bestZ);
            stackTopY = maxYAtHitXz + 1;
            while (stackTopY < SimConstants.GridY && world.IsOccupied(bestX, stackTopY, bestZ))
            {
                stackTopY++;
            }

            return true;
        }

        private static VisualHitPart[] BuildVisualHitParts(GameObject prefabRoot)
        {
            MeshFilter[] filters = prefabRoot.GetComponentsInChildren<MeshFilter>(false);
            if (filters == null || filters.Length == 0)
            {
                return System.Array.Empty<VisualHitPart>();
            }

            var list = new List<VisualHitPart>(filters.Length);
            Matrix4x4 rootWorldToLocal = prefabRoot.transform.worldToLocalMatrix;
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                if (mf == null || mf.sharedMesh == null)
                {
                    continue;
                }

                Bounds b = mf.sharedMesh.bounds;
                Matrix4x4 childToPiece = rootWorldToLocal * mf.transform.localToWorldMatrix;
                list.Add(new VisualHitPart(childToPiece.inverse, b.min, b.max));
            }

            return list.ToArray();
        }

        private static bool RayIntersectsAabb(
            Vector3 origin,
            Vector3 dir,
            Vector3 bMin,
            Vector3 bMax,
            out float hitT)
        {
            float tMin = 0f;
            float tMax = float.PositiveInfinity;

            for (int axis = 0; axis < 3; axis++)
            {
                float d = dir[axis];
                float o = origin[axis];
                float mn = bMin[axis];
                float mx = bMax[axis];
                if (Mathf.Abs(d) < 1e-7f)
                {
                    if (o < mn || o > mx)
                    {
                        hitT = 0f;
                        return false;
                    }
                }
                else
                {
                    float inv = 1f / d;
                    float t1 = (mn - o) * inv;
                    float t2 = (mx - o) * inv;
                    if (t1 > t2)
                    {
                        float tmp = t1;
                        t1 = t2;
                        t2 = tmp;
                    }

                    if (t1 > tMin) tMin = t1;
                    if (t2 < tMax) tMax = t2;
                    if (tMin > tMax)
                    {
                        hitT = 0f;
                        return false;
                    }
                }
            }

            hitT = tMin;
            return true;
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
