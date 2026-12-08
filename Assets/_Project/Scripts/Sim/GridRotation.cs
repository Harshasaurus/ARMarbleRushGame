namespace MarbleCraft.Sim
{
    /// <summary>Left-handed Y-up 90-degree rotation math matching Unity Quaternion.Euler(0, steps * 90, 0).</summary>
    public static class GridRotation
    {
        /// <summary>Normalizes any rotation step count into [0..3].</summary>
        public static byte NormalizeSteps(int rotStepsY)
        {
            int m = rotStepsY & 3;
            return (byte)m;
        }

        /// <summary>Rotates a local offset clockwise around +Y by rotStepsY * 90 degrees.</summary>
        public static GridOffset RotateOffset(GridOffset local, int rotStepsY)
        {
            switch (rotStepsY & 3)
            {
                case 0:
                    return local;
                case 1:
                    return new GridOffset(local.Z, local.Y, -local.X);
                case 2:
                    return new GridOffset(-local.X, local.Y, -local.Z);
                default:
                    return new GridOffset(-local.Z, local.Y, local.X);
            }
        }

        /// <summary>Transforms a local offset around an integer origin into world grid coordinates.</summary>
        public static GridCoord LocalToWorld(GridCoord origin, GridOffset local, int rotStepsY)
        {
            GridOffset rotated = RotateOffset(local, rotStepsY);
            return new GridCoord(origin.X + rotated.X, origin.Y + rotated.Y, origin.Z + rotated.Z);
        }

        /// <summary>Rotates horizontal SocketMask face bits clockwise around +Y by rotStepsY * 90 degrees.</summary>
        public static SocketMask RotateMask(SocketMask mask, int rotStepsY)
        {
            int steps = rotStepsY & 3;
            if (steps == 0 || mask == SocketMask.None)
            {
                return mask;
            }

            SocketMask current = mask;
            for (int i = 0; i < steps; i++)
            {
                SocketMask next = SocketMask.None;
                if ((current & SocketMask.PosX) != 0)
                {
                    next |= SocketMask.NegZ;
                }

                if ((current & SocketMask.NegZ) != 0)
                {
                    next |= SocketMask.NegX;
                }

                if ((current & SocketMask.NegX) != 0)
                {
                    next |= SocketMask.PosZ;
                }

                if ((current & SocketMask.PosZ) != 0)
                {
                    next |= SocketMask.PosX;
                }

                current = next;
            }

            return current;
        }

        /// <summary>Returns the opposite face bitmask across a shared cell boundary.</summary>
        public static SocketMask OppositeFace(SocketMask face)
        {
            SocketMask result = SocketMask.None;
            if ((face & SocketMask.PosX) != 0)
            {
                result |= SocketMask.NegX;
            }

            if ((face & SocketMask.NegX) != 0)
            {
                result |= SocketMask.PosX;
            }

            if ((face & SocketMask.PosZ) != 0)
            {
                result |= SocketMask.NegZ;
            }

            if ((face & SocketMask.NegZ) != 0)
            {
                result |= SocketMask.PosZ;
            }

            return result;
        }

        /// <summary>Maps an incoming grid step (from -> to) to the target cell face hit by the marble.</summary>
        public static SocketMask StepToIncomingFace(int dx, int dy, int dz)
        {
            if (dx > 0)
            {
                return SocketMask.NegX;
            }

            if (dx < 0)
            {
                return SocketMask.PosX;
            }

            if (dz > 0)
            {
                return SocketMask.NegZ;
            }

            if (dz < 0)
            {
                return SocketMask.PosZ;
            }

            return SocketMask.None;
        }

        /// <summary>Converts a single cardinal SocketMask face to a horizontal grid delta.</summary>
        public static GridOffset FaceToDelta(SocketMask singleFace)
        {
            switch (singleFace)
            {
                case SocketMask.PosX:
                    return new GridOffset(1, 0, 0);
                case SocketMask.NegX:
                    return new GridOffset(-1, 0, 0);
                case SocketMask.PosZ:
                    return new GridOffset(0, 0, 1);
                case SocketMask.NegZ:
                    return new GridOffset(0, 0, -1);
                default:
                    return default;
            }
        }
    }
}
