using System.Collections.Generic;
using UnityEngine;

namespace MarbleCraft.Presentation
{
    /// <summary>Precomputed child mesh bounds in piece-local space for zero-allocation OBB raycasting.</summary>
    internal readonly struct VisualHitPart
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

    /// <summary>Shared zero-allocation visual OBB raycaster for collider-free VisualPrefabs.</summary>
    internal static class VisualRaycaster
    {
        public static VisualHitPart[] BuildHitParts(GameObject prefabRoot)
        {
            if (prefabRoot == null)
            {
                return System.Array.Empty<VisualHitPart>();
            }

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

        public static bool TryIntersectInstance(
            Ray worldRay,
            Transform pieceTransform,
            VisualHitPart[] parts,
            ref float bestDist)
        {
            if (pieceTransform == null || parts == null || parts.Length == 0)
            {
                return false;
            }

            Matrix4x4 worldToPiece = pieceTransform.worldToLocalMatrix;
            Vector3 pieceOrigin = worldToPiece.MultiplyPoint3x4(worldRay.origin);
            Vector3 pieceDir = worldToPiece.MultiplyVector(worldRay.direction);

            bool hit = false;
            for (int i = 0; i < parts.Length; i++)
            {
                ref readonly VisualHitPart part = ref parts[i];
                Vector3 childOrigin = part.PieceToChild.MultiplyPoint3x4(pieceOrigin);
                Vector3 childDir = part.PieceToChild.MultiplyVector(pieceDir);
                if (RayIntersectsAabb(childOrigin, childDir, part.BoundsMin, part.BoundsMax, out float t) && t < bestDist)
                {
                    bestDist = t;
                    hit = true;
                }
            }

            return hit;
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
    }
}
