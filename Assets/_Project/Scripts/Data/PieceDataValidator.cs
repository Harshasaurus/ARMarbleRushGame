using System;
using System.Collections.Generic;
using UnityEngine;

namespace MarbleCraft.Data
{
    /// <summary>Validates PieceRegistrySO and PieceDefinitionSO invariants (GDD Section 4).</summary>
    public static class PieceDataValidator
    {
        /// <summary>Validates the full registry and appends human-readable errors to errorsOut.</summary>
        public static bool ValidateRegistry(PieceRegistrySO registry, List<string> errorsOut)
        {
            if (errorsOut == null)
            {
                throw new ArgumentNullException(nameof(errorsOut));
            }

            int initialErrors = errorsOut.Count;
            if (registry == null)
            {
                errorsOut.Add("PieceRegistrySO is null.");
                return false;
            }

            if (registry.Pieces == null || registry.Pieces.Length == 0)
            {
                errorsOut.Add("PieceRegistrySO contains zero pieces.");
                return false;
            }

            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < registry.Pieces.Length; i++)
            {
                PieceDefinitionSO def = registry.Pieces[i];
                if (def == null)
                {
                    errorsOut.Add($"PieceRegistrySO.Pieces[{i}] is null.");
                    continue;
                }

                ValidateDefinition(def, i, seenIds, errorsOut);
            }

            return errorsOut.Count == initialErrors;
        }

        /// <summary>Validates a single PieceDefinitionSO against canonical GDD data rules.</summary>
        public static void ValidateDefinition(
            PieceDefinitionSO def,
            int index,
            HashSet<string> seenIds,
            List<string> errorsOut)
        {
            string label = !string.IsNullOrWhiteSpace(def.PieceId) ? def.PieceId : $"index {index}";

            if (string.IsNullOrWhiteSpace(def.PieceId))
            {
                errorsOut.Add($"Piece[{index}] ({def.name}) has empty/whitespace PieceId.");
            }
            else if (seenIds != null && !seenIds.Add(def.PieceId))
            {
                errorsOut.Add($"Duplicate PieceId '{def.PieceId}' found at index {index}.");
            }

            if (def.KpCost == 0)
            {
                errorsOut.Add($"Piece '{label}' has KpCost == 0.");
            }

            if (def.OccupiedOffsets == null || def.OccupiedOffsets.Length == 0)
            {
                errorsOut.Add($"Piece '{label}' has empty OccupiedOffsets.");
            }
            else
            {
                bool hasOrigin = false;
                var uniqueCells = new HashSet<Vector3Int>();
                for (int i = 0; i < def.OccupiedOffsets.Length; i++)
                {
                    Vector3Int offset = def.OccupiedOffsets[i];
                    if (offset == Vector3Int.zero)
                    {
                        hasOrigin = true;
                    }

                    if (!uniqueCells.Add(offset))
                    {
                        errorsOut.Add($"Piece '{label}' contains duplicate OccupiedOffset {offset}.");
                    }
                }

                if (!hasOrigin)
                {
                    errorsOut.Add($"Piece '{label}' OccupiedOffsets must include origin (0,0,0).");
                }

                if (def.Sockets != null)
                {
                    for (int s = 0; s < def.Sockets.Length; s++)
                    {
                        SocketAuthoring sock = def.Sockets[s];
                        if (!uniqueCells.Contains(sock.CellOffset))
                        {
                            errorsOut.Add($"Piece '{label}' socket[{s}] CellOffset {sock.CellOffset} lies outside OccupiedOffsets.");
                        }

                        if (sock.Face == Sim.SocketMask.None && !sock.AcceptsDropIn && sock.DeltaY == 0)
                        {
                            errorsOut.Add($"Piece '{label}' socket[{s}] has SocketMask.None without vertical drop or delta.");
                        }
                    }
                }
            }

            if (def.PhysicsColliderPrefab == null)
            {
                errorsOut.Add($"Piece '{label}' is missing PhysicsColliderPrefab.");
            }
            else
            {
                if (def.PhysicsColliderPrefab.GetComponentsInChildren<MeshRenderer>(true).Length > 0)
                {
                    errorsOut.Add($"Piece '{label}' PhysicsColliderPrefab must not contain MeshRenderer components.");
                }

                if (def.PhysicsColliderPrefab.GetComponentsInChildren<AudioSource>(true).Length > 0)
                {
                    errorsOut.Add($"Piece '{label}' PhysicsColliderPrefab must not contain AudioSource components.");
                }
            }

            if (def.VisualPrefab == null)
            {
                errorsOut.Add($"Piece '{label}' is missing VisualPrefab.");
            }
            else
            {
                Collider[] colliders = def.VisualPrefab.GetComponentsInChildren<Collider>(true);
                for (int c = 0; c < colliders.Length; c++)
                {
                    if (colliders[c].enabled)
                    {
                        errorsOut.Add($"Piece '{label}' VisualPrefab must not contain active Collider components ({colliders[c].GetType().Name}).");
                        break;
                    }
                }
            }
        }
    }
}
