The eight first-floor braziers use original geometry resource 0x2B, tile 111
(0x6F). Their upper bowl is at native Z=-80. The retail pedestal remains in
both art styles. Flames follow the tile height and are rebuilt/removed with
the retail floor surfaces.

Original verification:

* PS1 screenshot: https://images.gog.com/ad327ba1e8f4dd4ef3eacacae83078f96fbd684714adaea44aaf1d2902da263e.webp?namespace=gamesdb
* `setup_run_and_load_track` selects track special 2 for layouts 3/6/7/8.
  `run_indexed_callback_list(1)` loads item module 0, callback list 0x800F8A58.
* The module descriptor at resident 0x800DF3EC loads LBA 0x3FB3 at
  0x800F6000 (DUNGEON.BIN offset 0x7CE800). That callback list calls
  `create_positioned_view_marker` (0x800F6090) at the eight brazier centres:
  X=1824/2208; Y=2144/2464/2784/3104, in original 1/64 units.
* Despite its generic recovered name, that function selects
  `ribbon_sprite_entries` (0x800DEAE0). Its eight frames start at 0x800DE258:
  16x32 pixels, TPAGE 0x1B, CLUT 0x7DCD, UV 64/80/96/112 by 64/96.
  Each frame lasts two 30-Hz ticks (15 fps), then loops.
* `Tools/extract_brazier_flame.py` reconstructs the shared VRAM uploads and
  extracts these pixels directly, using the existing verified LZ decoder.
  No image synthesis is used for Classic.

Classic uses the extracted pixel animation and no particles or added light.
Redesigned uses procedural additive flame particles, sparse rising embers
and a cached flickering amber light. Per-pira limits are 40 flame particles
and 12 embers; no resources, components or cameras are looked up per frame.
The procedural shader includes URP and Built-in passes.
