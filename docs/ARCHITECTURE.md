# MarbleCraft AR — Architecture Overview

## Strict Inward Assembly Dependency Graph
Compile-time enforced via `.asmdef` files under `Assets/_Project/Scripts/`:

- `MarbleCraft.Core` — `IEventBus`, `EventBus`, `ServiceRegistry`, `StateMachine<T>`, `ISettingsService`, `Log` *(no assembly references)*
- `MarbleCraft.Sim` — Pure C# simulation (`noEngineReferences: true`, zero `UnityEngine` / `UnityEditor` references)
- `MarbleCraft.Data` — `ScriptableObject` catalog assets (`Sim`)
- `MarbleCraft.Physics` — Isolated canonical 50 Hz `PhysicsScene` (`Core`, `Sim`, `Data`)
- `MarbleCraft.Net` — Host-authoritative NGO `IMatchLink` (`Core`, `Sim`, `Data`, `Physics`)
- `MarbleCraft.AR` — AR Foundation 6 behind `IArenaOrigin` & `ITrackingMonitor` (`Core`)
- `MarbleCraft.Presentation` — `ArenaMapper`, pooled piece/marble views, VFX, audio (`Core`, `Sim`, `Data`, `AR`)
- `MarbleCraft.UI` — UI Toolkit `.uxml` / `.uss`, `SafeAreaContainer`, MVP Presenters (`Core`, `Sim`, `Data`, `Presentation`)
- `MarbleCraft.App` — Composition roots (`Boot`, `MainMenuInstaller`, `ARSpikeInstaller`, `MatchInstaller`)

## Coordinate Systems
- **Sim Grid Space:** `16 (X) x 8 (Y) x 10 (Z)` integer voxels (`1.0` sim meter per cell).
- **Arena-Local Space:** Centered on table surface, scaled by `RenderScale` (`0.05` default -> `0.80 m x 0.40 m x 0.50 m`).
