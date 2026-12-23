# ADR-03: Data-Driven `PieceRegistrySO` & `MR1-` Bit-Packed Track Codes

- **Status:** Accepted
- **Date:** 2026-12-08

## Context
Players need instant cross-platform sharing between Android AR and Desktop Virtual Desk without cloud storage, and designers must be able to introduce new track pieces without modifying simulation or HUD code.

## Decision
1. Author every piece as a `PieceDefinitionSO` asset ordered stably inside `PieceRegistrySO` (`0..13` shipped MVP roster), baked into pure-C# `PieceSpec[]` via `DataBaker`.
2. Encode boards via `TrackCodeCodec` into `MR1-` Base64-compressed strings guarded by CRC-16 checksums, decompression cap checks (zip-bomb defense), and unknown-`PaletteIndex` rejection, rendered offline to scannable QR textures by pure-C# `QrCodeEncoder`.

## Consequences
- **Positive:** Verified zero-code 15th-piece extensibility in automated tests; backward-compatible sharing of built-in Puzzle Gauntlets and custom tracks between mobile and desktop without servers.
- **Negative:** Existing canonical indices `0..13` must remain append-only so historical `MR1-` codes never shift meanings.
