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

        /// <summary>Generates separated PhysicsColliderPrefab and VisualPrefab pairs for all 14 canonical pieces.</summary>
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
                case "riser_pillar":
                    BuildRiserPillar(cubeMesh, accentMat, out physPrefab, out visPrefab);
                    return true;
                case "booster_em":
                    BuildBoosterEm(cubeMesh, accentMat, out physPrefab, out visPrefab);
                    return true;
                case "loop_360":
                    BuildLoop360(cubeMesh, accentMat, out physPrefab, out visPrefab);
                    return true;
                case "jump_spring":
                    BuildJumpSpring(cubeMesh, accentMat, out physPrefab, out visPrefab);
                    return true;
                case "funnel_spiral":
                    BuildFunnelSpiral(cubeMesh, accentMat, out physPrefab, out visPrefab);
                    return true;
                case "splitter_flipflop":
                    BuildSplitterFlipFlop(cubeMesh, accentMat, out physPrefab, out visPrefab);
                    return true;
                case "bumper_peg":
                    BuildBumperPeg(cubeMesh, accentMat, out physPrefab, out visPrefab);
                    return true;
                case "gel_slow":
                    BuildGelSlow(cubeMesh, accentMat, out physPrefab, out visPrefab);
                    return true;
                case "checkpoint_gate":
                    BuildCheckpointGate(cubeMesh, accentMat, out physPrefab, out visPrefab);
                    return true;
                case "portal_pair":
                    BuildPortalPair(cubeMesh, accentMat, out physPrefab, out visPrefab);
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
                // 26.565 deg slope fitting strictly within [-0.50..+0.50] X bounds to avoid neighbor overlap
                float angleDeg = -26.565f;
                float length = 1.115f;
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
                // Smooth 5-segment concave Bezier chute trimmed cleanly inside [-0.50..+0.50] cell bounds
                Vector2 p0 = new Vector2(-0.49f, 1.54f);
                Vector2 p1 = new Vector2(0.02f, 0.22f);
                Vector2 p2 = new Vector2(0.49f, 0.05f);

                const int segs = 5;
                for (int i = 0; i < segs; i++)
                {
                    float t0 = (float)i / segs;
                    float t1 = (float)(i + 1) / segs;
                    Vector2 a = EvalQuadratic(p0, p1, p2, t0);
                    Vector2 b = EvalQuadratic(p0, p1, p2, t1);
                    Vector2 delta = b - a;
                    float len = delta.magnitude * 1.05f;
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
                "riser_pillar" => new Color(0.76f, 0.54f, 0.30f, 1f),
                "booster_em" => new Color(1.00f, 0.68f, 0.16f, 1f),
                "booster_chevron" => new Color(1.00f, 0.90f, 0.24f, 1f),
                "loop_360" => new Color(0.95f, 0.34f, 0.28f, 1f),
                "jump_spring" => new Color(1.00f, 0.50f, 0.14f, 1f),
                "funnel_spiral" => new Color(0.22f, 0.78f, 0.68f, 1f),
                "splitter_flipflop" => new Color(0.86f, 0.42f, 0.82f, 1f),
                "bumper_peg" => new Color(0.94f, 0.26f, 0.44f, 1f),
                "gel_slow" => new Color(0.16f, 0.86f, 0.48f, 1f),
                "checkpoint_gate" => new Color(1.00f, 0.80f, 0.22f, 1f),
                "portal_pair" => new Color(0.46f, 0.38f, 0.98f, 1f),
                _ => new Color(0.24f, 0.72f, 0.88f, 1f)
            };

            Shader shader = fallbackMat != null ? fallbackMat.shader : (Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            var mat = new Material(shader) { color = color };
            AssetDatabase.CreateAsset(mat, matPath);
            return mat;
        }

        private static PhysicsMaterial EnsurePhysicsMaterialAsset(string key)
        {
            if (!AssetDatabase.IsValidFolder(MaterialsFolder))
            {
                System.IO.Directory.CreateDirectory(MaterialsFolder);
                AssetDatabase.Refresh();
            }

            string path = $"{MaterialsFolder}/M3_{key}.physicMaterial";
            PhysicsMaterial existing = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (existing != null)
            {
                return existing;
            }

            PhysicsMaterial created = key == "RubberPeg"
                ? CanonicalPhysicsMaterial.CreateRubberPeg()
                : CanonicalPhysicsMaterial.CreateGel();
            created.name = $"M3_{key}";
            AssetDatabase.CreateAsset(created, path);
            return created;
        }

        private static void BuildRiserPillar(Mesh cubeMesh, Material mat, out GameObject physPrefab, out GameObject visPrefab)
        {
            var physRoot = new GameObject("riser_pillar_Phys");
            var visRoot = new GameObject("riser_pillar_Vis");
            try
            {
                AddPart(physRoot.transform, visRoot.transform, cubeMesh, mat, new Vector3(0f, 0.50f, 0f), Quaternion.identity, new Vector3(0.68f, 1.00f, 0.68f), "PillarShaft");
                AddPart(physRoot.transform, visRoot.transform, cubeMesh, mat, new Vector3(0f, 0.04f, 0f), Quaternion.identity, new Vector3(0.88f, 0.08f, 0.88f), "BaseCap");
                AddPart(physRoot.transform, visRoot.transform, cubeMesh, mat, new Vector3(0f, 0.96f, 0f), Quaternion.identity, new Vector3(0.88f, 0.08f, 0.88f), "TopCap");

                physPrefab = PrefabUtility.SaveAsPrefabAsset(physRoot, $"{PhysPrefabsFolder}/riser_pillar_Phys.prefab");
                visPrefab = PrefabUtility.SaveAsPrefabAsset(visRoot, $"{VisPrefabsFolder}/riser_pillar_Vis.prefab");
            }
            finally
            {
                Object.DestroyImmediate(physRoot);
                Object.DestroyImmediate(visRoot);
            }
        }

        private static void BuildJumpSpring(Mesh cubeMesh, Material mat, out GameObject physPrefab, out GameObject visPrefab)
        {
            var physRoot = new GameObject("jump_spring_Phys");
            var visRoot = new GameObject("jump_spring_Vis");
            try
            {
                AddUChannelSegment(physRoot.transform, visRoot.transform, cubeMesh, mat, new Vector3(0f, 0.025f, 0f), Quaternion.identity, 1.0f, 0.90f, 0.42f, 0.05f);

                var triggerGo = new GameObject("JumpZone");
                triggerGo.transform.SetParent(physRoot.transform, false);
                BoxCollider trig = triggerGo.AddComponent<BoxCollider>();
                trig.isTrigger = true;
                trig.center = new Vector3(0.05f, 0.28f, 0f);
                trig.size = new Vector3(0.72f, 0.45f, 0.68f);
                triggerGo.AddComponent<JumpSpringVolume>();

                Material plateMat = EnsureAccentMaterial("booster_chevron", mat);
                AddVisualOnlyBox(visRoot.transform, cubeMesh, plateMat, new Vector3(0.08f, 0.09f, 0f), Quaternion.Euler(0f, 0f, 18f), new Vector3(0.55f, 0.03f, 0.50f), "SpringPad");

                physPrefab = PrefabUtility.SaveAsPrefabAsset(physRoot, $"{PhysPrefabsFolder}/jump_spring_Phys.prefab");
                visPrefab = PrefabUtility.SaveAsPrefabAsset(visRoot, $"{VisPrefabsFolder}/jump_spring_Vis.prefab");
            }
            finally
            {
                Object.DestroyImmediate(physRoot);
                Object.DestroyImmediate(visRoot);
            }
        }

        private static void BuildFunnelSpiral(Mesh cubeMesh, Material mat, out GameObject physPrefab, out GameObject visPrefab)
        {
            var physRoot = new GameObject("funnel_spiral_Phys");
            var visRoot = new GameObject("funnel_spiral_Vis");
            try
            {
                Mesh funnelMesh = EnsureFunnelBasinMesh();

                var physMeshGo = new GameObject("FunnelBasinMesh");
                physMeshGo.transform.SetParent(physRoot.transform, false);
                MeshCollider mc = physMeshGo.AddComponent<MeshCollider>();
                mc.sharedMesh = funnelMesh;
                mc.convex = false;

                var visMeshGo = new GameObject("FunnelBasinMeshVis");
                visMeshGo.transform.SetParent(visRoot.transform, false);
                visMeshGo.AddComponent<MeshFilter>().sharedMesh = funnelMesh;
                visMeshGo.AddComponent<MeshRenderer>().sharedMaterial = mat;

                // Lower exit U-chute catching marble from (0.5, 0.5) center throat and guiding smoothly downhill out +X exit.
                // Tilts down -11 deg toward +X so vertically dropped marbles gain forward exit velocity immediately.
                AddPart(physRoot.transform, visRoot.transform, cubeMesh, mat, new Vector3(0.55f, 0.20f, 0.25f), Quaternion.Euler(0f, 0f, -11f), new Vector3(1.85f, 0.05f, 1.35f), "Deck");
                AddPart(physRoot.transform, visRoot.transform, cubeMesh, mat, new Vector3(-0.36f, 0.42f, 0.25f), Quaternion.identity, new Vector3(0.08f, 0.52f, 1.35f), "BackStop");
                // Angled side deflector wall guiding Z=+0.50 catches neatly toward Z=0.00 (+X exit)
                AddPart(physRoot.transform, visRoot.transform, cubeMesh, mat, new Vector3(0.58f, 0.36f, 0.72f), Quaternion.Euler(0f, 22f, 0f), new Vector3(1.65f, 0.44f, 0.08f), "RailFunnelPosZ");
                AddPart(physRoot.transform, visRoot.transform, cubeMesh, mat, new Vector3(0.55f, 0.36f, -0.41f), Quaternion.identity, new Vector3(1.85f, 0.44f, 0.07f), "RailFunnelNegZ");

                physPrefab = PrefabUtility.SaveAsPrefabAsset(physRoot, $"{PhysPrefabsFolder}/funnel_spiral_Phys.prefab");
                visPrefab = PrefabUtility.SaveAsPrefabAsset(visRoot, $"{VisPrefabsFolder}/funnel_spiral_Vis.prefab");
            }
            finally
            {
                Object.DestroyImmediate(physRoot);
                Object.DestroyImmediate(visRoot);
            }
        }

        private static Mesh EnsureFunnelBasinMesh()
        {
            if (!AssetDatabase.IsValidFolder(MeshesFolder))
            {
                System.IO.Directory.CreateDirectory(MeshesFolder);
                AssetDatabase.Refresh();
            }

            string meshPath = $"{MeshesFolder}/funnel_spiral_Basin.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing == null)
            {
                existing = new Mesh { name = "funnel_spiral_Basin" };
                AssetDatabase.CreateAsset(existing, meshPath);
            }

            // Two-sided thick conical funnel centered at (0.5, y, 0.5):
            // Top rim radius=0.95 at y=1.55 tapering smoothly down to inner open drop throat radius=0.36 at y=0.58.
            const int segs = 32;
            const int rings = 4; // outer top rim, inner top rim, inner throat, outer throat
            Vector3 center = new Vector3(0.5f, 0f, 0.5f);
            float[] radii = { 0.96f, 0.91f, 0.40f, 0.45f };
            float[] heights = { 1.72f, 1.62f, 0.80f, 0.74f };

            var verts = new Vector3[segs * rings];
            var tris = new int[segs * rings * 6];

            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    float a = (float)s / segs * Mathf.PI * 2f;
                    verts[r * segs + s] = center + new Vector3(Mathf.Cos(a) * radii[r], heights[r], Mathf.Sin(a) * radii[r]);
                }
            }

            int tri = 0;
            for (int r = 0; r < rings; r++)
            {
                int rNext = (r + 1) % rings;
                for (int s = 0; s < segs; s++)
                {
                    int sNext = (s + 1) % segs;
                    int a0 = r * segs + s;
                    int a1 = r * segs + sNext;
                    int b0 = rNext * segs + s;
                    int b1 = rNext * segs + sNext;

                    tris[tri++] = a0;
                    tris[tri++] = b1;
                    tris[tri++] = a1;
                    tris[tri++] = a0;
                    tris[tri++] = b0;
                    tris[tri++] = b1;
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

        private static void BuildSplitterFlipFlop(Mesh cubeMesh, Material mat, out GameObject physPrefab, out GameObject visPrefab)
        {
            var physRoot = new GameObject("splitter_flipflop_Phys");
            var visRoot = new GameObject("splitter_flipflop_Vis");
            try
            {
                // Entry U-chute (-0.50..+0.05) opening onto clear wide fork deck (+0.05..+1.50) exiting cleanly toward +Z and -Z
                AddPart(physRoot.transform, visRoot.transform, cubeMesh, mat, new Vector3(0.50f, 0.025f, 0f), Quaternion.identity, new Vector3(2.0f, 0.05f, 1.00f), "Deck");
                AddPart(physRoot.transform, visRoot.transform, cubeMesh, mat, new Vector3(-0.225f, 0.235f, -0.41f), Quaternion.identity, new Vector3(0.55f, 0.42f, 0.07f), "RailL");
                AddPart(physRoot.transform, visRoot.transform, cubeMesh, mat, new Vector3(-0.225f, 0.235f, 0.41f), Quaternion.identity, new Vector3(0.55f, 0.42f, 0.07f), "RailR");
                // Center wedge diverter apex + outer guide backstop near x=+1.46
                AddPart(physRoot.transform, visRoot.transform, cubeMesh, mat, new Vector3(1.44f, 0.235f, 0f), Quaternion.identity, new Vector3(0.08f, 0.42f, 0.28f), "CenterWedge");

                var paddleGo = new GameObject("MechanicalPaddle");
                paddleGo.transform.SetParent(physRoot.transform, false);
                paddleGo.transform.localPosition = new Vector3(0.64f, 0.20f, 0f);
                var visPaddle = new GameObject("MechanicalPaddleVis");
                visPaddle.transform.SetParent(visRoot.transform, false);
                visPaddle.transform.localPosition = new Vector3(0.64f, 0.20f, 0f);
                AddVisualOnlyBox(visPaddle.transform, cubeMesh, EnsureAccentMaterial("booster_chevron", mat), Vector3.zero, Quaternion.identity, new Vector3(0.56f, 0.24f, 0.06f), "Blade");

                var triggerGo = new GameObject("SplitterTrigger");
                triggerGo.transform.SetParent(physRoot.transform, false);
                BoxCollider trig = triggerGo.AddComponent<BoxCollider>();
                trig.isTrigger = true;
                trig.center = new Vector3(0.52f, 0.28f, 0f);
                trig.size = new Vector3(0.24f, 0.45f, 0.70f);
                SplitterPaddle splitter = triggerGo.AddComponent<SplitterPaddle>();
                var sObj = new SerializedObject(splitter);
                sObj.FindProperty("_paddleTransform").objectReferenceValue = paddleGo.transform;
                sObj.ApplyModifiedPropertiesWithoutUndo();

                physPrefab = PrefabUtility.SaveAsPrefabAsset(physRoot, $"{PhysPrefabsFolder}/splitter_flipflop_Phys.prefab");
                visPrefab = PrefabUtility.SaveAsPrefabAsset(visRoot, $"{VisPrefabsFolder}/splitter_flipflop_Vis.prefab");
            }
            finally
            {
                Object.DestroyImmediate(physRoot);
                Object.DestroyImmediate(visRoot);
            }
        }

        private static void BuildBumperPeg(Mesh cubeMesh, Material mat, out GameObject physPrefab, out GameObject visPrefab)
        {
            var physRoot = new GameObject("bumper_peg_Phys");
            var visRoot = new GameObject("bumper_peg_Vis");
            try
            {
                AddPart(physRoot.transform, visRoot.transform, cubeMesh, mat, new Vector3(0f, 0.025f, 0f), Quaternion.identity, new Vector3(1.00f, 0.05f, 0.94f), "Deck");

                // High-restitution central rubber peg (0.88 bounciness)
                PhysicsMaterial rubberMat = EnsurePhysicsMaterialAsset("RubberPeg");
                var pegGo = new GameObject("BumperPegCol");
                pegGo.transform.SetParent(physRoot.transform, false);
                pegGo.transform.localPosition = new Vector3(0f, 0.26f, 0f);
                CapsuleCollider pegCol = pegGo.AddComponent<CapsuleCollider>();
                pegCol.radius = 0.20f;
                pegCol.height = 0.48f;
                pegCol.sharedMaterial = rubberMat;

                Mesh cylMesh = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx") ?? cubeMesh;
                var visPeg = new GameObject("BumperPegVis");
                visPeg.transform.SetParent(visRoot.transform, false);
                visPeg.transform.localPosition = new Vector3(0f, 0.26f, 0f);
                visPeg.transform.localScale = new Vector3(0.40f, 0.22f, 0.40f);
                visPeg.AddComponent<MeshFilter>().sharedMesh = cylMesh;
                visPeg.AddComponent<MeshRenderer>().sharedMaterial = mat;

                physPrefab = PrefabUtility.SaveAsPrefabAsset(physRoot, $"{PhysPrefabsFolder}/bumper_peg_Phys.prefab");
                visPrefab = PrefabUtility.SaveAsPrefabAsset(visRoot, $"{VisPrefabsFolder}/bumper_peg_Vis.prefab");
            }
            finally
            {
                Object.DestroyImmediate(physRoot);
                Object.DestroyImmediate(visRoot);
            }
        }

        private static void BuildGelSlow(Mesh cubeMesh, Material mat, out GameObject physPrefab, out GameObject visPrefab)
        {
            var physRoot = new GameObject("gel_slow_Phys");
            var visRoot = new GameObject("gel_slow_Vis");
            try
            {
                AddUChannelSegment(physRoot.transform, visRoot.transform, cubeMesh, mat, new Vector3(0f, 0.025f, 0f), Quaternion.identity, 1.0f, 0.90f, 0.42f, 0.05f);

                PhysicsMaterial gelMat = EnsurePhysicsMaterialAsset("GelSlow");
                Transform deckTf = physRoot.transform.Find("Deck");
                if (deckTf != null && deckTf.TryGetComponent<BoxCollider>(out BoxCollider deckCol))
                {
                    deckCol.sharedMaterial = gelMat;
                }

                var triggerGo = new GameObject("GelZone");
                triggerGo.transform.SetParent(physRoot.transform, false);
                BoxCollider trig = triggerGo.AddComponent<BoxCollider>();
                trig.isTrigger = true;
                trig.center = new Vector3(0f, 0.28f, 0f);
                trig.size = new Vector3(0.76f, 0.45f, 0.70f);
                triggerGo.AddComponent<GelSlowVolume>();

                AddVisualOnlyBox(visRoot.transform, cubeMesh, mat, new Vector3(0f, 0.058f, 0f), Quaternion.identity, new Vector3(0.72f, 0.02f, 0.62f), "GelStrip");

                physPrefab = PrefabUtility.SaveAsPrefabAsset(physRoot, $"{PhysPrefabsFolder}/gel_slow_Phys.prefab");
                visPrefab = PrefabUtility.SaveAsPrefabAsset(visRoot, $"{VisPrefabsFolder}/gel_slow_Vis.prefab");
            }
            finally
            {
                Object.DestroyImmediate(physRoot);
                Object.DestroyImmediate(visRoot);
            }
        }

        private static void BuildCheckpointGate(Mesh cubeMesh, Material mat, out GameObject physPrefab, out GameObject visPrefab)
        {
            var physRoot = new GameObject("checkpoint_gate_Phys");
            var visRoot = new GameObject("checkpoint_gate_Vis");
            try
            {
                AddUChannelSegment(physRoot.transform, visRoot.transform, cubeMesh, mat, new Vector3(0f, 0.025f, 0f), Quaternion.identity, 1.0f, 0.90f, 0.42f, 0.05f);

                var triggerGo = new GameObject("CheckpointZone");
                triggerGo.transform.SetParent(physRoot.transform, false);
                BoxCollider trig = triggerGo.AddComponent<BoxCollider>();
                trig.isTrigger = true;
                trig.center = new Vector3(0f, 0.30f, 0f);
                trig.size = new Vector3(0.55f, 0.50f, 0.72f);
                triggerGo.AddComponent<CheckpointGateVolume>();

                AddVisualOnlyBox(visRoot.transform, cubeMesh, mat, new Vector3(0f, 0.45f, -0.43f), Quaternion.identity, new Vector3(0.12f, 0.80f, 0.08f), "ArchL");
                AddVisualOnlyBox(visRoot.transform, cubeMesh, mat, new Vector3(0f, 0.45f, 0.43f), Quaternion.identity, new Vector3(0.12f, 0.80f, 0.08f), "ArchR");
                AddVisualOnlyBox(visRoot.transform, cubeMesh, mat, new Vector3(0f, 0.84f, 0f), Quaternion.identity, new Vector3(0.14f, 0.10f, 0.94f), "ArchBanner");

                physPrefab = PrefabUtility.SaveAsPrefabAsset(physRoot, $"{PhysPrefabsFolder}/checkpoint_gate_Phys.prefab");
                visPrefab = PrefabUtility.SaveAsPrefabAsset(visRoot, $"{VisPrefabsFolder}/checkpoint_gate_Vis.prefab");
            }
            finally
            {
                Object.DestroyImmediate(physRoot);
                Object.DestroyImmediate(visRoot);
            }
        }

        private static void BuildPortalPair(Mesh cubeMesh, Material mat, out GameObject physPrefab, out GameObject visPrefab)
        {
            var physRoot = new GameObject("portal_pair_Phys");
            var visRoot = new GameObject("portal_pair_Vis");
            try
            {
                AddUChannelSegment(physRoot.transform, visRoot.transform, cubeMesh, mat, new Vector3(0f, 0.025f, 0f), Quaternion.identity, 1.0f, 0.90f, 0.42f, 0.05f);

                var triggerGo = new GameObject("PortalZone");
                triggerGo.transform.SetParent(physRoot.transform, false);
                BoxCollider trig = triggerGo.AddComponent<BoxCollider>();
                trig.isTrigger = true;
                trig.center = new Vector3(-0.15f, 0.30f, 0f);
                trig.size = new Vector3(0.42f, 0.50f, 0.70f);
                triggerGo.AddComponent<PortalLinkVolume>();

                AddVisualOnlyBox(visRoot.transform, cubeMesh, mat, new Vector3(0f, 0.46f, -0.42f), Quaternion.identity, new Vector3(0.16f, 0.82f, 0.08f), "PortalPostL");
                AddVisualOnlyBox(visRoot.transform, cubeMesh, mat, new Vector3(0f, 0.46f, 0.42f), Quaternion.identity, new Vector3(0.16f, 0.82f, 0.08f), "PortalPostR");
                AddVisualOnlyBox(visRoot.transform, cubeMesh, mat, new Vector3(0f, 0.86f, 0f), Quaternion.identity, new Vector3(0.18f, 0.10f, 0.92f), "PortalRingTop");

                physPrefab = PrefabUtility.SaveAsPrefabAsset(physRoot, $"{PhysPrefabsFolder}/portal_pair_Phys.prefab");
                visPrefab = PrefabUtility.SaveAsPrefabAsset(visRoot, $"{VisPrefabsFolder}/portal_pair_Vis.prefab");
            }
            finally
            {
                Object.DestroyImmediate(physRoot);
                Object.DestroyImmediate(visRoot);
            }
        }
    }
}
