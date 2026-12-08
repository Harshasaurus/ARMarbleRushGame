# MarbleCraft AR

> **AR Tabletop Physics Marble-Run Builder & Multiplayer Racer**
> Unity 6 LTS (`6000.x`) · URP · AR Foundation 6 · Netcode for GameObjects 2 · UI Toolkit

## Current Milestone Status
- **UI Design Phase:** Completed (`ui-prototype/marblecraft_ar_ui.html`, Dash Game Arcade UI style + `MarbleCraftTokens.uss`).
- **M0 — Project Setup & AR Spike:** Built and verified in Unity `6000.3.28f1` (`Packages/manifest.json`, 12 `.asmdef` assembly boundaries, `MarbleCraft_URP_Mobile` + `ARBackgroundRendererFeature`, Android `ARCoreLoader`, `Boot`/`MainMenu`/`Match_AR` scenes, Android IL2CPP ARM64 APK at `Builds/MarbleCraftAR-M0.apk` [`32.48 MB`]).
  - *Pending hardware verification:* Installing and running `Builds/MarbleCraftAR-M0.apk` on a physical ARCore Android device (`adb devices` currently has no attached device).
- **M1 — Pure Simulation Core & Track Codes:** Completed and verified (`MarbleCraft.Sim` zero-GC `GridWorld`, `PlacementValidator`, `SolvabilityBfs`, `MatchStateRunner`, `MR1-` `TrackCodeCodec` + CRC-16, `MarbleCraft.Data` `PieceDefinitionSO`/`PieceRegistrySO`/`MatchConfigSO`/`DataBaker`/`PieceDataValidator`, and 14 canonical piece assets + separated physics/visual starter prefabs).
- **M2 — Canonical Physics & Flat Playable Match (`Match_Flat`):** Completed and verified (`HostPhysicsRunner` isolated `50 Hz` `PhysicsScene` at `(0,0,0)` scale `1.0`, `gravity = -14.0 sim m/s²`, `ContinuousSpeculative` `MarbleBody`, `BoosterVolume` + `LoopAssist`, starter 6 U-channel & welded corkscrew `loop_360` prefabs, `ArenaMapper`/`PieceViewPool`/`MarbleViewPool`/`GhostPreview`, `LocalMatchLink` [`IMatchLink`], UI Toolkit `MatchHud`, `OrbitCameraRig`, and `Match_Flat.unity` launched from `MainMenu` -> `PLAY VIRTUAL DESK (M2)`).
- **M3 — Track Editor & Full 14-Piece Roster (`TrackEditor`):** Completed and verified (all 14 canonical pieces with separated `PhysicsColliderPrefab` & `VisualPrefab` pairs and trigger physics for `riser_pillar`, `jump_spring`, `funnel_spiral`, `splitter_flipflop`, `bumper_peg`, `gel_slow`, `checkpoint_gate`, and channel-paired `portal_pair`; `SocketSnapAssist` auto-rotation + `loop_360` low-speed advisory with 4-state `GhostPreview`; `TrackUndoHistory` Undo/Redo; 2-second isolated `PeekTrajectoryView`; `QrCodeEncoder` + `TrackJsonStorage` + `TrackCodeModalController` with `MR1-` clipboard/QR/JSON/5 Puzzle Gauntlets up to 30 pieces; zero-code 15th `PieceDefinitionSO` extensibility; `TrackEditor.unity` launched from `MainMenu`).
- **M4 — AR Layer & Walk-Around UX (`Match_AR`):** Completed and verified on Android device (`ZD222LNGN3`, Android 15): `PlaneTapOrigin` + `MarkerSharedOrigin` `IArenaOrigin`, `TrackingMonitor` coaching & 5.0s tracking-loss pause, `LightEstimation`, `OcclusionController`, URP `ShadowCatcher.shader`, `CalibrationOverlay` UI, open-end cross-piece shadow previews + `EXTEND +`, multi-finger orbit/zoom/pan camera controls, unlimited KP toggle, and visual raycast piece stacking via `MatchInstaller` in `Match_AR.unity`.
- **M5 — Multiplayer Lobby & Host-Authoritative NGO 2 Matchmaking (`Lobby`):** Completed and verified (`IMatchSession`, `LocalMatchLink`, `NetcodeMatchLink` via Netcode for GameObjects 2 `CustomMessagingManager` + `UnityTransport` + `MultiplayerSessionContext`, `LanRoomDiscovery` UDP subnet announcer/scanner on port `47777`, `Lobby.uxml`/`Lobby.uss`/`LobbyPresenter`/`LobbyInstaller`/`M5SceneBootstrap`, `MainMenu` `MULTIPLAYER LOBBY (M5)` entry, Android Internet permission enabled, Duel split-lane authority + 20 Hz `RaceSnapshotFrame` broadcast across `Match_Flat`/`Match_AR`).

## Quick Verification (Pure C# Simulation Boundary)
Run the headless .NET check verifying `MarbleCraft.Sim` compiles and runs with zero `UnityEngine` references:
```powershell
dotnet run --project tools/DotNetSimCheck/DotNetSimCheck.csproj --configuration Release
```

## Opening in Unity 6 (`6000.3.28f1`)
1. Open `D:\Unity\MarbleCraft-AR` in **Unity `6000.3.28f1`**.
2. Use **Tools -> MarbleCraft -> M0..M5** menu items (`M0ProjectBootstrap` / `M1DataBootstrap` / `M2SceneBootstrap.SetupM3Project` / `M4SceneBootstrap.SetupM4Project` / `M5SceneBootstrap.SetupM5Project`) to regenerate scenes (`Boot`, `MainMenu`, `Lobby`, `Match_AR`, `Match_Flat`, `TrackEditor`).
3. Run **Window -> General -> Test Runner -> EditMode** (`31/31`) and **PlayMode** (`25/25`) plus `DotNetSimCheck` (`7/7`) to confirm all M0–M5 checks pass.
4. Use **Tools -> MarbleCraft -> M5 -> Build Android APK (M5)** to generate `Builds/MarbleCraftAR-M5.apk` and install on an ARCore Android phone via USB (`adb install -r`).
