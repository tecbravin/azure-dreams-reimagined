# Kewne HD gameplay sprites

The approved `ArtExperiments/KewneSpriteHD/FullSheet-v1/` art is installed only in
`Resources/Reimagined/Monsters/HD/Kewne.png` and `Kewne.json`. Classic atlases,
the prefab and dialogue portraits are unchanged.

`Tools/install_kewne_hd.py` stores the 100 distinct poses once in a 3840×3840 atlas
(384px cells), with seven action sequences in eight directions. Source pose IDs
are sparse, so the JSON maps them to compact atlas indices. Sprite rectangles
retain the body/floor anchor while trimming empty padding. Runtime scale is
243PPU: existing Kewne54PPU × source enlargement6 × packing reduction0.75.
Direction anchors match the original locomotion atlas's body centre and feet.

`KewneSpriteView.Reimagined.cs` extends Kewne's dedicated renderer. It selects
flight/walk, attack, cast, sleep and hit sequences with their source tick weights.
Town flight, carried pose, landing, hit offsets, height lunge and status tints
continue through the existing view. Stationary HD flight cycles the wings at
8cels/s; moving flight retains the existing distance/town cadence. Height attacks
reuse the approved standard attack art while retaining the old vertical lunge.
This is a presentation fallback, not newly extracted height-attack art.

The seventh sheet sequence (defeated) is retained in the layout but has no new
callback: Kewne's existing controller owns disappearance. Sleep/cast poses whose
native bank had detached parts are the approved full-body reconstructions; they
are generated art, not extracted original sprites.

`AssetMode.Changed` reloads/restores HD or Classic without prefab changes.
Species other than2 keep the existing presentation. Frog form's existing hiding
of the renderer is respected (this view never reenables it). Runtime camera and
locomotion references are cached at Start; frame selection allocates nothing.

## Colour variants

Exception to mask/LUT installation: the source catalogue
`Resources/Town/Retail/monster_palettes.json`, species2, contains four **identical
64-entry palettes**. The installer asserts equality for enemy/fire/water/wind.
Consequently the approved HD colours are unchanged for all four; generating a
LUT would unnecessarily recolour the artwork. Other HD species still follow
`MonsterHDColorVariants.md`.

## Validation (2026-11-26)

- Unity6000.6.7f1: compile succeeded, zero errors/warnings on final compile.
- Editor-only validation, no Play/PlayerPrefs writes: 100 decoded sprites,
  896 weighted-frame samples, 48 action/direction selections, eight actual
  LateUpdate facings, four mode switches, four palettes, three height attacks,
  carried/status/town-flight/hidden-renderer guards and non-Kewne species guard.
- Atlas imported RGBA32, 4096 limit, mipmaps/Trilinear/Clamp, non-readable;
  WebGL and Standalone overrides preserve all3840px.
- `Validation/KewneHD/Import.cs`, `Validate.cs`, `runtime-result.json` reproduce
  checks without driving the owner's game. Visual in-game review remains with
  the owner. Existing unrelated RoostBlume coroutine exception appeared in
  Console before these checks; Console ground-truth at completion has0errors.

## Atualização2026-11-30

Pendência concluída: importação, testes isolados de runtime/modos/quadros e verificações offline passaram. Kewne agora usa FullSheet-v2-aligned normalizado;896weighted e48GPU passaram. Compilação eConsoleatual0erros0warnings. Esta atualização substitui as notas antigas de validação/integração pendente.

## Gentle flight correction (2026-11-30)
GentleFlight-v3 replaces40locomotion slots with20new imagegen cels (five views, four small wing phases repeated twice). Profile no longer switches into horizontal poses; head centre and helmet width registered per view, display weights evenly6ticks. World pivots/PPU unchanged; all60other action cels and Classic preserved. Offline head registration/size checks passed; Editor100sprites/896weighted/48presentations/8LateUpdates/4mode swaps passed. Preview and backups in ArtExperiments/KewneSpriteHD/GentleFlight-v3. Use Tools/install_kewne_gentle_flight.py for this correction after older installer; old install_kewne_hd.py alone restores v2. No Play/saves.
