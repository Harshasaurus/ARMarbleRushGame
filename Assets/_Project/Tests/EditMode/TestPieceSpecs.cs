using System;
using MarbleCraft.Sim;

namespace MarbleCraft.Tests.EditMode
{
    /// <summary>Builds pure-C# canonical 14-piece PieceSpec arrays for headless M1 EditMode tests.</summary>
    internal static class TestPieceSpecs
    {
        public static PieceSpec[] CreateCanonicalCatalog()
        {
            GridOffset[] single = { new GridOffset(0, 0, 0) };
            GridOffset[] span2X = { new GridOffset(0, 0, 0), new GridOffset(1, 0, 0) };
            GridOffset[] tall2Y = { new GridOffset(0, 0, 0), new GridOffset(0, 1, 0) };
            GridOffset[] loop2X3Y2Z =
            {
                new GridOffset(0, 0, 0), new GridOffset(1, 0, 0), new GridOffset(0, 0, 1), new GridOffset(1, 0, 1),
                new GridOffset(0, 1, 0), new GridOffset(1, 1, 0), new GridOffset(0, 1, 1), new GridOffset(1, 1, 1),
                new GridOffset(0, 2, 0), new GridOffset(1, 2, 0), new GridOffset(0, 2, 1), new GridOffset(1, 2, 1)
            };
            GridOffset[] funnel2X2X2 =
            {
                new GridOffset(0, 0, 0), new GridOffset(1, 0, 0), new GridOffset(0, 0, 1), new GridOffset(1, 0, 1),
                new GridOffset(0, 1, 0), new GridOffset(1, 1, 0), new GridOffset(0, 1, 1), new GridOffset(1, 1, 1)
            };

            SocketDef[] straight =
            {
                new SocketDef(new GridOffset(0, 0, 0), SocketMask.NegX, true),
                new SocketDef(new GridOffset(0, 0, 0), SocketMask.PosX, false)
            };

            return new[]
            {
                new PieceSpec(0, "ramp_gentle", PieceCategory.Structural, 5, 0, single, straight),
                new PieceSpec(1, "ramp_steep", PieceCategory.Structural, 8, 0, tall2Y, new[]
                {
                    new SocketDef(new GridOffset(0, 1, 0), SocketMask.NegX, true, acceptsDropIn: true),
                    new SocketDef(new GridOffset(0, 0, 0), SocketMask.PosX, false)
                }),
                new PieceSpec(2, "turn_banked_90", PieceCategory.Structural, 6, 0, single, new[]
                {
                    new SocketDef(new GridOffset(0, 0, 0), SocketMask.NegX, true),
                    new SocketDef(new GridOffset(0, 0, 0), SocketMask.PosZ, false)
                }),
                new PieceSpec(3, "bridge_flat_2", PieceCategory.Structural, 8, 0, span2X, new[]
                {
                    new SocketDef(new GridOffset(0, 0, 0), SocketMask.NegX, true),
                    new SocketDef(new GridOffset(1, 0, 0), SocketMask.PosX, false)
                }),
                new PieceSpec(4, "riser_pillar", PieceCategory.Structural, 3, 0, single, Array.Empty<SocketDef>()),
                new PieceSpec(5, "booster_em", PieceCategory.Kinetic, 18, 0, single, straight),
                new PieceSpec(6, "loop_360", PieceCategory.Kinetic, 22, 0, loop2X3Y2Z, new[]
                {
                    new SocketDef(new GridOffset(0, 0, 0), SocketMask.NegX, true),
                    new SocketDef(new GridOffset(1, 0, 0), SocketMask.PosX, false)
                }),
                new PieceSpec(7, "jump_spring", PieceCategory.Kinetic, 14, 0, single, new[]
                {
                    new SocketDef(new GridOffset(0, 0, 0), SocketMask.NegX, true),
                    new SocketDef(new GridOffset(0, 0, 0), SocketMask.PosX, false, deltaY: 1)
                }),
                new PieceSpec(8, "funnel_spiral", PieceCategory.Kinetic, 20, 0, funnel2X2X2, new[]
                {
                    new SocketDef(new GridOffset(0, 1, 0), SocketMask.NegX | SocketMask.NegZ, true, acceptsDropIn: true),
                    new SocketDef(new GridOffset(1, 1, 0), SocketMask.PosX | SocketMask.NegZ, true, acceptsDropIn: true),
                    new SocketDef(new GridOffset(0, 1, 1), SocketMask.NegX | SocketMask.PosZ, true, acceptsDropIn: true),
                    new SocketDef(new GridOffset(1, 1, 1), SocketMask.PosX | SocketMask.PosZ, true, acceptsDropIn: true),
                    new SocketDef(new GridOffset(0, 0, 0), SocketMask.None, false, deltaY: -1)
                }),
                new PieceSpec(9, "splitter_flipflop", PieceCategory.Tactical, 16, 0, span2X, new[]
                {
                    new SocketDef(new GridOffset(0, 0, 0), SocketMask.NegX, true),
                    new SocketDef(new GridOffset(1, 0, 0), SocketMask.PosZ | SocketMask.NegZ, false)
                }),
                new PieceSpec(10, "bumper_peg", PieceCategory.Tactical, 10, 0, single, new[]
                {
                    new SocketDef(new GridOffset(0, 0, 0), SocketMask.PosX | SocketMask.NegX | SocketMask.PosZ | SocketMask.NegZ, true, acceptsDropIn: true),
                    new SocketDef(new GridOffset(0, 0, 0), SocketMask.PosX | SocketMask.NegX | SocketMask.PosZ | SocketMask.NegZ, false)
                }),
                new PieceSpec(11, "gel_slow", PieceCategory.Tactical, 12, 0, single, straight),
                new PieceSpec(12, "checkpoint_gate", PieceCategory.Utility, 10, 0, single, straight),
                new PieceSpec(13, "portal_pair", PieceCategory.Utility, 30, 2, single, new[]
                {
                    new SocketDef(new GridOffset(0, 0, 0), SocketMask.NegX, true, acceptsDropIn: true),
                    new SocketDef(new GridOffset(0, 0, 0), SocketMask.PosX, false)
                })
            };
        }
    }
}
