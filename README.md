# MarbleCraft AR

> **AR Tabletop Physics Marble-Run Builder & Host-Authoritative Multiplayer Racer**
> Unity 6 LTS (`6000.3.28f1`) · URP `17.3.0` · AR Foundation `6.0.8` · Netcode for GameObjects `2.1.1` · UI Toolkit

[![Milestones](https://img.shields.io/badge/Milestones-M0--M7%20Complete-27C8D9)](docs/README.md)
[![Unity](https://img.shields.io/badge/Unity-6000.3.28f1-000000)](ProjectSettings/ProjectVersion.txt)
[![Tests](https://img.shields.io/badge/Tests-7%20.NET%20%7C%2031%20Edit%20%7C%2038%20Play-38EF7D)](docs/PerformanceLog.md)

Build modular marble tracks on a real tabletop in **AR** (or on your desk/PC in **Virtual Desk** mode), share tracks with compact `MR1-` codes & QR previews, and race head-to-head over local Wi-Fi or Android Mobile Hotspot using host-authoritative `50 Hz` isolated physics and `18-byte` quantized marble snapshots.

---

## Play in Under 3 Minutes

### Option A — Android APK (AR Tabletop + Virtual Desk + Multiplayer)
1. Install `Builds/MarbleCraftAR-M7.apk` on an Android phone (API 26+, ARCore supported for `Match_AR`):
   ```powershell
   adb install -r Builds/MarbleCraftAR-M7.apk
   ```
2. Launch **MarbleCraft AR** -> tap **`PLAY VIRTUAL DESK (M2)`** (no camera required) or **`PLAY AR TABLETOP (M4)`** (scan table -> tap **`LOCK TABLE`**).
3. Tap **`CODE / QR`** in the top rail, paste the sample track code below, tap **`LOAD CODE`**, and press **`RACE!`**:
   ```text
   MR1-Y2QQ4ODKYwCCIEUGJoZgRSDrsCWQ5WzFwMigogQkWJUYWBnYlBjYGNiVGJgZOEEEtxIDDwOvEkPNPgA
   ```
   *(Built-in Puzzle Gauntlet `G1_LOOP` — "1. Twin Drop & 360 Loop", decoded & validated via `TrackCodeCodec`.)*

### Option B — Desktop Virtual Desk (Windows x64)
1. Launch `Builds/Desktop/MarbleCraftAR.exe`.
2. Choose **`PLAY VIRTUAL DESK (M2)`** or **`TRACK EDITOR & PUZZLES (M3)`**, paste the `MR1-` code above (or open **`PUZZLES`**), and press **`RACE!`**.
3. Controls: **Right-drag** to orbit, **Middle-drag / Shift+Right-drag** to pan, **Scroll** to zoom, **Left-click** to place/stack/extend, **`R`** rotate, **`Q`/`E`** layer down/up, **`P`** peek trajectory, **`Z`/`Y`** undo/redo.

### 2-Player Local Wi-Fi / Android Hotspot Multiplayer
1. Both devices open **`MULTIPLAYER LOBBY (M5)`**.
2. **Player 1 (Host):** Pick mode (`DUEL`, `CHAOS`, or `BEST OF 3`), pick arena (`VIRTUAL DESK` or `AR TABLETOP`), and tap **`HOST ROOM`**.
3. **Player 2 (Guest):** Tap **`JOIN`** under **LAN ROOMS (AUTO-DISCOVERY)** *(or enter Player 1's shown IP and tap **`JOIN IP`**)*.
4. Player 1 taps **`START MATCH`**. Both devices build together and tap **`RACE!`** to launch the race.

---

## Architecture Overview

```mermaid
flowchart TD
    Core["MarbleCraft.Core (No Deps)"]
    Sim["MarbleCraft.Sim (Pure C#, Zero UnityEngine)"]
    Data["MarbleCraft.Data (ScriptableObjects)"]
    Phys["MarbleCraft.Physics (50 Hz Isolated PhysicsScene)"]
    Net["MarbleCraft.Net (NGO 2 + 18B Quantized Snapshots + LAN)"]
    AR["MarbleCraft.AR (AR Foundation 6 / IArenaOrigin)"]
    Pres["MarbleCraft.Presentation (TrackPieceLit, VFX, Audio, Haptics)"]
    UI["MarbleCraft.UI (UI Toolkit + Tutorial + SafeArea)"]
    App["MarbleCraft.App (Composition Roots & QualityTierController)"]

    Sim --> Core
    Data --> Sim
    Phys --> Core
    Phys --> Sim
    Phys --> Data
    Net --> Core
    Net --> Sim
    Net --> Data
    Net --> Phys
    AR --> Core
    Pres --> Core
    Pres --> Sim
    Pres --> Data
    Pres --> AR
    UI --> Core
    UI --> Sim
    UI --> Data
    UI --> Pres
    App --> UI
    App --> Net
    App --> Phys
    App --> Pres
```

Read more in [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) and our Engineering ADRs:
- [ADR-01: Decoupled Stationary PhysicsScene vs. AR World](docs/decisions/ADR-01-decoupled-physics-scene.md)
- [ADR-02: Pure-C# Sim & 18-Byte Quantized Snapshots](docs/decisions/ADR-02-pure-sim-quantized-snapshots.md)
- [ADR-03: Data-Driven PieceRegistrySO & MR1- Track Codes](docs/decisions/ADR-03-data-driven-registry-and-mr1-codes.md)

---

## Verified Metrics & Automated Test Results (M7)

| Check | Result | Target |
| :--- | :--- | :--- |
| **`DotNetSimCheck`** (pure C#, zero `UnityEngine`) | **`7 / 7` passed** | `0` leaks, `0 B` GC |
| **Unity `EditMode` Suite** | **`31 / 31` passed** (`0` failed, `0` skipped) | `100%` |
| **Unity `PlayMode` Suite** | **`38 / 38` passed** (`0` failed, `0` skipped) | `100%` |
| **`HostPhysicsRunner` `50 Hz` Step Cost** | **`0.033 ms/step`** avg (250 steps) | `<= 0.600 ms` |
| **Quantized Snapshot Traffic (4 marbles @ `20 Hz`)** | **`77 B/pkt` (`1.50 KB/s`)** | `<= 2.5 KB/s` |
| **20-Match Consecutive Soak** | **`20 / 20` finished (`0.000 MB` GC delta)** | `0` crashes, `< 10 MB` |

Full logs and pending on-device profiler measurements: [docs/PerformanceLog.md](docs/PerformanceLog.md) · [docs/DeviceMatrix.md](docs/DeviceMatrix.md) · [docs/CREDITS.md](docs/CREDITS.md) · [docs/ASSUMPTIONS.md](docs/ASSUMPTIONS.md).

---

## Build & Verify From Source (Unity `6000.3.28f1`)
1. Run pure-C# boundary check:
   ```powershell
   dotnet run --project tools/DotNetSimCheck/DotNetSimCheck.csproj
   ```
2. Open `D:\Unity\MarbleCraft-AR` in **Unity `6000.3.28f1`**.
3. Menu tools under **Tools -> MarbleCraft -> M0..M7**:
   - `M6 -> Setup Game Feel, Shaders & Polish` (registers shaders, upgrades 17 `TrackPieceLit` materials, builds all 6 scenes)
   - `M7 -> Build Release Android APK (M7)` -> `Builds/MarbleCraftAR-M7.apk`
   - `M7 -> Build Desktop Virtual Desk (Windows x64)` -> `Builds/Desktop/MarbleCraftAR.exe`
4. Run **Window -> General -> Test Runner -> EditMode & PlayMode**.

## Portfolio Demo Reel Script (60–90s)
1. **0:00–0:20:** Real tabletop AR plane scan, lock `0.80 m × 0.50 m` arena at `0.05` scale, walk around while placing pieces with hologram shadow extensions and `EXTEND +`.
2. **0:20–0:45:** Two-phone Android Hotspot Lobby -> `DUEL` / `CHAOS` build -> synchronized `RACE!` with boost trails, portal warp rings, audio/haptics, and photo-finish slow-mo confetti.
3. **0:45–1:10:** Copy `MR1-` code from mobile -> paste straight into Desktop `MarbleCraftAR.exe` -> identical track races cleanly.
