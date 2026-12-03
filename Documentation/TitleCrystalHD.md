# Title crystal HD

2026-12-01. The title selection crystal now has a registered HD animation only in Redesigned. `Resources/Reimagined/Title/RetailEffects/Crystals.png` is 3584×1024, seven columns by two rows, preserving the original opposite rotations, UV layout, per-frame silhouette bounds and seven four-tick durations. Native 448×128 art and `data.json` are unchanged.

Generated with the built-in imagegen tool from the extracted crystal frames. Sources, exact prompt, technical packing manifest, GIF and backups: `ArtExperiments/TitleCrystalHD/`. Rebuild using `Tools/install_title_crystal_hd.py`. `RefreshTitleCrystalStyle` refreshes the cached atlas on art-mode changes without rebuilding the flare resources or changing confirmation flights.

The main title menu now contains three entries. Gallery was removed from the drawn rows, keyboard wrap and selection dispatch. Its underlying page implementation remains available to existing internal flows. Continue availability and New Game/Continue confirmation are preserved.

`Validation/TitleCrystalHD/Validate.cs` passed outside Play: both dimensions, 14 UV cells, native timing, four style loads/cache refreshes, three menu options and invalid fourth-option guard. No saves or PlayerPrefs were written. Full interactive title navigation was not driven in a player's session.
