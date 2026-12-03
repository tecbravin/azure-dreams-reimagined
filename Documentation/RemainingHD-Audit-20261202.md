# Auditoria adicional HD — 2026-12-02

Auditoria de arquivos e rotas de carregamento, sem alterar arte ou gameplay. Ausência de overlay equivalente foi cruzada com loaders e substituições alternativas. Não é garantia de cobertura visual de todas as cenas.

## Lacunas confirmadas
- 26 fundos da torre: `Tower/Retail/backdrop_01..26.png`; carregados por AssetMode em TowerGameController.RetailFloorMesh.cs:457/514, sem overlay local ou streamed equivalente.
- Portal da entrada: `Tower/Entrance/Portal.png`; EntranceMaterial em TowerGameController.Entrance.cs:81.
- Brilho dos ícones da entrada: `Tower/Entrance/IconGlow.png`; Entrance.cs:334.
- Título de andar da entrada: `Tower/Entrance/FloorTitle.png`; Entrance.cs:398 (interface, separado de piso/parede).
- Selo/círculo do confronto de Beldo: `Tower/Retail/Beldo/Symbol.png`; TowerGameController.BeldoArena.cs:76.
- 18 ilustrações de flashback de Beldo: `Tower/Retail/Beldo/Scene00..17.png`; TowerGameController.Beldo.cs:243. São ilustrações de cena, não sprites de monstros.
- Cobertor de Wreath no prólogo: `Town/Prologue/BirthBlanket.png`; TowerGameController.Prologue.cs:516.

## Não confundir com lacunas
- Piras: RetailBrazierFlame é Classic; Redesigned cria TowerBrazierFire (RetailBraziers.cs:22–23).
- Interiores e fachadas: overlays externos em hd_streamed.txt; ausência de PNG em Resources não significa falta de HD.
- Elevador, escudos, armas, itens no chão, Mushroom/Soilclaw e Nyuels têm rotas HD alternativas já auditadas. Sprites originais individuais permanecem para Classic.
- Pontes/água da cidade já têm HD, mas há defeitos visuais antigos registrados no HANDOFF; é correção de qualidade, não arte ausente.

## Limites
Não houve Play Mode, captura de todas as cenas nem build WebGL. Graphify CLI falhou no uv trampoline; consulta MCP disponível porém snapshot de novembro e cobertura parcial. As conclusões acima foram conferidas no código atual. Nenhum arquivo C# foi alterado; não foi necessária recompilação.


## Atualização — versões HD criadas em 2026-12-02

Os49arquivos acima agora possuem overlays em Reimagined. Evidencia: ArtExperiments/HandoffRemainingHD/Guided-v1/README.md,manifest.json,installation.json epreview-all.png. Compilacao passou;capturaGPU eexecucao completa dafixture aguardamforaPlay. A rota atual da torre usa fractalJulia animado noRedesigned;os26backdropsHD ficam como alternativas,sem substituir essefeito. A primeira auditoria havia deixado de considerar essa rota procedural.
