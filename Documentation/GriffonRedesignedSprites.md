# Griffon HD — Redesigned

Species8 now resolves through the existing HD lookup in `MonsterTurnSpriteView.Reimagined.cs`. Assets live exclusively in `Resources/Reimagined/Monsters/HD/Griffon*`. The existing spawn renderer, collider/prefab, Classic art and default16tick defeat fade are retained. No flight offset was added.

Imagegen art is an HD interpretation of `../extracted_assets/rom_monster_sprites/08_Griffon.png/.json`.60poses in3840x2304 atlas,384px cells,288PPU,5native viewing angles+3mirrors. `ArtExperiments/GriffonHD/FullSheet-v1/` includes generated raw grids, cropped references, individual512px poses, PNG/JSON/GIF/ZIP and prompts. `source-map.json` records all weighted command frames/ticks.

States: idle0–4/walk5–9/attack20–24 follow native commands. Magic uses full-body guard15–19: original magic50–54 includes detached/shared effects and the current retail builder overlays idle body. Those effects are not presented as new HD anatomical frames. Sleep30–34 has no local body pixels; five generated crouches follow the existing retail builder's compressed-idle fallback, not a newly extracted native sleep. Hit60–64 uses135–144; defeated is available in the shared loader, while actual defeat uses the unchanged fade presenter.

Native CLUT regions: body1–6, red crest/wings10–14, muted legs7–9. One mask and four LUTs preserve separate colour families. Broad automatic hue bands merged red/olive, so the installer uses explicit hue/saturation families; neutral ivory eyes/fangs/claws are left unmasked. Atlas/mask importRGBA32 max4096 with mips/Trilinear; mask linear, LUTs sRGB/no mips/Bilinear. Technical Python only crops/scales/packs generated art and derives masks; it does not paint anatomy.

Classic uses the actual retail128px cells/16px pivot/64PPU (the raw pose extraction uses96px). Registration follows each Classic view's opaque idle bounds. Editor checks in `Validation/GriffonHD/` cover weighted playback, eight directions, seven states, mode/palette changes, status/frog guards, GPU palette/flash renders and original fade. No Play mode or personal saves were touched; owner in-game visual review remains.
