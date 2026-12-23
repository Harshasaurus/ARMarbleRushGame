# Credits — MarbleCraft AR

## Engineering & Design
- **MarbleCraft AR** — Unity 6 LTS (`6000.3.28f1`) prototype & architecture built following `GDD_Marble_Run_AR.md`.

## Unity Packages & SDKs
- **Universal Render Pipeline (URP)** `17.3.0` — Unity Technologies
- **AR Foundation** `6.0.8` & **Google ARCore XR Plugin** `6.0.8` — Unity Technologies / Google
- **Netcode for GameObjects** `2.1.1` & **Unity Transport** `2.4.0` — Unity Technologies
- **Input System** `1.11.2` — Unity Technologies
- **Unity Test Framework** `1.6.0` — Unity Technologies

## Assets, Shaders, Audio & Typography
- **Shaders:** Custom HLSL URP shaders authored in-project (`TrackPieceLit.shader`, `ShadowCatcher.shader`).
- **Procedural Audio:** All SFX, marble rolling loop, and 2-layer dynamic Build/Race music synthesized in-code by `ProceduralAudioBank.cs` (zero external sample licenses required).
- **Procedural Geometry & Trim:** Canonical track meshes (`loop_360_Track.asset`, `funnel_spiral_Basin.asset`) and accessibility badges (`AccessibilityTrimMesh.cs`) generated programmatically in-project.
- **QR Generation:** Built-in pure-C# ISO 18004 Byte Mode encoder (`QrCodeEncoder.cs`).
- **UI System:** Unity UI Toolkit with custom Dash-inspired tokens (`MarbleCraftTokens.uss`).
