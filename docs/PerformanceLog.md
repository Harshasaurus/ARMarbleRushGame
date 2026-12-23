# MarbleCraft AR — Performance Log (M7)

## Automated Measurements (Unity `6000.3.28f1`, Editor PlayMode Batchmode, Windows 11)
Captured on `2026-12-23` from `Builds/m7_playmode.log` & `Builds/m7_playmode.xml`:

| Metric | Measured Value | GDD Budget | Status |
| :--- | :---: | :---: | :---: |
| **`DotNetSimCheck`** (pure C#, 7 groups) | `7 / 7 passed` | `0 B` GC, zero `UnityEngine` | PASS |
| **Unity `EditMode` Suite** | `31 / 31 passed` (`0.17s`) | `0` failed, `0` skipped | PASS |
| **Unity `PlayMode` Suite** | `38 / 38 passed` (`4.74s`) | `0` failed, `0` skipped | PASS |
| **`HostPhysicsRunner` `50 Hz` step** (`250` steps) | **`0.033 ms / step`** | `<= 0.600 ms / step` | PASS |
| **Quantized Snapshot Packet** (`4` marbles) | **`77 B / pkt`** (`18 B / marble + 5 B header`) | `18 B / marble` | PASS |
| **Outbound Snapshot Bandwidth @ `20 Hz`** (`4` marbles) | **`1,540 B/s` (`1.50 KB/s`)** | `<= 2.5 KB/s` | PASS |
| **20-Match Consecutive Soak** | **`20 / 20`** (`1,112 ms`, `801,632,256 B -> 801,632,256 B`, **`0.000 MB` delta**) | `0` crashes, `< 10 MB` | PASS |

## Release Build Sizes
- `Builds/MarbleCraftAR-M0.apk`: `32.48 MB` (initial AR spike)
- `Builds/MarbleCraftAR-M5.apk`: `34.96 MB` (`34,958,604` bytes)
- `Builds/MarbleCraftAR-M6.apk`: `35.05 MB` (`35,046,388` bytes)
- `Builds/MarbleCraftAR-M7.apk`: `33.43 MB` (`35,048,716` bytes; well under `110 MB` GDD budget)
- `Builds/Desktop/MarbleCraftAR.exe`: `667,136` bytes (`Builds/Desktop/` total `96.21 MB` / `100,881,834` bytes)

## Quality Tiers (`QualityTierController`)
| Tier | Directional Shadows | Shadow Resolution | AR Depth Occlusion |
| :--- | :---: | :---: | :---: |
| **`High`** | Soft (`distance = 8 m`) | `Medium` | Enabled (auto-disables `< 28 FPS`) |
| **`Medium`** | Hard (`distance = 6 m`) | `Low` | Disabled |
| **`Low`** | Disabled (`0 m`) | Off | Disabled |

## Pending On-Device Hardware Profiler Sign-Off
*(No physical Android phone was connected over USB when M7 ran.)* Run Unity Profiler attached to a reference Snapdragon 7-series ARCore device (`6 GB` RAM) to log:
- [ ] Average FPS (`>= 55 FPS`) and `1% low` (`>= 30 FPS`)
- [ ] Main Thread CPU (`<= 11 ms`) / GPU (`<= 12 ms`)
- [ ] Draw calls (`<= 120`) / SetPass (`<= 35`)
- [ ] Total device RAM (`<= 650 MB`)
