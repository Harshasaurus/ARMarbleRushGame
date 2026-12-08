using MarbleCraft.Physics;
using UnityEditor;
using UnityEngine;

namespace MarbleCraft.Editor
{
    /// <summary>Builds realistic 3D collider and visual prefabs for the 6 M2 starter pieces.</summary>
    public static class M2StarterPrefabBuilder
    {
        private const string PhysPrefabsFolder = "Assets/_Project/Prefabs/PhysicsPieces";
        private const string VisPrefabsFolder = "Assets/_Project/Prefabs/VisualPieces";
        private const string MaterialsFolder = "Assets/_Project/Art/Materials";
        private const string MeshesFolder = "Assets/_Project/Art/Meshes";

        /// <summary>Generates separated PhysicsColliderPrefab and VisualPrefab pairs for the 6 starter M2 pieces.</summary>
        public static bool TryBuildStarterPrefabPair(
            string pieceId,
            Mesh cubeMesh,
            Material trackMat,
            out GameObject physPrefab,
            out GameObject visPrefab)
        {
            Material accentMat = EnsureAccentMaterial(pieceId, trackMat);

            switch (pieceId)
            {
                case "ramp_gentle":
                    BuildRampGentle(cubeMesh, accentMat, out physPrefab, out visPrefab);
                    return true;
                case "ramp_steep":
                    BuildRampSteep(cubeMesh, accentMat, out physPrefab, out visPrefab);
                    return true;
                case "turn_banked_90":
                    BuildTurnBanked90(cubeMesh, accentMat, out physPrefab, out visPrefab);
                    return true;
                case "bridge_flat_2":
                    BuildBridgeFlat2(cubeMesh, accentMat, out physPrefab, out visPrefab);
                    return true;
                case "booster_em":
                    BuildBoosterEm(cubeMesh, accentMat, out physPrefab, out visPrefab);
                    return true;
                case "loop_360":
                    BuildLoop360(cubeMesh, accentMat, out physPrefab, out visPrefab);
                    return true;
                default:
                    physPrefab = null;
                    visPrefab = null;
                    return false;
            }
        }

        private static void BuildRampGentle(Mesh cubeMesh, Material mat, out GameObject physPrefab, out GameObject visPrefab)
        {
            var physRoot = new GameObject("ramp_gentle_Phys");
            var visRoot = new GameObject("ramp_gentle_Vis");
            try
            {
                // 26.565 deg slope from (-0.5, 0.55) down to (+0.5, 0.05)
                float angleDeg = -26.565f;
                float length = 1.15f;
                Vector3 center = new Vector3(0f, 0.275f, 0f);
                Quaternion rot = Quaternion.Euler(0f, 0f, angleDeg);

                AddUChannelSegment(physRoot.transform, visRoot.transform, cubeMesh, mat, center, rot, length, 0.90f, 0.42f, 0.05f);

                physPrefab = PrefabUtility.SaveAsPrefabAsset(physRoot, $"{PhysPrefabsFolder}/ramp_gentle_Phys.prefab");
                visPrefab = PrefabUtility.SaveAsPrefabAsset(visRoot, $"{VisPrefabsFolder}/ramp_gentle_Vis.prefab");
            }
            finally
            {
                Object.DestroyImmediate(physRoot);
                Object.DestroyImmediate(visRoot);
            }
        }

        private static void BuildRampSteep(Mesh cubeMesh, Material mat, out GameObject physPrefab, out GameObject visPrefab)
        {
            var physRoot = new GameObject("ramp_steep_Phys");
            var visRoot = new GameObject("ramp_steep_Vis");
            try
            {
                // Smooth 5-segment concave Bezier chute from (-0.5, 1.55) down to (+0.5, 0.05)
                Vector2 p0 = new Vector2(-0.5f, 1.55f);
                Vector2 p1 = new Vector2(0.02f, 0.22f);
                Vector2 p2 = new Vector2(0.50f, 0.05f);

                const int segs = 5;
                for (int i = 0; i < segs; i++)
                {
                    float t0 = (float)i / segs;
                    float t1 = (float)(i + 1) / segs;
                    Vector2 a = EvalQuadratic(p0, p1, p2, t0);
                    Vector2 b = EvalQuadratic(p0, p1, p2, t1);
                    Vector2 delta = b - a;
                    float len = delta.magnitude * 1.12f;
                    float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
                    Vector2 mid = (a + b) * 0.5f;
                    Vector3 pos = new Vector3(mid.x, mid.y - 0.025f, 0f);
                    Quaternion rot = Quaternion.Euler(0f, 0f, angle);
                    AddUChannelSegment(physRoot.transform, visRoot.transform, cubeMesh, mat, pos, rot, len, 0.90f, 0.42f, 0.05f);
                }

                physPrefab = PrefabUtility.SaveAsPrefabAsset(physRoot, $"{PhysPrefabsFolder}/ramp_steep_Phys.prefab");
                visPrefab = PrefabUtility.SaveAsPrefabAsset(visRoot, $"{VisPrefabsFolder}/ramp_steep_Vis.prefab");
            }
            finally
            {
                Object.DestroyImmediate(physRoot);
                Object.DestroyImmediate(visRoot);
            }
        }

        private static void BuildTurnBanked90(Mesh cubeMesh, Material mat, out GameObject physPrefab, out GameObject visPrefab)
        {
            var physRoot = new GameObject("turn_banked_90_Phys");
            var visRoot = new GameObject("turn_banked_90_Vis");
            try
            {
                // Flat floor slab (-0.5..+0.5 in X and Z, top at y = 0.05)
                AddPart(physRoot.transform, visRoot.transform, cubeMesh, mat, new Vector3(0f, 0.025f, 0f), Quaternion.identity, new Vector3(1.0f, 0.05f, 1.0f), "Floor");

                // Inner corner curb near (-0.42, y, +0.42) keeping marble in track
                AddPart(physRoot.transform, visRoot.transform, cubeMesh, mat, new Vector3(-0.42f, 0.16f, 0.42f), Quaternion.identity, new Vector3(0.16f, 0.24f, 0.16f), "InnerPost");

                // Curved outer wall guiding -X (entering toward +X at z=0) onto +Z (exiting at x=0, z=+0.5)
                Vector3 pivot = new Vector3(-0.45f, 0f, 0.45f);
                const int segs = 7;
                float wallRadius = 0.90f;
                for (int i = 0; i < segs; i++)
                {
                    float frac = (i + 0.5f) / segs;
                    float theta = Mathf.Lerp(-Mathf.PI * 0.5f, 0f, frac);
                    Vector3 offset = new Vector3(Mathf.Cos(theta) * wallRadius, 0.22f, Mathf.Sin(theta) * wallRadius);
                    Vector3 worldPos = pivot + offset;
                    // Tangent direction along curve in XZ
                    float yawDeg = -theta * Mathf.Rad2Deg;
                    Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
                    AddPart(physRoot.transform, visRoot.transform, cubeMesh, mat, worldPos + new Vector3(0f, 0.08f, 0f), rot, new Vector3(0.09f, 0.56f, 0.28f), $"BankWall_{i}");
                }

                physPrefab = PrefabUtility.SaveAsPrefabAsset(physRoot, $"{PhysPrefabsFolder}/turn_banked_90_Phys.prefab");
                visPrefab = PrefabUtility.SaveAsPrefabAsset(visRoot, $"{VisPrefabsFolder}/turn_banked_90_Vis.prefab");
            }
            finally
            {
                Object.DestroyImmediate(physRoot);
                Object.DestroyImmediate(visRoot);
            }
        }

        private static void BuildBridgeFlat2(Mesh cubeMesh, Material mat, out GameObject physPrefab, out GameObject visPrefab)
        {
            var physRoot = new GameObject("bridge_flat_2_Phys");
            var visRoot = new GameObject("bridge_flat_2_Vis");
            try
            {
                AddUChannelSegment(
                    physRoot.transform,
                    visRoot.transform,
                    cubeMesh,
                    mat,
                    new Vector3(0.5f, 0.025f, 0f),
                    Quaternion.identity,
                    2.0f,
                    0.90f,
                    0.42f,
                    0.05f);

                physPrefab = PrefabUtility.SaveAsPrefabAsset(physRoot, $"{PhysPrefabsFolder}/bridge_flat_2_Phys.prefab");
                visPrefab = PrefabUtility.SaveAsPrefabAsset(visRoot, $"{VisPrefabsFolder}/bridge_flat_2_Vis.prefab");
            }
            finally
            {
                Object.DestroyImmediate(physRoot);
                Object.DestroyImmediate(visRoot);
            }
        }

        private static void BuildBoosterEm(Mesh cubeMesh, Material mat, out GameObject physPrefab, out GameObject visPrefab)
        {
            var physRoot = new GameObject("booster_em_Phys");
            var visRoot = new GameObject("booster_em_Vis");
            try
            {
                AddUChannelSegment(
                    physRoot.transform,
                    visRoot.transform,
                    cubeMesh,
                    mat,
                    new Vector3(0f, 0.025f, 0f),
                    Quaternion.identity,
                    1.0f,
                    0.90f,
                    0.42f,
                    0.05f);

                // Trigger volume exclusively on PhysicsColliderPrefab
                var triggerGo = new GameObject("BoostZone");
                triggerGo.transform.SetParent(physRoot.transform, false);
                BoxCollider trig = triggerGo.AddComponent<BoxCollider>();
                trig.isTrigger = true;
                trig.center = new Vector3(0f, 0.28f, 0f);
                trig.size = new Vector3(0.80f, 0.45f, 0.70f);
                triggerGo.AddComponent<BoosterVolume>();

                // Visual chevron strip on VisualPrefab
                Material chevronMat = EnsureAccentMaterial("booster_chevron", mat);
                AddVisualOnlyBox(visRoot.transform, cubeMesh, chevronMat, new Vector3(0f, 0.056f, 0f), Quaternion.identity, new Vector3(0.65f, 0.015f, 0.42f), "ChevronPad");

                physPrefab = PrefabUtility.SaveAsPrefabAsset(physRoot, $"{PhysPrefabsFolder}/booster_em_Phys.prefab");
                visPrefab = PrefabUtility.SaveAsPrefabAsset(visRoot, $"{VisPrefabsFolder}/booster_em_Vis.prefab");
            }
            finally
            {
                Object.DestroyImmediate(physRoot);
                Object.DestroyImmediate(visRoot);
            }
        }

        private static void BuildLoop360(Mesh cubeMesh, Material mat, out GameObject physPrefab, out GameObject visPrefab)
        {
            var physRoot = new GameObject("loop_360_Phys");
            var visRoot = new GameObject("loop_360_Vis");
            try
            {
                // Single seamless welded MeshCollider from x=-0.50 entry, around 360 corkscrew, out to x=+1.50 exit
                Mesh loopMesh = EnsureLoopCorkscrewMesh();

                var physMeshGo = new GameObject("LoopTrackMesh");
                physMeshGo.transform.SetParent(physRoot.transform, false);
                MeshCollider mc = physMeshGo.AddComponent<MeshCollider>();
                mc.sharedMesh = loopMesh;
                mc.convex = false;

                var visMeshGo = new GameObject("LoopTrackMeshVis");
                visMeshGo.transform.SetParent(visRoot.transform, false);
                visMeshGo.AddComponent<MeshFilter>().sharedMesh = loopMesh;
                visMeshGo.AddComponent<MeshRenderer>().sharedMaterial = mat;

                BoxCollider loopTrigger = physRoot.AddComponent<BoxCollider>();
                loopTrigger.isTrigger = true;
                loopTrigger.center = new Vector3(0.48f, 0.90f, 0.37f);
                loopTrigger.size = new Vector3(2.2f, 2.2f, 2.20f);
                physRoot.AddComponent<LoopAssist>();

                physPrefab = PrefabUtility.SaveAsPrefabAsset(physRoot, $"{PhysPrefabsFolder}/loop_360_Phys.prefab");
                visPrefab = PrefabUtility.SaveAsPrefabAsset(visRoot, $"{VisPrefabsFolder}/loop_360_Vis.prefab");
            }
            finally
            {
                Object.DestroyImmediate(physRoot);
                Object.DestroyImmediate(visRoot);
            }
        }

        private static Mesh EnsureLoopCorkscrewMesh()
        {
            if (!AssetDatabase.IsValidFolder(MeshesFolder))
            {
                System.IO.Directory.CreateDirectory(MeshesFolder);
                AssetDatabase.Refresh();
            }

            string meshPath = $"{MeshesFolder}/loop_360_Track.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing == null)
            {
                existing = new Mesh { name = "loop_360_Track" };
                AssetDatabase.CreateAsset(existing, meshPath);
            }

            // Build one continuous extruded U-trough along: Straight Entry (Z=0) -> 360 Corkscrew (+Z=+0.72) -> Monotonic Exit S-curve (Z=0)
            // Circle centered at (0.16, 0.63), rIn=0.58 (rOut=0.63, rightmost=+0.79) so Exit curves gently over 0.68m (x=+0.80..+1.48).
            const int entrySteps = 10;
            const int loopSegs = 48;
            const int exitSteps = 18;
            int totalStations = entrySteps + loopSegs + exitSteps + 1;
            const int ringVerts = 8;

            var verts = new Vector3[totalStations * ringVerts];
            var tris = new int[(totalStations - 1) * ringVerts * 6];

            Vector3 loopCenter = new Vector3(0.16f, 0.63f, 0f);
            float rIn = 0.58f;
            float rOut = 0.63f;
            int station = 0;

            void WriteStation(Vector3 bedCenter, Vector3 tangent, Vector3 inDir, float halfW, float wallHLeft, float wallHRight, float thick)
            {
                Vector3 side = Vector3.Cross(tangent.normalized, inDir).normalized;
                float outW = halfW + 0.03f;
                Vector3 p0 = bedCenter + inDir * wallHLeft - side * halfW;
                Vector3 p1 = bedCenter - side * halfW;
                Vector3 p2 = bedCenter + side * halfW;
                Vector3 p3 = bedCenter + inDir * wallHRight + side * halfW;

                Vector3 outerBed = bedCenter - inDir * thick;
                Vector3 q0 = bedCenter + inDir * wallHLeft - side * outW;
                Vector3 q1 = outerBed - side * outW;
                Vector3 q2 = outerBed + side * outW;
                Vector3 q3 = bedCenter + inDir * wallHRight + side * outW;

                int vBase = station * ringVerts;
                verts[vBase + 0] = p0;
                verts[vBase + 1] = p1;
                verts[vBase + 2] = p2;
                verts[vBase + 3] = p3;
                verts[vBase + 4] = q3;
                verts[vBase + 5] = q2;
                verts[vBase + 6] = q1;
                verts[vBase + 7] = q0;
                station++;
            }

            // 1. Straight flush entry deck: (-0.50, 0.050, 0) -> (+0.16, 0.050, 0)
            for (int i = 0; i < entrySteps; i++)
            {
                float tEntry = (float)i / entrySteps;
                float x = Mathf.Lerp(-0.50f, 0.16f, tEntry);
                float widthT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(tEntry / 0.50f));
                float halfW = Mathf.Lerp(0.41f, 0.35f, widthT);
                WriteStation(new Vector3(x, 0.050f, 0f), Vector3.right, Vector3.up, halfW, 0.34f, 0.34f, 0.05f);
            }

            Vector3 EvalLoopPoint(float frac, out Vector3 inDir)
            {
                float angle = -Mathf.PI * 0.5f + frac * (2f * Mathf.PI);
                Vector3 radialOut = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                inDir = -radialOut;
                float shiftT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((frac - 0.16f) / 0.48f));
                float z = Mathf.Lerp(0.0f, 0.72f, shiftT);
                return loopCenter + radialOut * rIn + new Vector3(0f, 0f, z);
            }

            // 2. 360 vertical corkscrew circle: ascending Z=0.00 -> top sweep -> descending Z=+0.72 cleanly beside entry
            for (int i = 0; i <= loopSegs; i++)
            {
                float frac = (float)i / loopSegs;
                Vector3 pos = EvalLoopPoint(frac, out Vector3 inDir);
                Vector3 posNext = frac < 0.99f
                    ? EvalLoopPoint(frac + 0.01f, out _)
                    : pos + Vector3.right * 0.05f;
                Vector3 posPrev = frac > 0.01f
                    ? EvalLoopPoint(frac - 0.01f, out _)
                    : pos - Vector3.right * 0.05f;
                WriteStation(pos, posNext - posPrev, inDir, 0.35f, 0.28f, 0.28f, rOut - rIn);
            }

            float EvalLowSlopeBlend(float u)
            {
                u = Mathf.Clamp01(u);
                if (u <= 0.25f)
                {
                    return (8f / 3f) * u * u;
                }

                if (u < 0.75f)
                {
                    return (1f / 6f) + (4f / 3f) * (u - 0.25f);
                }

                float d = 1f - u;
                return 1f - (8f / 3f) * d * d;
            }

            Vector3 EvalExitPoint(float tExit)
            {
                float x = Mathf.Lerp(0.16f, 1.50f, tExit);
                // Bend gently over x=0.80..1.48 (tExit 0.478..0.985) using C1 parabolic-linear blend (max slope 1.33 vs SmoothStep 1.5).
                float bendT = EvalLowSlopeBlend((tExit - 0.478f) / 0.507f);
                float z = Mathf.Lerp(0.72f, 0.0f, bendT);
                return new Vector3(x, 0.05f, z);
            }

            // 3. Monotonic X exit S-curve back to center lane: starts past loop (+0.80) with +0.24m Z-flare across bend.
            for (int i = 1; i <= exitSteps; i++)
            {
                float tExit = (float)i / exitSteps;
                Vector3 pos = EvalExitPoint(tExit);
                float bendPhase = Mathf.Clamp01((tExit - 0.478f) / 0.507f);
                float bendSin = Mathf.Sin(bendPhase * Mathf.PI);
                float halfW = Mathf.Lerp(0.35f, 0.41f, bendPhase) + 0.24f * bendSin;
                float wallHRight = Mathf.Lerp(0.36f, 0.34f, tExit);
                WriteStation(pos, Vector3.right, Vector3.up, halfW, 0.34f, wallHRight, 0.05f);
            }

            int tri = 0;
            for (int s = 0; s < totalStations - 1; s++)
            {
                int aBase = s * ringVerts;
                int bBase = (s + 1) * ringVerts;
                for (int k = 0; k < ringVerts; k++)
                {
                    int kNext = (k + 1) % ringVerts;
                    int a0 = aBase + k;
                    int a1 = aBase + kNext;
                    int b0 = bBase + k;
                    int b1 = bBase + kNext;

                    tris[tri++] = a0;
                    tris[tri++] = a1;
                    tris[tri++] = b1;
                    tris[tri++] = a0;
                    tris[tri++] = b1;
                    tris[tri++] = b0;
                }
            }

            existing.Clear();
            existing.vertices = verts;
            existing.triangles = tris;
            existing.RecalculateNormals();
            existing.RecalculateBounds();
            EditorUtility.SetDirty(existing);
            AssetDatabase.SaveAssets();
            return existing;
        }

        private static void AddUChannelSegment(
            Transform physParent,
            Transform visParent,
            Mesh cubeMesh,
            Material mat,
            Vector3 center,
            Quaternion rot,
            float lengthX,
            float widthZ,
            float railHeightY,
            float floorThickness)
        {
            AddPart(physParent, visParent, cubeMesh, mat, center, rot, new Vector3(lengthX, floorThickness, widthZ), "Deck");

            float railZ = widthZ * 0.5f - 0.04f;
            float railY = (railHeightY + floorThickness) * 0.5f;
            Vector3 leftOffset = rot * new Vector3(0f, railY, -railZ);
            Vector3 rightOffset = rot * new Vector3(0f, railY, railZ);

            AddPart(physParent, visParent, cubeMesh, mat, center + leftOffset, rot, new Vector3(lengthX, railHeightY, 0.07f), "RailL");
            AddPart(physParent, visParent, cubeMesh, mat, center + rightOffset, rot, new Vector3(lengthX, railHeightY, 0.07f), "RailR");
        }

        private static void AddPart(
            Transform physParent,
            Transform visParent,
            Mesh cubeMesh,
            Material mat,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 size,
            string name)
        {
            var colGo = new GameObject(name);
            colGo.transform.SetParent(physParent, false);
            colGo.transform.localPosition = localPos;
            colGo.transform.localRotation = localRot;
            BoxCollider col = colGo.AddComponent<BoxCollider>();
            col.size = size;

            AddVisualOnlyBox(visParent, cubeMesh, mat, localPos, localRot, size, name);
        }

        private static void AddVisualOnlyBox(
            Transform visParent,
            Mesh cubeMesh,
            Material mat,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 size,
            string name)
        {
            var visGo = new GameObject(name);
            visGo.transform.SetParent(visParent, false);
            visGo.transform.localPosition = localPos;
            visGo.transform.localRotation = localRot;
            visGo.transform.localScale = size;

            MeshFilter mf = visGo.AddComponent<MeshFilter>();
            mf.sharedMesh = cubeMesh;
            MeshRenderer mr = visGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
        }

        private static Vector2 EvalQuadratic(Vector2 p0, Vector2 p1, Vector2 p2, float t)
        {
            float u = 1f - t;
            return (u * u) * p0 + (2f * u * t) * p1 + (t * t) * p2;
        }

        private static Material EnsureAccentMaterial(string key, Material fallbackMat)
        {
            string matPath = $"{MaterialsFolder}/M2_{key}.mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (existing != null)
            {
                return existing;
            }

            Color color = key switch
            {
                "ramp_gentle" => new Color(0.22f, 0.72f, 0.90f, 1f),
                "ramp_steep" => new Color(0.18f, 0.82f, 0.75f, 1f),
                "turn_banked_90" => new Color(0.32f, 0.65f, 0.95f, 1f),
                "bridge_flat_2" => new Color(0.38f, 0.56f, 0.85f, 1f),
                "booster_em" => new Color(1.00f, 0.68f, 0.16f, 1f),
                "booster_chevron" => new Color(1.00f, 0.90f, 0.24f, 1f),
                "loop_360" => new Color(0.95f, 0.34f, 0.28f, 1f),
                _ => new Color(0.24f, 0.72f, 0.88f, 1f)
            };

            Shader shader = fallbackMat != null ? fallbackMat.shader : (Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            var mat = new Material(shader) { color = color };
            AssetDatabase.CreateAsset(mat, matPath);
            return mat;
        }
    }
}
