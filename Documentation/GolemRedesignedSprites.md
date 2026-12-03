# Golem HD — Redesigned

Species44, source `../extracted_assets/rom_monster_sprites/44_Golem.png/.json`, native bank0x16FC800,96px cells,origin33,68;229shared parts/callbacks omitted by extraction. `Tools/build_retail_monster_actions.py` maps idle0,walk5,attack15,magic50/body30,sleep10. The original indexed `Monsters/RetailActions/monster_2c.png` and prefab are preserved.

75generated HD cels across five views plus three mirrors cover eight directions and seven states. Neutral scale/pivot is registered against Classic; head/shoulder width registers the remaining poses. Body construction, motion interpolation, complete magic/sleep/recoil poses are authored HD reconstructions rather than newly extracted original frames. The manifest retains native command weights for idle,walk,attack,magic,sleep. Gameplay owns movement,attack/cast durations and punch effects; none of those systems are replaced.

Atlas3840x3072,384px cells,75poses plus5padding rectangles,288PPU, installed only as `Resources/Reimagined/Monsters/HD/Golem.png/.json`. The generic AssetMode HD loader maps species44. Bronze uses the original CLUT1–6 plus12 as a combined value ramp; four native enemy/fire/water/wind LUTs recolour it. Mapping index12 into the shared bronze shading is an artistic approximation because the generated bronze cannot identify individual original texel indices. Neutral black joints/fists remain outside the recolour mask. Existing original16tickfade and gameplay/prefab/collider/Classic routes are unchanged.

Art, native reference, raw imagegen sheets,75individual PNGs,manifest,alignment,GIF,ZIP,prompts and validation are in `ArtExperiments/GolemHD/FullSheet-v1/`. Built-in imagegen creates the artwork; `Tools/install_golem_hd.py` only slices/registers/scales/packs it and makes masks/LUTs. `Tools/check_golem_hd.py` validates source integrity,bounds,weights and Editor evidence. Editor scripts: `Validation/GolemHD/Import.cs`, `Validate.cs`, `Render.cs`, `Defeat.cs`; run scene-object checks outside Play, with no PlayerPrefs persistence.


## Validation � 2026-11-29

Import3840x3072/12mips,896weighted frame samples,56action-direction selections,8LateUpdate facings,4mode transitions,4palettes,status/species/frog guards andnativeanchor passed outsidePlay. Six GPU renders passed;Classic-HD bounds differ by at most1px anddamageflash works. Original16tickfade retainsHD. Offline75alpha/bounds,80rectangles,400sequenceentries,nativeweights,sourceSHA256 andZIPCRC passed. Compilation andcurrentConsole0errors0warnings. LUT endpoints extend toblack/white outside the originalbrightnessrange,retainingHDshadow/highlightvolume whileinteriorknots use nativecolours.

The existing C# combat uses the generic attack/cast route for Golem. Its damage/MP/SFX/controller logic is unchanged; the separate extended punch selector seen in decomp is not newly implemented by this visual task. Owner visual review remains in the normal player session.
