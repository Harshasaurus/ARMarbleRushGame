using MarbleCraft.Net;
using MarbleCraft.Physics;
using MarbleCraft.Presentation;
using UnityEngine;

namespace MarbleCraft.App
{
    /// <summary>Zero-alloc snapshot diff detector triggering boost, portal warp, and bumper FX/SFX from RaceSnapshotFrames.</summary>
    public sealed class SnapshotFxTracker
    {
        private readonly Vector3[] _prevPos = new Vector3[4];
        private readonly Vector3[] _prevVel = new Vector3[4];
        private readonly bool[] _prevActive = new bool[4];
        private readonly bool[] _prevBoosting = new bool[4];
        private readonly bool[] _prevRespawning = new bool[4];
        private float _lastBumperFxTime = -10f;
        private float _lastPortalFxTime = -10f;

        public float FastestMarbleSpeed { get; private set; }

        public void Reset()
        {
            FastestMarbleSpeed = 0f;
            for (int i = 0; i < 4; i++)
            {
                _prevActive[i] = false;
                _prevBoosting[i] = false;
                _prevRespawning[i] = false;
            }
        }

        public void ProcessFrame(
            in RaceSnapshotFrame frame,
            byte localOwnerSlot,
            MatchVfxPool vfx,
            MatchAudioService audio,
            HapticsService haptics)
        {
            float maxSpeed = 0f;
            float now = Time.unscaledTime;

            for (int i = 0; i < 4; i++)
            {
                if (i >= frame.ActiveCount)
                {
                    _prevActive[i] = false;
                    _prevBoosting[i] = false;
                    _prevRespawning[i] = false;
                    continue;
                }

                MarbleSnapshot snap = frame.Marbles[i];
                bool boosting = (snap.StateFlags & MarbleSnapshot.FlagBoosting) != 0;
                bool respawning = (snap.StateFlags & MarbleSnapshot.FlagRespawning) != 0;
                float speed = snap.Velocity.magnitude;
                if (!respawning && speed > maxSpeed)
                {
                    maxSpeed = speed;
                }

                bool isOwn = snap.OwnerSlot == localOwnerSlot || localOwnerSlot == 0;
                if (_prevActive[i] && !respawning && !_prevRespawning[i])
                {
                    if (boosting && !_prevBoosting[i])
                    {
                        vfx?.SpawnBoostBurst(snap.Position);
                        audio?.PlayBoost();
                        if (isOwn) haptics?.LightPulse();
                    }
                    else if (Vector3.Distance(snap.Position, _prevPos[i]) > 1.6f && now - _lastPortalFxTime > 0.25f)
                    {
                        _lastPortalFxTime = now;
                        vfx?.SpawnPortalWarp(_prevPos[i]);
                        vfx?.SpawnPortalWarp(snap.Position);
                        audio?.PlayPortal();
                        if (isOwn) haptics?.LightPulse();
                    }
                    else if (_prevVel[i].sqrMagnitude > 4f && snap.Velocity.sqrMagnitude > 4f &&
                             Vector3.Angle(_prevVel[i], snap.Velocity) > 65f &&
                             now - _lastBumperFxTime > 0.14f)
                    {
                        _lastBumperFxTime = now;
                        vfx?.SpawnBumperSparks(snap.Position);
                        audio?.PlayBumper();
                        if (isOwn) haptics?.Tick();
                    }
                }

                _prevActive[i] = true;
                _prevPos[i] = snap.Position;
                _prevVel[i] = snap.Velocity;
                _prevBoosting[i] = boosting;
                _prevRespawning[i] = respawning;
            }

            FastestMarbleSpeed = maxSpeed;
        }
    }
}
