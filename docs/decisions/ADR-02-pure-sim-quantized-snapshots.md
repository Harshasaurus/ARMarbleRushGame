# ADR-02: Pure-C# Simulation & Host-Authoritative 18-Byte Quantized Snapshots

- **Status:** Accepted
- **Date:** 2026-12-24

## Context
Syncing 2–4 physics marbles with NGO `NetworkRigidbody` objects couples network clients to engine physics, inflates per-client bandwidth, and allows divergence across mobile CPU/FPS variations.

## Decision
1. Isolate grid occupancy, placement rules, KP economy, undo history, solvability BFS, and match state machine in `MarbleCraft.Sim` (`noEngineReferences: true`, verified by `tools/DotNetSimCheck`).
2. Run authoritative simulation exclusively on the Host (`NetcodeMatchLink`), transmitting discrete build commands over NGO 2 `CustomMessagingManager` (`ReliableSequenced`) and streaming marble poses at `20 Hz` (`Unreliable`) via `QuantizedSnapshotCodec` (`18 B / marble`: 3× `short` pos at `1 mm`, 4× `short` quat, 3× `sbyte` vel, 1 B packed id/owner/flags).

## Consequences
- **Positive:** Measured outbound snapshot payload for 4 marbles at `20 Hz` is `77 B/packet` = `1.50 KB/s` (well under the `2.5 KB/s` GDD budget). Zero physics desync; clients cannot bypass Duel lane ownership or protected gate halos.
- **Negative:** Clients wait for host confirmation (`MsgStateSync`) before finalizing placed extensions (mitigated in `ExtensionController` via pending-anchor promotion).
