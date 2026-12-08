using UnityEngine;

namespace MarbleCraft.Physics
{
    /// <summary>Factory for the canonical smooth acrylic PhysicsMaterial used across all track colliders and marbles.</summary>
    public static class CanonicalPhysicsMaterial
    {
        /// <summary>Creates a smooth acrylic material matching GDD Section 4 physics calibration.</summary>
        public static PhysicsMaterial CreateAcrylic()
        {
            return new PhysicsMaterial("MarbleCraft_Acrylic")
            {
                dynamicFriction = 0.03f,
                staticFriction = 0.03f,
                bounciness = 0.05f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
        }

        /// <summary>Creates high-restitution rubber material (0.88 bounciness) for kinetic bumper pegs.</summary>
        public static PhysicsMaterial CreateRubberPeg()
        {
            return new PhysicsMaterial("MarbleCraft_RubberPeg")
            {
                dynamicFriction = 0.04f,
                staticFriction = 0.04f,
                bounciness = 0.88f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Maximum
            };
        }

        /// <summary>Creates high-friction viscous gel material (0.80 friction) for gel_slow pads.</summary>
        public static PhysicsMaterial CreateGel()
        {
            return new PhysicsMaterial("MarbleCraft_GelSlow")
            {
                dynamicFriction = 0.80f,
                staticFriction = 0.80f,
                bounciness = 0.01f,
                frictionCombine = PhysicsMaterialCombine.Maximum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
        }
    }
}
