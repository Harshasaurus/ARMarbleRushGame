using System.Collections.Generic;
using System.IO;
using MarbleCraft.Data;
using MarbleCraft.Sim;
using UnityEditor;
using UnityEngine;

namespace MarbleCraft.Editor
{
    /// <summary>M1 Editor generator and validator for the 14 canonical pieces, separated prefabs, and MatchConfig.</summary>
    public static class M1DataBootstrap
    {
        private const string DataFolder = "Assets/_Project/Data";
        private const string PiecesFolder = "Assets/_Project/Data/Pieces";
        private const string PhysPrefabsFolder = "Assets/_Project/Prefabs/PhysicsPieces";
        private const string VisPrefabsFolder = "Assets/_Project/Prefabs/VisualPieces";
        private const string MaterialsFolder = "Assets/_Project/Art/Materials";

        public const string RegistryAssetPath = DataFolder + "/PieceRegistry.asset";
        public const string MatchConfigAssetPath = DataFolder + "/MatchConfig.asset";

        /// <summary>Creates separated Physics/Visual starter prefabs, 14 PieceDefinitionSOs, PieceRegistrySO, and MatchConfigSO.</summary>
        [MenuItem("Tools/MarbleCraft/M1/Generate 14 Piece Assets & Registry")]
        public static void GenerateCanonicalDataAssets()
        {
            EnsureFolder(DataFolder);
            EnsureFolder(PiecesFolder);
            EnsureFolder("Assets/_Project/Prefabs");
            EnsureFolder(PhysPrefabsFolder);
            EnsureFolder(VisPrefabsFolder);
            EnsureFolder("Assets/_Project/Art");
            EnsureFolder(MaterialsFolder);

            Material placeholderMat = EnsurePlaceholderMaterial();
            Mesh cubeMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");

            Blueprint[] specs = BuildCanonicalBlueprints();
            var definitions = new PieceDefinitionSO[specs.Length];

            for (int i = 0; i < specs.Length; i++)
            {
                Blueprint bp = specs[i];
                GameObject physPrefab;
                GameObject visPrefab;
                if (!M2StarterPrefabBuilder.TryBuildStarterPrefabPair(bp.PieceId, cubeMesh, placeholderMat, out physPrefab, out visPrefab))
                {
                    physPrefab = EnsurePhysicsPrefab(bp);
                    visPrefab = EnsureVisualPrefab(bp, cubeMesh, placeholderMat);
                }

                definitions[i] = EnsurePieceDefinition(bp, physPrefab, visPrefab);
            }

            PieceRegistrySO registry = AssetDatabase.LoadAssetAtPath<PieceRegistrySO>(RegistryAssetPath);
            if (registry == null)
            {
                registry = ScriptableObject.CreateInstance<PieceRegistrySO>();
                AssetDatabase.CreateAsset(registry, RegistryAssetPath);
            }

            registry.Pieces = definitions;
            EditorUtility.SetDirty(registry);

            MatchConfigSO matchConfig = AssetDatabase.LoadAssetAtPath<MatchConfigSO>(MatchConfigAssetPath);
            if (matchConfig == null)
            {
                matchConfig = ScriptableObject.CreateInstance<MatchConfigSO>();
                AssetDatabase.CreateAsset(matchConfig, MatchConfigAssetPath);
            }

            EditorUtility.SetDirty(matchConfig);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var errors = new List<string>();
            if (!PieceDataValidator.ValidateRegistry(registry, errors))
            {
                throw new System.Exception($"M1 PieceRegistry validation failed:\n{string.Join("\n", errors)}");
            }

            Debug.Log($"[MarbleCraft.Editor] M1 generated and validated {definitions.Length} canonical pieces in {RegistryAssetPath}.");
        }

        /// <summary>Validates PieceRegistry.asset against all GDD Section 4 data rules.</summary>
        [MenuItem("Tools/MarbleCraft/M1/Validate Piece Registry & Data")]
        public static void ValidateCanonicalDataAssets()
        {
            PieceRegistrySO registry = AssetDatabase.LoadAssetAtPath<PieceRegistrySO>(RegistryAssetPath);
            var errors = new List<string>();
            if (!PieceDataValidator.ValidateRegistry(registry, errors))
            {
                foreach (string err in errors)
                {
                    Debug.LogError($"[MarbleCraft.Data] {err}");
                }

                throw new System.Exception($"PieceRegistry validation failed with {errors.Count} error(s).");
            }

            Debug.Log($"[MarbleCraft.Data] Validation passed cleanly for {registry.Pieces.Length} pieces.");
        }

        private static GameObject EnsurePhysicsPrefab(in Blueprint bp)
        {
            string path = $"{PhysPrefabsFolder}/{bp.PieceId}_Phys.prefab";
            var root = new GameObject($"{bp.PieceId}_Phys");
            try
            {
                for (int i = 0; i < bp.Offsets.Length; i++)
                {
                    Vector3Int cell = bp.Offsets[i];
                    BoxCollider box = root.AddComponent<BoxCollider>();
                    box.center = new Vector3(cell.x, cell.y + 0.05f, cell.z);
                    box.size = new Vector3(0.95f, 0.1f, 0.95f);
                }

                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static GameObject EnsureVisualPrefab(in Blueprint bp, Mesh cubeMesh, Material mat)
        {
            string path = $"{VisPrefabsFolder}/{bp.PieceId}_Vis.prefab";
            var root = new GameObject($"{bp.PieceId}_Vis");
            try
            {
                for (int i = 0; i < bp.Offsets.Length; i++)
                {
                    Vector3Int cell = bp.Offsets[i];
                    var block = new GameObject($"Cell_{i}");
                    block.transform.SetParent(root.transform, false);
                    block.transform.localPosition = new Vector3(cell.x, cell.y, cell.z);
                    block.transform.localScale = new Vector3(0.9f, 0.25f, 0.9f);

                    MeshFilter mf = block.AddComponent<MeshFilter>();
                    mf.sharedMesh = cubeMesh;
                    MeshRenderer mr = block.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = mat;
                }

                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static PieceDefinitionSO EnsurePieceDefinition(in Blueprint bp, GameObject phys, GameObject vis)
        {
            string assetPath = $"{PiecesFolder}/{bp.PaletteIndex:D2}_{bp.PieceId}.asset";
            PieceDefinitionSO def = AssetDatabase.LoadAssetAtPath<PieceDefinitionSO>(assetPath);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<PieceDefinitionSO>();
                AssetDatabase.CreateAsset(def, assetPath);
            }

            def.PieceId = bp.PieceId;
            def.DisplayName = bp.DisplayName;
            def.Category = bp.Category;
            def.KpCost = bp.KpCost;
            def.MaxPerPlayer = bp.MaxPerPlayer;
            def.OccupiedOffsets = bp.Offsets;
            def.Sockets = bp.Sockets;
            def.PhysicsColliderPrefab = phys;
            def.VisualPrefab = vis;
            EditorUtility.SetDirty(def);
            return def;
        }

        private static Material EnsurePlaceholderMaterial()
        {
            string matPath = $"{MaterialsFolder}/M1_TrackPlaceholder.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat != null)
            {
                return mat;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader) { color = new Color(0.24f, 0.72f, 0.88f, 1f) };
            AssetDatabase.CreateAsset(mat, matPath);
            return mat;
        }

        private static void EnsureFolder(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder))
            {
                Directory.CreateDirectory(folder);
                AssetDatabase.Refresh();
            }
        }

        private static Blueprint[] BuildCanonicalBlueprints()
        {
            Vector3Int[] single = { Vector3Int.zero };
            Vector3Int[] span2X = { Vector3Int.zero, new Vector3Int(1, 0, 0) };
            Vector3Int[] tall2Y = { Vector3Int.zero, new Vector3Int(0, 1, 0) };
            Vector3Int[] loop2X3Y2Z =
            {
                new Vector3Int(0, 0, 0), new Vector3Int(1, 0, 0), new Vector3Int(0, 0, 1), new Vector3Int(1, 0, 1),
                new Vector3Int(0, 1, 0), new Vector3Int(1, 1, 0), new Vector3Int(0, 1, 1), new Vector3Int(1, 1, 1),
                new Vector3Int(0, 2, 0), new Vector3Int(1, 2, 0), new Vector3Int(0, 2, 1), new Vector3Int(1, 2, 1)
            };
            Vector3Int[] funnel2X2X2 =
            {
                new Vector3Int(0, 0, 0), new Vector3Int(1, 0, 0), new Vector3Int(0, 0, 1), new Vector3Int(1, 0, 1),
                new Vector3Int(0, 1, 0), new Vector3Int(1, 1, 0), new Vector3Int(0, 1, 1), new Vector3Int(1, 1, 1)
            };

            SocketAuthoring[] straightSockets =
            {
                new SocketAuthoring { CellOffset = Vector3Int.zero, Face = SocketMask.NegX, IsEntry = true },
                new SocketAuthoring { CellOffset = Vector3Int.zero, Face = SocketMask.PosX, IsEntry = false }
            };

            return new[]
            {
                new Blueprint(0, "ramp_gentle", "Gentle Ramp", PieceCategory.Structural, 5, 0, single, straightSockets),
                new Blueprint(1, "ramp_steep", "Steep Drop", PieceCategory.Structural, 8, 0, tall2Y, new[]
                {
                    new SocketAuthoring { CellOffset = new Vector3Int(0, 1, 0), Face = SocketMask.NegX, IsEntry = true, AcceptsDropIn = true },
                    new SocketAuthoring { CellOffset = Vector3Int.zero, Face = SocketMask.PosX, IsEntry = false }
                }),
                new Blueprint(2, "turn_banked_90", "Banked Turn 90", PieceCategory.Structural, 6, 0, single, new[]
                {
                    new SocketAuthoring { CellOffset = Vector3Int.zero, Face = SocketMask.NegX, IsEntry = true },
                    new SocketAuthoring { CellOffset = Vector3Int.zero, Face = SocketMask.PosZ, IsEntry = false }
                }),
                new Blueprint(3, "bridge_flat_2", "Flat Bridge 2x", PieceCategory.Structural, 8, 0, span2X, new[]
                {
                    new SocketAuthoring { CellOffset = Vector3Int.zero, Face = SocketMask.NegX, IsEntry = true },
                    new SocketAuthoring { CellOffset = new Vector3Int(1, 0, 0), Face = SocketMask.PosX, IsEntry = false }
                }),
                new Blueprint(4, "riser_pillar", "Support Pillar", PieceCategory.Structural, 3, 0, single, System.Array.Empty<SocketAuthoring>()),
                new Blueprint(5, "booster_em", "EM Booster Pad", PieceCategory.Kinetic, 18, 0, single, straightSockets),
                new Blueprint(6, "loop_360", "360 Loop", PieceCategory.Kinetic, 22, 0, loop2X3Y2Z, new[]
                {
                    new SocketAuthoring { CellOffset = Vector3Int.zero, Face = SocketMask.NegX, IsEntry = true },
                    new SocketAuthoring { CellOffset = new Vector3Int(1, 0, 0), Face = SocketMask.PosX, IsEntry = false }
                }),
                new Blueprint(7, "jump_spring", "Jump Pad", PieceCategory.Kinetic, 14, 0, single, new[]
                {
                    new SocketAuthoring { CellOffset = Vector3Int.zero, Face = SocketMask.NegX, IsEntry = true },
                    new SocketAuthoring { CellOffset = Vector3Int.zero, Face = SocketMask.PosX, IsEntry = false, DeltaY = 1 }
                }),
                new Blueprint(8, "funnel_spiral", "Spiral Funnel", PieceCategory.Kinetic, 20, 0, funnel2X2X2, new[]
                {
                    new SocketAuthoring { CellOffset = new Vector3Int(0, 1, 0), Face = SocketMask.NegX | SocketMask.NegZ, IsEntry = true, AcceptsDropIn = true },
                    new SocketAuthoring { CellOffset = new Vector3Int(1, 1, 0), Face = SocketMask.PosX | SocketMask.NegZ, IsEntry = true, AcceptsDropIn = true },
                    new SocketAuthoring { CellOffset = new Vector3Int(0, 1, 1), Face = SocketMask.NegX | SocketMask.PosZ, IsEntry = true, AcceptsDropIn = true },
                    new SocketAuthoring { CellOffset = new Vector3Int(1, 1, 1), Face = SocketMask.PosX | SocketMask.PosZ, IsEntry = true, AcceptsDropIn = true },
                    new SocketAuthoring { CellOffset = Vector3Int.zero, Face = SocketMask.None, IsEntry = false, DeltaY = -1 }
                }),
                new Blueprint(9, "splitter_flipflop", "Flip-Flop Splitter", PieceCategory.Tactical, 16, 0, span2X, new[]
                {
                    new SocketAuthoring { CellOffset = Vector3Int.zero, Face = SocketMask.NegX, IsEntry = true },
                    new SocketAuthoring { CellOffset = new Vector3Int(1, 0, 0), Face = SocketMask.PosZ | SocketMask.NegZ, IsEntry = false }
                }),
                new Blueprint(10, "bumper_peg", "Kinetic Bumper", PieceCategory.Tactical, 10, 0, single, new[]
                {
                    new SocketAuthoring { CellOffset = Vector3Int.zero, Face = SocketMask.PosX | SocketMask.NegX | SocketMask.PosZ | SocketMask.NegZ, IsEntry = true, AcceptsDropIn = true },
                    new SocketAuthoring { CellOffset = Vector3Int.zero, Face = SocketMask.PosX | SocketMask.NegX | SocketMask.PosZ | SocketMask.NegZ, IsEntry = false }
                }),
                new Blueprint(11, "gel_slow", "Gel Slow Strip", PieceCategory.Tactical, 12, 0, single, straightSockets),
                new Blueprint(12, "checkpoint_gate", "Checkpoint Gate", PieceCategory.Utility, 10, 0, single, straightSockets),
                new Blueprint(13, "portal_pair", "Linked Portal Pair", PieceCategory.Utility, 30, 2, single, new[]
                {
                    new SocketAuthoring { CellOffset = Vector3Int.zero, Face = SocketMask.NegX, IsEntry = true, AcceptsDropIn = true },
                    new SocketAuthoring { CellOffset = Vector3Int.zero, Face = SocketMask.PosX, IsEntry = false }
                })
            };
        }

        private readonly struct Blueprint
        {
            public readonly ushort PaletteIndex;
            public readonly string PieceId;
            public readonly string DisplayName;
            public readonly PieceCategory Category;
            public readonly byte KpCost;
            public readonly byte MaxPerPlayer;
            public readonly Vector3Int[] Offsets;
            public readonly SocketAuthoring[] Sockets;

            public Blueprint(
                ushort paletteIndex,
                string pieceId,
                string displayName,
                PieceCategory category,
                byte kpCost,
                byte maxPerPlayer,
                Vector3Int[] offsets,
                SocketAuthoring[] sockets)
            {
                PaletteIndex = paletteIndex;
                PieceId = pieceId;
                DisplayName = displayName;
                Category = category;
                KpCost = kpCost;
                MaxPerPlayer = maxPerPlayer;
                Offsets = offsets;
                Sockets = sockets;
            }
        }
    }
}
