# MarbleCraft AR — Dash Game Style Mobile UI Specification

- **Interactive HTML UI Prototype:** `ui-prototype/marblecraft_ar_ui.html`
- **Unity UI Toolkit Stylesheet:** `Assets/_Project/UI/Styles/MarbleCraftTokens.uss`
- **Visual Reference Match:** User-provided Dash Game Mobile Game UI kit (`media_1796680035432_1b172c74.jpg`)

## Copied Reference UI Architecture & Components
1. **Workshop Steel Stage:** `#1A2A3A` paneling + bottom-left/bottom-right amber radial floor glows + cyan center hologram ambient light.
2. **Stepped Top HUD Rail:** Navy-steel stepped contour traced by `#27C8D9` cyan edge glow; 3 recessed left resource counters (`KP`, `CUP`, `COINS`) with glossy amber `[+]` buttons + far-right square amber menu/settings button.
3. **Stepped Bottom Nav Dock:** Isolated left square button (`MR1 SHOP`) + 4 right navigation tabs (`MENU`, `LOBBY`, `PIECES`, `BUILD`) with active bright-gold bevel highlight.
4. **Cyan Volumetric Hologram Pedestal:** Angled cyan light cone above an octo-beveled gunmetal/slate platform with cyan digital screen (`LV` / `KP`) and amber corner action button.
5. **Beveled Teal Panels & 3D Buttons:** `#1B4963` beveled panels with `#08121D` thick dark borders, `#E37424` orange side brackets, top title cap (`#0B1929`), glossy amber 3D buttons, crimson 3D buttons with red badges, orange-to-crimson 5-card piece carousel, segmented green stat bars, and 4×3 recessed inventory grid.

## All 8 Screens Implemented
- `01 · Main Menu` (Left 3 badge stack + Hologram Pedestal + Right 3-button teal panel)
- `02 · 3-Pedestal Lobby` (Sub-tabs `PLANE TAP` / `MARKER CARD` / `VIRTUAL DESK` + 3 side-by-side hologram pedestals + `◀ ▶` arrows)
- `03 · 5-Card Track Pieces Carousel` (Orange-red card art headers + dual stat bars + bottom amber KP buttons)
- `04 · Piece Workbench & Spec` (Wing panel + Pedestal + Elevated Spec card with segmented bar, 3 slots, 2×2 stat grid)
- `05 · 4×3 Track Inventory Grid` (2 vertical equipped slots + Pedestal + 14-piece beveled grid)
- `06 · Live AR Build & 50Hz Race HUD` (Same stepped rails & 3D buttons applied to live AR Build & Race)
- `07 · MR1- & Bundles Shop` (5 spotlight cards: Tutorial TV, MR1- QR, Puzzle 5x, +50 KP Barrel, Starter Vault)
- `08 · Victory & Best-of-3 Result` (Stepped header cap + P1/P2 split-time slots + Rematch & +50 KP Upgrade)
