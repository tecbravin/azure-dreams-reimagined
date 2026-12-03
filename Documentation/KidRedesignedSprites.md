# Kid HD — Redesigned

Species4 (0x04), source `../extracted_assets/rom_monster_sprites/04_Kid.png/.json`,96px cells, origin28/43, bank20580352,129 omitted shared parts. Original retail atlas `Monsters/RetailActions/monster_04.png` preserved. Native action definition: idle0,walk5,attack50,sleep10; no native casting action.

75 complete imagegen poses:25idle/walk,15attack,10authoredcasting,15sleep,10authoredrecoil. Five source directions plus3 mirrors give8 facings and7 actions. Native idle/walk and attack/sleep ticks preserved; directional neutral walk poses4/10/16/22 alias the first idle pose, matching silhouette. Attack145..159 uses native2/4/6 timing. Sleep source28..51 is partial: complete crouched bodies are artistic reconstructions, not new complete ROM extractions. Cast and recoil are authored. Rear views curated through direction references. A compact darkpurple baby dragon, orange belly, ivory horns/claws and black winglets retained.

Atlas3840x3072,384px cells,288PPU;80 rectangles including5 unused padding. Source-map records all native aliases. Skin1..6 and belly7..11 native CLUT ramps are separate masks; neutral horns/claws/wings are kept. Four native variant LUTs from one enemy sheet. Only `Resources/Reimagined/Monsters/HD/Kid` and species4 lookup use this art via AssetMode. No original prefab/collider/AI/gameplay changes.

Native Hop defeat remains:14tick parabola and facing drift, HD four-stage clip.5s, then5 fade ticks with Kid-specific sinking. Total20ticks with HD clip; Classic uses its existing animation duration. No presenter changes. Validation in `Validation/KidHD/` checks hop offsets, timing, fade and sprite continuity. No gameplay Play mode or persisted settings. Actual in-game visual review remains with the owner.

Tools `prepare_kid_hd.py`, `install_kid_hd.py`, `check_kid_hd.py`. Raw outputs/reference/prompts/75individualPNGs/GIF/atlasJSON/ZIP in `ArtExperiments/KidHD/FullSheet-v1/`. Built-in imagegen created anatomy; Python only slices/resizes/aligns/packs and creates masks/LUTs.

## Atualização2026-11-30

Pendência concluída: importação, testes isolados de runtime/modos/quadros e verificações offline passaram. Ver evidências finais em Validation/KidHD; testes semPlay/PlayerPrefs. Compilação eConsoleatual0erros0warnings. Esta atualização substitui as notas antigas de validação/integração pendente.
