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
    }
}
