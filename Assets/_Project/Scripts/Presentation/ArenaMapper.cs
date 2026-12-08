using MarbleCraft.Sim;
using UnityEngine;

namespace MarbleCraft.Presentation
{
    /// <summary>Converts between Canonical Sim Space, Arena-Local Space, and AR/World Space (GDD Section 5).</summary>
    public sealed class ArenaMapper
    {
        private readonly Transform _arenaRoot;

        /// <summary>Gets the root Transform representing the scaled tabletop arena.</summary>
        public Transform ArenaRoot => _arenaRoot;

        /// <summary>Gets active render scale converting 1 sim meter to world meters.</summary>
        public float RenderScale { get; private set; } = SimConstants.DefaultRenderScale;

        /// <summary>Creates a coordinate mapper attached to arenaRoot.</summary>
        public ArenaMapper(Transform arenaRoot, float renderScale = SimConstants.DefaultRenderScale)
        {
            _arenaRoot = arenaRoot;
            SetRenderScale(renderScale);
        }

        /// <summary>Applies clamped AR/tabletop scale to ArenaRoot without altering simulation units.</summary>
        public void SetRenderScale(float scale)
        {
            RenderScale = Mathf.Clamp(scale, SimConstants.MinRenderScale, SimConstants.MaxRenderScale);
            if (_arenaRoot != null)
            {
                _arenaRoot.localScale = Vector3.one * RenderScale;
            }
        }

        /// <summary>Converts a canonical simulation position to centered Arena-Local space.</summary>
        public Vector3 SimToArenaLocal(Vector3 simPos)
            => new Vector3(simPos.x - SimConstants.GridX * 0.5f, simPos.y, simPos.z - SimConstants.GridZ * 0.5f);

        /// <summary>Returns the canonical bottom-center sim coordinate for integer grid cell (x, y, z).</summary>
        public Vector3 GridOriginToSim(GridCoord cell)
            => new Vector3(cell.X + 0.5f, cell.Y, cell.Z + 0.5f);

        /// <summary>Converts a canonical simulation position to Unity world space.</summary>
        public Vector3 SimToWorld(Vector3 simPos)
            => _arenaRoot != null ? _arenaRoot.TransformPoint(SimToArenaLocal(simPos)) : SimToArenaLocal(simPos);

        /// <summary>Converts a Unity world position into canonical simulation space.</summary>
        public Vector3 WorldToSim(Vector3 worldPos)
        {
            Vector3 local = _arenaRoot != null ? _arenaRoot.InverseTransformPoint(worldPos) : worldPos;
            return new Vector3(local.x + SimConstants.GridX * 0.5f, local.y, local.z + SimConstants.GridZ * 0.5f);
        }

        /// <summary>Maps a Unity world hit point and active Y slice into clamped canonical GridCoord.</summary>
        public GridCoord WorldToGridCell(Vector3 worldHit, int activeLayerY)
        {
            Vector3 local = _arenaRoot != null ? _arenaRoot.InverseTransformPoint(worldHit) : worldHit;
            int gx = Mathf.Clamp(Mathf.FloorToInt(local.x + SimConstants.GridX * 0.5f), 0, SimConstants.GridX - 1);
            int gz = Mathf.Clamp(Mathf.FloorToInt(local.z + SimConstants.GridZ * 0.5f), 0, SimConstants.GridZ - 1);
            int gy = Mathf.Clamp(activeLayerY, 0, SimConstants.GridY - 1);
            return new GridCoord(gx, gy, gz);
        }

        /// <summary>Zero-allocation raycast onto horizontal slice plane activeLayerY inside ArenaRoot.</summary>
        public bool TryRaycastLayerPlane(Ray worldRay, int activeLayerY, out GridCoord cell)
            => TryRaycastLayerPlane(worldRay, activeLayerY, out cell, out _);

        /// <summary>Zero-allocation raycast onto horizontal slice plane activeLayerY returning hit distance in world space.</summary>
        public bool TryRaycastLayerPlane(Ray worldRay, int activeLayerY, out GridCoord cell, out float enterDistance)
        {
            Vector3 planeOrigin = SimToWorld(new Vector3(SimConstants.GridX * 0.5f, activeLayerY, SimConstants.GridZ * 0.5f));
            Vector3 planeNormal = _arenaRoot != null ? _arenaRoot.up : Vector3.up;
            var plane = new Plane(planeNormal, planeOrigin);
            if (!plane.Raycast(worldRay, out enterDistance) || enterDistance <= 0f)
            {
                cell = default;
                return false;
            }

            Vector3 hitPoint = worldRay.GetPoint(enterDistance);
            Vector3 local = _arenaRoot != null ? _arenaRoot.InverseTransformPoint(hitPoint) : hitPoint;
            int gx = Mathf.FloorToInt(local.x + SimConstants.GridX * 0.5f);
            int gz = Mathf.FloorToInt(local.z + SimConstants.GridZ * 0.5f);
            if (gx < 0 || gx >= SimConstants.GridX || gz < 0 || gz >= SimConstants.GridZ)
            {
                cell = default;
                return false;
            }

            cell = new GridCoord(gx, Mathf.Clamp(activeLayerY, 0, SimConstants.GridY - 1), gz);
            return true;
        }
    }
}
