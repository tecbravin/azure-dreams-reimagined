# Blume HD no Reimagined

Espécie27 seleciona Monsters/HD/Blume pelo loaderHD existente.80poses384px em atlas3840×3072RGBA,240PPU,JSON7ações/8direções. OrigemROM42,66 e base71 do quadro0; instalador Tools/install_blume_hd.py converte a âncora artística sem redesenhar a folha aprovada. Arquivos em Resources/Reimagined/Monsters/HD/Blume.*. Classic usa os próprios assets; forma de sapo ignoraHD. O Blume do Roost usa SpawnActor comspecies27 e recebe o mesmo loader.

MáscaraR/G e4LUTs:corpoverde índices2–8,florcoral10–15 daCLUT nativa. O gerador separa essas rampas em build_monster_hd_variants.py. Uma única folha serve enemy/fire/water/wind. ImportaçãoHD/máscara/LUTs segue Documentation/MonsterHDColorVariants.md.

Fonte e limitesartísticos em ArtExperiments/BlumeHD/FullSheet-v1/README.md; reações com partes nativas parciais foram reconstruídas. Nenhum sprite original substituído. ValidaçãoEditor semPlay em Validation/BlumeHD, sem acessar saves.
