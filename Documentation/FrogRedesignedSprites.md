# Frog HD — redesigned

25imagegenbodyposes (20nativepose references plus5authored closed-eye rests),5views+3mirrors,7player states. Atlas1920x1920/25rectangles/384pxcells/288PPU. Native source species46 bank0x1727800, 46_Frog.png/.json; Classic reference is specialized RGB Sprites/Monsters/Community/FrogActions.png, retained in prefab. Green/ivory/red fixed RGB; no genus recoloring. IdentityLUTs/blackmask preserve colors even when a transformed actor has another species/palette.

Native idle and hop-cycle2/4/6/4/2 weights retained. Walk retains existing .16hop and run retains no positionalhop. Attack/cast have idle fallback because transformed units cannot use them; no new attack/magic capability. Sleep/defeat use authored closed-eye pose, hit reuses crouch. Existing16tick fade retained.

Integration: MonsterTurnSpriteView.Reimagined normalizes actual FrogActions to46 and selects FrogHD, while foreign fake frog flags keep the existing HD exclusion. No prefab/status/AI/collision change. PresentFrogForm continues to instantiate the same Frog prefab for Koh/Kewne/otherunits and restores original renderers after status ends. Owner saves/Play never driven.

Tools/install_frog_hd.py,Tools/check_frog_hd.py;ArtExperiments/FrogHD/FullSheet-v1 raw/frames/PNG/JSON/GIF/ZIP/prompts;Validation/FrogHD. Current status: compile/runtime/GPU validation pending.

## Atualização2026-11-30

Pendência concluída: importação, testes isolados de runtime/modos/quadros e verificações offline passaram. Ver evidências finais em Validation/FrogHD; testes semPlay/PlayerPrefs. Compilação eConsoleatual0erros0warnings. Esta atualização substitui as notas antigas de validação/integração pendente.
