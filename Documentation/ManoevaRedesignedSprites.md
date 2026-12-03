# Manoeva HD — complete art and Reimagined integration

`ArtExperiments/ManoevaHD/FullSheet-v1/` holds85base poses: nine approved idle
cels reused and76additional generated cels. Five painted views plus three mirrors
cover eight facings. The expanded art sheet has208cells; the runtime sheet stores
85poses plus five padding duplicates in3840×3456RGBA,90cells of384px,288PPU.
`Tools/install_manoeva_hd.py` installs only
`Resources/Reimagined/Monsters/HD/Manoeva` (PNG/JSON/mask/fourLUTs).
`MonsterTurnSpriteView.Reimagined.cs` now includes species30. Classic uses the
unchanged original atlas/prefab.

## Pose provenance

Native reference: `../extracted_assets/rom_monster_sprites/30_Manoeva.png/.json`.
Idle groups0–4, walk5–9, sleep/puddle25–29 retain their source tick sequences.
Attack combines the native body component groups10–24 (four unique poses per
view), reproducing the elongated/compressed body and offsets. Magic uses those
body groups as an explicit presentation fallback, without shared VRAM effects.
Native hit groups44–48 contain sparse detached pieces; HD supplies reconstructed
full-body reactions instead. The optional HD defeat sequence is authored hit →
emerging-head puddle → half-head → flat puddle. None of this generated artwork is
claimed as original extraction. `source-map.json` records the selected commands.

Actual Manoeva gameplay defeat still uses the existing default fade and alternate
retail SFX cue, species30. Its existing disguise/copy state is unchanged: current
code stores state/messages but has no visual target replacement. HD integration
does not add or change that separate mechanic. Frog/status hiding continues on
the existing renderer; there is no added actor hierarchy.

## Registration and palette

Art is positioned at6×native scale with a common512px anchor(256,440), then
packed to384px. The installer derives per-view pivot corrections from the current
Classic128px atlas's opaque bounds and16px pivot. This matters for Manoeva:
opaque feet sit7–10native pixels above that pivot. Native attack vertical offsets
and puddle flattening remain intentional; normal idle matches Classic placement.

Native CLUT species30 has three anatomical regions: gold body indices1–8,
eye structures9–13, tongue/pupils14–15. A customRGB mask selects three LUT rows.
The shared HD shader and preview recolor helper now accept maskB as a third ramp;
existing masks have B=0. Neutral/background pixels remain outside all regions.
See `Validation/ManoevaHD/variants-preview.png`.

## Validation — 2026-11-27

-Unity6000.6.7f1 compilation:0errors/0warnings when compiled.
-Editor without Play or PlayerPrefs writes:90sprites,896weighted samples,
  56action/facing presentations,eightLateUpdate facings,fourmode switches,
  fourpalettes,status/defeat and frog/species guards passed.
-Six GPU renders: Classic,HD enemy/fire/water/wind,damageflash. Final normal
  Classic/HD opaque bounds are both[92,98,167,199] in the controlled256px render.
-24Troll GPU regression renders: pixel difference0 versus pre-change reference.
-85individual alpha bounds,288runtime sequence entries,source SHA256 and ZIP CRC
  passed. Runtime atlas/mask imports retain full4096limit,RGBA32,non-readable,
  mipmaps/Trilinear/Clamp; LUTs use sRGB,no mipmaps,Bilinear/Clamp.

Reproduce with `Validation/ManoevaHD/Import.cs`, `Validate.cs`, `Render.cs`.
Evidence is saved beside them. No gameplay was driven; the owner's visual review
in a normal game remains outstanding.
