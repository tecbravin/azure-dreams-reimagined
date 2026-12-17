# SpineWall + Rain Fire art — 2026-12-16

Art was generated with the connected Adobe Firefly integration, then background-cut with Adobe. The PNGs are stored as Resources so the existing `AssetMode.Load` path selects the Classic or Redesigned version. The runtime rules were left intact.

## Files

Paths are relative to `Assets/AzureDreams/Resources/`; the Redesigned copies use the same path beneath `Reimagined/`.

| Resource | Use |
|---|---|
| `Tower/Retail/Obstacles/SpineVine.png` | Blocking vine wall, ~1.2 tile |
| `Tower/Retail/Obstacles/VineHold.png` | Low loop around the target |
| `Tower/Retail/Obstacles/SpineVineTrail.png` | Ground crack/root trail during each cell's emergence |
| `Tower/Retail/Obstacles/SpineVineSprout.png` | Short sprout presentation before the full wall |
| `Tower/Retail/Obstacles/SpineVineBreak.png` | Burst of broken vine fragments |
| `Tower/Retail/Obstacles/RainFireMarker.png` | Ground marker during Ifrit's warning turn |
| `Tower/Retail/Obstacles/RainFireLavaTile.png` | Ground tile after Rain Fire resolves |

Classic textures import at 256 px, Point, no mipmaps. Redesigned textures import at 512 px, Bilinear, with mipmaps. All use source alpha. The source PNGs keep the full Adobe output size.

## Runtime

- `SpineVineView.Initialize` loads style-specific sprites and falls back to the procedural mesh if one is missing. Existing 0.06 s per-cell delay and 0.3 s rise are preserved. The ground trail fades while each vine grows. `BeginBreak` presents the break sprite for 0.28 s; `RetireTowerHitView` then removes the object. Deterministic horizontal mirroring and slight height variation keep six copies from being identical.
- `TowerGameController.IfritBoss` loads the new warning/lava textures by `AssetMode`, with the old red tile / Volcano lava retained as fallback. Eight marked cells, damage timing, cooldown, lava damage, MP cost and boss immunity rules are unchanged.

## Adobe output identifiers

Final outputs used in Resources:

- Spine wall HD `d2eed474-4c04-435e-9317-f874ba50356e`; Classic `f20008f4-b362-467f-ba9c-786f040bf422`.
- Hold loop HD `c6b52fbe-9b57-40f7-85be-a4f7a3874807`; Classic `f46fa83e-80a8-496c-90df-5287d4b14043`.
- Rain marker HD `fa877f71-cd46-49f2-82f5-066c90515020`; Classic `16ca704b-598b-4db0-86c0-a3d567894094`.
- Rain lava HD `ac53b54f-b38d-430c-ac9c-1aa1512d66b6`; Classic `998c553c-a44d-4eac-b4cd-cdd6ff4c803a`.
- Vine trail HD `38f81335-1f42-49ff-86dc-673d40465af0`; Classic `3d9a20e0-eb51-4942-9d10-698f032b16db`.
- Sprout HD `231ef601-5563-44b9-ad12-512bff7338b2`; Classic `b86ba5fa-2b29-4e6e-be47-b11efa8ec9e9`.
- Break HD `f707568e-5b72-413b-af03-106fbaf42c87`; Classic `5ce7dd30-3b80-4ca9-a926-9b8aa4713c7d`.

## Validation

Unity 6000.6.7f1 `script recompile` completed with no errors. Unity asset import settings confirm alpha, Point/no-mip Classic, and Bilinear/mip Redesigned. Current Console ground truth reported 0 errors and 0 warnings. No Play Mode, build, or owner save was used. Graphify query/update still fails in the uv trampoline. The in-game placement/occlusion and both-style effect timing still need a safe, stopped-Editor visual preview.
