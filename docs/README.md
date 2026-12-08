# MarbleCraft AR

> **AR Tabletop Physics Marble-Run Builder & Multiplayer Racer**
> Unity 6 LTS (`6000.x`) · URP · AR Foundation 6 · Netcode for GameObjects 2 · UI Toolkit

## Current Milestone Status
- **UI Design Phase:** Completed (`ui-prototype/marblecraft_ar_ui.html`, Dash Game Arcade UI style + `MarbleCraftTokens.uss`).
- **M0 — Project Setup & AR Spike:** Built and verified in Unity `6000.3.28f1` (`Packages/manifest.json`, 12 `.asmdef` assembly boundaries, `MarbleCraft_URP_Mobile` + `ARBackgroundRendererFeature`, Android `ARCoreLoader`, `Boot`/`MainMenu`/`Match_AR` scenes, Android IL2CPP ARM64 APK at `Builds/MarbleCraftAR-M0.apk` [`32.48 MB`]).
  - *Pending hardware verification:* Installing and running `Builds/MarbleCraftAR-M0.apk` on a physical ARCore Android device (`adb devices` currently has no attached device).
- **M1 — Pure Simulation Core & Track Codes:** Completed and verified (`MarbleCraft.Sim` zero-GC `GridWorld`, `PlacementValidator`, `SolvabilityBfs`, `MatchStateRunner`, `MR1-` `TrackCodeCodec` + CRC-16, `MarbleCraft.Data` `PieceDefinitionSO`/`PieceRegistrySO`/`MatchConfigSO`/`DataBaker`/`PieceDataValidator`, and 14 canonical piece assets + separated physics/visual starter prefabs).
- **M2 — Canonical Physics & Flat Playable Match (`Match_Flat`):** Completed and verified (`HostPhysicsRunner` isolated `50 Hz` `PhysicsScene` at `(0,0,0)` scale `1.0`, `gravity = -14.0 sim m/s²`, `ContinuousSpeculative` `MarbleBody`, `BoosterVolume` + `LoopAssist`, starter 6 U-channel & welded corkscrew `loop_360` prefabs, `ArenaMapper`/`PieceViewPool`/`MarbleViewPool`/`GhostPreview`, `LocalMatchLink` [`IMatchLink`], UI Toolkit `MatchHud`, `OrbitCameraRig`, and `Match_Flat.unity` launched from `MainMenu` -> `PLAY VIRTUAL DESK (M2)`).

## Quick Verification (Pure C# Simulation Boundary)
Run the headless .NET check verifying `MarbleCraft.Sim` compiles and runs with zero `UnityEngine` references:
```powershell
dotnet run --project tools/DotNetSimCheck/DotNetSimCheck.csproj --configuration Release
```

## Opening in Unity 6 (`6000.3.28f1`)
1. Open `D:\Unity\MarbleCraft-AR` in **Unity `6000.3.28f1`**.
2. Use **Tools -> MarbleCraft -> M0 / M1 / M2** menu items (`M0ProjectBootstrap` / `M1DataBootstrap` / `M2SceneBootstrap`) to regenerate scenes, Android/InputSystem settings, canonical pieces, or `Match_Flat.unity`.
3. Run **Window -> General -> Test Runner -> EditMode** (`17/17`) and **PlayMode** (`6/6`) to confirm all M0+M1+M2 checks pass (including zero steady-state GC allocation).
4. Connect an ARCore Android phone via USB (`adb devices`) and install `Builds/MarbleCraftAR-M0.apk` to verify live camera passthrough and plane tap placement of the `0.80m x 0.50m` arena wire box.
