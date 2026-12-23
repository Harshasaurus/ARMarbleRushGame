using UnityEngine;

namespace MarbleCraft.Presentation
{
    /// <summary>Cached procedural colorblind-safe trim meshes (Hexagon for P1 Azure, Diamond for P2 Coral).</summary>
    public static class AccessibilityTrimMesh
    {
        private static Mesh _hexMesh;
        private static Mesh _hexRingMesh;
        private static Mesh _diamondMesh;

        public static Mesh GetHexPlateMesh()
        {
            if (_hexMesh != null) return _hexMesh;
            _hexMesh = BuildRegularPolygon(6, 0.24f, 0f, "MC_HexPlate");
            return _hexMesh;
        }

        public static Mesh GetHexRingMesh()
        {
            if (_hexRingMesh != null) return _hexRingMesh;
            _hexRingMesh = BuildRing(6, 0.90f, 1.12f, "MC_HexRing");
            return _hexRingMesh;
        }

        public static Mesh GetDiamondMesh()
        {
            if (_diamondMesh != null) return _diamondMesh;
            _diamondMesh = BuildRegularPolygon(4, 0.26f, 0f, "MC_DiamondPlate");
            return _diamondMesh;
        }

        private static Mesh BuildRegularPolygon(int sides, float radius, float angleOffsetRad, string name)
        {
            var mesh = new Mesh { name = name };
            var verts = new Vector3[sides + 1];
            var norms = new Vector3[sides + 1];
            var tris = new int[sides * 3];

            verts[0] = Vector3.zero;
            norms[0] = Vector3.up;
            for (int i = 0; i < sides; i++)
            {
                float a = angleOffsetRad + (Mathf.PI * 2f * i) / sides;
                verts[i + 1] = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                norms[i + 1] = Vector3.up;
                int next = i + 1 == sides ? 1 : i + 2;
                tris[i * 3] = 0;
                tris[i * 3 + 1] = next;
                tris[i * 3 + 2] = i + 1;
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildRing(int sides, float innerRadius, float outerRadius, string name)
        {
            var mesh = new Mesh { name = name };
            var verts = new Vector3[sides * 2];
            var norms = new Vector3[sides * 2];
            var tris = new int[sides * 6];

            for (int i = 0; i < sides; i++)
            {
                float a = (Mathf.PI * 2f * i) / sides;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts[i * 2] = new Vector3(c * innerRadius, 0f, s * innerRadius);
                verts[i * 2 + 1] = new Vector3(c * outerRadius, 0f, s * outerRadius);
                norms[i * 2] = Vector3.up;
                norms[i * 2 + 1] = Vector3.up;

                int ni = (i + 1) % sides;
                int t = i * 6;
                tris[t] = i * 2;
                tris[t + 1] = i * 2 + 1;
                tris[t + 2] = ni * 2 + 1;
                tris[t + 3] = i * 2;
                tris[t + 4] = ni * 2 + 1;
                tris[t + 5] = ni * 2;
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
