# Nyuel HD — com e sem joquei

Two separate HD sheets: Nyuel (bare) and NyuelMounted (embedded original-style jockey),75bodyposes each,80rectangles/3840x3072/288PPU,7states and8facings. Artwork generated with builtin imagegen from native species14 extracted sprites, bank0x1477000. Original local frames0..4 are mounted,5..9 bare; walk pairs10..15 mounted/16..21 bare per direction. Directional HD idle avoids mixing native directional idle cels as phases. Walk/attack/magic durations retained; sleep/hit/collapse are authored complete body poses, not claimed original art.

Runtime: MonsterTurnSpriteView.Reimagined.cs selects bare Nyuel for both the tower monster atlas and the original Town/Racetrack/NyuelIndexed atlas. The separate NyuelMounted artwork remains available but is not selected for tower monsters. Racing retains separate Koh and jockey models, with the HD bare body underneath. Classic source assets, gameplay, colliders, AI and16tick defeat fade unchanged.

Color: blue CLUT2..6, purple8..12, grey1/13..15 with3region mask and4native LUTs. Rider browns/skin kept; coarse fixed rider region excludes cap/shirt from body recoloring. Edge separation is artistically approximate. Final requested eye design is black lines only, no white; black stays outside recoloring.

Art source/raw, individual512px cels, two sheets/JSON, GIFs, ZIPs and prompts: ArtExperiments/NyuelHD/FullSheet-v1/. Build Tools/install_nyuel_hd.py; checks Tools/check_nyuel_hd.py; Editor scripts/evidence Validation/NyuelHD/. Five views plus3mirrors.

Final status: installed Reimagined-only. Requested black-line eyes (NO WHITE) generated in all6source sheets; sleeping/collapsed poses have curved black eyelids. Both forms passed Editor import,896weighted samples,56action-direction presentations,8LateUpdate facings,4mode switches,4palettes,frog/species guards each. Four explicit form switches passed. Both native opaque anchors0.09375 preserved;12GPU renders show Classic/HD bounds within1pixel. Both original16tick fades passed.150alpha/bounds,160rectangles,384sequence entries,originalSHA and bothZIPCRC passed. Compilation and currentConsole0errors/0warnings. No Play mode or saves driven. Owner visual review in-game remains.

2026-11-30: corrected tower default to bare Nyuel at user request. Removed source-atlas-dependent mounted selection; race separate rider handling remains unchanged. Forms/Validate/Defeat validation expectations updated.
