# Takopoo HD — redesigned

Nine imagegen poses matched to extracted originals in Town/Minigames/TakopooOriginal. Crimson round body/yellow tentacles/trumpetmouth/black eye retained. Original TOWN.BIN animation addresses idle0x800F7968,reaction0x800F79E8 retained in Animations.json; native clips and60tick timing unchanged.

Runtime overlay Resources/Reimagined/Town/Minigames/TakopooOriginal/{Sprites.png,Animations.json}. Atlas1536x1536,3x3cells512px,192PPU (8x original24PPU),origin256/384; silhouette bounds and native offsets preserved exactly. Classic source files unchanged by SHA256. Original source hashes/individualPNG/GIF/prompt/raw/ZIP in ArtExperiments/TakopooHD.

ArcadeOriginalSpriteView supports optional pixelsPerUnit (legacy fallback24), listens to AssetMode changes, reuses its visual and releases old sprites. Reload retains reaction name,time and ink. Re-enable refreshes selected art. Soilclaw now has its own HD overlay (2026-11-30). No gameplay timing/inkscore/colliders changed. Tools/install_takopoo_hd.py/check_takopoo_hd.py;Validation/TakopooHD/Import.cs andValidate.cs.

Offline9alpha/frame bounds/native origins/clip timing/ZIPCRC/sourceSHA passed. Compilation0errors. Editor runtime validation pending outside owner Play;Validate.cs guards gameplay and touches no saves. Asset import is separate and only modifies texture settings. Next: runValidate.cs outsidePlay, inspect rendered art and Console.

## Atualização2026-11-30

Pendência concluída: importação, testes isolados de runtime/modos/quadros e verificações offline passaram. Ver evidências finais em Validation/TakopooHD; testes semPlay/PlayerPrefs. Compilação eConsoleatual0erros0warnings. Esta atualização substitui as notas antigas de validação/integração pendente.
