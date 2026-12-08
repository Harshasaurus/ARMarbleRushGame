namespace MarbleCraft.Sim
{
    /// <summary>Provides the 5 built-in Puzzle Gauntlet challenge tracks encoded as canonical MR1- Track Codes.</summary>
    public static class PuzzleGauntletCatalog
    {
        private static PuzzleGauntletPreset[] s_presets;

        /// <summary>Returns the 5 built-in Puzzle Gauntlet presets validated via TrackCodeCodec.</summary>
        public static PuzzleGauntletPreset[] GetPresets(PieceSpec[] specs)
        {
            if (s_presets == null)
            {
                s_presets = BuildPresets(specs);
            }

            return s_presets;
        }

        private static PuzzleGauntletPreset[] BuildPresets(PieceSpec[] specs)
        {
            return new[]
            {
                BuildPreset(
                    "G1_LOOP",
                    "1. Twin Drop & 360 Loop",
                    "Stack Steep Drops into a Booster to clear Loop 360.",
                    110,
                    new[]
                    {
                        new PlacedPieceRecord(0, 2, 5, 2, 0, 1),
                        new PlacedPieceRecord(2, 3, 5, 2, 0, 1),
                        new PlacedPieceRecord(0, 3, 4, 3, 3, 1),
                        new PlacedPieceRecord(2, 3, 4, 4, 3, 1),
                        new PlacedPieceRecord(1, 4, 2, 4, 0, 1),
                        new PlacedPieceRecord(1, 5, 0, 4, 0, 1),
                        new PlacedPieceRecord(5, 6, 0, 4, 0, 1),
                        new PlacedPieceRecord(6, 7, 0, 4, 0, 1),
                        new PlacedPieceRecord(3, 9, 0, 4, 0, 1),
                        new PlacedPieceRecord(3, 11, 0, 4, 0, 1),
                        new PlacedPieceRecord(12, 13, 0, 4, 0, 1)
                    },
                    specs),
                BuildPreset(
                    "G2_VAULT",
                    "2. Spring Vault & Funnel",
                    "Boost into a Jump Pad to clear an airborne gap into Spiral Funnel.",
                    130,
                    new[]
                    {
                        new PlacedPieceRecord(0, 2, 5, 2, 0, 1),
                        new PlacedPieceRecord(2, 3, 5, 2, 0, 1),
                        new PlacedPieceRecord(0, 3, 4, 3, 3, 1),
                        new PlacedPieceRecord(2, 3, 4, 4, 3, 1),
                        new PlacedPieceRecord(1, 4, 2, 4, 0, 1),
                        new PlacedPieceRecord(5, 5, 2, 4, 0, 1),
                        new PlacedPieceRecord(7, 6, 2, 4, 0, 1),
                        new PlacedPieceRecord(8, 8, 0, 4, 0, 1),
                        new PlacedPieceRecord(3, 10, 0, 4, 0, 1),
                        new PlacedPieceRecord(3, 12, 0, 4, 0, 1)
                    },
                    specs),
                BuildPreset(
                    "G3_PORTAL",
                    "3. Portal Warp Shortcut",
                    "Warp across elevation via Channel-1 Linked Portals directly into Loop 360.",
                    160,
                    new[]
                    {
                        new PlacedPieceRecord(0, 2, 5, 2, 0, 1),
                        new PlacedPieceRecord(13, 3, 5, 2, 0, 1, 1),
                        new PlacedPieceRecord(13, 4, 2, 4, 0, 1, 1),
                        new PlacedPieceRecord(4, 4, 1, 4, 0, 1),
                        new PlacedPieceRecord(1, 5, 0, 4, 0, 1),
                        new PlacedPieceRecord(5, 6, 0, 4, 0, 1),
                        new PlacedPieceRecord(6, 7, 0, 4, 0, 1),
                        new PlacedPieceRecord(3, 9, 0, 4, 0, 1),
                        new PlacedPieceRecord(3, 11, 0, 4, 0, 1),
                        new PlacedPieceRecord(12, 13, 0, 4, 0, 1)
                    },
                    specs),
                BuildPreset(
                    "G4_SPLITTER",
                    "4. Flip-Flop & Tactical Gel",
                    "Alternate lanes using Splitter, Bumper Peg, and Gel Slow Strip.",
                    180,
                    new[]
                    {
                        new PlacedPieceRecord(0, 2, 5, 2, 0, 1),
                        new PlacedPieceRecord(1, 3, 3, 2, 0, 1),
                        new PlacedPieceRecord(2, 4, 3, 2, 0, 1),
                        new PlacedPieceRecord(3, 4, 3, 3, 3, 1),
                        new PlacedPieceRecord(2, 4, 3, 5, 3, 1),
                        new PlacedPieceRecord(9, 5, 3, 5, 0, 1),
                        new PlacedPieceRecord(10, 7, 2, 4, 0, 1),
                        new PlacedPieceRecord(1, 8, 0, 4, 0, 1),
                        new PlacedPieceRecord(11, 9, 0, 4, 0, 1),
                        new PlacedPieceRecord(10, 7, 2, 6, 0, 1),
                        new PlacedPieceRecord(8, 10, 0, 4, 0, 1),
                        new PlacedPieceRecord(3, 12, 0, 4, 0, 1)
                    },
                    specs),
                BuildPreset(
                    "G5_MASTER30",
                    "5. Master 30-Piece Gauntlet",
                    "All 14 pieces combined: Portals, Splitter, Loop, Boosters, Jump, Funnel & Risers.",
                    320,
                    new[]
                    {
                        new PlacedPieceRecord(0, 2, 5, 2, 0, 1),
                        new PlacedPieceRecord(2, 3, 5, 2, 0, 1),
                        new PlacedPieceRecord(0, 3, 4, 3, 1, 1),
                        new PlacedPieceRecord(2, 3, 4, 4, 3, 1),
                        new PlacedPieceRecord(12, 4, 4, 4, 0, 1),
                        new PlacedPieceRecord(9, 5, 4, 4, 0, 1),
                        new PlacedPieceRecord(11, 6, 3, 3, 3, 1),
                        new PlacedPieceRecord(2, 6, 3, 2, 3, 1),
                        new PlacedPieceRecord(0, 7, 3, 2, 0, 1),
                        new PlacedPieceRecord(13, 8, 3, 2, 0, 1, 1),
                        new PlacedPieceRecord(10, 6, 3, 5, 0, 1),
                        new PlacedPieceRecord(2, 7, 3, 5, 0, 1),
                        new PlacedPieceRecord(0, 7, 2, 6, 1, 1),
                        new PlacedPieceRecord(13, 2, 4, 6, 0, 1, 1),
                        new PlacedPieceRecord(4, 2, 3, 6, 0, 1),
                        new PlacedPieceRecord(5, 3, 4, 6, 0, 1),
                        new PlacedPieceRecord(7, 4, 4, 6, 0, 1),
                        new PlacedPieceRecord(8, 5, 2, 6, 0, 1),
                        new PlacedPieceRecord(1, 7, 0, 6, 0, 1),
                        new PlacedPieceRecord(2, 8, 0, 6, 2, 1),
                        new PlacedPieceRecord(0, 8, 0, 5, 3, 1),
                        new PlacedPieceRecord(5, 8, 0, 4, 0, 1),
                        new PlacedPieceRecord(6, 9, 0, 4, 0, 1),
                        new PlacedPieceRecord(12, 11, 0, 4, 0, 1),
                        new PlacedPieceRecord(3, 12, 0, 4, 0, 1),
                        new PlacedPieceRecord(4, 2, 4, 2, 0, 1),
                        new PlacedPieceRecord(4, 2, 3, 2, 0, 1),
                        new PlacedPieceRecord(4, 2, 2, 2, 0, 1),
                        new PlacedPieceRecord(4, 2, 1, 2, 0, 1),
                        new PlacedPieceRecord(4, 2, 0, 2, 0, 1)
                    },
                    specs)
            };
        }

        private static PuzzleGauntletPreset BuildPreset(
            string id,
            string title,
            string subtitle,
            ushort budgetKp,
            PlacedPieceRecord[] pieces,
            PieceSpec[] specs)
        {
            var data = new TrackData(GameMode.SoloPuzzle, budgetKp, pieces);
            string code = specs != null ? TrackCodeCodec.Encode(data) : string.Empty;
            return new PuzzleGauntletPreset(id, title, subtitle, budgetKp, code, pieces.Length);
        }
    }
}
