# ADR-01: Decoupled Stationary `PhysicsScene` vs. AR World Simulation

- **Status:** Accepted
- **Date:** 2026-12-08

## Context
Running marble `Rigidbody` physics directly inside the AR camera world beneath a scaled (`0.035–0.065`) and moving `ARAnchor` introduces severe floating-point scale distortion, `ContinuousSpeculative` tunneling through thin loops, and spurious impulse forces whenever ARCore relocalizes or adjusts the anchor pose.

## Decision
Simulate all marbles exclusively inside a dedicated stationary `PhysicsScene` (`LocalPhysicsMode.Physics3D`) in `MarbleCraft.Physics.HostPhysicsRunner` at origin `(0, 0, 0)` and scale `1.0` (`50 Hz` fixed step, `gravity = -14.0 sim m/s²`). Translate resulting canonical poses through `ArenaMapper` into `ArenaRoot` local space strictly for visual rendering (`PieceViewPool`, `MarbleViewPool`, `MatchVfxPool`).

## Consequences
- **Positive:** Identical deterministic behavior across AR Tabletop, Virtual Desk, Track Editor, and headless PlayMode tests; AR tracking loss cleanly pauses the match without shifting marbles; `loop_360` and `funnel_spiral` colliders are authored once at `1.0` sim scale.
- **Negative:** Requires maintaining paired `PhysicsColliderPrefab` and `VisualPrefab` assets and keeping `ArenaMapper` synchronized whenever `RenderScale` changes.
