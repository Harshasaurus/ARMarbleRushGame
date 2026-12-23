# MarbleCraft AR — Device & QA Matrix (M7)

## Tested Devices

| Device / Serial | Model / OS | Builds Verified | Verified Notes |
| :--- | :--- | :---: | :--- |
| **`ZD222LNGN3`** | Motorola `moto g64 5G` (Android 15) | M4, M5 (both builds) | Full AR passthrough, 20:9 UI scaling fix verified, multi-finger orbit/zoom/pan, open-end extension shadows, M5 LAN/Hotspot discovery fix installed & launched. |
| **`RZCX91PY3BV`** | Samsung `SM-M356B` (Galaxy M35 5G) | M5 (initial) | M5 installed & launched; tested two-phone hotspot multiplayer (surfaced Device A hotspot broadcast issue & missing leave notification — both fixed in commit `303718d`). |
| *Device #3 (TBD)* | *Reference ARCore device (pending)* | — | Pending third-device check for GDD `>= 3` devices sign-off. |

## Manual Two-Phone QA Scenarios (GDD Section 11)

### Scenario 1 — Happy Path (`SharedChaos` + `Best-of-3` + `MR1-` Transfer)
- [ ] Phone A (Hotspot host) & Phone B (Wi-Fi client) both lock table in `Match_AR` (or `Match_Flat`).
- [ ] Build 20+ pieces together in `SharedChaos`, finish 3 rounds (`Best-of-3`).
- [ ] Export `MR1-` Track Code from Phone A -> import into `TrackEditor` on Phone B -> verify identical layout.

### Scenario 2 — Hostile Tracking (`Match_AR`)
- [ ] Dim lighting + rapid `360°` walk-around.
- [ ] Cover rear camera for `6 s` -> confirm `TrackingMonitor` banner & `5 s` match pause on both devices.
- [ ] Uncover camera -> verify clean relock with zero marble position shift or race desync.

### Scenario 3 — Network Stress & Disconnect Notice
- [ ] Guest leaves room/match cleanly -> confirm Host immediately shows `PLAYER 2 LEFT THE ROOM` / `PAUSED · PEER LEFT` banner (verified in PlayMode `Ngo2PeerLeave_NotifiesRemainingPlayer_Immediately`).
- [ ] Host leaves room cleanly -> confirm Guest immediately shows `HOST CLOSED THE ROOM` / `HOST LEFT THE MATCH`.
- [ ] Toggle Airplane Mode on Guest for `8 s` mid-match -> confirm Host pauses -> disable Airplane Mode -> verify `FullState` recovery within `20 s`.

### Scenario 4 — Fresh Install M6/M7 Onboarding
- [ ] Install `Builds/MarbleCraftAR-M7.apk` fresh on both phones.
- [ ] Verify 5-step Tutorial guides user from piece selection -> place -> rotate/layer -> `PEEK 2S` -> `RACE!`.
- [ ] Verify `SFX: ON/OFF`, `CFG` (`HIGH`/`MED`/`LOW`), `TrackPieceLit` hologram pulse, VFX rings/confetti, and haptics on Android.
