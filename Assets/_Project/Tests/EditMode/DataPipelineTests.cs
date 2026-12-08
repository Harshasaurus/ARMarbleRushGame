using System.Collections.Generic;
using MarbleCraft.Data;
using MarbleCraft.Sim;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace MarbleCraft.Tests.EditMode
{
    /// <summary>Verifies M1 ScriptableObject catalog integrity, DataBaker output, and layer separation.</summary>
    public sealed class DataPipelineTests
    {
        [Test]
        public void CanonicalPieceRegistry_PassesValidation_AndBakes14Specs()
        {
            var registry = AssetDatabase.LoadAssetAtPath<PieceRegistrySO>("Assets/_Project/Data/PieceRegistry.asset");
            Assert.IsNotNull(registry, "PieceRegistry.asset must exist via M1DataBootstrap.");

            var errors = new List<string>();
            bool valid = PieceDataValidator.ValidateRegistry(registry, errors);
            Assert.IsTrue(valid, string.Join("\n", errors));
            Assert.AreEqual(14, registry.Pieces.Length);

            PieceSpec[] baked = DataBaker.BakePieces(registry);
            Assert.AreEqual(14, baked.Length);
            Assert.AreEqual("ramp_gentle", baked[0].PieceId);
            Assert.AreEqual("portal_pair", baked[13].PieceId);

            var config = AssetDatabase.LoadAssetAtPath<MatchConfigSO>("Assets/_Project/Data/MatchConfig.asset");
            Assert.IsNotNull(config);
            MatchRulesConfig bakedConfig = DataBaker.BakeMatchConfig(config);
            Assert.AreEqual(100, bakedConfig.StartingKp);
            Assert.AreEqual(-14.0f, bakedConfig.CanonicalGravity, 0.001f);
        }

        [Test]
        public void DataValidator_Rejects_DuplicateIds_ZeroCost_InvalidOffsets_And_MixedLayerComponents()
        {
            GameObject cleanPhys = new GameObject("CleanPhys", typeof(BoxCollider));
            GameObject cleanVis = new GameObject("CleanVis", typeof(MeshFilter), typeof(MeshRenderer));
            GameObject dirtyPhys = new GameObject("DirtyPhys", typeof(BoxCollider), typeof(MeshRenderer));
            GameObject dirtyVis = new GameObject("DirtyVis", typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider));

            PieceRegistrySO reg = ScriptableObject.CreateInstance<PieceRegistrySO>();
            PieceDefinitionSO p1 = ScriptableObject.CreateInstance<PieceDefinitionSO>();
            PieceDefinitionSO p2 = ScriptableObject.CreateInstance<PieceDefinitionSO>();
            PieceDefinitionSO badOffsets = ScriptableObject.CreateInstance<PieceDefinitionSO>();
            PieceDefinitionSO badMixed = ScriptableObject.CreateInstance<PieceDefinitionSO>();

            try
            {
                p1.PieceId = "dup_id";
                p1.KpCost = 5;
                p1.OccupiedOffsets = new[] { Vector3Int.zero };
                p1.PhysicsColliderPrefab = cleanPhys;
                p1.VisualPrefab = cleanVis;

                p2.PieceId = "dup_id";
                p2.KpCost = 0; // Also invalid cost
                p2.OccupiedOffsets = new[] { Vector3Int.zero };
                p2.PhysicsColliderPrefab = cleanPhys;
                p2.VisualPrefab = cleanVis;

                badOffsets.PieceId = "no_origin_and_bad_socket";
                badOffsets.KpCost = 4;
                badOffsets.OccupiedOffsets = new[] { new Vector3Int(1, 0, 0) }; // Missing (0,0,0)
                badOffsets.Sockets = new[]
                {
                    new SocketAuthoring { CellOffset = new Vector3Int(9, 0, 0), Face = SocketMask.PosX, IsEntry = false }
                };
                badOffsets.PhysicsColliderPrefab = cleanPhys;
                badOffsets.VisualPrefab = cleanVis;

                badMixed.PieceId = "mixed_components";
                badMixed.KpCost = 10;
                badMixed.OccupiedOffsets = new[] { Vector3Int.zero };
                badMixed.PhysicsColliderPrefab = dirtyPhys; // Has MeshRenderer
                badMixed.VisualPrefab = dirtyVis;           // Has active BoxCollider

                reg.Pieces = new[] { p1, p2, badOffsets, badMixed };

                var errors = new List<string>();
                bool valid = PieceDataValidator.ValidateRegistry(reg, errors);

                Assert.IsFalse(valid);
                Assert.That(errors, Has.Some.Contains("Duplicate PieceId 'dup_id'"));
                Assert.That(errors, Has.Some.Contains("KpCost == 0"));
                Assert.That(errors, Has.Some.Contains("must include origin (0,0,0)"));
                Assert.That(errors, Has.Some.Contains("lies outside OccupiedOffsets"));
                Assert.That(errors, Has.Some.Contains("PhysicsColliderPrefab must not contain MeshRenderer"));
                Assert.That(errors, Has.Some.Contains("VisualPrefab must not contain active Collider"));
            }
            finally
            {
                Object.DestroyImmediate(p1);
                Object.DestroyImmediate(p2);
                Object.DestroyImmediate(badOffsets);
                Object.DestroyImmediate(badMixed);
                Object.DestroyImmediate(reg);
                Object.DestroyImmediate(cleanPhys);
                Object.DestroyImmediate(cleanVis);
                Object.DestroyImmediate(dirtyPhys);
                Object.DestroyImmediate(dirtyVis);
            }
        }
    }
}
