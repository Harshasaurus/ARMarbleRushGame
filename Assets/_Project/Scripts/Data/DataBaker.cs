using System;
using MarbleCraft.Sim;
using UnityEngine;

namespace MarbleCraft.Data
{
    /// <summary>Translates Unity ScriptableObject catalogs into pure-C# MarbleCraft.Sim structs.</summary>
    public static class DataBaker
    {
        /// <summary>Bakes PieceRegistrySO entries into an indexed PieceSpec array usable inside MarbleCraft.Sim.</summary>
        public static PieceSpec[] BakePieces(PieceRegistrySO registry)
        {
            if (registry == null || registry.Pieces == null)
            {
                return Array.Empty<PieceSpec>();
            }

            PieceDefinitionSO[] defs = registry.Pieces;
            var specs = new PieceSpec[defs.Length];

            for (int i = 0; i < defs.Length; i++)
            {
                PieceDefinitionSO def = defs[i];
                if (def == null)
                {
                    continue;
                }

                specs[i] = BakeSinglePiece((ushort)i, def);
            }

            return specs;
        }

        /// <summary>Bakes a single PieceDefinitionSO into an immutable PieceSpec.</summary>
        public static PieceSpec BakeSinglePiece(ushort paletteIndex, PieceDefinitionSO def)
        {
            if (def == null)
            {
                return default;
            }

            Vector3Int[] srcOffsets = def.OccupiedOffsets ?? Array.Empty<Vector3Int>();
            var offsets = new GridOffset[srcOffsets.Length];
            for (int i = 0; i < srcOffsets.Length; i++)
            {
                Vector3Int v = srcOffsets[i];
                offsets[i] = new GridOffset(v.x, v.y, v.z);
            }

            SocketAuthoring[] srcSockets = def.Sockets ?? Array.Empty<SocketAuthoring>();
            var sockets = new SocketDef[srcSockets.Length];
            for (int i = 0; i < srcSockets.Length; i++)
            {
                SocketAuthoring s = srcSockets[i];
                sockets[i] = new SocketDef(
                    new GridOffset(s.CellOffset.x, s.CellOffset.y, s.CellOffset.z),
                    s.Face,
                    s.IsEntry,
                    s.DeltaY,
                    s.AcceptsDropIn);
            }

            return new PieceSpec(
                paletteIndex,
                def.PieceId,
                def.Category,
                def.KpCost,
                def.MaxPerPlayer,
                offsets,
                sockets);
        }

        /// <summary>Bakes MatchConfigSO into pure-simulation MatchRulesConfig.</summary>
        public static MatchRulesConfig BakeMatchConfig(MatchConfigSO config)
        {
            if (config == null)
            {
                return new MatchRulesConfig(
                    GameMode.SharedChaos,
                    SimConstants.DefaultBuildDurationSec,
                    SimConstants.DefaultUpgradeBuildDurationSec,
                    SimConstants.DefaultRaceTimeoutSec,
                    SimConstants.DefaultStartingKp,
                    SimConstants.DefaultUpgradeBonusKp,
                    -14.0f,
                    SimConstants.DefaultRenderScale);
            }

            return new MatchRulesConfig(
                config.DefaultMode,
                config.BuildDurationSec,
                config.UpgradeBuildDurationSec,
                config.RaceTimeoutSec,
                config.StartingKp,
                config.UpgradeBonusKp,
                config.CanonicalGravity,
                config.DefaultRenderScale);
        }
    }
}
