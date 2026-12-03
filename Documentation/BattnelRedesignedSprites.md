# Battnel HD — redesigned

100 generated body poses, five source views and three mirrored views. 7 states: idle, walk, attack, magic, sleep, hit, defeated. Atlas3840x3840, cells384px,288PPU. Individual512px PNGs, all-actions GIF and ZIP here.

Source: extracted_assets/rom_monster_sprites/13_Battnel.png/.json, species13, ROM bank0x1462000. Native six-phase idle and static walk timings retained. Attack40 and magic45 timing retained, but partial native command sprites are reconstructed as complete HD body poses. Hit and collapse are authored; they are not claimed original art. Sleep uses native command durations and authored complete poses; rear-threequarter first pose curated to the closed-eye seated cel. Native AnimateVanish defeat route preserved.

Blue CLUT2..7, orange8..11, magenta12..14, silver1 fixed. Mask and four LUTs installed beside runtime atlas. Original sprites and gameplay untouched. Only Reimagined lookup selects this sheet.

Generation: builtin imagegen; exact prompts in PROMPTS.md, untouched generation outputs in raw/. Technical packer Tools/install_battnel_hd.py. Validation scripts Validation/BattnelHD/; offline checker Tools/check_battnel_hd.py. Editor validation status is recorded in Documentation/BattnelRedesignedSprites.md.

Editor: import3840x3840 RGBA32, 896weighted samples,56action/directions,8LateUpdate facings,4mode switches,4palettes,frog/species guards passed. Native anchor identical0.109375;Classic/HD GPU bounds differ at most1pixel. Six GPU renders and16defeat ticks/4collapse stages passed. Compile0errors and current Console0errors/0warnings. No Play or saves driven. 100alpha/bounds checks,280weighted sequence entries,ZIPCRC and originalSHA passed. Visual in-game review remains with owner.
