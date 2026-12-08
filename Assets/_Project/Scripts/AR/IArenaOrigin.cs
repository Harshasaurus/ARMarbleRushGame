using System;
using UnityEngine;

namespace MarbleCraft.AR
{
    /// <summary>Abstracts table origin acquisition across PlaneTap AR, Marker Card, and Virtual Desk.</summary>
    public interface IArenaOrigin
    {
        /// <summary>Gets the current origin lock state.</summary>
        OriginState State { get; }

        /// <summary>Gets the locked or candidate table pose in Unity world space.</summary>
        Pose ArenaPose { get; }

        /// <summary>Raised whenever State transitions.</summary>
        event Action<OriginState> StateChanged;

        /// <summary>Starts or resumes searching for a valid horizontal table surface.</summary>
        void BeginSearch();

        /// <summary>Locks the current candidate pose as the active arena origin.</summary>
        void ConfirmCandidate();

        /// <summary>Clears the locked origin and returns to Searching.</summary>
        void ResetOrigin();
    }
}
