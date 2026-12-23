# MarbleCraft AR — Architecture Overview

## Strict Inward Assembly Dependency Graph
Compile-time enforced via `.asmdef` files under `Assets/_Project/Scripts/`:

- `MarbleCraft.Core` — `IEventBus`, `EventBus`, `ServiceRegistry`, `StateMachine<T>`, `ISettingsService`, `QualityTier`, `QrCodeEncoder`, `Log` *(zero assembly references)*
- `MarbleCraft.Sim` — Pure C# simulation (`noEngineReferences: true`, zero `UnityEngine` / `UnityEditor` references): `GridWorld`, `PlacementValidator`, `SolvabilityBfs`, `SocketSnapAssist`, `TrackExtensionAssist`, `TrackUndoHistory`, `TrackCodeCodec` (`MR1-` + CRC-16), `PuzzleGauntletCatalog`, `MatchStateRunner`
- `MarbleCraft.Data` — `ScriptableObject` catalog assets (`PieceDefinitionSO`, `PieceRegistrySO`, `MatchConfigSO`, `DataBaker`, `PieceDataValidator`)
- `MarbleCraft.Physics` — Isolated canonical `50 Hz` `PhysicsScene` at origin `(0,0,0)` scale `1.0` (`HostPhysicsRunner`, `MarbleBody`, `BoosterVolume`, `LoopAssist`, trigger volumes)
- `MarbleCraft.Net` — Host-authoritative NGO `2.1.1` session layer (`IMatchLink`, `IMatchSession`, `LocalMatchLink`, `NetcodeMatchLink`, `QuantizedSnapshotCodec` [18 B/marble], `LanRoomDiscovery` [multi-interface broadcast + hotspot gateway `MCAR5_PING` probe], `MultiplayerSessionContext`)
- `MarbleCraft.AR` — AR Foundation `6.0.8` behind `IArenaOrigin` & `ITrackingMonitor` (`PlaneTapOrigin`, `MarkerSharedOrigin`, `FixedPoseOrigin`, `TrackingMonitor`, `LightEstimation`, `OcclusionController`)
- `MarbleCraft.Presentation` — `ArenaMapper`, `PieceViewPool` (team `MaterialPropertyBlock` + pop animations + accessibility badges), `MarbleViewPool` (clear-coat + `TrailRenderer` + crests), `GhostPreview` / `ExtensionShadowPool` (`TrackPieceLit` hologram mode), `PeekTrajectoryView`, `AccessibilityTrimMesh`, `MatchVfxPool`, `ProceduralAudioBank`, `MatchAudioService`, `HapticsService`
- `MarbleCraft.UI` — UI Toolkit `.uxml` / `.uss`, `SafeAreaContainer`, `MainMenuPresenter`, `LobbyPresenter`, `CalibrationOverlayPresenter`, `MatchHudPresenter`, `TrackCodeModalController`, `TutorialController`
- `MarbleCraft.App` — Composition roots (`Boot`, `MainMenuInstaller`, `LobbyInstaller`, `MatchFlatInstaller`, `MatchInstaller`, `SettingsService`, `QualityTierController`, `OrbitCameraRig`, `BuildTouchInput`, `BuildPlacementHelper`, `ExtensionController`, `PhotoFinishSlowMo`, `SnapshotFxTracker`)
- `MarbleCraft.Editor` — Deterministic scene/asset/release bootstrappers (`M0ProjectBootstrap` through `M7ReleaseBootstrap`)

## Coordinate Systems
- **Sim Grid Space:** `16 (X) × 8 (Y) × 10 (Z)` integer voxels (`1.0` sim meter per cell).
- **Canonical Physics Space:** Stationary `PhysicsScene` at `(0,0,0)`, scale `1.0`, `gravity = -14.0 sim m/s²`, `50 Hz` fixed step.
- **Arena-Local / AR Space:** Centered on physical table surface via `ArenaMapper`, scaled by `RenderScale` (`0.035..0.065`, default `0.05` -> `0.80 m × 0.40 m × 0.50 m`). Physics never reads AR transforms.

## Master Shaders
- `Assets/_Project/Shaders/TrackPieceLit.shader` — SRP-Batcher URP shader for all track pieces, marbles, and animated ghost/extension holograms.
- `Assets/_Project/Shaders/ShadowCatcher.shader` — Receives real-time directional light shadows over live AR camera passthrough.

## Scenes (All 6 Registered in `EditorBuildSettings`)
1. `Boot.unity` — Display orientation, `60 FPS` cap, `ServiceRegistry`, `QualityTierController`.
2. `MainMenu.unity` — Dash Game arcade menu (`Virtual Desk`, `AR Tabletop`, `Track Editor`, `Multiplayer Lobby`, `GUIDE`, `CFG` quality tier).
3. `Lobby.unity` — 3-pedestal NGO 2 lobby with LAN auto-discovery (including Android Hotspot gateway unicast probe) and Direct IP join.
4. `Match_AR.unity` — Live AR plane/marker calibration + walk-around build & race.
5. `Match_Flat.unity` — Virtual Desk tabletop mode with orbit/zoom/pan camera & 5-step tutorial.
6. `TrackEditor.unity` — Sandbox track builder with `MR1-` code / QR / JSON storage & 5 Puzzle Gauntlets.
