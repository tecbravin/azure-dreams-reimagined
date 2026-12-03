# Troll HD — Reimagined runtime integration

Approved art: `ArtExperiments/TrollHD/FullSheet-v1/`.
Installer: `Tools/install_troll_hd.py`. Runtime files under
`Resources/Reimagined/Monsters/HD/TrollUnarmed|TrollSword|TrollHammer|TrollBow`.
Each equipment has a3840×1920RGBA atlas with50distinct384px poses, JSON layout,
matching variant mask and four256×4LUTs. Original action atlases and prefab stay
at their existing paths; Classic uses those originals.

## Equipment and animation

`MonsterTurnSpriteView.UseEquipmentAtlas` retains the original source atlas and
refreshes the HD overlay. `HdPresentationName` maps that source atlas's identity
to the equipment HD name. All original entry paths therefore work: unarmed
Awake, enemy spawn action atlas, familiar/ally `TrollEquipmentView` equipment
changes. Weapon subtype13 is sword,14 hammer,15 bow (existing original mapping
in `TrollEquipmentView`). Asset-mode changes restore the same equipment without
changing the actor's inventory or genus.

The shared HD renderer uses `_hdAssetName` as well as species to invalidate its
sprite cache. Colour changes retain the same50sprites; equipment changes reload
the corresponding sheet. Eight facings use five source views plus three mirrors.
Seven actions follow the approved authored sequences: idle, walk, attack, magic,
sleep, hit, defeated. These are generated HD poses and authored cycles, not
newly extracted command tables. Turn/action progress still owns playback duration.
Status tint, defeat callback and frog hiding/guard remain in the existing view.

Pivots register the approved512px cells at(256,440); compact384px cells use
384PPU (existing64PPU ×8source enlargement ×.75packing). Empty padding is trimmed
while retaining the floor anchor; weapons keep their complete silhouettes.

## Palette regions

Source: `Resources/Town/Retail/monster_palettes.json`, species22decimal (0x16).
Body ramp uses indices8,10,11,7,12; orange details use4,5,9. The installer uses
the established variant tool's LUT interpolation with these explicit separate
ramps. A Troll-specific two-region hue/saturation mask excludes neutral silver,
white and the red mouth instead of merging adjacent palette entries. Masks use
linear import; LUT/colour atlas imports follow the project's Gamma convention.
Preview: `Validation/TrollHD/variants-preview.png`.

## Validation — 2026-11-27

- Unity6000.6.7f1 compilation completed with0errors; existing UAC0005 warning in
  `PipelineDisconnectedResponseTests` is unrelated.
- Editor-only, no Play/PlayerPrefs writes: five equipment transitions (including
  return to unarmed),4480weighted samples,280action/facing selections,40actual
  LateUpdates,10mode changes,20palette bindings; status, defeat, frog guards and
  Pulunpa/Noise/Blume regression checks passed.
-24GPU renders: Classic, HD enemy/fire/water/wind and damage flash for all four
  equipment sets. Neutral weapons stay visible and coloured variants differ.
-24textures imported uncompressedRGBA32, non-readable, Clamp,4096maximum;
  Standalone/WebGL overrides preserve full resolution. Atlas/mask use mipmaps
  and Trilinear; LUTs have no mipmaps and use Bilinear.
-No new Console errors during these validations. No gameplay was driven; the
  owner's visual review inside a normal game remains outstanding.

Reproduce with `Validation/TrollHD/Import.cs`, `Validate.cs`, `Render.cs` through
Unity CLI script eval. Evidence: `import-result.json`, `runtime-result.json`,
`gpu-result.json`, `runtime-palette-render.png`. Reinstall with the Python tool,
then rerun import settings via the Editor (do not hand-edit `.meta`).

## Atualização2026-11-30

Pendência concluída: importação, testes isolados de runtime/modos/quadros e verificações offline passaram. Troll agora usa FullSheet-v2-integrated com espada v3 e bestas v2;4480weighted e24GPU passaram. Compilação eConsoleatual0erros0warnings. Esta atualização substitui as notas antigas de validação/integração pendente.
