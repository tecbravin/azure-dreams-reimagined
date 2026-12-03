# Beldo HD — Redesigned

The native final-event body bank is `DUNGEON.BIN+0x904800`, CLUT at bank+0x2F000. `Tools/extract_monster_sprites.py` exports species56 to `ArtExperiments/BeldoHD/FullSheet-v1/56_Beldo.png/.json`:648 local poses,159 animation records,96px cells and origin47,57. Shared parts/callbacks omitted by the extractor remain recorded, not invented as extracted art. The original20×5 RGB `Sprites/Monsters/Community/BeldoActions.png` is the Classic reference. `build_retail_monster_actions.py --beldo` uses idle/walk96, attack104 and magic112.

## Art and integration

75 generated gameplay cels, seven states and eight view directions (five authored plus three mirrored),3840x3072 atlas/80rectangles including padding,384px cells,288PPU. Original body silhouette guides scale and pivot; the existing approved Beldo portrait guides face, voluminous cyan hair, white scarf/gloves, charcoal outfit and purple/gold cape. Anatomy, action and directional interpolation are artistic HD reconstructions, not extracted originals. Native command weights `[2,2,2,4,8,8,6,4]` are retained in idle/walk/attack/magic; existing gameplay owns playback/action duration.

`MonsterTurnSpriteView.Reimagined.cs` maps56 to `Beldo`. `TowerGameController.SpawnActor` explicitly calls `InitializeReimaginedPresentation` for56: `MonsterPalettes.Apply` otherwise returns early because the genus palette catalog has no Beldo entry. Both the31F vision and40F boss use this route. The RGB colours remain fixed; no invented elemental LUTs. Classic retains its original atlas and prefab. Combat, dialogue, rescue-strike removal and original16tick fade are unchanged. Existing dialogue portraits are a separate already-HD path and were not replaced.

## Files and reproduction

`Tools/install_beldo_hd.py` slices/aligns/packs imagegen art and installs only `Resources/Reimagined/Monsters/HD/Beldo.png/.json`. `ArtExperiments/BeldoHD/FullSheet-v1` contains sources, original references,individual frames,manifest,GIF,ZIP and prompts. `Tools/check_beldo_hd.py` verifies alpha,rectangles,weights,source hashes and delivery integrity. Editor scripts in `Validation/BeldoHD`:Import,Validate,Render,Defeat,Prefab,Spawn. Run scene-object validations outside Play; no saves or persisted art-style settings should be touched.


The explicit initialization loads only the overlay and is safe before the inactive sprite prefab has run Awake. It does not force a palette rebuild against uninitialized Classic frame columns. Spawn validation keeps the controller host inactive and never executes its save-loading Start; only the isolated sprite lifecycle is simulated.

## Validation — 2026-11-29

Import3840x3072/12mips/uncompressed/non-readable and shader support passed. Editor896weighted samples,56action-direction selections,8LateUpdate facings,4mode transitions,4palette-enum checks (RGB colour stays identical),native anchor and species/frog guards passed. Six GPU renders passed; Classic/HD bounds differ by at most1px; damage flash works. Stock16tickfade retainsHD. Two actual prefabs pass6mode checks, and the real `SpawnActor` passes4checks for boss/vision in Classic/Reimagined without activating the controller or touching saves. The first spawn test caught an early palette/frame initialization error; the dedicated overlay initialization fixes it, and the repeat passed.

Offline75alpha/bounds checks,80rectangles,312sequence entries,native weights,sourceSHA256 and ZIP CRC passed. Compilation/currentConsole show0errors; one pre-existingUAC0005 warning remains in `PipelineDisconnectedResponseTests.cs:108`. Final visual review in a normal player session remains the owner's review, not an unperformed implementation step.
