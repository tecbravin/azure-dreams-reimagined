# Hikewne HD — Redesigned

Species1, native bank0x1360000. Source `../extracted_assets/rom_monster_sprites/01_Hikewne.png/.json`:240local poses,67animation records,96px cells,origin43,60,754shared parts/callbacks omitted. The source ActionSet uses idle0,walk5,attack15,magic40/body15,sleep10. Idle weights4/2/6/8 and walk2/4/6/8 are complete; attack and magic contain only one drawable2tick pose per direction. HD action continuity is therefore authored, not claimed as a new original extraction.

75generated cels cover seven states and eight directions (five views plus three mirrors). Narrow violet-blue head/long ears,bright green torso/arms,dark lower body,tail and small dark olive wings follow the native reference. Idle cycles low/mid/raised/return wing poses without changing head registration. Scale/opaque baseline is calibrated against the original128px retail atlas. The packed atlas is3840x3072,80rectangles including5padding,384px cells,288PPU.

`MonsterTurnSpriteView.Reimagined.cs` maps1 to `Hikewne` through the existing AssetMode loader. Original `Monsters/RetailActions/monster_01.png`,prefab,AI,combat/casting/MP/SFX,status,colliders and16tick defeat fade remain unchanged. All four64entry source palettes are identical,asserted by the installer. HD therefore preserves its approved RGB colours in every palette mode without invented recolour masks/LUTs; this is a source-backed exception to normal monster colour variants.

Art/references/raws/frames/GIF/ZIP/prompts/JSON live in `ArtExperiments/HikewneHD/FullSheet-v1`. Built-in imagegen creates anatomy; Python only slices,registers,resizes and packs. Reproduce via `Tools/install_hikewne_hd.py`, then `Validation/HikewneHD/Import.cs`, `Validate.cs`, `Render.cs`, `Defeat.cs` outsidePlay, and `Tools/check_hikewne_hd.py`. No gameplay or persisted PlayerPrefs settings are driven by validation.


## Validation completed 2026-11-29

Import3840x3072/12mips/uncompressed/nonreadable passed. OutsidePlay896weighted samples,56action-direction selections,8LateUpdate facings,4mode transitions,4identical palette outputs,status/species/frog guards,native anchor,6GPUrenders andoriginal16tickfade passed. NeutralClassic-HD bounds differ by at most1px after2%widthcalibration. Offline75alpha/80rectangles/184sequenceentries/nativeidle-walk-sleepweights/sourceSHA/ZIPCRC passed. Compile/currentConsole0errors0warnings. Final normal-game visual review byowner remains.
