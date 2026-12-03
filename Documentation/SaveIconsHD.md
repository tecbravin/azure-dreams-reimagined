# Save progress icons HD

The nine badges in the save/load cards use HD artwork only in Redesigned. `TowerGameController.SaveSummary.cs:SaveSlotIcon` loads a cached set through `AssetMode.Load` from `UI/SaveIcons`. Classic still uses the textures serialized in the existing scenes. A missing HD badge falls back to its serialized original. Switching styles needs no scene edits or save migration.

Order remains question mark, Nico, Selfi, Fur, Vivian, Cherrl, Patty, Mia, Beldo (existing filename). Milestone bits and locked-slot logic are unchanged. The final blue-haired angry head faithfully follows the original icon regardless of the historical filename.

Imagegen source, original reference, nine-icon manifest and 25px menu preview: `ArtExperiments/SaveIconsHD`. The art retains the original chibi head silhouettes, slit eyes, colours and hairstyle details. `Tools/install_save_icons_hd.py` technically crops alpha components and packs nine256px transparent PNGs with padding; it does not paint the artwork. Original SHA256 values are recorded in manifest.json. Runtime images are under `Assets/AzureDreams/Resources/Reimagined/UI/SaveIcons`.

Editor validation is isolated in `Validation/SaveIconsHD/Validate.cs`: import dimensions/settings, four style changes, exact nine-index mapping, repeated-cache reuse, invalid-index guard and missing-HD fallback. It does not read or write player saves.

Validation passed:9imports,36style selections,4style switches,cache identity,missingHDfallback and2invalidindices. Offline9alpha/dimensions/Classic hashes passed;25pxpreview inspected. Compile0errors,one preexistingUAC0005warning. NoPlay/saves.
