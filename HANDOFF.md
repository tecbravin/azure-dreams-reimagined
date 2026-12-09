# HANDOFF.md â€” work in progress between agents

Shared by Claude Code, ChatGPT/Codex and the owner. Keep it short and current: one entry per open item.
Format: `- [status] Title â€” where it stopped / next step (files, offsets). (agent, date)`.
Status: `open`, `in progress`, `blocked`, `needs test` (code done, not checked in the Editor/Play).
Finished items go to "Done recently" (keep the last ~15), the full write-up goes in `CLAUDE.md`.

## Open / blocked
- [needs test] Elevação/Fenda como no original: 5x5, 1–3 níveis sorteados por casa, 16 turnos, sem sobrepor (trap.c). Validation/UpheavalTrap passou. Próximo: ver em partida (malha, monstros sobre o terreno erguido). (Claude,2026-12-09)
- [needs test] Armadilha de explosão: cruz de 8 casas por braço (poder 12 centro / 6 braços, nível do Koh), destrói itens e armadilhas atingidos (trap.c). Validation/BombTrap passou. Próximo: ver a animação e o alcance em partida. (Claude,2026-12-09)
- [needs test] Diagonal pelo canto de parede/pilar bloqueia golpe e passo (RetailTowerFloor.BlocksDiagonal, IsDiagonalSideWall, golpe do Koh via CanStrike). Probe passou (1.319 cantos em 30 andares, 0 golpes/passos); conferir em partida. (Claude,2026-12-09)
- [needs test] Mobile: moedas de IA por colar (vermelho/azul) na torre, toque alterna seguir/esperar daquele familiar com giro de moeda, segurar abre os comandos dele; ícones AI no Redesigned. Validation/FamiliarCollarButtons passou. Próximo: testar em aparelho (tempo do segurar 0,45 s, animação, posição do ícone do colar). (Claude,2026-12-09)
- [needs test] ReimaginedDemo limpa (30 objetos de teste removidos, só câmera/luz/controlador) e elevador/Cyclone/Noise/Kewne indexado carregados sob demanda (57,2 → 28,6 MB na abertura). Validation/SceneCleanup passou. Próximo: abrir o jogo e conferir elevador, Cyclone, Noise e Kewne no Classic. (Claude,2026-12-09)
- [open] Pendências sem fonte ou só visuais (consolidado 2026-12-09, Claude): Pulunpa A7/A8 (campo ligado por roteiro fora do módulo), sequência visual do Killer, warp do Garuda, projétil do soco do Golem (precisam de arte); plantas pretas da clínica 1 e perna extra no Koh dormindo (fila de 2026-12-05, não reproduzidas); Validation/StaleFixtures.md lista os testes antigos que falham por mudanças intencionais (não usar como evidência).
- [needs test] (1) Reversal: ActorSpriteDepth.shader mantém o sinal de V[1].y no plano de profundidade. (2) Folhas indexadas Classic dos monstros restauradas (TinyPNG de 3/12 as tinha reduzido a silhuetas; checar com Tools/check_indexed_atlases.py). (3) Paleta dos monstros Classic no shader (sem cópias recoloridas; folhas sem Read/Write), 16 prefabs sem a folha antiga, elevador HD descarregado no título. Validado no Editor (Validation/PaletteShader). Próximo: jogar no Classic (cores de inimigos e familiares de cada gênero, fade de morte, esquiva, corrida) e numa build WebGL. Detalhes no CLAUDE.md 2026-12-08 (Claude,2026-12-08)
- [complete] Travadas do Profiler (2026-12-09, CLAUDE.md): sprites HD compartilhados por espécie + pré-carga das espécies do andar; recoloração Classic adiada no Redesigned (Kewne/Troll/Cyclone/Noise/Ghosh); cache de recoloração até a troca de área; bancos HD do Koh 4 por transição; GroundedIdlePivot lê só a faixa do idle; CachedHomeRank. Falta: jogar e gravar nova sessão (Assets/Editor/ProfilerSessionCapture.cs, EditorPrefs AD.ProfilerCapture) para medir o ganho. Suspeito não tratado: PreloadFirstFloorEmbeddedAssets usa Resources.LoadAsync na cidade (mesma espera de LockPersistentManager do gato/pássaros). Validadores TrollHD/KewneHD (esperam atlas 3840) e PulunpaSleep (folha Classic regerada) estão desatualizados (Claude,2026-12-09) VERIFICADO 2026-12-09 (Claude): Validation/HitchFixes passou; ganho de tempo não medido em nova sessão de Profiler.
- [complete] Auditoria das folhas de ação dos monstros (Validation/MonsterActionAudit): sono Classic do U-Boat corrigido (mostrava idle); Pulunpa/Troll/Flame sem folha não usada no prefab; folhas RGB Cyclone/Noise/kewne-*/Ghosh/Troll sem Read/Write (recoloração e pivô pela GPU, idênticos). Noise HD sono/hit invertidos e fogo do Flame apagando ao dormir (2026-12-08). Restante para decidir: Pulunpa HD ataque=poses de idle. Próximo: jogar no Classic (U-Boat dormindo, Cyclone/Noise/Troll/Kewne nas 4 paletas). (Claude,2026-12-08) VERIFICADO 2026-12-09 (Claude): audit.py repetido (mesmos casos, documentados como fiéis à ROM) e NoiseSleepSwap passou; 397 folhas indexadas sem dano (check_indexed_atlases).
- [complete] Volta da torre (desmaio/magia de retorno): tela preta até Koh deitado na cama; item carregado não impede mais a ida para casa. Validation/DefeatReturnFade. Próximo: morrer na torre carregando um item e conferir que não aparece o portão. (Claude,2026-12-08) VERIFICADO 2026-12-09 (Claude): Validation/DefeatReturnFade passou; a volta completa não foi jogada.
- [complete] Weedy HD: cabeça reduzida à proporção da Classic nas 45 poses (Tools/scale_weedy_hd_head.py; Validation/WeedySize/HeadScale). Próximo: ver a Weedy em casa no Redesigned. (Claude,2026-12-08) VERIFICADO 2026-12-09 (Claude): Validation/WeedySize/HeadScale passou.
- [open] Residentes HD borrados: arte gerada com muitas poses numa só imagem (~170 px por pose, ex. Mia 36 poses em 1254x1254) e ampliada para a célula; os mais moles (pool_cheril, mia, selfy, pool_hunter1, cheril, odori1-4, mie, pool_bary, cheril_window, pool_kimani/kimotouto, brten...) estão no topo de Validation/ResidentSharpness/result.txt. Todos os atlas de residentes também foram reduzidos de célula 432 para 324 (commit 01fadecd). Correção real: regerar esses bancos com menos poses por imagem (como Patty), mantendo IDs/clipes/pivôs. Aguardando decisão do dono. (Claude,2026-12-08)
- [needs test] Andar 40: Kewne roteirizado voa até o Koh e é absorvido (roteiro original), ovo do selo com ícone HD, Seraphim cravada em HD, Kewne do grupo indisponível até o fim da luta, sem elevador no 40; pés de Tyrant/Maximum/Dragon HD acima do piso. Próximo: jogar a introdução do Beldo. Beldo com braço/espada não tem arte HD (decisão do dono). (Claude,2026-12-08)
- [complete] NullReferenceException recorrente em MonsterTurnSpriteView.Beldo.cs:192 (_beldoClips[clip][direction]) na luta do Beldo (Claude,2026-12-08) CORRIGIDO 2026-12-09 (Claude): causa = recompilação com o jogo rodando apaga o dicionário de clipes (o Sprite[] sobrevive); a view refaz a apresentação mantendo a forma. Validation/ReloadRecovery passou.

- [complete] Input System embutido 1.20.1 -> 1.20.2 oficial, sem os dois patches locais (asmdef Unity.ugui->UnityEngine.UI; remoção do override InputModuleComponentFactory). Patches não são mais necessários: compilou sem erros, dono testou o jogo sem problemas e o teste no Editor confirmou que InputModuleComponentFactory.AddInputModule cria InputSystemUIInputModule com actions atribuídas. Backup dos arquivos antigos em Validation/InputSystemUpdate/Patched-1.20.1. (Claude,2026-12-08)

- [complete] LOP2_WS.mp4 primárias/transferBT709 declaradas em VUI+colr, faixa full/matrizBT709 mantidas; hashes vídeo/áudio decodificados idênticos. Reencoder preserva metadados. Validation/PrologueColor/result.json. Próximo: reproduzir prólogo e confirmar ausência do avisoWMF. (Codex,2026-12-03) VERIFICADO 2026-12-09 (Claude): ffprobe: pc/bt709 declarados, primeiro DTS 0.

- [complete] Flores brancas decorativas sem bloqueio: cleanup page8clut29710 restaura10amostras de chão0; outras colisões idênticas. Gerador e town_stone_walls.json atualizados; offlinePASS/Unityup_to_date. Validation/WhiteFlowersCollision. (Codex,2026-12-03)

- [needs test] Roost movido4tiles abaixo, RoostFieldCell(80,105), perto das ervas Z107..111. CompilePASS; próximo: conferir ao recarregar cidade. (Codex,2026-12-02)

- [complete] Poço abaixo da Fortune Teller removido por inteiro: base plana incluída, grama nativa reposta, colisão circular removida e chão0 restaurado. HalWell.cs; EditorPASS120triângulos removidos/8grama/0restantes, idempotente, semPlay. Validation/HalWell/result.json. (Codex,2026-12-02)

- [needs test] Koh AuraBike cabeça diagonal estabilizada sóHD: cels2,3/6,7 compartilham cabeça corrigida com bob3pxHD.12cels ecorpos preservados; offlinePASS econtact inspecionado; Unityup_to_date. Fontes/prompt/backups/manifest em ArtExperiments/KohBagBikeHD/HeadStable-v2. Próximo: conferir montado em partida. (Codex,2026-12-02)

- [needs test] Ginásio: roda GymEmblem +1.25Z afastada da parede; Kim maior +2X/esquerda da tela, célula(12,12), fora do cilindro. SetupGym e TownResidentPlacementCatalog; compilePASS e raio da roda conferido offline. Próximo: conferir ao reentrar na sala. (Codex,2026-12-02)

- [needs test] Atendente das toupeiras centralizado atrás do balcão amarelo em(11.5,0,14.85), virado baixo/+Z. TownResidentPlacementCatalog e SetupArcade; compilePASS. Próximo: conferir ao reentrar na sala. (Codex,2026-12-02)

- [needs test] Atendente das rebatidas ajustado para (14.5,0,10.85), olhando para baixo/+Z, em SetupArcade; aproximação de0.35tile sem entrar no balcão. CompilePASS; Editor emPlay, não controlado. Próximo: conferir ao reentrar no arcade. (Codex,2026-12-02)


- [needs test] Mulherdapiscina pool_woman agora pool_narder HD demaio rosa(21poses),somenteRedesigned;residentenarder normalpreservada. CompilePASS,alinhamentooffline epreviewPASS. ArtExperiments/Resident_pool_narderHD/Swimsuit-v1;nativealiascopiaexatanarder(fallbackClassic,naoe maionativo). Proximo:conferirvisual emjogo/trocadeestilo;Editor estavaemPlay. (Codex,2026-12-02)

- [needs test] Kiku piscina infantil(15poses) e senhora pool_baba idle apenasnod(9cels novos/corpo fixo) instaladas soRedesigned. OfflinePASS/preservaClassic,JSONKiku ewalksenhora;previews inspecionadas. ArtExperiments/Resident_pool_kikuHD/Childlike-v2 eResident_pool_babaHD/IdleNod-v2. Proximo:conferir noEditor foraPlay e visualemjogo;Editor estavaemPlay. (Codex,2026-12-02)

- [needs test] Miru piscina HD mais infantil instalado:15poses refeitas,atlas/alinhamentooffline PASS,preview inspecionada em ArtExperiments/Resident_pool_miruHD/Childlike-v2. Classic eJSON intocados. Editor emPlay;proximo: conferiraparencia aoandar/virar noRedesigned. (Codex,2026-12-02)





- [open] Cidade HD anterior: captura full em Validation/CivicMinigameHD/town-bridges-planters-comparison.png mostra agua branca, laterais azuis/buracos em pontes. Diagnostico town-task-patches-final.png recomposto com apenas14atlases/17patches novos elimina esses defeitos; origem sao pixels HD anteriores fora dos patches desta tarefa. Nao confundir com orientacao dos15blobs novos, todos GPU-validados. Proximo: auditar regioes UV restantes de page8 e agua nos overlays antigos, junto a migracao Claude; manter novos patches. (Codex,2026-12-01)

- [complete] (RESOLVIDO por Claude 2026-12-01: ver entrada Blob flip abaixo) Para Claude: blobs DXT5 invertidos em Y confirmados por GPU: Validation/RemainingTownPropsHD/StreamOrientation.cs e stream-orientation-result.json; erro medio normal59.085 versus invertido2.699 (atlas fc01af...). load_source/encode_chain mantem linhas Pillow top-down; Unity LoadRawTextureData espera bottom-up. Carregador/encoder compartilhados nao foram alterados por Codex. Os1016blobs desta tarefa sao reconstruidos com flip de entrada localizado em Tools/stream_remaining_town_props_hd.py; demais blobs continuam a cargo da migracao Claude. Proximo: corrigir orientacao na origem da conversao compartilhada e reconstruir demais fontes. (Codex,2026-12-01) VERIFICADO 2026-12-09 (Claude): já resolvido (entrada Blob flip).

- [needs test] Streamed HD art (WebGL first-load): Monsters/HD atlases + `*_VariantMask`, Town/InteriorObjects and Town/BuildingExteriors (1628 PNGs, 1.1 GB) left Resources. They are now gzip'd DXT5 mip chains in `StreamingAssets/HdArt` (358 MB; masks halved, atlases colour-bled; built by `Tools/build_streamed_hd_art.py`, manifest `Resources/Reimagined/hd_streamed.txt`, sidecar infos in `Validation/HdMove/Info`). `StreamedTextures.cs` loads them: on WebGL (or PlayerPrefs int `ad_stream_async`=1 to test in the Editor) `AssetMode.Load<Texture2D>` returns null while downloading and `StreamedTextures.Ready` makes MonsterTurnSpriteView, KewneSpriteView, TownExteriorArtView and TownInteriorScene swap in the HD art (Classic/native art meanwhile); elsewhere they load synchronously from disk. Title screen prefetches exteriors + Koh's house, Town prefetches monsters then all interiors (`TowerGameController.HdArt.cs`); the top-right dialogue-skip icon pulses 100%→20% while anything streams. Residents/Minigames/InteriorProps/Restaurant/AuraBike still live in Resources (~160 MB PNG). Compression is my own numpy DXT5 encoder (~30 dB PSNR on textures, 31 dB atlas): compare visually. Webgl compression switched to Brotli (needs HTTPS/`Content-Encoding: br`). Not compiled or played yet. Originals: `Validation/HdMove/Originals` (+ Metas); `python Tools/move_streamed_pngs.py --revert` puts them back (delete `hd_streamed.txt` entries/handling first or the streamed path still wins). The `Tools/install_*_hd.py` scripts still write PNGs into Resources/Reimagined/Monsters/HD: after them run `build_streamed_hd_art.py`, `--manifest` and `move_streamed_pngs.py`. (Claude, 2026-12-01)

- [needs test] WebGL memory pass: the WebGL texture override of 1716 large smooth-art PNGs (Monsters/HD atlases, Town/InteriorObjects, BuildingExteriors, Residents, Restaurant, InteriorProps, Minigames, AuraBike) changed from RGBA32 to DXT5 (~7.8 GB less if everything were loaded; masks/LUTs and pixel art untouched). Unity will reimport them on focus; check HD monsters/interiors for compression artefacts. Revert: `python Tools/compress_webgl_textures.py --revert` (backups in Validation/WebMemory/Before). New `TowerGameController.MemoryTrim.cs` only clears the static HD mask cache in ClearGenerated (a Resources.UnloadUnusedAssets call was removed: it unloaded textures held only by MaterialPropertyBlocks, so building exteriors/interior objects rendered missing/grey). Not done: runtime streaming of HD atlases, downscaling (HD JSON layouts validate texture size), Standalone profile still RGBA32. (Claude, 2026-12-01)

- [needs test] Floor 40 Beldo: retail combat sprites in both art modes (fusion with Kewne, sword summon, arm + sword for the duel, idle laugh, rescue shake/separation), floating Hikewne egg, rotating additive seal circle and planted sword in the middle of the room; Beldo now starts on retail (32, 37), the 3x3 centre is closed and the camera arrives turned 180 degrees and pans during the intro. Compile and play the whole confrontation; check sprite size, circle alignment, blink sound 0x818, egg height. (MonsterTurnSpriteView.Beldo.cs, BeldoSealView.cs, TowerGameController.BeldoArena.cs/BeldoScript.cs/Floor.cs/Camera.cs, TowerFloorManager.cs, Tools/extract_beldo_boss.py). (Claude, 2026-12-01)
- [needs test] Racetrack: the ridden race is now a tick-exact port of the original (original controls, 4 laps, ends when two finish, best-lap record, chase camera), rivals use the mounted Nyuel sprite, and ticket/results/HUD windows follow the UI design system. Not compiled in Unity yet; play one ridden and one watched race. (NyuelRaceSimulation.cs, TowerGameController.Racetrack.cs, .RacetrackResidents.cs, .Camera.cs, MonsterTurnSpriteView*.cs, Documentation/Racetrack.md). (Claude, 2026-12-01)
- [needs test] Trap sounds now follow the retail handlers: no shared trigger cue; per-trap selectors and timings (Slam 50D/701/601, Prison 50D/701/612, Poison 608, Blind 612, Seal 70A, Rust 615 only if gear rusts, Bomb 817, Bump silent, Reversal 818 on start and end, Crack/Upheaval 818 x4 on change and restore). New Resources/Sfx/Retail/Trap*.wav rendered with SPU loop/ADSR/pitch/volume/reverb (Tools/render_trap_sfx.py). Compile, play each trap, listen. (TowerGameController.TrapSounds.cs, .Traps.cs, .ItemEffects.cs, .Movement.cs). (Claude, 2026-12-01)
- [needs test] Rare-item glow looked blocky: it was drawn inside the 480p/240p grid and enlarged with point filtering. Bright halos (rare drops, eggs, quest items) are now drawn after the upscale by a new URP step (`RareGlow.shader`, screen blend, depth-tested against walls, up to 16), dimmer over the item; the old HDR sprite halo is only a fallback. Braziers and global bloom unchanged. Not compiled/played yet: check orientation (glow centred on the item), walls hiding it, 240p/480p/Native. (Rendering/GlowHalo.cs, URP/AzurePostProcessFeature.cs, Resources/Shaders/RareGlow.shader, TowerGameController.FramePacing.cs; backups Validation/RareItemBloom/Before). (Claude, 2026-12-01)
- [needs test] The six FX prefabs (Resources/FX) had untextured materials, so smoke, magic (purple), dust, lightning, fire and water showed as solid squares. They are now built in code and pooled in place of the prefabs, in both asset modes (ParticleFxLibrary.cs, Resources/Shaders/ParticlePuff.shader new; glows reuse DustMote). Reimagined also gets a smooth spell orb/hit puff instead of the 9x9 pixel sprite and a particle blast-trap explosion; Classic keeps those two. Not yet compiled when written; check in town and tower, and in WebGL. (FramePacing, SpellPresentation, FloorMesh, TrapEffects). (Claude, 2026-12-01)
- [needs test] Remake-only (user request): after refusing to forgive Kewne, the next climb finds him lying on floor 40 (Beldo's spot) without MP; a thrown herb or fruit revives him, he thanks Koh and joins with saved level/stats/nickname and full HP/MP, to the bag or else an empty Monster Hut slot (throw refused if both are full). Clears flag 0x1392; saves where he had already left get a level-1 Kewne. Arrival hint line added by us. (TowerGameController.KewneReturn.cs new; Beldo, Floor, Checkpoints, Lift, ItemEffects, TowerGameController.cs, KewneSpriteView.cs). (Claude, 2026-12-01)
- [needs test] Fountain-complete celebration: Nico now walks out behind Ghosh instead of staying; follow distance is an adaptation. (TowerGameController.NicoFountainStaging.cs, GhoshStory.cs). (Claude, 2026-12-01)
- [needs test] Remake-only steam (user request): bath scene at all three house levels, and a small plume over Koh's plate when Patty serves any dish. (SteamPlume.cs, Resources/Shaders/Steam.shader new; HomeBath, HomeBathRoom, Restaurant). (Claude, 2026-12-01)
- [needs test] Prologue angel scene smoothed: new tileable warped gradient-noise clouds in three layers; the HD angel atlas glow (square-block alpha) rebuilt, character/halo pixels kept; alignment hash refreshed. Classic atlas untouched. After repacking with Tools/PackOpeningAngel.cs run Tools/smooth_opening_angel_aura.py (needs scipy) once, then measure_opening_angel_alignment.py. Check the scene and the one-off cloud generation time in WebGL. (TowerGameController.Prologue.cs, AngelOpeningFrames.png). (Claude, 2026-12-01)
- [needs test] Town performance and doorway fade: town collision triangles are bucketed on a 2-unit grid, ground shadows resample the floor only on movement or every 20 frames, natural vegetation is combined into 32-unit blocks per material; building doors and room passages now fade out/in (scripted black screens keep their timing). Check in WebGL: walls/bridges/stepping stones collision unchanged, trees/shrubs look and sway the same, enter/leave several buildings, Cherrl walk, Vivian walk, tower return, prologue. (TowerGameController.RetailTown.cs, TownNaturalVegetation.cs, ActorGroundShadow.cs, DoorTransition.cs, Interiors.cs). (Claude, 2026-12-01)
- [needs test] Tower tiles checked against the original. Face selection/UVs of the retail mesh match render_map_cell_mesh.c. Fixed: Redesigned atlases showed wrong colours/motifs on many floor cells (new per-tile colour_variant, 26 atlases rebuilt) and 11 water themes used another drawing (now native upscale); ClearRegion was one cell off (generator, clear_region_grid_rectangle); random floors now sink the elevator cell by 0x20 (place_random_floor_elevators). Not compiled/played: check floors in both graphics modes, elevator pad height and ascend animation. (Tools/install_tower_*_hd.py, RetailTowerFloor.cs, TowerFloorManager.cs; backups Validation/TowerTiles/Before). (Claude, 2026-12-01)
- [complete] Credits.mp4 had no colour description (WindowsMediaFoundation "Color primaries 0" warning). Tagged BT.601 (VUI + colr) by stream copy, video/audio hashes unchanged; Tools/build_credits_video.py now writes the same tags. Reimport/Play the credits and confirm the warning is gone. LOP2_WS corrigido por Codex2026-12-03:BT709/fullrange VUI+colr, streams decodificados idênticos; ver Validation/PrologueColor. (backups Validation/CreditsColor/Before). (Claude, 2026-12-01) VERIFICADO 2026-12-09 (Claude): ffprobe: smpte170m declarado, primeiro DTS 0.

- [complete] Species actions ported (new TowerGameController.SpeciesAbilities.cs; SpeciesActions, Movement, FamiliarOrders, InventoryMenu, Experience, Item*/FamiliarEquipment, inventory_text.json, Sfx/Retail): Dreamin hypnosis, Zu bark, Mandara spin, Noise seal, Cyclone anorexia/cure, Blume brainwash, Baloon flight, Saber/Snowman obstacle break, Weadog meat (+ Meat item), Glacier rolling ice boulder (replaces the ice wall); monster self-heal, confused friendly fire (wild and familiar), wild-on-wild XP; Troll ranged attack now requires the Bow Gun (no random roll). Supersedes the "Not ported" and Troll notes of the AI entry below. Volcano rock is a normal rock in retail. Still missing: Golem/Tyrant/Killer/Stealth/Pulunpa/Blume familiar commands. Details and adaptations: Documentation/MonsterTraitsAndAbilities.md. Not compiled (static review only); test each ability wild and as familiar. (backups Validation/SpeciesActions/Before). (Claude, 2026-12-01) VERIFICADO 2026-12-09 (Claude): MonsterMechanics, MonsterMechanics2, MonsterTraits e MonsterAiParity passaram.

- [complete] Monster and familiar positioning/decisions ported from the retail overlay (new TowerGameController.ActorAI.cs). Tile distance is now Chebyshev; familiar contact = same room or <3 to regain, lost from 6 outside the room (was Manhattan >6); the turn resolver no longer rejects a diagonal past a non-walkable tile that CanTowerStep allows (DLL unchanged, corners opened during ResolveTurn); monsters strike all 8 neighbours (<2 blocks height, no side wall) and shoot along diagonals; targets = same room / corridor neighbours; chase with the 45-degree step loop, wander doorway to doorway when out of contact; blind monsters/familiars only move. Familiar orders: Stay still = adjacent strike only; Follow = never attacks; Prefer magic = heals (HP <= max/(level/2+2)), wards, mixes with Koh's strike, no melee; Attack directly = target <3, melee; Attack aggressively = same room or corridor <4, offensive magic 1 turn in 4; Koh asleep/paralyzed/frog turns every non-aggressive order into Attack directly; a familiar out of contact wanders. Remake adaptations: monsters plan nearest-to-Koh first (retail reorders its actor list); cast chance 21.25% and range 2..4 kept (retail may also cast at 1); species/thief/holy-bell logic and Troll ranged attack (retail needs a bow) kept; scripted duels always target Koh. Not ported: enemy self-heal skill, confused attacks hitting own side. Not compiled; test: walk diagonally in rooms and corridors, diagonal enemy hits, each familiar order, Ghosh duel, Beldo, tutorial Pulunpa; run FamiliarTurnSequenceTests and TowerMovementIntegrationTests. (backups Validation/MonsterAI/Before). (Claude, 2026-12-01) VERIFICADO 2026-12-09 (Claude): PartyWalking, SequentialTurns, FamiliarCommandPriority e FamiliarAiOrder passaram.

- [needs test] Beldo scenes rebuilt from the retail scripts: floor 31 apparition now has the 14 original lines (replaces 2 invented ones); floor 40 intro adds the 3 missing opening lines, the 18 sepia pictures with the retail position/lift transitions, 6 XA voices, SFX 601/602/605 and original portraits (hidden in the flashback); Kewne rescue replaced by the original finale with portraits and the Forgive/Never choice. "Never" = Kewne leaves permanently (party, bag, hut; skipped in the homecoming; flags 0x1391/0x1392; reading of routine 800F6490). Remake kept: triggers (proximity, Kewne alive for rescue), direct-victory page, Seraphim+egg reward. Not recreated: actor poses between pages. Tools/extract_beldo_scene.py. (TowerGameController.Beldo.cs, .BeldoScript.cs, .BeldoHomecoming.cs, .GuyStory.cs, .Camera.cs, .SoundEffects.cs) (Claude, 2026-12-01)

- [needs test] Familiar crystals when riding the tower elevator (both elevators) and in the Wind Crystal return: shared FamiliarCrystal = native octahedron, 16-tick growth, orbit around Koh (radius 1 tile, bob 0..2, spin), 50% translucent, hue by genus (none yellow, fire red, water blue, wind green), familiar visible inside at half size; sound 0x802. Replaces the opaque fixed red/blue crystals that hid the familiars; corrects the Wind Crystal version (always blue, familiar hidden). Remake adjustments: smooth shrink to half (retail 1/4 then 1/2), tall sprites down to 0.35, ground shadow hidden while inside, boarding 16 ticks; platform curve and ElevatorAscent clip unchanged. Quake and Go Up trap unchanged. Not compiled; test: ride with 0/1/2 familiars, sizes, draw order, shadow restored on the next floor. (TowerGameController.FamiliarCrystal.cs, .Elevator.cs, .ReturnMagic.cs, .FloorMesh.cs; backups Validation/ElevatorCrystal/Before). (Claude, 2026-12-01)

- [needs test] Wind Crystal return magic animation as the original (was instant): floor pentagram 31 ticks (0x704), light shafts + Koh streak ascent (0x603), familiars inside orbiting genus-coloured translucent crystals (0x802); input blocked ~3 s then town; same path for the familiar-sacrifice fruit. Adaptations: return ascent pose implemented (Codex2026-12-02; native groups54..58 +HD), ordinary item-use staging still absent, rise length 30 ticks estimated, familiar shrink smoothing inferred (see crystal entry above). Not covered: retail floor-40 block ("An unusual power has prevented the return magic", resident bit 0xA2). (TowerGameController.ReturnMagic.cs, Resources/Shaders/ReturnMagic.shader, Resources/Tower/Retail/ReturnMagicGlow.bytes, Tools/extract_return_magic.py, Sfx/Retail/603.wav; Movement/ItemEffects/SoundEffects/FramePacing/TowerGameController.cs). (Claude, 2026-12-01)

- [complete] Wild monsters no longer cast hidden spells: PrepareMonsterSpell uses nativeSpellId only. Affects Noise, Baloon, Dreamin, Volcano, Cyclone, Barong, Weadog, Stealth, Naplass, Zu, Killer, Tyrant, Golem, Maximum. Species abilities (Cyclone/Zu paralysis, Mandara spin etc.) and familiar/fusion spells unchanged. Not compiled. (TowerGameController.Movement.cs; backup Validation/EnemyHiddenSpells/Before). (Claude, 2026-12-01) VERIFICADO 2026-12-09 (Claude): MonsterAiParity (17134 checagens, seletor de magia real) passou.

- [complete] Remaining passive monster traits: MP Conservation on every MP spend (was spells/mixtures only; NativeSpellCost now returns the base cost and SpendMonsterMp halves once), Steal-proof vs Picket, Roar-proof vs wild Zu paralysis, Viper melee ATK -1 (16/target luck) with 0x4000 resistance. Not compiled (no compiler here; Unity DLL older than the edit). Test in Play: Cyclone MP drop per attack/spell, Griffon familiar vs Picket, Flame familiar vs Zu, Viper hit messages. (TowerGameController.MonsterTraits.cs and callers; backups Validation/MonsterTraits/Before2; Documentation/MonsterTraitsAndAbilities.md). (Claude, 2026-12-01) VERIFICADO 2026-12-09 (Claude): Validation/MonsterTraits passou.

- [needs test] Roubo do Picket e fuga do ladrao: bote e recuo (estado 0x17 do original, som 0x80E, 2 MP) e fuga pelos caminhos do andar com as duas acoes do Picket (faz curvas); quem carrega item roubado so ataca encurralado (inclusive na diagonal). O teleporte original para outra sala apos a tentativa NAO foi implementado (pedido do usuario: fugir andando). Logica de fuga conferida numa simulacao em Python; falta compilar e testar em Play (TowerGameController.EnemyTheft.cs, .Movement.cs, .SoundEffects.cs, .SpeciesActions.cs). (Claude, 2026-12-01)
- [complete] Doacao para a fonte (Nico/Ghosh) conferida com TOWN.BIN 0x2CF800-0x2D05FB: o tema da cidade some em 31 frames, o tema do Ghosh comeca antes de ele entrar andando (na briga com o Chero, so quando ele chega), segue ate ele sair e entao a musica da cidade volta; sem fonte construida ele anda em linha reta; spawn garantido; reacao alternada "called me Lady" / "so cultured"; sem ouro suficiente = fala original do 0 G; Esc/etapa 11 recriam o elenco. (NicoFountainStaging.cs, NicoStory.cs, Music.cs, StoryActors.cs). C# nao compilado nem testado no Play; Validation/TownEventFollowups/Pure.cs continua usando o mesmo metodo de rota. (Claude, 2026-12-01) VERIFICADO 2026-12-09 (Claude): Validation/TownEventFollowups passou.

- [needs test] Banho da casa do Koh refeito a partir do original nos 3 níveis: salas 63/57/56 (geometria 37/35/33), câmera, luz, água, ordem de desenho, poses do Koh, falas, e visita da Kiku/Narder alternada no nível 1 (chave `home.bath.l1.next`). Vista 4:3 com bordas pretas. Falta compilar e jogar os 3 níveis (2 banhos seguidos no nível 1) nos modos Classic e Redesigned. Sem vapor e sem sons de água (rotina não localizada). (`HomeBathRoom.cs`, `TowerGameController.HomeBath.cs`, `Resources/Shaders/HomeBath.shader`, `Tools/build_home_bath_rooms.py`, `Resources/Town/Retail/Bath/`; também uma linha em `TowerGameController.cs` e `.KohHome.cs`). (Claude, 2026-12-01)

- [needs test] Chuva do prólogo (volta na chuva): o fade-in toca uma vez e só o trecho 1,25–2,85 s se repete, com emenda
  cruzada. `Tools/build_prologue_rain_loop.py`, `Sfx/Retail/Prologue704RainLoop.bytes`, `TowerGameController.PrologueAudio.cs`.
  Falta compilar e ouvir no Play/WebGL. (Claude, 2026-12-01)


- [complete] Roleta: corescorrigidas(worldangle-wheelrotation),384casosC#contrafacesnativas passaram. Premiopersistentesemexpirar/semPaytimer;topocollider64segmentos+subida gradual;camera inclui tabladoinclinado antesignorado. Compile0erros1warningpreexistente;snippetsValidate/Camera compilaramdryrun. UnitycontinuaPlay(capturaleituraatualrestaurante);aguardando sair paraValidation/RouletteCorrections/{Validate,Camera}.cs +regressoes+revisaovisualdaareapreta. DocCasinoRouletteFixes.md. Weedy/Pattytestspendentesseparados. (Codex,2026-11-30) CORRIGIDO/VERIFICADO 2026-12-09 (Claude): borda sul do aro estava bloqueada pela grade de alturas do cassino; RetailTownGroundOpen aceita a superfície da roda; Validation/RouletteCorrections passou (335 pontos, 3 prêmios, 114 faces de câmera).


- [needs test] Weedy retratos1frames0..2 comcabelo claro instalados Accepted/runtime, imagensimagegen/backup/validacao emArtExperiments/WeedyPortraitHair/LightHair-v1. PattyHD27posesnormalizadas viaframeScales/framePivots(297pxequivalentes), rawatlas/Classic/9especiais preservados;installerretemcalibracao. Offlinepaletas/copias/27ancoras passaram; compile0erros1warningpreexistente. Editor bloqueadoPlay: executar Validation/PattyHD/ScaleConsistency/{Validate,Render}.cs, Validate.cs/Spawn/Serving e checkeraposusuario sairPlay. Atualizacao2026-12-01: validacoesPatty/ScaleConsistency27+Render8/Validate/Spawn/Serving echeckernovopassaram durantetarefacabelo;3WeedyHDtambemdecodificadospelaFixture. Revisaoempartidanaoexecutada. (Codex,2026-11-30/12-01)


- [complete] Auditoria traits/abilities concluida; comandos manuais faltantes e efeitos incertos listados em Documentation/MonsterTraitsAndAbilities.md (Baloon/Dreamin/Golem/Killer/Saber/Snowman/Stealth/Tyrant/Weadog/Noise etc). Proximo: rastrear dispatch/custos/alvos nativos por especie antes de implementar. Noise Spell-proof vs MAGIC_BIND e Viper16384 precisam evidencia; eggs Nyuel/Battnel guia50 vs catalogo3 preservado. (Codex,2026-11-30) FECHADO 2026-12-09: comandos/efeitos portados desde então (MonsterMechanics); restante sem fonte consolidado no topo.


- [complete] Dark Wave mixture cost is now the native 8 MP (alternate_spell_mp_costs[46-48]=32<<6) instead of the provisional 4 MP; Wall/Mirror chart 0.5 MP vs native 0.75 MP left as is (owner decision). Spec for Golem/Tyrant/Killer/Stealth special actions recorded in Documentation/MonsterTraitsAndAbilities.md (not implemented). (Claude, 2026-12-01) VERIFICADO 2026-12-09 (Claude): Validation/SpellCommands passou.


- [needs test] Aura HD alinhada +30%clara/+50%forte: fixture Validation/HutAuraHD/Validate.cs pendente foraPlay. Compile passou; Graphify update concluído30101nodes. Não usar result.json antigo como validação desta mudança. (Codex,2026-11-30)

- [open] Aura Monster Hut Classic: localizar/verificar recurso nativo e corrigir efeito Clássico. Captura em ArtExperiments/HutLightHD/ChromaticAura-draft/original-hut-reference.png; coluna translúcida cromática ascendente. HD Redesigned concluído separadamente, baseado na captura. (Codex, 2026-11-30)
- [complete] Animação de tirar o familiar da bag (Reimagined): luz azul HD em 4 estágios de crescimento sobre o saco retail, `Resources/Reimagined/Tower/SummoningLightHD.png` (Tools/build_bag_light_hd.py; preview em Validation/BagLightHD/). `FamiliarLightFrames` usa a folha HD no modo Reimagined; Classic e a luz da Monster Hut (StoredFamiliarBeamSprite) intactos. Falta Play: conferir escala/alinhamento com a Koh e o familiar. (Claude, 2026-12-01) VERIFICADO 2026-12-09 (Claude): FamiliarBagJump e FamiliarBagStore passaram.








- [open] A cidade do remake aparece espelhada na horizontal em relação aos vídeos originais (no original o bar e o porquinho ficam
  à direita do restaurante; na câmera yaw 180 ficam à esquerda). Não alterado. (Claude, 2026-12-01)
- [needs test] `Tools/export_town_geometry_meshes.py`: `uv_index` agora avança 4 por face (corrigido; reexportar para conferir). (Claude, 2026-12-01)
- [open] Original combat log texts â€” DUNGEON.BIN stores them with a dictionary text coding (around file 0xFB63E,
  symbols D_800E0D92..D_800E0DEA); the remake uses its own wording for evasion/critical lines.
- [complete] Itens da general store na casa do Koh: sprites/animacoes originais, camas, tapetes e quadros com as malhas originais, fala ao examinar (EN original + PT traduzido), reacoes e troca de papel de parede (casas 1 e 3). Corrigido o deslocamento de 1 casa (agora cell+8). Sem Play/compilacao ainda; conferido so por previa offline. Ordem das compras: o remake usa a ordem do catalogo, o original usa a ordem de compra (TowerGameController.HomeGoods.cs, KohHomeGoodsView.cs, TownInteriorScene.cs, Tools/extract_koh_home_goods.py). (Claude, 2026-12-01) VERIFICADO 2026-12-09 (Claude): Validation/GeneralStoreHD passou.

## Done recently

- [complete] PNGs exatos WandMotion06, WandStatic06, Sword12 e grupos water_tiles arquivados com metas; AssetMode mantém aliases. BuildReport embedded-atlas-audit confirma Sword11/12 e WandStatic03/06, economia serializada comprovada de 2.621.684 bytes (Motion não contado como nova). Kim preservados por importers/chaves HD. Hash/GUID/alias checados offline; sem Unity/build/Play. (Codex, 2026-12-03)



- [needs test] Atlas Community duplicados arquivados: SpawnActor usa RetailActions primeiro e nao exige Community; os seis atlas sem par foram mantidos. 39 PNG+meta (381076 bytes) arquivados fora de Assets em Validation/MonsterCommunityAtlasDedup/Archived/Community. GUIDs verificados sem referencias; hashes em Validation/MonsterCommunityAtlasDedup/manifest.json. Geradores atualizados para nao recriar os duplicados. Build Unity pendente pelo agente raiz. (Codex, 2026-12-03)
- [complete] WebGL por área, ícones compartilhados e cache leve. Sem fila global no título/cidade. Entrada agenda somente o interior selecionado. 28 IDs remapeados em ambos os estilos, 57 PNGs + metas arquivados em Old Files. Perfil Web usa AzureDreamsPWA com cache Storage só para a casca e limpeza de cópias antigas no escopo. Unity Edit Mode e Chrome localhost PASS. Nova exportação completa/publicação ainda não feitas. Evidência Validation/WebAreaStreaming. (Codex, 2026-12-03)

- [complete] WebGL abaixo de 1 GB. Build Web Brotli 947.054.739 bytes pós-build; ZIP 947.709.537 bytes. 611 atlas e 85 aliases em 512 px, 26 fundos importados em 256 px. Chrome localhost iniciou e baixou aliases e 9 texturas. Publicação e verificação em jogo no Unity Play pendentes. ZIP em Validation/WebBuildBudget/Scenery/AzureDreams-UnityPlay.zip. (Codex, 2026-12-03)
- [needs test] Interiores HD a 75% (cassino 06/2b, biblioteca, academia, fliperama 09/2a, pista 0a/37, prédios genéricos 19-1d): 419 blobs reencodados a partir dos PNGs originais (-14.5 MB, StreamingAssets 795 -> 780 MB; Tools/downscale_town_blobs.py, originais em Validation/TownDownscale/Before). page_134* (atlas das slots, lido em pixels por CasinoHdArt) e Minigames ficaram intactos. Conferir visualmente cada interior (Claude,2026-12-02)
- [needs test] Build < 1 GB (cortes sem perda, StreamingAssets 961 -> 795 MB): (1) 207 PNGs de retratos Reimagined saíram do build (-97 MB; ficam em Validation/PortraitPngs, placeholders de 0 bytes mantêm os índices; Galeria reconstrói o PNG do blob via Blit em TowerGameController.Gallery.cs; Tools/build_streamed_media_art.py lê Validation/PortraitPngs); (2) 1377 blobs opacos da cidade de DXT5 para DXT1 sem reencode (-58 MB e metade da VRAM; Tools/convert_opaque_dxt1.py, coluna 8 do hd_streamed.txt, StreamedTextures.cs, originais em Validation/Dxt1/Before); (3) 6 MP3 de música para OGG 96k (-11 MB, MP3 em Validation/SizeCuts/Before/Music, media_overlay.txt atualizado) (Claude,2026-12-02)
- [needs test] Evento do 2º andar (Ghosh x Selfi): Selfi com movimento calmo (passos 35%, pulo 15%, TowerEventNpc.SetCalm + MonsterTurnSpriteView.HopScale); causa exata da tremedeira não confirmada, prefab da Selfi é serializado. Backup Validation/SelfiCalm/Before (Claude,2026-12-02)
- [needs test] Aura Bike: trepidação do Koh (2 quadros alternando 1px a 30 Hz) reduzida em 30% (KohSpriteView BikeShakeKohReduction) e a bike recebe metade da trepidação original (BikeShakeBikeShare, AuraBike.cs). Poço do Hal: guard agora aceita 1..96 triângulos (a construção já remove parte; log mostrava 48). Backups Validation/BikeShake/Before (Claude,2026-12-02)

- [complete] Koh magiaretorno:30framesnativos grupos54..58 extraidos+HD ImageGen;pose acionadaemCircleCompleteTick,reset aoencerrar,Classic/HD porAssetMode. Validation/KohReturnPose960checksPASS/compile0erros;ArtExperiments/KohReturnPoseHD/Guided-v1. Shorthand0x24 corrigido:no original usa return_magic_frames. SemPlay. (Codex,2026-12-02)
- [needs test] Otimizações: QueueMonsterSpriteAction busca MonsterTurnSpriteView uma vez só (Movement.cs). Auditoria: Shader.Find já coberto por Resources/Shaders + warm-up (sem mudança); WebGL settings ok (exceções=1 de propósito, o código usa try/catch); ASTC e IMGUI NÃO feitos (ver resposta). Backup Validation/Opt1/Before (Claude,2026-12-02)
- [complete] Andar levantando objeto: o ciclo tinha só uma perna (mancava). Gerei colunas 12–14 nos atlas koh-retail-lift.png e KohActionsHD/lift.png com as pernas espelhadas (poses 8–10) e o ciclo agora tem 8 passos alternando pernas (KohSpriteView HeldWalkColumns/HeldWalkStride). Backup em Validation/HeldWalk/Before (Claude,2026-12-02) VERIFICADO 2026-12-09 (Claude): KohCarryClassic e KohCarryGrounding passaram.
- [needs test] Boliche: scroll do mouse agora dá zoom (ReadCameraZoom chamado em HandleBowlingInput) e a bola acompanha a mão levantada do Koh (PresentBowlingBallInHand em LateUpdate, via KohSpriteView.LiftHandPosition) nas fases Position/Aim/Spin (Claude,2026-12-02)

- [complete] Koh11bancosHD instalados:6acoesexistentes+banho/natacao/maio/bolsa/piloto147desenhosnovos. Runtime3x viaKohSpriteView.ActionsHD;Classic/nativos/tempos preservados;bagpivot3.5 ewaterlineHDcorrigidos. Editor441cels55GPU PASS/compilePASS. Validation/KohActionsHD/Integration.md,art-validation.json;12extrasabaixoIoU.80 documentados apósreview. SemPlay;conferirvisualpartida. (Codex,2026-12-02)
- [complete] Remoção parcial do poço substituída pela remoção integral de2026-12-02: inclui base plana, grama e colisão; ver Validation/HalWell/result.json. (Codex,2026-12-02)
- [needs test] Boliche: o Apostador (bowling_gambler) agora usa o sprite de campo do Bet (RetailResidentBanks.ApplyBank 'bet' em SetupBowling + mapa bowling_gambler→bet) e, no Reimagined, o retrato HD Dialogue/Bet_variant0_frame0 (FindDialoguePortrait e StoryAsk); o nome continua 'Apostador'; no Classic não existe retrato do Bet, fica como antes. Backup Validation/BowlingBet/Before (Claude,2026-12-02)
- [needs test] Correção dos retratos DXT5: 68 PNGs de Media/Reimagined/Portraits eram 1254² (DXT5 exige múltiplo de 4 → erro 'could not be decoded'); blobs regerados com Lanczos para 1256² e manifest atualizado (nenhuma entrada do manifesto tem lado não múltiplo de 4); Tools/build_streamed_media_art.py agora ajusta sozinho (Claude,2026-12-02)
- [needs test] Resources: movida a pasta Town/Retail/GeometryPreview (41 OBJ/MTL + 530 texturas, ~37 MB, sem nenhuma referência no código; só preview de geometria) para Validation/ResourcesCleanup/Before; o resto de Resources tem referências dinâmicas por nome (tiles_vNN, Lut, Traps…) e ficou como está; sem duplicatas do streaming nem .meta órfão (Claude,2026-12-02)
- [needs test] Oggs de música em StreamingAssets/Media (Music + Reimagined/Music, 65 arquivos) reencodados para 96 kbps libvorbis (eram 160-192 kbps; 51+110 MB → 21+70 MB incluindo os 6 mp3 intocados); duração conferida igual; originais em Validation/OggBitrate/Before. Audio/bgm e sfx (importados pelo Unity) não mexidos (Claude,2026-12-02)
- [needs test] PNGs de Media/Reimagined/Portraits (207) no pipeline DXT5: blobs em StreamingAssets/HdArt/Media/... (78 MB vs 93 MB de PNG), manifest hd_streamed.txt com 2023 entradas, Tools/build_streamed_media_art.py; TowerGameController.StreamedMedia.cs:StreamImage usa StreamedTextures quando a chave Media/<caminho> está no manifesto (sem LoadImage na thread principal, ~1/4 da memória de vídeo). Os PNGs ficaram em StreamingAssets porque a Galeria baixa o arquivo original; Classic/Book/Manual não convertidos (Claude,2026-12-02)
- [needs test] ServiceWorker: template de projeto Assets/WebGLTemplates/AzureDreamsPWA (index.html com macros, ServiceWorker.js novo, manifest, TemplateData) e webGLTemplate = PROJECT:AzureDreamsPWA em ProjectSettings e no perfil Web. Antes: lista fixa com .gz (quebrava o install com Brotli), cache-first eterno de tudo sem invalidação (nome fixo 'Bravini Games-Azure Dreams-0.6'), tentava gravar respostas Range (áudio). Agora: Build/*.data|wasm|framework fora do cache (IndexedDB do Unity já guarda), HdArt/Media imagens com cache-first + revalidação por ETag, casca rede-primeiro, caches de versão antiga apagados no activate. Versão do cache = bundleVersion do perfil Web (0.6, diferente do 0.7 do ProjectSettings): subir a versão a cada deploy (Claude,2026-12-02)
- [needs test] Pacotes removidos do manifest: localization, terrain-tools, timeline (+ referência Unity.Localization no AzureDreams.Runtime.asmdef); addressables/SBP saem como dependências; 2d.sprite mantido. Backup Validation/PackagesCleanup/Before. Compilar e abrir o Editor para regenerar packages-lock (Claude,2026-12-02)
- [needs test] Atlas HD reduzidos a 75% (Monsters/HD + máscaras, Town/Residents*; 213 PNG): cellSize 384→288 / 432→324, frameRects/pixelsPerUnit (monstros) e groundingPixels/pixelsPerUnitScale (moradores) escalados, pivôs recalculados; PNG em Validation/HdMove/Originals reduzidos, .dxt5z/.info/hd_streamed.txt regenerados (Hikewne com unsharp leve). Chappy.png sem JSON, ficou como estava. Backup completo em Validation/AtlasDownscale/Before (restaurar: copiar Originals+Json de volta e re-rodar Tools/build_streamed_hd_art.py) ; script Tools/downscale_hd_atlases.py. Verificar nitidez e pés no jogo (Claude,2026-12-02)
- [info] Texturas Classic já estão na resolução nativa (Tower/Retail tiles 1024², sheets de 128 px sem upscale detectado; só Reimagined/Tower/Retail tem 2048²): nada reduzido (Claude,2026-12-02)
- [needs test] Otimizacao (lote 'mais sugestoes' 1-6): (1) KohLocomotion.png: override WebGL RGBA32 -> DXT5 (so WebGL; conferir visual do Koh; as atlas Classic da torre ficam sem compressao de proposito). (3) ActorGroundShadow.FindSource: com corpo valido reescaneia a cada 90 frames (antes 20); fonte perdida ainda reescaneia na hora. (5) HUD de ouro da cidade cacheia '{gold}G' (HudGoldText). Sem mudanca: (2) light pools: loop/sort tem poucas luzes, ganho desprezivel; (4) WebGL: resto depende de rebuild; (6) audio: stereo de Audio/sfx e bgm NAO e dual-mono (canais divergem), forcar mono arriscaria cancelamento de fase; musica ja usa streamAudio. Backups Validation/OptPass5/Before. Nao compilado nem jogado (Claude,2026-12-02)

- [complete] Patty costas14..20,31..34 refeitas inteiras ImageGen sememendas;27poses escalas/pes normalizados;idlecostas17fixo. Blob/source/JSON atualizados soRedesigned;25outroscels intactos. Validation/PattyHeadRepair:36slices27ancorasPASS/compilePASS/GIFpreview. Nao reaplicar ferramentas antigas lift/stabilize;semPlay. (Codex,2026-12-02)
- [needs test] Config WebGL (auditoria skill optimize-web): Quality padrao de WebGL High->Low (QualitySettings.asset; Low ja tem vSync 0), perfil de build Web Gzip->Brotli (Assets/Settings/Build Profiles/Web.asset). Novo Assets/Editor/WebOptimizer.cs aplica 1x ao abrir o Editor (e em Tools > Apply Web Release Settings): IL2CPP Optimize Size, managed stripping High, Brotli. Exceptions/codeOptimization nao alterados. High stripping pode cortar campos de JsonUtility: testar build e, se faltar algo, link.xml. Brotli exige HTTPS + Content-Encoding br no host. Backups Validation/WebOpt/Before. Nao compilado, nao buildado (Claude,2026-12-02)

- [complete] Itens em andares randomretail restaurados antes de AddEquipment:BuildFromRetail criava inventario vazio. Regra spawn.c:uma sala8..15,demais rooms/2+0..3;RoomItems extras preservados. CompilePASS/400cenariosPASS(200 branchuma sala forçado);Validation/SingleRoomLoot. Tiposdeitem continuam fallbackexistente. SemPlay. (Codex,2026-12-02)

- [complete] Minimap: inimigos visiveis vermelhos, todos vivos apos Monster Loupe;Koh verde. Frustum+linha de visao semlupa, semmortos/inativos. CompilePASS,8checks isoladosPASS,Console0erros;Validation/MinimapEnemies. SemPlay. (Codex,2026-12-02)

- [complete] 49 overlays HD doHANDOFF validados noEditor foraPlay:49hashes nativos,196loadsciclosestilo,PPU/bounds cobertor eglow PASS;98capturasGPU inspecionadas emValidation/HandoffRemainingHD. Fractal atualpreservado;26PNG alternativas. (Codex,2026-12-02)

- [complete] Ran/Kiku/Miru HD:63cels refeitas, escala uniforme porvista e alinhamento;Ranidlefixo. Residentes com sombra suave decontato noanchor, vendedorcamisetas action_00 fixo. Criancas correm na mesma orbita com fase .8rad, terreno e colisao, fase retida ao bloquear. Editor:84frames/16trocas,18000ticks(30/60/240fps),GPU sombra eTshirtStall PASS;Console0erros. SemPlay;conferir volta completa na praca duranteproxima partida (nao validado contra todasvariantesdeconstrucao). Validation/TownAnimationFixes,ActorShadowFix;ArtExperiments/TownAnimationFixes. (Codex,2026-12-02)


- [needs test] Otimizacao grafica (3): alvo temporario do passe retro no caminho Built-in (OnRenderImage) agora ARGB32 em vez de source.format (que seria half-float em HDR). Sem efeito no URP atual: o buffer HDR do AzureDreams_URP ja e 32 bits (m_HDRColorBufferPrecision 0 = R11G11B10) e as sombras estao desligadas, entao nao ha ganho de banda para tirar no AzurePostProcessFeature. Backup Validation/OptPass4/Before. Nao compilado nem jogado (Claude,2026-12-02)
- [needs test] Otimizacao grafica (3o lote): (6) SpellLightFlash reutiliza luzes ociosas (pilha _idleSpellLights; SetActive em vez de criar/destruir GameObject) e se registra em _poolLights se tiver saido da lista. (4) materiais: Go Up spring (TrapEffects) usa 1 material compartilhado (antes 1 novo por gatilho, nunca destruido); nevoa/poeira da torre (TowerAmbience, criadas 1 vez) compartilham 1 material em vez de 2. Ja estavam em cache: piso retail, wall fade, home goods, entrance. Nao mexi em Construction/NativeMinigameArt (por secao, destruidos com a cena; MinigameTextureBinding rebinda por path). Backup Validation/OptPass3/Before. Nao compilado nem jogado (Claude,2026-12-02)
- [needs test] Otimizacao grafica (2o lote): (8) SpellLightFlash registra a luz direto em _poolLights (sem FindObjectsByType por feitico); WebGL/mobile: brazier 24/8 particulas (era 40/12) e dust 30 (era 60). (11) warm-up de shaders varre os materiais em lotes de 120 por frame (sem pico no titulo). Nao feitos de proposito: (7) handlers do Update ja saem cedo por flag, sem ganho; (9) HUD ja cacheia strings e protege Repaint; (10) streaming mipmaps desligado pois sprites/billboards com shaders proprios ficariam borrados. Backup Validation/OptPass2/Before. Nao compilado nem jogado (Claude,2026-12-02)
- [needs test] Otimizacao grafica: (2) AO comeca desligado em WebGL/mobile (PostProcessingController.ApplyPrefabPreset + LowEndPlatform; desktop inalterado; ainda ligavel no menu Graficos; sem AO o depth so e pedido por fog/DoF/glow/agua). (5) ActorGroundShadow so reescreve transform/cor/sprite/flip/property block quando mudam (atores parados deixam de gerar escritas por frame). (1) Nao aplicavel: o projeto usa URP e AzurePostProcessFeature ja faz low-res antes dos efeitos e funde o retro; o OnRenderImage so e o caminho Built-in. Backup Validation/ShadowAoPerf/Before. Nao compilado nem jogado (Claude,2026-12-02)
- [complete] Chocar ovo na torre: o ovo agora e o proprio pivo (BeginEggWarming): altura = TowerGroundY(celula)+WorldItemHeight e depois a base do renderer e alinhada ao piso; antes usava player.y-0.53 (derivado do Koh) e o centro do ovo ficava no nivel do chao, afundando. Backup Validation/EggWarmHeight/Before. Nao compilado nem jogado (Claude,2026-12-02) VERIFICADO 2026-12-09 (Claude): KohWarmingGrounding e WarmingEggHD passaram.
- [needs test] Vasos da frente do restaurante removidos (Town.cs, cells vazio). Pool de itens perdidos na cidade: ao trocar de cena (ClearGenerated -> ResetInventoryCommands) os itens que ficaram no chao (_townDroppedItems + pilhas) vao para _townLostItemPool (max 80, descarta o mais antigo); cada vaso quebrado na cidade (arremessado na parede ou atropelado pela AuraBike) solta o proximo item no chao no ponto da quebra (PlaceInventoryItem; se a celula nao aceita, volta ao inicio da fila). Novo TowerGameController.TownItemPool.cs; hooks em TownPots.cs, AuraBikePots.cs, ItemCommands.cs. Pool so em memoria (nao vai para o save). So vasos reais: sobram os da loja geral e da ferraria. Backups Validation/TownItemPool/Before. Nao compilado nem jogado (Claude,2026-12-02)
- [needs test] Streaming de Town/Minigames (23), AuraBike (1), Restaurant (15), InteriorProps (4) e Residents raiz+Prologue (14): 57 blobs (70 MB de dxt5z; manifest 1816 entradas), PNGs/metas em Validation/HdMove/Originals|Metas. Quase todos tem contraparte Classic em Resources/Town/* (so BowlingBallBody e ArcadeVisitor sao HD-only e ja tratam null). StreamedTextures.IsArtRefreshPath (Residents/Minigames/AuraBike/Restaurant/InteriorProps) dispara AssetMode.ArtChanged apos download; assinam ArtChanged (em vez de Changed): TownObjectSpriteView (dishes, copo, props), ArcadeOriginalSpriteView (Takopoo/Soilclaw/pinos), AuraBikeSpriteView, ArcadeVisitorArtView, RetailTownResidentSpriteView; todos com guarda de idempotencia (mesmo atlas+JSON = nada). Os que ja ouviam StreamedTextures.Ready ficaram: MinigameTextureBinding (moedas, texturas de malhas), NativeSizedSpriteBinding (barra, Chappy), BowlingBallHdView. AssetMode.Load<TextAsset> devolve o JSON Classic enquanto o atlas do mesmo caminho (ou X/Sprites para X/Animations) nao chegou. Limites: KohSpriteView AuraBike Rider/banho e HomeBath nao mudam; HomeBathRoom.UseBank nao re-le a arte. Backups Validation/StreamMigration2/Before. Nao compilado nem jogado em Editor/WebGL (Claude,2026-12-02)
- [needs test] Streaming de Town/Residents/Retail (101 PNG, 154 MB -> 57 MB de dxt5z em StreamingAssets/HdArt, manifest 1759 entradas; PNGs/metas movidos para Validation/HdMove/Originals|Metas). Novo AssetMode.ArtChanged (estilo muda OU bloco de Town/Residents/ terminou de baixar, debounce 0.35s em StreamedTextures.Pump); RetailTownResidentSpriteView.ReloadResidentArt agora assina ArtChanged; AssetMode.Load<TextAsset> de Town/Residents/Retail/ devolve o JSON Classic enquanto o atlas HD nao chegou (par atlas+JSON coerente); textura streamed de Town/Residents/ leva so o nome do banco (HasHdResidentArt/_atlas.name). Em WebGL o morador nasce com a arte Classic e troca ao chegar. Limites: HomeBath/pool (HomeBathRoom.UseBank) nao re-le a arte (fica Classic se o atlas nao estava baixado). NAO migrados: Minigames, AuraBike, Restaurant, InteriorProps e Residents raiz/Prologue (~25 MB, arte HD sem contraparte Classic: consumidores lancam 'Missing original resident' ou ficam sem arte ate ter Ready). build_streamed_hd_art.py: FOLDERS ganhou Town/Residents/Retail e main() so roda como script. Scripts install_*/fix_resident_volume/sharpen_resident que liam o PNG em Resources agora devem ler Validation/HdMove/Originals e rodar build_streamed_hd_art.py --only ... Backups Validation/ResidentStreaming/Before. Nao compilado nem jogado (Claude,2026-12-02)
- [needs test] Borrado Hikewne/Vivian: mipMapBias -0.75 nos atlas streamed de Monsters/ (StreamedTextures.cs) e nos metas vivian/pool_vivian; Hikewne com unsharp mais forte (raio 2, 200%, Tools/sharpen_hd_texture.py). Arte de origem do Hikewne e suave (ampliada). Backups Validation/BlurFix/Before, MonsterBatch3/Before. Nao compilado (Claude,2026-12-02)
- [needs test] Otimizacao pos-sessao 12-01: WebGL DXT5 em Tower/Obstacles/Ice+Rock e Title/RetailEffects/Crystals (backups Validation/WebMemory/Before; revert: compress_webgl_textures.py --revert). Hikewne blob re-gerado (sharpen). KohLocomotion.png (2 MB, HD do Koh) NAO comprimido por qualidade. Blobs/manifest ja cobrem 1658 PNGs; Residents/Home/Minigames seguem [open]. (Claude,2026-12-02)
- [complete] HD monstros: idle parado (Death, Golem, Metal, Block), idle mais calmo (Beldo, Ifrit); pivô mais baixo +10px (Griffon, Maximum, Stealth, Tyrant, Volcano, Dragon, Arachne); Blume sobe 12px (loader aceita pivotY>=-0.5); Hikewne com unsharp no blob. Tools/single_hd_idle.py, sharpen_hd_texture.py, ground_hd_monsters.py --extra. Não compilado (Claude,2026-12-02) VERIFICADO 2026-12-09 (Claude): Validation/HdArtContract (51 folhas aceitas pelo carregador) e MonsterIdle passaram; calma visual não revista em partida.
- [needs test] Koh: arma/escudo na mão usam o mesmo material do corpo (KohSpriteView.SetHandSprite) para serem ocultados por objetos à frente; não compilado (Claude,2026-12-02)
- [needs test] Hipnose do Dreamin: removido o cue da bolinha arremessada (QueueSpellCue em QueueHypnosis); fica só o relógio balançando; o efeito de sono não mudou (Claude,2026-12-02)
- [complete] Beldo e Death HD: idle calmo (por direção só as 2-3 poses mais parecidas em ping-pong, 16-24 ticks cada; Tools/calm_hd_idle.py); originais em Validation/BeldoDeathIdle/Before (Claude,2026-12-02) VERIFICADO 2026-12-09 (Claude): HdArtContract e MonsterIdle passaram.
- [complete] Monstros HD flutuando: pivotY de todas as rects = linhas vazias sob os pés (mediana das poses idle)/altura, em Glacier, Battnel, Arachne, Ashra, Barong, Beldo, Block, Golem, Hikewne, Snowman, Mandara, Saber, Kid, Picket, Viper, Dreamin, Grineut, Killer, Kraken, Maximum, Nyuel, Volcano, Weadog, Unicorn, Manoeva, Metal, Ifrit, Naplass, Tyrant (Tools/ground_hd_monsters.py; voadores Baloon/Garuda/Griffon/Dragon/Univern/UBoat/Death/Clown/Frog/NyuelMounted ficaram de fora; originais em Validation/MonsterGround/Before) (Claude,2026-12-02) VERIFICADO 2026-12-09 (Claude): HdArtContract passou; pivôs revistos depois em 2026-12-08 (ground_monster_hd_pivots).
- [complete] Volcano: pedra mais frequente (1/6 por turno elegível em vez de 1/32; aware e distância 2 do original mantidos) e monstro selvagem só precisa de MP>0 como no original (antes exigia >=4 MP e podia nunca criar a pedra) — TowerGameController.SpeciesActions.cs (Claude,2026-12-02) SUPERADO: Volcano voltou a 1/32 (MonsterAiParity, 2026-12-05).
- [needs test] Dreamin HD: relógio de bolso hipnótico balançando da mão levantada durante a ação magic/hipnose (novo MonsterTurnSpriteView.DreaminWatch.cs, sprite procedural filho do renderer; o atlas HD não tem pose do relógio; posição da mão por direção estimada, tamanho/balanço a ajustar no Play; vale para qualquer cast do Dreamin) (Claude,2026-12-02)
- [needs test] U-Boat HD: hélice do rabo pintada (cruz de lâminas + cubo) nas vistas de costas, diagonal-costas e perfil (Tools/add_uboat_tail_propeller.py; máscara de variante limpa sob a hélice; aproximação procedural, não arte do imagegen); dxt5z UBoat e UBoat_VariantMask regravados no lugar; originais em Validation/UBoatTail/Before (Claude,2026-12-02)
- [complete] U-Boat HD: idle/walk com ciclos reordenados/reduzidos às poses mais parecidas e 14 ticks por pose, para menos morphing (Tools/calm_uboat_cycles.py, UBoat.json) (Claude,2026-12-02) VERIFICADO 2026-12-09 (Claude): HdArtContract passou.
- [needs test] U-Boat mergulhado: poça preta com periscópio girando na casa onde ele está (novo UBoatPuddleView.cs, filho da view; criado em Dive, removido em Surface/FamiliarInventory; primitivos, sem arte; precisa Unity gerar o .meta; checar altura/visibilidade e se Sprites/Default aparece em URP) (Claude,2026-12-02)
- [needs test] Elevador: cristal do familiar 1 sempre vermelho e do familiar 2 sempre azul (TowerGameController.Elevator.cs, AddElevatorFamiliar; magia de retorno continua pela genus) (Claude,2026-12-02)
- [needs test] Barry (bary, pool_bary): clipes walk e action_02-04/06-09 (cópias de caminhada) agora seguram o frame parado em todas as direções, sem marchar; se ele precisar andar numa cutscene, restaurar de Validation/BaryStill/Before (Claude,2026-12-02)
- [needs test] Gosh: cabeças estabilizadas por grupo de direção (Tools/stabilize_gosh_heads.py; piscadas 3/10 mantêm os olhos; frame 7 deixado original); só gosh.png, pool_gosh não tocado (Claude,2026-12-02)
- [needs test] Restaurante: tampos das mesas sem os quadrinhos (célula HD page_149_clut_28800 trocada por madeira lisa; dxt5z reconstruído no lugar, textura nativa/Classic intacta; cadeiras e frente vertical das mesas (surface 24) não tocadas; original em Validation/RestaurantTableTop/Before) (Claude,2026-12-02)
- [needs test] Barry (bary, pool_bary): idle agora segura 1 frame neutro por direção (antes alternava frames de passada, 'marchando'); morphing de cabeça corrigido em bary.png com a cabeça do idle (Tools/stabilize_bary_heads.py; costura leve visível no frame 14 de costas). Backup Validation/BaryFix. Não compilado nem jogado (Claude,2026-12-02)
- [needs test] Shiela (casa da vidente): posição Z 13.125→12.7 (0,4 tile para cima na tela, atrás do balcão) em SetupFortuneHouse; interpretação de 'para cima' = -Z, trocar para Y se era altura. Backup Validation/ShielaUp. Não compilado nem jogado (Claude,2026-12-02)
- [needs test] Patty no restaurante: (17,12)→(17,13), 1 tile para baixo (célula não verificada contra colisão; cenas da conta usam a posição atual dela como origem). Backup Validation/PattyRestaurantDown. Não compilado nem jogado (Claude,2026-12-02)
- [needs test] Vivian (vivian.png, pool_vivian.png): sombra leve refeita da arte original (0.2/0.15, keepmean) + nitidez suave (Tools/sharpen_resident.py, raio 1.2, 60%) contra o aspecto borrado. Backup Validation/VivianFix. Não compilado nem jogado (Claude,2026-12-02)
- [needs test] Mia de maiô (pool_mia.png): sombra leve refeita da arte original. Cherrl de maiô: movida 1 tile para a direita ((17,25)→(16,25), célula não verificada contra colisão da piscina) e morphing corrigido com a cabeça do idle em todos os frames (Tools/stabilize_pool_cherrl_heads.py), mantendo volume leve e formas suaves. Backups Validation/PoolMiaShadow, PoolCherrlMorph, PoolCherrlMove. Não compilado nem jogado (Claude,2026-12-02)
- [needs test] Patty de maiô (pool_paty.png): sombra refeita a partir da arte original com volume mínimo (0.15/0.1, keepmean). Backup Validation/PoolPattyShadow. Não compilado nem jogado (Claude,2026-12-02)
- [needs test] Cherrl de maiô (pool_cheril.png): sombra refeita a partir da arte original com volume mínimo (0.15/0.1, keepmean) e formas suavizadas (blur 1.6px, mistura 60%, Tools/soften_resident_shapes.py). Backup Validation/PoolCherrlSoft. Não compilado nem jogado (Claude,2026-12-02)
- [needs test] Patty HD: morphing corrigido também no idle (blink lateral 26/27 e costas 31/32 com a cabeça do idle; fórmula de escala do registro corrigida em Tools/stabilize_patty_side_back_heads.py). Cherrl: idle das variantes window/bed com menos movimento (cheril_window/cheril_bed.json: frames de maior oscilação trocados; o idle principal já era parado). Backups Validation/PattyFix, CherrlIdleCalm. Não compilado nem jogado (Claude,2026-12-02)
- [complete] Koh HD: corrida nas diagonais para cima (linhas 3/5, colunas 9-16) com o balanço vertical reduzido a 25% (Tools/calm_koh_run_bob.py, frames deslocados em até ~4px); respiração parada do Koh com amplitude 0.025→0.012 (KohSpriteView.cs). Backup Validation/KohRunBobBreath. Não compilado nem jogado (Claude,2026-12-02) SUPERADO: folha de locomoção do Koh substituída (Guided-v1 2026-12-01 / Stability-v1 2026-12-02).
- [needs test] Hush HD: animação ~40% mais lenta (ticksPerSecond 60→36). Silver HD: cabeça de frente (frames 0-6) e de costas (14-20) igualada à do idle por registro no pescoço (Tools/stabilize_silver_front_back_heads.py), volume refeito a partir da arte sem sombra. Backups Validation/HushSlow, SilverFrontBack. Não compilado nem jogado (Claude,2026-12-02)
- [needs test] Koppe de volta na cozinha (31,12). Patty HD: cabeça/cabelo de caminhada lateral e costas igualados ao idle (Tools/stabilize_patty_side_back_heads.py), sombra reduzida (volume leve 0.3/0.2, keepmean), animação ~40% mais lenta (ticksPerSecond 60→36). Selfi (selfy, selfy_equipped, pool_selfy): mesma sombra leve. Backups Validation/PattyFix, SelfiShadow, KoppeKitchen. Não compilado nem jogado (Claude,2026-12-02)
- [needs test] Escudo do Koh HD nas diagonais traseiras (cima-esquerda/direita): offset do facingRow 3 de 2 para 6 px nativos, centro do escudo mais perto do braço (Claude,2026-12-02)

- [complete] Auditoria/complemento objetos HD:12portas (Selfi melhorada, Fortune fornecida aplicada),14escudos/70views,Chappy176x224,carne inventario/chao,rochasVolcano/Glacier1024,gelo comvolume ebatentesentradaHD. Escudoaproximadoantebraco efrente nasposesdireita/baixo/diagonalbaixo-direita. Arte/prompts/auditoria:ArtExperiments/ObjectHDCompletion/Guided-v1/README.md. EditorPASS280shields48doors4Chappy,3808poses/order,48GPUKoh,4GPUrochas,spawnsreaisChappy/Glacier; Classic/fontesinalterados,semPlay/save. Compile0erros/1CS0219preexistente. (Codex,2026-12-02)
- [needs test] Profundidade nos monstros/familiares HD (só Reimagined): volume em tempo real no shader ActorSpriteDepth (_HdVolume por renderer, ligado em ActorSpriteDepth.cs para MonsterTurnSpriteView e KewneSpriteView; só vale com _HdSprite=1) — campo de altura pelo alfa em 8 amostras (raios 5 e 14 texels), luz de cima simétrica + escurecimento suave na borda, faixa 0.80–1.12. Não altera os atlas .dxt5z/máscaras de variante. Shader não compilado aqui; custo = 8 amostras extra por pixel HD. Ajustar os raios/forças em AzHdVolume se a borda ficar suja. Backup em Validation/MonsterDepthVolume/Before. (Claude,2026-12-02)
- [needs test] Retratos da Cherrl: as variantes 4 (agulha, usada na cena da janela) e 5 (outro objeto) não têm versão HD em Media/Reimagined/Portraits/Dialogue (só 0,1,2,3,6,7,8), então apareciam em pixel art PSX. Enquanto não houver arte, AssetMode.ResolveHeroinePortraitOverlay usa o HD da variante 3 (mesma pose) — perde a agulha/o objeto. Arte HD real de 4 e 5 ainda é preciso desenhar. Backup em Validation/CherrlPortrait/Before; comparação em Validation/CherrlPortrait/overview.png. (Claude,2026-12-02)
- [needs test] Armadilhas Go Up / Go Down: Koh agora é arremessado em linha reta para cima, acelerando forte (70·t², ~0,55 s), ou cai através do chão (-22·t², ~0,75 s), junto com o fade já existente; câmera fica no chão (_trapKohLift subtraído em UpdateCameraFollow) e a posição de Koh é restaurada antes de trocar de andar. Sprite/sombra/familiar não foram ajustados: o familiar não acompanha, e a queda depende do chão ocultar o sprite — conferir. Backup em Validation/TrapUpDownMotion/Before. (Claude,2026-12-02)
- [needs test] Água da piscina restaurada (Interior_0d_pool_quest_done, só Reimagined): usa o modo da fonte com _Crystal=0.6 — refração limpa com ondulação, brilhos e anéis de respingo sobre 50% do azul da piscina; sem fluxo radial (TownWater.shader: radial só para _Crystal 0.9–1.5; AzureWater.hlsl: poolBase; TownInteriorScene.cs seta o valor). Shader nunca compilado aqui — conferir erro de compilação e se a piscina não ficou transparente demais; ajustar o lerp 0.5 em AzureWater.hlsl. Backup em Validation/PoolWaterRipple/Before. (Claude,2026-12-02)
- [needs test] Evento da fonte (Ghosh/Nico): Ghosh agora nasce embaixo, para 1.3 tiles abaixo da Nico (mesmo x, +Z) e fala com ela por baixo; ao sair ele e a Nico descem em linha reta (sem contornar pela esquerda, que ignorava os colliders). Removido NicoGhoshFountainPath; evita Koh como antes. Backup em Validation/NicoGhoshBelow/Before. Não verificado se há colliders no caminho x≈54 a z+8. (Claude,2026-12-02)
- [needs test] Fur na piscina (pool_fur): célula (30,22) -> (32,22) (2 tiles para a esquerda, +X); idle/action_05 do pool_far.json seguram um frame neutro por direção (7/2/7/12) em vez de ciclar — sem balanço. Backup em Validation/PoolFur/Before. Não verifiquei se (32,22) é água/livre no jogo. (Claude,2026-12-02)
- [needs test] Crianças HD: sombra reduzida (força 0.5, borda 0.35, faixa 0.82–1.10 e brilho médio de cada frame mantido igual ao original — opção keepmean; antes 1.1/0.9/0.70–1.18) — refeito do original com fix_resident_volume.py (novos args opcionais); atlas da versão anterior em Validation/ChildrenVolumeLight/Before. (Claude,2026-12-02)
- [complete] Koh HD: diagonais igualadas ao tamanho dos cardinais — alturas em pé: frente 119 / diag-frente 123 / lado 130 / diag-costas 123 / costas 128; linhas 1 e 7 (diag-frente) x0.967, linhas 3 e 5 (diag-costas) x1.04 escalando em torno do pivô dos pés (Tools/scale_koh_diagonals.py, KohLocomotion.png; JSON igual). Antes em Validation/KohDiagScale/Before. (Claude,2026-12-02) SUPERADO: folha de locomoção do Koh substituída (Guided-v1 / Stability-v1).
- [needs test] Bar: colliders conferidos contra a malha capturada (mapa em Validation/CherrlTable/bar_map.png): balcão estava deslocado 2 tiles (x15–24 -> malha x13–22; agora 13.1–21.9 x 11.45–12.05, ainda pulável), estante do fundo 19–22, banco da direita 25–26 x 14–17 (antes 23–26 x 13–16.5, sobrava área vazia) e dois caixotes de 1,5 m em z18–19 (x15–16 e x19–20) que não tinham collider agora têm. Mesas seguem pelo grid de alturas. Backup em Validation/BarColliderMesh/Before. (Claude,2026-12-02)
- [needs test] Crianças HD (miru, kiku, otouto, kimotouto + pool_*; 8 atlas): mesma correção de sombra simétrica das mulheres (Tools/fix_resident_volume.py, refeito a partir de Validation/ResidentVolume/Before; atlas anteriores em Validation/ChildrenVolumeFix/Before). Velhos/caçadores seguem com volume antigo. (Claude,2026-12-02)
- [complete] Koh HD (Tower/KohLocomotion.png, 17x8): estabilização anti-morphing com Tools/stabilize_koh_hd.py — por direção/grupo de marcha: centro da cabeça alinhado à mediana, tamanho da cabeça corrigido pela metade (±4%), cor média puxada para a mediana (±10%); altura/pés intactos, JSON igual. Equipamento usa coordenadas próprias — conferir se não desalinhou. Antes em Validation/KohHdMorph/Before. (Claude,2026-12-02) SUPERADO: folha de locomoção do Koh substituída (Guided-v1 / Stability-v1).
- [needs test] Casa da Cherrl: bloqueio invisível ao lado da mesa removido — o collider da mesa começava em x13 mas a malha da mesa é x15–17.5 (z13–15.5); agora mesa = 15.1–17.4 x 13.1–15.4 e armário/lâmpada = 14.1–15.9 x 11.1–12.0 (ajustados pela geometria capturada; substitui a linha anterior dos colliders da Cherrl). Mapa em Validation/CherrlTable/cherrl_map.png (desenhado antes do ajuste). (Claude,2026-12-02)
- [needs test] Mulheres HD genéricas (28 atlas: paty, vivian, cheril+bed/window/recovery, mia, selfy, selfy_equipped, nerdia, okami, obasan, obasan2, ran, narder, baba, odori1-4, romi, pool_*): volume refeito a partir do original com Tools/fix_resident_volume.py — sombra agora simétrica (antes a luz só vinha da esquerda e o lado escuro aparecia espelhado) e cor média de cada frame puxada para a mediana do grupo de direção (±12%) contra o 'morfar de cor'. Atlas antes do fix em Validation/WomenVolumeFix/Before. Crianças/velhos/caçadores continuam com o volume antigo. (Claude,2026-12-02)
- [needs test] Velhos (silver, gigi, hal, pool_gigi): idle/action_05 de lado (direções 0 e 2) agora seguram um único frame neutro (9; pool_gigi 7) em vez de ciclar poses de passo ('marchando'); frente/costas intactas; yoda não alterado (já usa 1 frame base). Backup dos JSON em Validation/ElderIdle/Before. (Claude,2026-12-02)
- [needs test] Barraquinha de camisetas (center_pop): agora gira para baixo (+Z) em vez de olhar para a praça; o vendedor acompanha a rotação; backup em Validation/TshirtStallFacing/Before. (Claude,2026-12-02)
- [needs test] Casa da Cherrl: colliders da mesa (13-17.5 x 13-15.5 -> 13.7-16.8 x 13.4-15.0) e do móvel/lâmpada de fundo (14-16.5 x 11-12.5 -> 14.6-15.9 x 11.2-12.1) reduzidos; backup em Validation/CherrlTable/Before. (Claude,2026-12-02)
- [needs test] Andar 2: passos rápidos/encadeados (QuietStep) liberados fora do evento do visitante (antes `_floor != 2` desligava tudo e cada passo tinha delay); só ficam normais perto das células de gatilho ou durante o evento (FloorTwoEventBlocksQuickStep em Movement.cs; backup em Validation/FloorTwoSteps/Before). (Claude,2026-12-02)
- [needs test] Weedy (wedy.json): pixelsPerUnitScale 6 -> 6.9 (~13% menor); backup em Validation/WeedySize/Before. (Claude,2026-12-02)
- [needs test] Silver (casa): movido 1 tile para a esquerda (cell 16,12 -> 17,12) para sair de cima da caixa; backup em Validation/SilverPlace/Before. (Claude,2026-12-02)
- [needs test] Silver (town): frames do atlas silver.png realinhados por grupo de direção (centro da cabeça/tronco, linha dos pés e escala da cabeça) com Tools/align_resident_frames.py, para parar de saltar de lado; backup em Validation/SilverAlign/Before. Morphing de arte entre poses não é corrigível por código. (Claude,2026-12-02)
- [needs test] Nyuels flutuando (casa do Silver / expositores): o atlas retail NyuelIndexed tem 6–8 px de linhas vazias sob os cascos e o GroundedIdlePivot limitava a busca ao pivô 0, então flutuavam ~0,2 un. (escala 2x/64 ppu). Para Nyuel (espécie 14, layout retail) a busca agora vai até size/4 e o pivô desce até o primeiro pixel opaco. Outras espécies inalteradas. Causa inferida pelo atlas, não vista no jogo — não compilado/testado (Claude,2026-12-02)
- [needs test] Volume (mesmo sombreamento dos caçadores, Tools/add_sprite_volume.py) em 41 atlas HD Reimagined de residentes: mulheres (paty, vivian, cheril+bed/window/recovery, mia, selfy, selfy_equipped, nerdia, okami, obasan, obasan2, ran, narder, baba, odori1-4, romi + pool_cheril/mia/paty/selfy/vivian/obasan/baba), crianças (miru, kiku, otouto, kimotouto + pool_*) e velhos (gigi, pool_gigi, silver, yoda, hal). Seleção por identidade presumida (sem checar sprite a sprite); originais em Validation/ResidentVolume/Before; preview de 5 — não visto no jogo (Claude,2026-12-02)
- [needs test] Aura bike (Reimagined): volume nos 32 frames de Bike.png (Tools/add_sprite_volume.py, original em Validation/AuraBikeVolume/Before), sombra suave elíptica sob o corpo (3º contato em AuraBikeGroundContact, entre os dois pneus), rodas 2,2x mais rápidas em movimento (AuraBikeSpriteView). Classic não alterado; sombra/escala só estimadas — não compilado/testado (Claude,2026-12-02)
- [needs test] Bar: collider do balcão (15,11.3–24,12) só bloqueia com pés abaixo de 1,0 (_townLowColliders em Movement.cs) — Koh salta por cima; Okami +0,8 em Z como o Barten; mesas do bar: os 4 blobs coloridos (Pots/small_*) trocados pelo copo Glass do restaurante (TownObjectSpriteView, mesmos pontos em DecorPots.cs) — não compilado/testado (Claude,2026-12-02)

- [complete] Retratos HD da tela de stats:144imagegen (132monstros/generos+12Koh), atlasKoh5x2 e2aliasesfrog, apenas Redesigned. Catalogo resolveHD pornome/cache/fallback; Koh conservaUV/expressoes. Classic144hashes intactos. Validation/StatusPortraitsHD/Validate.cs PASS564consultas4estilos144imports10crops; GPU144+10alpha inspecionado em imported-gpu-on-panel.png. Compile0erros,1CS0219preexistente Floor.cs; semPlay/save/buildWebGL. Arte/prompts/preview:ArtExperiments/StatusPortraitsHD/Guided-v1/README.md. (Codex,2026-12-02)
- [needs test] Volume nos sprites HD dos caçadores (hunter1–5 e pool_hunter1, só Reimagined): sombreamento por célula (altura = alfa borrado, luz cima-esquerda, base mais escura) via Tools/add_sprite_volume.py; só RGB muda (alfa/layout/JSON iguais). Originais em Validation/HunterVolume/Before; preview só do hunter1 — não visto no jogo (Claude,2026-12-02)
- [needs test] Pré-carregamento do Beldo: ao subir o elevador do andar 30 (→31) e 39 (→40), BeldoPrewarm carrega prefab, Boss atlas/JSON, vozes 1–6 e cenas 00–17 (e Symbol, shader FusionGlow e som 818 no andar 40), 1 por frame, com referências guardadas. Hook em BeginElevatorAscent; não cobre subida por terremoto/gatilho sem passar por ele — não compilado/testado (Claude,2026-12-02)
- [needs test] Andar 2, movimento: AnimateSecondTowerElevator (todo LateUpdate) lia PlayerPrefs com concatenação de string a cada frame (SecondTowerElevatorUnsealed) — agora em cache de 0,5 s; escritas de sprite/cor/escala do orbe selado só quando mudam. Suspeita, sem Profiler — não compilado/testado (Claude,2026-12-02)

- [complete] Arvore da referencia HD: duas texturas imagegen (TreeLeaves/TreeBark), copa volumetrica mais cheia/afunilada e projecao triplanar sem folhas esticadas, apenas Redesigned. Classic/arbustos/posicoes/colisoes preservados. Validation/TownTreeHD/Validate.cs PASS:10 batches copa+10 tronco+20 arbustos,2GPU; tree-gpu-v2.png inspecionado. Compile sem erros, warning preexistente CS0219 Floor.cs:255. Sem Play/saves/WebGLbuild. Fontes/prompts:ArtExperiments/TownTreeHD/Guided-v1. (Codex,2026-12-02)
- [needs test] Andar 2: atlas/JSON HD do Ghosh e da Selfi pré-carregados no andar 1 (PrewarmFloorTwoVisitorArt em FramePacing.cs) para evitar a travadinha ao gerar o andar; causa é hipótese, sem Profiler — não compilado/testado (Claude,2026-12-02)
- [needs test] Trava ao abrir Continuar no título: ícones HD de save (UI/SaveIcons) agora pré-carregados 1 por frame ao mostrar o título (PreloadSaveSlotIcons); causa é hipótese, não medida com Profiler — não compilado/testado (Claude,2026-12-02)
- [needs test] Spawn de monstros alinhado ao original: 4–8 iniciais por andar, reforço a cada 32–63 turnos em tile >32 (Manhattan) do Koh, teto de 32 monstros (Floor.cs) — não compilado/testado (Claude,2026-12-02)

- [complete] Kewne HD reduzido:12poses imagegen3vistas4fases em ArtExperiments/KewneHDBase/ExperimentalReduced-v1; atlas2048x1536, GIF e conformance12/12IoU>=.80(min.828mean.923). Apenas teste separado, versao instalada intacta; folha completa continua pendencia distinta. (Codex,2026-12-02)
- [complete] Gato/passaro HD:13poses imagegen8x instaladas soRedesigned; recortes/PPU dinamicos em TownCatAndBirds/TownTreeBirds, refresh preserva frames/estado. Validation/TownCatBirdHD/result.json PASS13+8crops,3swaps12selections; gpu-comparison.png. SemPlay/save. (Codex,2026-12-02)
- [complete] Armas Koh HD:391canons imagegen/1005posicoes em30atlases4x instalados soRedesigned; KohSpriteView.EquipmentHD, offsets/behind/Classic intocados. Validate PASS105static+900motion+105Classic+55shields; equipped-48-gpu-final.png. Tools/pack_koh_weapons_hd.py; fontes/prompts em ArtExperiments/KohWeaponsHD/Guided-v1. (Codex,2026-12-02)
- [complete] Objetos HD adicionais:30vasos/estilhacos,3banhos(62crops),4ginasiotextures eportaferro instalados soRedesigned; Fortuneprops6materiais jaHDauditados. Portao madeira confirmado porprint no sul(62..65,119),page10clut30723 UV[160,192,224,256], novo blob+2bindingsCatalog, atlasrestanteintacto. Validation/TownExtraObjectsHD PASS24potcases/96swaps,6baths,6gym,2doors,16gateTriangles; bath-comparison.png/wooden-gate-gpu-final.png. (Codex,2026-12-02)

- [needs test] Menus de loja: botões Anterior/Próxima trocados por setas animadas (ShopArrowButton em ShopText.cs; Barry, Temper, loja de monstros, infusão, loja geral, carpinteiro) — não compilado/testado (Claude,2026-12-02)
- [needs test] Nico (fonte) mais 1 tile à direita: (55,72)→(54,72); parada do Ghosh (57,72)→(56,72); corredor x=59 ao lado da fonte mantido — não compilado/testado (Claude,2026-12-02)
- [needs test] Chero (fonte) (58,72)→(59,72), 1 tile à esquerda da tela (+X) — não compilado/testado (Claude,2026-12-02)
- [needs test] Fonte da Nico: Nico (58,72)→(55,72) (3 tiles à direita da tela, -X); parada do Ghosh (60,72)→(57,72), mesma distância dela; Chero não mexido — não compilado/testado (Claude,2026-12-02)
- [needs test] Evento da fonte da Nico: Ghosh agora entra e sai por baixo da tela (+Z, 8 tiles do ponto de parada) em vez de pela esquerda (+X); rota com fonte construída contorna pelo x=59 — não compilado/testado (Claude,2026-12-02)
- [needs test] Bar: collider do balcão afinado de z11–12,5 para z11,3–12 (InteriorColliders.cs); interpretação de "muito alto" = muito profundo na tela — não compilado/testado (Claude,2026-12-02)
- [needs test] Fur (loja geral) +0,4 em Z, mais perto do balcão (Interiors.cs) — não compilado/testado (Claude,2026-12-02)
- [needs test] Barry (ferreiro) e Master (loja de monstros) +0,4 em Z, mais perto do balcão (mesmo ajuste do Tonka, Interiors.cs) — não compilado/testado (Claude,2026-12-02)
- [needs test] Carpinteiro: Tonka +0,4 em Z, mais perto do balcão (Interiors.cs) — não compilado/testado (Claude,2026-12-02)
- [needs test] Bar: caçador do tablado azul (bar_hunter_3) agora em (19,16), ao lado da mesa, fora do tablado (x15-19,z13-16); Barten +0,8 em Z (ignora checagem de colisão para ficar junto ao balcão). Restaurante: vasos de (82,82)/(86,82) para (82,84)/(86,84) (z82 é o muro, altura 1). Koppe (31,12)→(31,13) — não compilado/testado (Claude,2026-12-02)
- [needs test] Bar: removidos os 2 colliders centrais que bloqueavam a passagem (InteriorColliderRooms Interior_20_bar); Okami e Barten +0,4 em Z (mais perto do balcão, Interiors.cs); caçador do tablado azul (bar_hunter_3) movido de (23,13) para (20,15) no catálogo — não compilado/testado, posição do caçador é palpite (Claude,2026-12-02)
- [needs test] Menus de loja (Barry/Wreath/Hush, Temper, loja de monstros + infusao, loja geral, carpinteiro, barraca de bolinhos): titulo agora cabe (ShopTitle, largura 432, negrito 15 reduzindo so se precisar); botoes em fonte 16 sem padding vertical (a fonte 13 da correcao anterior e o padding do skin deixavam o texto pequeno); botao Voltar virou icone animado de porta abrindo (ShopBackButton, desenhado por codigo, com a tecla de cancelar em [..] ao lado) em todos esses menus, inclusive nas confirmacoes. TowerGameController.ShopText.cs. Voltar do hospital (Hush) e dialogos de ovo seguem como estavam. Backup Validation/ShopMenusV2/Before. Nao compilado nem jogado; tamanhos de fonte sao estimativa (nao vi em tela). (Claude,2026-12-02)
- [needs test] Os dois vasos Gold/Green do chao da cidade sairam de perto do templo (62,42 e 68,42) e foram para os lados da porta do restaurante (82,82 e 86,82; porta em 84,80 virada para +z), em TowerGameController.Town.cs. Posicao escolhida pela porta (Doors/placements.json), sem ver o terreno em tela: se algum vaso ficar na calcada errada, ajustar so as duas celulas. Backup Validation/PotsToRestaurant/Before. Nao compilado nem jogado. (Claude,2026-12-02)
- [needs test] Casa nivel 1 do Koh: collider extra na parede encostada na cama (InteriorExtraSolids Interior_01_koh_house_1 = Rect x22-25, z9.5-14.5 em coordenadas espelhadas). O chao dos interiores so testa o centro de Koh contra a malha capturada, entao ele entrava na parede ao lado da cama; o retangulo usa o raio de 0.30 como os outros. Deduzido da malha (cama 0.5 em raw x10-11,z10-13; parede 3.0 em raw x7-9), nao vi em tela: se a parede era outra (ex.: a do fundo, z<10), me diga qual. Backup Validation/KohHouse1BedWall/Before. Nao compilado nem jogado. (Claude,2026-12-02)

- [complete] Koh HD caminhada/corrida estabilizadas soRedesigned:80poses refeitas imagegen,128cels movimento com8fases distintas/ciclo;8idles/native/metas/JSON preservados. HairanchorX/Y<=1.5/1.02px(antes5.5/17.81),apoio comum por ciclo. ArtExperiments/KohHDBase/Stability-v1 e Tools/stabilize_koh_gait_hd.py. OfflinePASS,Editor544selecoes4swaps8equipamentos/48GPUviews,compileConsole0;semPlay/saves. Documentacao atualizada. (Codex,2026-12-02)
- [complete] Pular a conversa com a Kewne (segurar cancelar): a porta de metal do andar 1 agora fica fechada atras de Koh (EnterTower, ramo _kewneSkipTransition: SetOpen(0f) em vez de 1f, e a referencia _innerTowerDoor e descartada para nao bloquear movimento, igual ao fim da animacao normal de entrada). Backup Validation/KewneSkipDoor/Before. Nao compilado nem jogado. (Claude,2026-12-02) VERIFICADO 2026-12-09 (Claude): Validation/TowerArrival passou (pular conversa + entrada andando).
- [needs test] Despertar da Nico antes da quest dela completa (NicoMorningWake/WakeUp): Koh agora fica deitado ate o soco ("Pow!") acontecer; antes levantava sozinho apos 0,85 s, ainda no "Get up!". Novos flags _nicoPowHoldKoh/_nicoPunchLanded; PlayWakeUp espera o soco (limite de seguranca 60 s) e a chegada da Nico nao espera mais Koh levantar nesse evento. Outros visitantes de manha nao mudaram. Backup Validation/NicoMorningPunchFirst/Before. Nao compilado nem jogado. (Claude,2026-12-02)
- [complete] Subir pelo elevador/chegar em andar: o familiar agora aparece direto ao lado de Koh, sem a animacao de sair da bag (SpawnFamiliar(showSummoningEffect:false) em Floor.cs e TowerGameController.cs). Tirar o familiar da bag manualmente (FamiliarInventory.cs, pullFromBag) e chocar ovo continuam com animacao. O familiar azul ja entrava sem animacao. Backup Validation/ElevatorNoBagAnim/Before. Nao compilado nem jogado. (Claude,2026-12-02) VERIFICADO 2026-12-09 (Claude): Validation/TowerArrival passou.
- [needs test] Menus de vendedores (Barry/ferraria, Wreath, Hush, Temper, loja de monstros, loja geral) cortando texto: novo TowerGameController.ShopText.cs (ShopDialogue/ShopLabel quebram linha e reduzem a fonte ate caber na altura; ShopButton reduz ate caber na largura, ate 8 px). Caixa de dialogo do Barry subiu para y128 h82 (antes y139 h70, texto longo de compra era cortado); na loja de monstros a caixa agora e h80 nas paginas com opcoes (antes h102 invadia os botoes em y212) e h112 nas de confirmacao. Backup Validation/ShopTextFit/Before. Nao compilado nem jogado; nao vi o corte em tela, entao a causa foi inferida do codigo. (Claude,2026-12-02)
- [needs test] Cajado de fogo (Fire Staff, varinha id 10) removido: saiu do estoque do Barry (BarryStock) e do catalogo inventory_text.json (item guardado em save antigo aparece como "Item desconhecido"). Nenhuma tabela de spawn o continha. Constante FireStaffSubtype mantida (ItemEffects). Backup Validation/RemoveFireStaff/Before. Nao compilado nem jogado. (Claude,2026-12-02)
- [needs test] Dark Shield: descricao agora termina com "DEF 6." (EN/PT, inventory_text.json, mesmo padrao dos outros escudos). O spawn ja nascia sempre amaldicoado (CreateTowerEquipment forca CursedEquipmentFlag para o Dark Shield, independente do sorteio de modificador); nenhuma mudanca de codigo. Backup Validation/DarkShieldDesc/Before. Nao compilado nem jogado. (Claude,2026-12-02)
- [needs test] Idle da Wreath (banco rees, rees.json): troca o ciclo de 4 quadros por um quadro neutro unico por direcao (mesmo tratamento da Cherrl); a caminhada nao muda. Backup Validation/WreathIdle/Before. Se quiser um leve respirar em vez de parada total, e so restaurar e alongar os ticks. Nao compilado nem jogado. (Claude,2026-12-02)
- [needs test] Terraform ajustado: sobe o tile de Koh (um nivel) quando o inimigo esta no mesmo nivel ou acima; se Koh ja esta acima do inimigo, nao tem efeito (TryTerraform). Nao compilado nem jogado. (Claude,2026-12-02)
- [needs test] Koh correndo: arma e escudo ficam ocultos enquanto corre (KohSpriteView.PresentEquipment, walking&&running). Pulo da corrida HD: quadros de corrida (colunas 9-16) de KohLocomotion.png tinham o pe subindo ate 21 px do chao; Tools/normalize_koh_run_hop.py desce cada quadro para o mesmo chao da caminhada (linha 158). Backup Validation/KohRunNoHop/Before (png + cs). A caminhada (colunas 1-8) ja tinha o pe no mesmo ponto; se ainda pular ao andar devagar, o suspeito passa a ser a propria arte. Nao compilado nem jogado. (Claude,2026-12-02)
- [needs test] Equipment Set (novo, TowerGameController.EquipmentSets.cs): 14 pares espada/varinha + escudo dao bonus a Koh (nome na tela de stats, abaixo do EXP). Ganchos: WithItemCombatEffects (Iron Fist +5% crit, Kung Fu +10% esquiva, Terraform sobe o tile de Koh antes do dano se o alvo esta no mesmo nivel ou abaixo, Hero's Resolve 10% x2, Mana Sap 10% +1 MP aos familiares, Meek Wrath 30% veneno, Witcher 20% cegueira, Steel Resolve 10% dano fisico=1, Divine Protection -10%), SpellOrImpactDamage (Divine Protection), QueueKrakenShock (Burning Skin, regra do Kraken, so contato), Status() (Penicilin imune a veneno), TickTowerVitals (Lifeline +3), ResolveTowerTurnEffects (Risk Management ouro = andar; Corruption passa o dano para familiares ativos, dividido entre dois). Limites: Corruption ainda mostra o numero de dano em Koh; Divine Protection nao cobre armadilhas/veneno; Terraform e permanente. Backup Validation/EquipmentSets/Before. Nao compilado nem jogado. (Claude,2026-12-02)
- [needs test] Koh trepidando ao andar na torre: ActorLocomotionView aplicava bob vertical (0.05) + roll (+-3 graus) por tile (sin(progress)) em cima do ciclo proprio do KohSpriteView; agora e pulado quando o ator tem KohSpriteView (exceto corrida procedural). Backup Validation/KohTowerJitter/Before. Se ainda tremer, o proximo suspeito e a taxa do clock de andar (walkRate 8) vs passo de 0.16s. Nao compilado nem jogado. (Claude,2026-12-02)
- [needs test] Gold Shield e Demon Hunter Shield agora nascem no chao da torre: entraram em ProceduralShields (TowerItemTrapManager), mesmo sorteio uniforme dos outros 11 escudos (5% de chance por item de ser escudo, 1/13 cada) e mesma regra de maldicao/modificador. Dark Shield segue so no sorteio raro 1/5000. Backup Validation/ShieldFloorSpawn/Before. Nao compilado nem jogado. (Claude,2026-12-02)
- [needs test] Demon Hunter Shield (shield id 14, catalogo): DEF 3, recebe 30% menos dano magico (ApplyDemonHunterShield no caminho de dano de magia/impacto, arredonda, minimo 1; nao afeta ataque fisico), venda Barry 2000 G (BarryShieldValues[14]). Arte equipada Resources/Tower/KohDemonHunterShield.png (linha do Scorch Shield em azul; Tools/build_demon_hunter_shield_art.py), atlas customizado no KohSpriteView (indice 2). Nao spawna nem e vendido em loja ate o dono definir. Backup Validation/DemonHunterShield/Before. Nao compilado nem jogado. (Claude,2026-12-02)
- [needs test] Gold Shield (shield id 13, catalogo): DEF 1, venda Barry 1000 G (BarryShieldValues[13], mesma formula dos outros: +modificador, +1000 se amaldicoado), nunca enferruja (so enferruja com DEF>1). Arte equipada Resources/Tower/KohGoldShield.png (linha do Copper Shield em dourado; Tools/build_gold_shield_art.py). KohSpriteView agora tem atlas proprios generalizados (CustomShieldAtlases: Dark=12, Gold=13). NAO spawna no chao nem em loja: so via debug/inventario ate o dono definir a origem. Backup Validation/GoldShield/Before. Nao compilado nem jogado; novo .png.meta com GUID novo. (Claude,2026-12-02)
- [needs test] Dark Shield (shield id 12, catalogo inventory_text.json): DEF 6, sempre amaldicoado (CreateTowerEquipment), +10% dano recebido (ApplyDarkShieldPenalty, fisico e magico, arredonda), venda Barry 50000 amaldicoado/10000 nao (BarryResalePrice), descricao "You feel dark forces emanating from it.", drop raro 1/5000 (RollRareFloorItem caso 5, com halo no chao), nao entra no sorteio de monstros. Arte equipada: Resources/Tower/KohDarkShield.png (linha do Diamond Shield em tons violeta escuros; Tools/build_dark_shield_art.py) lida em KohSpriteView.DarkShieldFrame; icone de inventario/chao continua o generico "shield". Backup Validation/DarkShield/Before. Nao compilado nem jogado; novo .png.meta copiado do KohEquipment (GUID novo). (Claude,2026-12-02)
- [needs test] Prologo Wake: Koh agora fica deitado depois do golpe da Nico ("Paf!") e so pula da cama quando entra o ultimo "Isso!" do Weedy, logo apos a fala "Levante e va cumprimenta-lo" da Nico (WakeFromPrologueBed(animate, continueWakeDialogue, resumeLine); Nico recua e volta ao lugar apos o golpe). Backup Validation/PrologueRiseAfterGetUp/Before. Nao compilado nem jogado. (Claude,2026-12-02)
- [complete] Guy HD andar de lado: frames individuais ainda fora do tamanho (ex. frame 25 ~201px, 29 ~169px). normalize_guy_hd.py agora limita cada frame de andar a 184+-4px alem do fator por direcao (refeito a partir do backup original; alturas andar 180-188, idle 184). Nao jogado. (Claude,2026-12-02)
- [needs test] Camera da torre suavizada: foco agora usa Vector3.SmoothDamp (0.11s andando, 0.075s correndo; TowerCameraSmoothTime/RunSmoothTime em TowerGameController.Camera.cs) em vez do Lerp exponencial (16/24 por s); cidade/interiores inalterados. Atraso estavel ~0.7u andando/~1.3u correndo; ajustar constantes se necessario. Backup Validation/TowerCameraSmooth/Before. Nao compilado nem jogado. (Claude,2026-12-02)
- [needs test] Torre: andar do Koh engasgava. Hipotese: entre dois tiles encadeados ActorLocomotionView.IsMoving cai por 1-2 frames e KohSpriteView desenhava a pose parada (pose 0) a cada tile. KohSpriteView agora segura "andando"/"correndo" por 0.07s (so na torre; LocomotionMoving/LocomotionRunning) para o ciclo continuar ate parar de verdade. Backup Validation/TowerWalkStutter/Before. Nao compilado nem jogado; se ainda engasgar, medir taxa do clock (walkRate) vs _turnDuration 0.16/0.104/0.056s. (Claude,2026-12-02)
- [complete] Cherrl HD idle (cheril.json): ciclo de 4 frames variava ate 18px de altura; idle e action_05 agora seguram 1 frame por direcao. Variantes window/bed/recovery (movimento <=8px) nao alteradas. Backup Validation/CherrlIdle/Before. Nao jogado; install_family_hd.py reverteria. (Claude,2026-12-02)
- [complete] Guy HD (Reimagined gy.png/gy.json): idle ~191px e andar de costas ~200px estavam maiores que andar de frente/lado (~170px); todos os frames idle/andar normalizados para ~184px (ratio retail 46x4) ancorados nos pes; idle e action_05 agora seguram 1 frame por direcao (antes oscilava ate 26px). Script Tools/normalize_guy_hd.py (rodar so em copia nova); backup Validation/GuyIdleWalkSize/Before. Nao jogado; install_family_hd.py reverteria. (Claude,2026-12-02)
- [complete] Prologo (Wake): golpe da Nico agora acontece antes de Koh sair da cama (windUp 0.40s = fim de action_07; Koh so levanta ~0.5s apos o impacto, depois do recuo action_08). Backup Validation/PrologueNicoPunch/Before. Nao compilado nem jogado. (Claude,2026-12-02)
- [complete] Elevador (SaveBeforeAscend): "Subir sem salvar" agora tecla E (antes N) e "Salvar" tecla F (antes interagir); rotulos [E]/[F]. Backup Validation/ElevatorKeys/Before. Nao compilado nem jogado. (Claude,2026-12-02)
- [complete] Prologo (Blessing): Jorda agora fica ao lado de Koh (esquerda da tela, 1.3) virada para ele; Nico logo ao lado dela; Wreath/Weedy foram para a direita de Koh. Nao compilado nem jogado. (Claude,2026-12-02)
- [complete] Prologo: Nico (Wake) agora surge no chão ao lado direito da cama (PrologueScreenRight*2.2), virada para a cama, e usa o banco HD "niko" no Reimagined (PlacePrologueActor aplica RetailResidentBanks.Apply para jorda e nico). Backup Validation/PrologueNico/Before. Nao compilado nem jogado no Unity. (Claude,2026-12-02)

- [complete] Koh HD acoes adicionais geradas: seis folhas (ataque, sentado/refeicao, levantar/carregar/empurrar, queda/sono, dano, aquecer ovos),150unicos/257posicoes/26vazias; masters8x+compactos3x e11GIFs. ArtExperiments/KohActionsHD/Guided-v1/Koh-HD-Actions.zip, Prompts e final-validation.json. Alpha/aliases/SHA/ZIP passam;149IoU>=.80,min.794/media.865. CompileConsole0. Arte separada, sem integrar acoes nem alterar locomocao instalada; loaders HD exigem adaptacao futura. (Codex,2026-12-01)

- [complete] Koh HD completo guiado instalado somenteRedesigned:85poses(15aprovadas+70novasimagegen),51espelhos->136cels/17x8/192. Oito fases unicas andar/correr,PPU144/pivo33,groundingClassicbaked.85IoU>=.80/media.858;544selecoes/136GPUbounds/8equipamentos/8levelup/cache/fallback e48renders passaram. Compile/Consoleatuais0;semPlay/saves/WebGL. Classic/metas intactos;backupFullSheet-v1/Before e ~/edits/orig. ArtExperiments/KohHDBase/FullSheet-v1, Tools/build_koh_guided_full.py, Validation/KohHD/GuidedFull, Documentation/KohRedesignedLocomotion.md. (Codex,2026-12-01)

- [complete] Koh HD experimental reduzido guiado:15poses(3vistas × idle+4passos),2560x1536/cel512, imagegen com smooth/parts/outline e idle porvista; tentativas de poses corrigidas individualmente. Final ArtExperiments/KohHDBase/ExperimentalReduced-v1/koh-hd-reduced-final.png +walk-three-views.gif;15/15IoU>=.80,min.801/media.850,altura1/pes0;14registradas+1recortealpha guia. Native/currentHD hashes preservados;semAssets/Play/integracao. Editorcompile/Consoleatuais0. Prompts/README/relatorios salvos,Tools/prepare_koh_guided_test.py e pack_koh_guided_test.py indexados. Proximo:usuario revisar estilo/continuidade;folha85poses completa continua fora deste teste. (Codex,2026-12-01)

- [complete] General Store/casa Koh HD:78PNG(14sprites134quadros,9atlases28malhas,21wallpapers,33icones+MusicBox), somenteRedesigned; tigrecom2olhos. AssetMode/Ready preservaescala/pivos/clip/ticks; casa2wallpaperbase, cacheMusicBoxdimensionado. Offlinehashes/alpha/bounds,14x4swaps24materiais42wallpaperpairs,56GPUMeshdraws e14sprites passaram;compile/Console0erros0avisosatuais. SemPlay/saves/buildWebGL. Documentation/GeneralStoreHD.md e Validation/GeneralStoreHD. (Codex,2026-12-01)

- [complete] Canteiros, pontes e jogos HD: 30 atlases/50 patches +3 moedas e bola suave instalados somente Redesigned; 34 aliases, 15 blobs com orientacao bottom-up. Rolos1024 animados com readback GPU e refresh apos material, sem reiniciar estado/premio. Offline hashes/alpha/pixels externos, GPU15orientacoes, props7modelos/3coins/bola,18casos slots e capturas passaram. Compile0erros, Console0errosatuais/UAC0005preexistente; semPlay/WebGL. Documentation/CivicMinigameHD.md, Validation/CivicMinigameHD. (Codex,2026-12-01)

- [complete] Barraca bolinhos Shin Classic/HD: fachada baixa volumetrica, balcao e3bandejas reconstruidos pela captura do usuario;12PNG/TownOctopusStallView. Toldo anterior substituido;condicaoquest/compra/falas preservadas,2footprintscollision.12imports/4swaps/6GPUcomsinn eguardquest passaram;fundo recuado para cabeca aparecer inteira. CompileConsole0erros0avisosatuais;semPlay/WebGL. Documentation/OctopusStall.md,ArtExperiments/OctopusStallHD/PROMPTS.md,Validation/OctopusStallHD/comparison.png. Nao e malha retail recuperada. (Codex,2026-12-01)

- [complete] Barraquinha camisetas Classic/HD implementada junto a center_pop quando a fonte existe; camiseta Classic nativa f8f08, balcao reconstruido pela referencia (nao malha extraida). HD Koh de frente corrigido com retrato aprovado;6PNGs, colisao retangular e conversa3m.4trocas/6colisoes/6GPU com vendedor real passaram, semPlay/prefs;compile0erros e1warningUAC0005preexistente. Documentation/TshirtStall.md;ArtExperiments/TshirtStallHD/PROMPTS.md;Validation/TshirtStallHD/comparison.png. (Codex,2026-12-01)

- [complete] Moinhos, porquinho e detalhes interiores HD:51atlases exteriores+965interiores/42salas,246motivos e3props;1016blobs integrados com PNG/meta arquivados.1511checks/84GPU interiores,8pigGPU/4millGPU,8rotores e hashes/alpha passaram;compile0erros0avisos. Somente nossos blobs com orientacaoY corrigida; bug dos demais permanece separado paraClaude acima. Documentation/RemainingTownPropsHD.md e Validation/RemainingTownPropsHD. Sem partida/buildWebGL. (Codex,2026-12-01)

- Cubocinza gigante identificado/desativado:Cube transitório semscripts/textura,rootReimaginedDemo,pos16.5/1.5/11.5,escala5;nenhumregistroScenes/Prefabs. Guardaexata afetou1objeto;verificação0visíveis,Console0erros0avisos. Validation/GrayCube/result.json;semasset/save/inputalterado. Origemdacriaçãonãolocalizada. (Codex,2026-12-01)

- Fonte/praça/rampaHD concluídos:27motivos/154atlases/487patches,cat328fontes176overlays;parábolaHD55%menosopaca. Offlinehashalpha/HDforapatch eEditor8vistas+4fluxo/4swaps passaram;geometriaUVpreservados;shader/compileestadofinalsemfalhas,Console0erros1warningpreexistente. WebGLDXT5preservado. Documentation/FountainPlazaHD.md;semPlay/saves. (Codex,2026-12-01)


- ExterioresHD:155atlas/282fontes/5262patches,191motivos imagegen+5portas. Catalogo por identidade nativa e adaptador MPB preservam Classic/geometria/efeitos; mipmaps/trilinear/aniso4. Offlinehash/alpha/UVregioes,Editor4swaps/125materiaisreais,10vistascidade+24construcoes/104slots passaram;compile0erros,Console0erros/1warningpreexistente. Documentation/BuildingExteriorsHD.md;semPlay/saves. (Codex,2026-12-01)


- InterioresHD:1331atlases42salas/13575patches;pisos/paredes, basesazul/branco, gaiolasMonsterShop, mesasFortune/Jorda,pilaresTemple2todos8slots;palcomadeiraencerada correto y1/centro26.5,14.5 nas7ilhas. Classic/alpha/UV/colliderspreservados. Editor1511styles/2662imports/84salasGPU+28objetos+14stage/offlineSHAalpha passaram;compile0erros,semPlay/saves. Documentation/InteriorSurfacesHD.md;ArtExperiments/InteriorDetailsHD. (Codex,2026-12-01)

- Móveis/armários dos interioresHD:777overlays42salas com molduras/recessos/relevo, Classic/sourceMaterials/alpha/wallfade preservados;4props2048px. Pratos originaisDavias12artes/15pedidos importados+HD3/4comvolume;PattyID correto,NPC3randomdistintos<300G. Editor6044materiais/60dishstyle/3000orders/16props passaram,semPlay/saves. Docs InteriorObjectsHD.md/RestaurantDishesHD.md;compras animadas separadas seguem nativas. (Codex,2026-12-01)

- Cristal do menu HD 14cels/7x2 integrado somente Redesigned; Galeria removida de desenho/navegacao/dispatch. Editor4trocas/14UV/timing3opcoes/guard passaram; Classic/ticks preservados. Tools/install_title_crystal_hd.py;Documentation/TitleCrystalHD.md. (Codex,2026-12-01)

- Elementos torreHD:26aguas256px seamless,26atlas detalhesregistrados/pedestais/passagens/folhagens eprimeiroandar; pedraVolcano/geloGlaciertexturizados3D somenteRedesigned,HDgelochao0/Classicrestauravel. Offline52hash/alpha/UV/HDforapatch;Editor26imports52loads104agua16scroll0alloc8GPU/12geometria/8spawn e4obstacleGPU passaram;compile0erros,graf30547nodes. Documentation/TowerElementsHD.md;semPlay/saves. (Codex,2026-12-01)

- Patty cabelo frontal estabilizado comquadro3(esquerdaaprovada) intacto;8celsfrontwalk/idlecompartilhamcabelo,28outros/body/JSON/Classic preservados,piscada22imagegenlocalizada. Editor384weighted/4modos/2guards/Spawn/Serving/27scale/8GPU2px e9GPUhairIoU>=96.24%,bounds<=2pxem512 passaram;compileConsole0erros0avisos,semPlay. Tools/stabilize_patty_front_hair.py;ArtExperiments/PattyHD/StableFrontHair-v2;Validation/PattyHD/StableFrontHair. (Codex,2026-12-01)

- Vivian caminhadaHD corrigida:15poses imagegen/contatos alternados,solasfixas/escalaestavel;24outrasposes/idle/JSON/Classic intactos. Screenshot revelouoffsetKoh+.55 usadoemNPC: passeioVivian/GhoshagoraNPC0/Koh+.55 comterreno. RetratosHD0/1paths corretos,3usaHD2maosnorosto;blink3/4arquivos,Classicpreservado. Editor384weighted/32walk/4modos/32GPU0drift,32worldsamples/6000portraitticks35files/endpoint passaram. CompileConsole0erros;Graphify30236nodes. ArtExperiments/VivianHD/WalkGrounded-v3;Validation/VivianHD/WalkGrounded;semPlay/saves. (Codex,2026-12-01)

- Pisos/paredes torre HD:26atlas(24temas+t1/t2) imagegen integrados somenteRedesigned,UVs/alpha/efeitos/Classic preservados. Cache acompanha trocaestilo,HDsuave/ClassicPoint. Offline26hash/alpha/regioes;Editor26imports52loads208materiais4modos8GPU passaram;Graphify30203nodes;compile/Consolefinal0erros0avisos,semPlay/saves. Tools/install_tower_surfaces_hd.py;Documentation/TowerSurfacesHD.md;Validation/TowerSurfacesHD. (Codex,2026-12-01)

- Visitante das rebatidas movido para perto do balcao vermelho, lado cliente:cell(13,13)/centro(13.5,0,13.5). Catalogoaplicado nosspawns ambosestilos; piso0conferido emgeometryJSON,1.5tiles dabordabalcao efora faixasz15.3..17.7. Atendente(14,10)preservado;compileConsole0erros0avisos,semPlay. Validation/BattingVisitor. (Codex,2026-11-30)

- Casa Cherrl normal com janela aberta: telhado nativo y2..3 preservado; janela y1..2/moldura UV igual vizinhas, abertura x14.08..14.92/y1.08..1.92. AncoraCherrl(.325y)/Chappy1.475y alinhadas. Editor2estilos6triangulos8quads/roof/sharedmesh/idempotencia e12GPUviews passaram;compilefinal0erros0avisos,semPlay/saves. Documentation/CherrlWindowFacade.md;Validation/CherrlWindow. (Codex,2026-11-30)

- Vivian idleHD corrigido: corpo/cabelo/bracos/roupa fixos eapenasuma bota bateope,duasbatidas/ciclo2.5s.3frames36..38imagegen montados combase18/23/28;36anteriores/walk/11acoes/Classic intactos. Editor39frames384weighted4modos2guards/ApplyBank eofflinepixel/hash passaram;compile0erros,Console0erros/1warningpreexistente. ArtExperiments/VivianHD/FootTap-v2;Tools/install_vivian_foot_tap.py;semPlay/saves. (Codex,2026-11-30)

- Jorda idleHD apenas sobrancelhas:4variantesimagegen em33..36, corpo/pes/cajado pixel-identicos a2frente/7perfil;costas12fixo.33frames anteriores/Classic/walk/acoes preservados. Editor37frames384weighted4modos2guards/ApplyBank eofflinepixel/hash passaram;compile0erros,Console0erros/1warningpreexistente. ArtExperiments/JordaHD/BrowIdle-v2;Tools/install_jorda_brow_idle.py. SemPlay/saves. (Codex,2026-11-30)

- Idle Nico/Selfi HD suavizado: repouso3.4s/variacao.133s/retorno.6s, costas estaveis; Classic/walk/acoes/PNG intactos. JSONs/instaladores/checkers atualizados. Editor384+64selecoes/8modos/5guards eofflinehash/ZIP passaram;compile0erros,Console0erros/1warningpreexistente. Backups/GIFs ArtExperiments/CalmHeroinesIdle;semPlay/saves. (Codex,2026-11-30)

- Icones de save HD:9badges imagegen256px transparentes integrados somente Redesigned; SaveSummary.SaveSlotIcon usa cache e fallbackClassic, sem alterar cenas/milestones. Editor9imports/36selecoes/4modos/cache/fallback/2indicesinvalidos passaram; offline9alpha/hashClassic epreview25px conferidos. Compile0erros/1warningUAC0005preexistente; Console0erros. ArtExperiments/SaveIconsHD; Documentation/SaveIconsHD.md;semPlay/saves. (Codex,2026-11-30)

- Ghosh HD cidade/restaurante refeito com imagegen:45poses nitidas, altura/centro/pes uniformes,12clips nativos preservados; so Redesigned. Editor768weighted/4modos/2guards/ApplyBank e5checks prefab real confirmam unico corpo visivel/legado desabilitado;16GPU inspecionados, sem duplicacao reproduzida. Offline45alpha/hash/alinhamento/ZIP passaram; compileConsole0erros0avisos,semPlay/saves. ArtExperiments/GhoshHD/CrispSprites-v2; Documentation/GhoshRedesignedSprites.md. (Codex,2026-11-30)

- Escala HD Grandpa frente0..6 e Aunt laterais7..13 corrigida via frameScales/pivôs com pés preservados; pixels/Classic/Silver/clips intactos. Editor42sprites/14corrigidos +768weighted/8trocas/4guardas/2SpawnRoute/16GPU<=2px passaram; checker42alpha/hash/ZIP passou. Compile/Console0erros0avisos, semPlay/saves. Tools/calibrate_elders_hd.py; ArtExperiments/EldersHD/ScaleConsistency-v2 e Validation/EldersScale. (Codex,2026-11-30)

- Atendente das rebatidas atrás do balcão vermelho: célula(14,10), centro(14.5,0,10.5), entre balcão e parede traseira. Piso0 e conversa pela frente dentro de3tiles conferidos; atendente da toupeira preservado. Compile0erros0avisos, sem dirigir Play. Validation/BattingAttendant. (Codex,2026-11-30)

- Atendente da toupeira movido para trás do balcão amarelo: célula(12,14), centro(12.5,0,14.5), alinhado ao início do jogo. Piso0 e alcance de conversa3 conferidos; outro salão preservado. TownResidentPlacementCatalog; compile/Console0erros0avisos, sem dirigir Play. (Codex,2026-11-30)

- Toupeiras azul (superior direito/slot0) e rosa (inferior esquerdo/slot2) agora iguais à amarela (superior esquerdo/slot3): frente sem espelho em ambos estilos. Verde mantém orientação. ArcadeOriginalSpriteView/fixture atualizados; compile/Console0erros0avisos. Sem conduzir Play. (Codex,2026-11-30)

- Ghosh retratos 404 corrigidos: HD usa apenas frame0/1; Classic mantém quatro poses, com cinco PNGs nativos ausentes restaurados da extração (hashes idênticos). Editor verificou 480 ticks/960 caminhos existentes; compile/Console 0 erros/0 avisos, sem controlar Play/saves. Validation/GhoshPortrait404. (Codex, 2026-11-30)

- Zoom retorno torre reforcado: reset1x+velocidadezoom0+followtargetlimpo emReturnToTown antesevento/EnterTown/ramoBeldo, mantendoresetcasaanterior. Defaultsemarrastarsuavizacaoantesacordar. Compile0erros0avisos;semcontrolarPlay/saves. (Codex,2026-11-30)


- Referencias adicionadas: azuredreams_10.txt(JjukilFusionFAQv1.4) eAD_Maths.docx emDocumentation/References, identicosaoriginais/SHAverificado. READMEindexaassuntos;AD_Maths.search.txt782paragrafos90equacoesmarcadasparabusca(notacaonoDOCX). Links/ZIP/hashes conferidos; somente documentacao,semalterarjogo. (Codex,2026-11-30)


- Restaurante semdinheiro: Koh/Patty agora cruzam porta cozinha emz11.5(contornamdivisoria x26..27), Pattyfalaao chegar e volta caminhando ao ponto/direcao inicial antesdeCoppecontinuar. Route.cs realiterators158276probes/744doorprobes e chegada/fala/retorno/callback/input passaram,semPlay/saves. CompileConsole0erros1warningpreexistente; Documentation/RestaurantBillScenes.md, graph/index atualizados. (Codex,2026-11-30)


- Guia traits ClayHalo arquivado identico + auditoria MonsterTraitsAndAbilities.md. Regras explicitas do usuario: imunidades dos familiares ativos red/blue protegem Koh; ervas enchem MP Nyuel. Demais ervas usam likesVegetation; Rust-proof e Garuda Abduct-proof corrigidos; fusao nao transfere hidden traits do doador. Editor16diet/35immunity/10fusion/2rust/abduct passaram, FamiliarTurnSequence5/5; compile/Console0erros0avisos, semPlay/saves. Lacunas de comandos documentadas acima, nao implementadas nesta auditoria. (Codex,2026-11-30)


- Magias: guiaClayHalo+tabela arquivados; menu3magias/cadaMixnomeado, ordemexatapara2colares, AIrandom elegível conformeusuário. Áreas/powersWave/Aqua/DeRock/Darkcorrigidos; Validate1200random/45costs eEffects6casos +5regressões passaram. CompileConsole0erros0avisos,semPlay. Documentation/FamiliarMagic.md. MixDarkWave4MPprovisório (fontesnãoinformamcusto). (Codex,2026-11-30)

- Cenas conta restaurante: fuga correndo atéporta/LeaveInterior preserva dívida; escoltaPatty atéCoppe, Koh olha bancada e Patty restauradireção. Editor4trechos/exitdispatch/escolta/facing/run/restauraçãoPatty/inputlivre passaram, semPlay/saves; Serving regressão passou. Validation/RestaurantBillScenes/result.json. Compile0erros. (Codex,2026-11-30)

- Restaurante: Dar/Bet/Hunter com3pratos distintos e copoHunter; omitidos comPattyAloneInRestaurant ouNPCausente. Factorydecomida reusada sem sobrescrever refeiçãoKoh. Compile0erros,3tampos conferidos; testeisolado bloqueadoPlay/revisãovisualpendente. (Codex,2026-11-30)

- Shiela: tentativa12.875 rejeitada; parapeito real vai atéz13. SetupFortuneHouse agora fixa z13.125 comfolga.125. Geometria/compile conferidos; revisão visual pelo usuário. (Codex,2026-11-30)

- Teleportes casa3/hut3 centralizados nos vãos capturados: casa(67.5,9.5), hut4x4(26.5,9.5). Marcador/gatilho/chegada compartilham coordenadas. Geometria conferida; compile/Console0erros0warnings, sem controlar Play. (Codex,2026-11-30)

- Aura HD: intensidade+80% e diâmetro2tiles para cobrir círculo claro inteiro. Editor3scales12swaps12renders/bounds2x2 passaram; compile0erros0warnings,semPlay. (Codex,2026-11-30)

- Kewne HD voo suave:40slots/20poses corrigidos, perfil estável, frente alinhada, asas com amplitude menor e pesos uniformes. Editor896weighted/48presentations/8facings/4swaps eoffline passaram; Classic/60outras poses preservados. ArtExperiments/KewneSpriteHD/GentleFlight-v3. (Codex,2026-11-30)

- Aura HD Monster Hut integrada só Redesigned: cilindro translúcido, faixas cromáticas ascendentes e filamentos suaves; Classic anterior preservado. Editor3escalas/12trocas/12GPU passaram, compile/Console sem erros; sem Play. Documentation/MonsterHutAuraHD.md. (Codex, 2026-11-30)

- Isaac após quest dos moinhos: fala solicitada indicando Roost, em duas páginas, inglês e português. TownStories.cs; compilação sem erros, sem Play. (Codex, 2026-11-30)

- Roost HD parado de braços cruzados nas três vistas; Redesigned atualizado, escala/pivô/JSON mantidos. Preview e backup em ArtExperiments/RoostHD/CrossedArms-v1; Editor/import e compile/Console sem erros, sem Play. (Codex, 2026-11-30)

- Porta do teatro removida em ambos os estilos; entrada do interior preservada. TowerGameController.RetailTown.cs; compilação sem erros/avisos, sem Play. (Codex, 2026-11-30)

- Restaurante: paredefrontal comvãolivre e traseiracompleta; lateraisexistentesmantidas. Editor97wall/20doorprobesradius.30passaram;compileConsole0erros0warnings,semPlay. Documentation/RestaurantWallCollision.md. (Codex,2026-11-30)

- MushroomHD integrado sóRedesigned:29poses/6clips nativos; pinosbolicheagoraMushromsprites emambosestilos,16pinos/2pistas. Editor46weighted/4trocas/rotareal eoffline29alpha/hash passaram;compile0erros. Documentation/MushroomRedesignedSprites.md. (Codex,2026-11-30)

- Janela externa daCherrl corrigida:8facesconflitantes substituídas, vão elevado/recuado, Cherrl eChappy alinhados; ambosestilos. 12GPUviews eguardasgeometria/idempotência passaram;compileConsole0erros0warnings,semPlay. Documentation/CherrlWindowFacade.md. (Codex,2026-11-30)

- Visitante HD:21poses, touca de gatinho, sem espada, sorriso grande/olhos amistosos; exclusivoRedesigned/Classicmodelo preservado. Editor296weighted/4swaps/12clips eofflinealpha/hash passaram;compile0erros,1warningpreexistente. Documentation/VisitorRedesignedSprites.md. (Codex,2026-11-30)

- Aura Bike: descrição inclui Press T to summon it / Pressione T para chamá-la; JSON validado. (Codex, 2026-11-30)

- Soilclawarcade:direção/espelho poríndicenativo(substituicâmera);HUD390x60inferior;shaderexclusivoimpedefundopretocobrir.8casosClassicHD+GPUoclusãopassaram,compile0erros,semPlay. Documentation/SoilclawArcadePresentation.md. (Codex,2026-11-30)

- Minimap:revela sala inteira+borda das portas ao entrar e atualiza terreno ao mover;sala distante permanece oculta. TowerGameController.MiniMap.cs;semPlay. (Codex,2026-11-30)

- MonsterDen fiel:usa Retail.Dens/lock original semsorteio extra;contador inclusivoaté29 e16tentativasdeposição por monstro.40andares/2048cálculos passaram;compile0erros0avisos,semPlay. Documentation/MonsterDenOriginal.md;Validation/MonsterDenOriginal. Não emula falhasdememóriaPS1. (Codex,2026-11-30)

- Trap rooms conforme PDF:roll4/256+sala especial/itens com lock compartilhado;RoomTraps agora integrado ao runtime,17IDs nativos e raridade3/ocupação corrigidos. Editor1024conteúdos/4bombrooms/9locks/17tipos e20/20regressão passaram;compile0erros,semPlay/saves. Documentation/TrapRoomProbabilities.md;Validation/TrapRooms. (Codex,2026-11-30)

- Roleta:moedas apoiadas na roda(antes caíam dentro);pagamentos6x/3x/2x validados. Câmera protegida de paredes:240vistas/61oclusões e outras salas passaram.0erros/1warningpreexistente,semPlay. Local exato de tela preta do usuário ainda não confirmado;proteção cobre oclusões reproduzidas. Documentation/CasinoRouletteFixes.md;Validation/CasinoPrizes. (Codex,2026-11-30)

- Retorno da torre:zoom padrão restaurado antes de adotar casa/cena de acordar, sucesso ou derrota. TowerGameController.Interiors.cs;compile0erros0avisos,semPlay. (Codex,2026-11-30)

- Soilclaw arcade:olha centrofixo da arena ao surgir e levanta cabeça ao golpe;4buracos×ClassicHD validados(32frameshit+espelho/recuperação),compile0erros,semPlay. Validation/SoilclawFacing/result.json. (Codex,2026-11-30)

- NPCs restantes HD integrados só Redesigned:71 bancos Retail/1419poses e9 bancos arcade-cassino/183poses; hunters, crianças, atendentes, moradores e piscina. Editor20730weighted/320modos/640GPU<=2px/71ApplyBank/9rotas especiais eofflinealpha/hash passaram;compileConsole0erros0warnings,semPlay. Documentation/RemainingResidentsRedesignedSprites.md;Validation/RemainingResidentsHD/summary.json. (Codex,2026-11-30)

- CheroHD integrado soRedesigned:serohiki28poses/12clips;Editor384weighted/4modos/2guards/Applyreal/8GPU<=2px eofflinealpha/hash/ZIPCRC passaram;compileConsole0erros,semPlay. Documentation/CheroRedesignedSprites.md;Tools/check_chero_hd.py;ArtExperiments/CheroHD/FullSheet-v1. (Codex,2026-11-30)

- Tonka/PenHD integrados soRedesigned:21+21poses/24clips nativos. Editor768weighted/8modos/4guards/2Applyreais/16GPU<=2px eoffline42alpha/hash/ZIPCRC passaram;compileConsole0erros,semPlay. Documentation/TonkaRedesignedSprites.md ePenRedesignedSprites.md;Tools/check_tonka_pen_hd.py. (Codex,2026-11-30)

- Barry/irmaosKimHD integrados soRedesigned:63poses/36clips nativos;academia comaliasesClassicidenticos e3clips preservados. Editor1344weighted/20modos/10guards/3Apply/4gymroutes/40GPU<=2px,offlinealpha/hash/ZIPCRC ePattyregressao passaram;compileConsole0erros,semPlay. Documentation/BarryRedesignedSprites.md,KimBigRedesignedSprites.md,KimLittleRedesignedSprites.md;Tools/check_barry_kim_hd.py. (Codex,2026-11-30)

- Master/CoppeHD integrados:mamonoya/koppe21+21quadros24clips;Editor768weighted/8modos/4guards/2Applyreais/16GPU<=2px eofflinealpha/hash/ZIPCRC passaram;Pattyregressaopassou,compileConsole0erros,semPlay. Documentation/MasterRedesignedSprites.md eCoppeRedesignedSprites.md;Tools/check_master_coppe_hd.py. (Codex,2026-11-30)

- Jorda/FonHD integrados:yoda33/fon36quadros24clips;prologoJordaHDna rota realcorrigido. Editor768weighted/8modos/4guards/2ApplyBank/16GPU<=2px/prologoHDClassic eoffline69alpha/hash/ZIPCRC passaram;Pattyregressaopassou,semPlay. Documentation/JordaRedesignedSprites.md eFonRedesignedSprites.md;Tools/check_jorda_fon_hd.py. (Codex,2026-11-30)

- SilverHD azul-claro varianteGrandpa integrada soRedesigned:21quadros/12clips;384weighted/4modos/2guards/Apply real/8GPU<=2px eofflinehash/alpha/ZIPCRC passaram. Grandpa verdeeClassicpreservados porhash;semPlay. Documentation/SilverRedesignedSprites.md;ArtExperiments/SilverHD/FullSheet-v1. (Codex,2026-11-30)

- Grandpa/AuntHD integrados:gigi/obasan21+21quadros/24clips;Grandpa semoculosescuros corrigido;6RainCastHDstills. Editor768weighted/8modos/4guards/2ApplyBank/16GPU<=2px/6media12styles eofflinehash/alpha/ZIPCRC passaram;compileConsole0erros,semPlay. Documentation/GrandpaRedesignedSprites.md eAuntRedesignedSprites.md;Tools/check_elders_hd.py. (Codex,2026-11-30)

- Koh HD alternancia corrigida:64poses-chave/128slots locomocao,4poses2ticks/ciclo; frontal/traseira e diagonais refeitos,8idle/Classic preservados.4checks profundidade botas eEditor544selecoes/import passaram,semPlay. ArtExperiments/KohWalkHD/AlternatingGait-v2;Tools/install_koh_alternating_gait.py. (Codex,2026-11-30)

- Koh HD refeito no estilo Patty/Guy:136poses,8direcoes,integrado soRedesigned.544selecoes e importEditor passaram;JSON/cadencia/Classic preservados,semPlay. ArtExperiments/KohWalkHD/FullSheet-PattyGuy-v1;Documentation/KohRedesignedLocomotion.md. (Codex,2026-11-30)

- JovemNico/JovemKohHD integrados sóRedesigned:13+8poses/24clips nativos/192PPU;768weighted/8modos/4guards/2rotasTownCharacterreais comPPUprefab/16GPU<=2px eofflinealpha/hash/ZIPCRC passaram;Nico regressão passou;compile/Console0erros0warnings,semPlay. Documentation/YoungNicoRedesignedSprites.md eYoungKohRedesignedSprites.md;Tools/check_prologue_children_hd.py. (Codex,2026-11-30)

- PendênciasHD concluídas:Soilclaw10poses integrado;Kewne100poses normalizadasv2 eTroll espada/bestasv2-v3 instalados;Kid/Dragon/Barong/Frog/Takopoo validaçõesEditor+offline concluídas. Kewne896weighted/48GPU,Troll4480weighted/24GPU,Soilclaw4modos/6GPU<=1px;compile/Console0erros0warnings,semPlay. Documentation/MonsterHDCoverageAudit.md;Validation/HDCompletion;Tools/check_hd_completion.py. (Codex,2026-11-30)

- Guy/Wreath/WeedyHD integrados sóRedesigned:60/24/45poses,36clips/8+8+4direções;1920weighted/12modos/6guards/3ApplyBank/40GPU<=2px eofflinehash/ZIPCRC passaram;compile/Console0erros0warnings,semPlay. Stillsdobebê/prólogo separadospreservados. Documentation/<Nome>RedesignedSprites.md;Tools/check_family_hd.py. (Codex,2026-11-30)

- CherrlHD variantes xale/Chappy/recuperação integradas sóRedesigned:cheril_window21/cheril_bed21/cheril_recovery25poses;1152weighted/12modos/6guards/3ApplyBank/24GPU<=2px/14transições passaram. Offlinealpha/hash/ZIPCRC;compile/Consoleatual0erros0warnings,semPlay. Documentation/CherrlRedesignedSprites.md;Tools/check_cherrl_hd_variants.py. (Codex,2026-11-30)

- Vivian/Fur/Cherrl/Mia/GhoshHD integrados sóRedesigned:186poses/60clips nativos/4direções garotas/8Ghosh;2304weighted/20modos/10guards/5ApplyBank/48GPU<=2px passaram. Offlinealpha/hash/ZIPCRC e regressõesNicoSelfiPatty passaram;compile/Console0erros0warnings,semPlay. Documentation/<Nome>RedesignedSprites.md;Validation/<Nome>HD. (Codex,2026-11-30)

- PattyHD integrada sóRedesigned:36poses/12clips4direções/pesos nativos/160PPU;atlas3456x2160/cells432com24pxmargem paracabelo. Import/384weighted/4modos/2guards/ApplyBankreal/8GPU<=1px/servirwalk→idle passaram;Nico/Selfi regressõespassaram;offline36alpha/clips/hash/ZIPCRC;compile/Console0erros0warnings. Retratos/piscinapreservados. Documentation/PattyRedesignedSprites.md;Validation/PattyHD. (Codex,2026-11-30)

- SelfiHD equipada integrada sóRedesigned na cidade/torre:48frames/36poses/2clips4direções/pesos nativos/106.6667PPU. PartialHDgeneralizada paraNico/Selfiequipada,renderer/estado preservados. Import/64weighted/4modos/3guards/ApplyBankreal/8GPU<=1px passaram;Nico regressão384weighted/4modos;offline48alpha/clips/hash/ZIPCRC;compile/Console0erros0warnings. Civil/piscina/retratos preservados. Documentation/SelfiRedesignedSprites.md;Validation/SelfiHD. (Codex,2026-11-30)

- NicoHD da cidade integrada sóRedesigned:48poses/12clips4direções/pesos nativos/160PPU. PartialRetailTownResidentSpriteView preserva estado e renderer na troca de estilo;PPUopcional mantémbancos antigos. Import/384weighted/4modos/2guards/ApplyBankreal+idempotência/8GPU<=2px passaram;offline48alpha/clips/hash/ZIPCRC;compile/Console0erros0warnings. Jovem/piscina/retratos preservados. Documentation/NicoRedesignedSprites.md;Validation/NicoHD. (Codex,2026-11-30)

- UBoatHD integrado sóRedesigned:75poses/80rects/7estados8direções/2rampas4LUTs;centro/diâmetro do casco normalizados/pesos nativos/16fade preservados. Editor896weighted/56actions/8facings/4modos/4paletas/6GPU/16fade passaram,Classic<=1px. Offline75alpha/400entries/hash/ZIPCRC;compile/Console0erros0warnings. Documentation/UBoatRedesignedSprites.md;Validation/UBoatHD. (Codex,2026-11-30)

- VolcanoHD integrado sóRedesigned:75poses/80rects/7estados8direções/2rampas4LUTs;idleestático/pesos nativos/16fade preservados. Editor896weighted/56actions/8facings/4modos/4paletas/6GPU/16fade passaram,Classic<=1px/âncora idêntica. Offline75alpha/272entries/hash/ZIPCRC;compile/Console0erros0warnings. Documentation/VolcanoRedesignedSprites.md;Validation/VolcanoHD. (Codex,2026-11-30)

- WeadogHD integrado sóRedesigned:75poses/80rects/7estados8direções/1rampa4LUTs;direções nativas invertidas corretamente/pesos positivos preservados. Editor896weighted/56actions/8facings/4modos/4paletas/6GPU/16fade passaram,Classic<=1px. Offline75alpha/256entries/hash/ZIPCRC;compile/Console0erros0warnings. Documentation/WeadogRedesignedSprites.md;Validation/WeadogHD. (Codex,2026-11-30)

- StealthHD integrado sóRedesigned:75poses/80rects/7states8directions/2rampas4LUTs;Editor896weighted/56actions/8facings/4modos/4paletas/6GPU/16fade eoffline passaram,Classic<=1px. Documentation/StealthRedesignedSprites.md;Validation/StealthHD. (Codex,2026-11-30)

- SnowmanHD integrado soRedesigned:75poses/80rects/7states8directions/2rampas4LUTs;idleestatico/nativeweights/16fade preservados. Import/896weighted/56actions/8facings/4modos/4paletas/6GPU/16fade passaram,Classic<=1px. Offline75alpha/200entries/hash/ZIPCRC;compile/currentConsole0errors0warnings. ArtExperiments/SnowmanHD/FullSheet-v1;Documentation/SnowmanRedesignedSprites.md;Validation/SnowmanHD. (Codex,2026-11-30)

- SaberHD integrado soRedesigned:75poses/80rects/7states8directions/2rampas4LUTs;nativeweights/16fade preservados. Import/896weighted/56actions/8facings/4modos/4paletas/6GPU/16fade passaram,Classic<=1px. Offline75alpha/216entries/hash/ZIPCRC;compile0errors0warnings. ArtExperiments/SaberHD/FullSheet-v1;Documentation/SaberRedesignedSprites.md;Validation/SaberHD. (Codex,2026-11-30)

- TyrantHD integrado ependenciaEditorconcluida:75poses/80rects/7states8directions/4paletas. Import/896weighted/56actions/8facings/4modos/4paletas/6GPU/16fade passaram,Classic<=1px;offline75alpha/200entries/ZIPCRC. MonsterPalettes cache destruido regenerado/substituido;teste destroy/rebuild/reuse passou;compile0errors0warnings. Documentation/TyrantRedesignedSprites.md;Validation/TyrantHD. (Codex,2026-11-30)

- NaplassHD integrado soRedesigned:75poses/80rects/7states8directions/3rampas4LUTs;nativeweights e16fade/narcolepsia preservados. Import/896weighted/56actions/8facings/4modos/4paletas/6GPU/16fade passaram apos usuario sairPlay;Classic<=1px. Offline75alpha/200entries/hash/ZIPCRC;compile0errors/currentConsole0errors(3warnings existentes). ArtExperiments/NaplassHD/FullSheet-v1;Documentation/NaplassRedesignedSprites.md;Validation/NaplassHD. (Codex,2026-11-30)

- Nyuel da torre Redesigned agora usa Nyuel sem joquei; lookup14 e selecao HD corrigidos, arte montada preservada. Editor4formas/fontes/896weighted/56actions/8facings/4modos/4paletas/16fade passaram;compile0errors0warnings/Console0errors. Validation/NyuelHD;Documentation/NyuelRedesignedSprites.md. (Codex,2026-11-30)

- MaximumHD integrado soRedesigned:75poses/80rects/7states8directions/3rampas4LUTs;nativeweights e16tickfade preservados. Import/896weighted/56actions/8facings/4modos/4paletas/6GPU/16fade passaram,Classic<=1px. Offline75alpha/256entries/hash/ZIPCRC ecompile/currentConsole0errors0warnings. ArtExperiments/MaximumHD/FullSheet-v1;Documentation/MaximumRedesignedSprites.md;Validation/MaximumHD. (Codex,2026-11-30)

- KrakenHD integrado soRedesigned:75poses/80rects/7states8directions/3rampas4LUTs; native timing totals eHop preservados. Import/896weighted/56actions/8facings/4modos/4paletas/6GPU/20Hop passaram;Classic<=1px. Offline75alpha/224entries/hash/ZIPCRC ecompile/currentConsole0errors0warnings. ArtExperiments/KrakenHD/FullSheet-v1;Documentation/KrakenRedesignedSprites.md;Validation/KrakenHD. (Codex,2026-11-30)

- IfritHD integrado soRedesigned:75cels/80rects/7states8directions/2rampas4LUTs;nativeweights preservados,attackHDreconstruido. Editorimport/896weighted/56actions/8facings/4modos/4paletas/6GPU/16fade passaram,Classic<=1px. Offline75alpha/259entries/hash/ZIPCRC ecompile/Console0errors0warnings. ArtExperiments/IfritHD/FullSheet-v1;Documentation/IfritRedesignedSprites.md;Validation/IfritHD. (Codex,2026-11-29)

- HikewneHD integrado soRedesigned:75cels/80rects,7states8directions,4CLUTsnativasidenticas/coresfixas. Banco0x1360000;idle/walk/sleepweights preservados;attack/castHDreconstruidos. Editorimport/896weighted/56actions/8facings/4modos/4paletasequivalentes/6GPU/16fade passaram,Classic<=1px. Offline75alpha/184entries/sourcehash/ZIPCRC ecompile/Console0errors0warnings. Documentation/HikewneRedesignedSprites.md;Validation/HikewneHD;ArtExperiments/HikewneHD/FullSheet-v1. (Codex,2026-11-29)

- GolemHD revalidado2026-11-30 (offline eEditor896weighted/56actions/8facings/4modos/4paletas passaram); ja integrado soRedesigned:75cels/80rects,7states8directions,bronzeramp1..6+12/4nativeLUTs comextremosHDpreservados. Banco0x16fc800;nativeweights idle/walk/attack/magic/sleep preservados;Classic/prefab/controllercombat/fade16ticks inalterados. Import/896weighted/56actions/8facings/4modos/4paletas/6GPU/16fade passaram,Classic<=1px. Offline75alpha/400entries/hashes/ZIPCRC ecompile/currentConsole0errors0warnings. Documentation/GolemRedesignedSprites.md;Validation/GolemHD;ArtExperiments/GolemHD/FullSheet-v1. (Codex,2026-11-29)

- Beldo HD integrado Redesigned:75cels/80rects/7states8directions,RGBfixo semLUT inventada. Banco0x904800/idle96/attack104/magic112;pesos nativos preservados. Novo InitializeReimaginedPresentation inicializa overlay semcolunasClassic prontas;SpawnActor56cobrechefe40F/visao31F. Import/896weighted/56actions/8facings/4modos/6GPU/16fade/6prefabchecks/4actualspawnchecks passaram,Classic-HD<=1px. Offline75alpha/312entries/hashes/ZIPCRC;compile/Console0errors (warningUAC0005preexistente). Documentation/BeldoRedesignedSprites.md;Validation/BeldoHD;ArtExperiments/BeldoHD/FullSheet-v1. (Codex,2026-11-29)

- TrollSword folha v3: corrigidosr2c3/r3c3 empunhando espada na mao estendida, r5c2 espada na direita anatomica.25alpha/recortes e revisao visual passaram; fonte preservada; runtime nao repackado. ArtExperiments/TrollHD/Corrections-v3 (PNG,prompt,README,validation);compile/Console0errors. (Codex,2026-11-29)

- Killer HD concluido somente Redesigned:import3840x3072/12mips eEditor896weighted/56actions/8facings/4modos/4paletas/6GPU/16tickfade passaram,Classic-HD<=1px. Offline75alpha/80rects/194entries/ZIPCRC ecompile/Console0erros. Pendencia anterior de importacao/testes resolvida. Documentation/KillerRedesignedSprites.md;Validation/KillerHD. (Codex,2026-11-29)

- Ashra HD integrado apenas Redesigned:75poses/80rectangles,7acoes8direcoes,3rampas/4paletas nativas. Nativeidle/walk ticks e16tickfade preservados; especiaisHD reconstruidos documentados. Import3840x3072/12mips eEditor896weighted/56actions/8facings/4modos/4paletas/6GPU/16fade passaram, Classic-HD<=1px,compile/Console0erros. Offline75alpha/hash/ZIPCRC passou. Art ArtExperiments/AshraHD/FullSheet-v1;Documentation/AshraRedesignedSprites.md;Validation/AshraHD. Usuario revisar na partida. (Codex,2026-11-29)

- Kewne HD: folhas v2 com 100 poses normalizadas sem ampliação, cabeça centralizada e contato dos pés y440; 7 ações/8direções/272células. Quatro cels de locomoção traseira corrigidos para direção traseira. Alpha/limites/hashes/ZIP e compile/Console atuais sem erros; prévias revisadas. ArtExperiments/KewneSpriteHD/FullSheet-v2-aligned, Tools/normalize_kewne_hd.py. Entrega de arte; runtime preservado. (Codex,2026-11-29)

- Tresfolhas TrollHD refeitas: espada semmaosextras;acoes/caminhada com bestas emvezdearcos.3PNG5x5/75quadros transparentes,recortes/anatomia revisados;ZIPCRC/compile0errors passed. ArtExperiments/TrollHD/Corrections-v2 (prompts,README,validation,ZIP). Entrega das3folhas anexadas;runtime nao repackado nesta tarefa. (Codex,2026-11-29)

- Dreamin HD integrado somenteReimagined:75poses/80rectangles,7states8directions,1maskramp4nativeLUTs. Nativeidle/walk timing andattack/cast durations retained; reconstructedposes documented. Classic/prefab/AI/collider/sleepabilities/SFX/fade unchanged. Editor896weighted/56actions/8facings/4modes/4palettes/16fade/6GPU passed,Classicwithin1px/nativeanchoridentical;compile/currentConsole0errors,noPlay.75alpha/bounds/272entries/originalSHA/ZIPCRC passed. Art ArtExperiments/DreaminHD/FullSheet-v1;docs Documentation/DreaminRedesignedSprites.md;Validation/DreaminHD. Ownerreviewingame. (Codex,2026-11-27)

- Nyuel HD com e sem joquei integrado soReimagined:2x75poses/80rectangles,7states8directions,4nativepalettes. Olhos somente tracospretos sembranco conforme usuario;6fontes *-lines.png. Monster atlas selects NyuelMounted, raceNyuelIndexed selects bareNyuel preserving separateKoh/jockey. Classic/AI/colliders/fade preserved. Editor2x896weighted/56actions/8facings/4modes/4palettes,4form switches,32fade ticks/12GPU passed,Classicwithin1px;compile/currentConsole0errors,noPlay.150alpha/bounds/originalSHA/ZIPCRC passed. Docs Documentation/NyuelRedesignedSprites.md;art ArtExperiments/NyuelHD/FullSheet-v1;Validation/NyuelHD. Ownerreviewingame. (Codex,2026-11-27)

- Battnel HD integrated Reimagined-only:100poses/100rectangles,8directions,7states,3maskregions/4nativeLUTs. Original timings retained; partial body reconstruction and sleep curation documented. Classic/prefab/AI/collider unchanged. Editor896weighted/56actions/8facings/4modes/4palettes/16vanish ticks/6GPU passed;native anchor identical,Classic within1px;compile/currentConsole0errors,noPlay. Art ArtExperiments/BattnelHD/FullSheet-v1; docs Documentation/BattnelRedesignedSprites.md; Validation/BattnelHD. Owner visual review in-game. (Codex,2026-11-27)

- Univern HD generated+integrated Reimagined-only:100poses/100rectangles,8directions,7states,3maskregions/4nativeLUTs. Nativeidle/flaptiming; attack/cast/sleep/recoil reconstruction documented. Classic/prefab/collider/AI preserved;4stageHDcollapse then16nativefade. Editor896weighted/56actions/8LateUpdate/4modes/4palettes/31defeat/6GPU passed;Classicwithin1px/nativehoveranchor,compile0errors. OwnerPlayguard respected, tests resumed outsidePlay. Art `ArtExperiments/UnivernHD/FullSheet-v1/`; docs `Documentation/UnivernRedesignedSprites.md`; evidence `Validation/UnivernHD/`. Owner visual review in game. (Codex,2026-11-27)

- Unicorn HD generated+integrated Reimagined-only:75poses/80rectangles,8directions,7states,3maskregions/4nativeLUTs. Nativeidle/walk/attack timing and4flash+8fade retained; authoredcast/sleep/recoil documented. Classic/prefab/collider/AI unchanged. Editor896weighted/56actions/8LateUpdate/4modes/4palettes/12defeat/6GPU passed; Classicwithin1px,compile/Console0errors,noPlay. Art `ArtExperiments/UnicornHD/FullSheet-v1/`; docs `Documentation/UnicornRedesignedSprites.md`, evidence `Validation/UnicornHD/`. Owner visual review in game. (Codex,2026-11-27)

- Zu HD generated+integrated Reimagined-only:75poses/80rectangles,8directions,7states,3maskregions/4LUTs. Nativehover/attacktiming,authoredcast/sleep/recoil/rearcuration documented;4stageHDdefeat+.5s then16ticknativefade. Classic/paralysisAI/status/collider preserved. Editor896weighted/56actions/8LateUpdate/4modes/4palettes/31defeat/6GPU passed; Classicwithin1px/nativefloatinganchor,compile0errors,noPlay. Art `ArtExperiments/ZuHD/FullSheet-v1/`; docs `Documentation/ZuRedesignedSprites.md`, evidence `Validation/ZuHD/`. Ownerreviewingame. (Codex,2026-11-27)

- Garuda HD generated+integrated Reimagined-only:75poses/80rectangles,8directions,7states,3maskregions/4LUTs. Nativewingflap/sleepchain,authoredcast/recoil and fixedgreenaccent/rearcuration documented. Classic/abductionAI/lift/collider/default16tickfade retained. Editor896weighted/56actions/8LateUpdate/4modes/4palettes/16defeat/6GPU passed; Classicwithin1px,compile0errors,noPlay. Art `ArtExperiments/GarudaHD/FullSheet-v1/`; docs `Documentation/GarudaRedesignedSprites.md`, evidence `Validation/GarudaHD/`. Ownerreviewingame. (Codex,2026-11-27)

- Mandara (requestedMadara) HD generated+integrated Reimagined-only:75poses/80rectangles,8directions,7states,3maskregions/4LUTs. Authoredcast/sleep/recoil/rearhandcuration/goldfamilyapproximation documented. Native6flash+8fade/AIspin/Classic/collider preserved. Editor896weighted/56actions/8LateUpdate/4modes/4palettes/14defeat/6GPU passed; Classicwithin1px,compile0errors,noPlay. Art `ArtExperiments/MandaraHD/FullSheet-v1/`; docs `Documentation/MandaraRedesignedSprites.md`, evidence `Validation/MandaraHD/`. Ownerreviewingame. (Codex,2026-11-27)

- Metal HD generated+integrated Reimagined-only:75poses/80rectangles,8directions,7states,mask/4nativepalettes. Nativewalk/attack timing, authoredcast/sleep/recoil documented. Classic/prefab/collider/AI/default16tickfade preserved. Editor896weighted/56actions/8LateUpdate/4modes/4palettes/16fade/6GPU passed; Classicwithin1px,compile0errors,noPlay. Art `ArtExperiments/MetalHD/FullSheet-v1/`; docs `Documentation/MetalRedesignedSprites.md`, evidence `Validation/MetalHD/`. Ownerreviewingame. (Codex,2026-11-27)

- Grineut HD generated+integrated Reimagined-only:75poses/80rectangles,8directions,7states,3maskregions/4nativepalettes. Authored cast/sleep/recoil documented, native walk/kick reference retained. Classic/prefab/collider/AI/default16tickfade preserved. Editor896weighted/56actions/8LateUpdate/4modes/4palettes/16fade/6GPU passed; Classicwithin1px,compile0errors,noPlay. Art `ArtExperiments/GrineutHD/FullSheet-v1/`; docs `Documentation/GrineutRedesignedSprites.md`, evidence `Validation/GrineutHD/`. Ownerreviewingame. (Codex,2026-11-27)

- Death HD generated+integrated Reimagined-only:75poses/80rectangles,8directions,7states,3maskregions/4nativepalettes. Partial command reconstructions and rear-left curations documented. Classic/prefab/collider/AI/default16tickfade retained. Editor896weighted/56actions/8LateUpdate/4modes/4palettes/16fade/6GPU passed; Classicwithin1px,compile0errors,noPlay. Art `ArtExperiments/DeathHD/FullSheet-v1/`; docs `Documentation/DeathRedesignedSprites.md`, evidence `Validation/DeathHD/`. Ownerreviewingame. (Codex,2026-11-27)

- Glacier HD generated+integrated Reimagined-only:75poses/80rectangles,8directions,7states,4nativepalettes. Complete attack/cast/recoil reconstruction documented; icewallAI/prefab/Classic/default16tickfade preserved. Editor896weighted/56actions/8LateUpdate/4modes/4palettes/16fade/6GPU andalpha/bounds/ZIP passed; Classicwithin1px,compile/Console0errors,noPlay. Art `ArtExperiments/GlacierHD/FullSheet-v1/`; docs `Documentation/GlacierRedesignedSprites.md`, evidence `Validation/GlacierHD/`. Ownerreviewingame. (Codex,2026-11-27)

- Block HD generated and integrated Reimagined-only:70 poses,8directions,7states, native4palettes. Sleep/recoil reconstructed from partial captures, documented. Editor896weighted/56action-directions/8LateUpdate/4modes/4palettes/16fade ticks +6GPU passed, Classic within1px; compile0errors, noPlay. Art `ArtExperiments/BlockHD/FullSheet-v1/`, docs `Documentation/BlockRedesignedSprites.md`, evidence `Validation/BlockHD/`. Owner visual review in game. (Codex,2026-11-27)

- Viper HD generated+integrated Reimagined-only:75bodyposes/8directions/7states(reconstructed coilcharge/sleep/recoil documented),3regionmask/4LUTs.4stageHDcollapse then existing16tickAnimateFade;Classic/poison/egg pickup-drop/collider preserved. Editor896weighted/56action-direction/8LateUpdate/4mode/4palette/31stagedticks +6GPU passed,Classicwithin1px;75alpha/bounds/ZIPCRC,compile0errors/Console0currenterrors,noPlay. Art/GIF/ZIP `ArtExperiments/ViperHD/FullSheet-v1/`; docs `Documentation/ViperRedesignedSprites.md`, evidence `Validation/ViperHD/`. Ownerreviewingame. (Codex,2026-11-27)


- Picket HD generated+integrated Reimagined-only:75bodyposes/8directions/7states(curated walk/reconstructed reach/casting/recoil documented),3regionmask/4LUTs.4stageHDcollapse then existing16tickAnimateFade;Classic/theftAI/itemdrop/collider preserved. Editor896weighted/56action-direction/8LateUpdate/4mode/4palette/31stagedticks +6GPU passed,Classicwithin1px;75alpha/bounds/ZIPCRC,compile0errors/Console0currenterrors,noPlay. Art/GIF/ZIP `ArtExperiments/PicketHD/FullSheet-v1/`; docs `Documentation/PicketRedesignedSprites.md`, evidence `Validation/PicketHD/`. Ownerreviewingame. (Codex,2026-11-27)


- Arachne HD generated+integrated Reimagined-only:90bodyposes/8directions/7states(curated walk/reconstructed roll/curl/recoil documented),3regionmask/4LUTs. Existing AnimateFade now plays4stageHDcollapse before16tickfade;Classic/collider/lift preserved. Editor896weighted/56action-direction/8LateUpdate/4mode/4palette/31stagedticks +6GPU passed,Classicwithin1px;90alpha/bounds/ZIPCRC,compile0errors/Console0currenterrors,noPlay. Art/GIF/ZIP `ArtExperiments/ArachneHD/FullSheet-v1/`; docs `Documentation/ArachneRedesignedSprites.md`, evidence `Validation/ArachneHD/`. Ownerreviewingame. (Codex,2026-11-27)


- Clown HD generated+integrated Reimagined-only:70bodyposes/8directions/7states(curated attack/magic and reconstructed sleep/hit documented),3regionmask/4LUTs. Classic/collider/lift/default16tickfade preserved. Editor896weighted/56action-direction/8LateUpdate/4mode/4palette/16fade ticks +6GPU passed,Classicwithin1px;70alpha/bounds/ZIPCRC,compile0errors/Console0currenterrors,noPlay. Art/GIF/ZIP `ArtExperiments/ClownHD/FullSheet-v1/`; docs `Documentation/ClownRedesignedSprites.md`, evidence `Validation/ClownHD/`. Ownerreviewingame. (Codex,2026-11-27)


- Griffon HD generated+integrated Reimagined-only:60bodyposes/8directions/7states(guardcasting/authoredsleep documented),3regionmask/4LUTs. Classic/prefab/default16tickfade preserved. Editor896weighted/56action-direction/8LateUpdate/4mode/4palette/16fade ticks +6GPU passed, Classicwithin1px;60alpha/bounds/ZIPCRC,compile0errors/Console0currenterrors,noPlay. Art/GIF/ZIP `ArtExperiments/GriffonHD/FullSheet-v1/`; docs `Documentation/GriffonRedesignedSprites.md`, evidence `Validation/GriffonHD/`. Ownerreviewingame. (Codex,2026-11-27)


- Baloon HD generated+integrated Reimagined-only:85bodyposes/8directions/7states(curated intermediates and side-sleep fallback documented),gold/red masks4LUTs; existing spin/drop/fade retained. Editor896weighted/56action-direction/8LateUpdate/4mode/4palette/86defeat ticks +6GPU renders passed, Classicwithin1px.85alpha/bounds/ZIPCRC, compile0errors/Console0currenterrors,noPlay. Art/GIF/ZIP `ArtExperiments/BaloonHD/FullSheet-v1/`; docs `Documentation/BaloonRedesignedSprites.md`, evidence `Validation/BaloonHD/`. Ownerreviewingame. (Codex,2026-11-27)


- Flame HD generated+integrated Reimagined-only:60bodyposes/8directions,7states(nativewalk/attack/guard;idle/sleep/hit/defeatfallbacks documented),2palettefamilies/4LUTs. Classic/prefab/fade unchanged. Editor896weighted/56action-direction/8LateUpdate/4mode/4palette and6GPUpassed,Classicwithin1px;60alpha/hash/ZIPCRC,compile0errors,noPlay. Art/GIF/ZIP `ArtExperiments/FlameHD/FullSheet-v1/`; docs `Documentation/FlameRedesignedSprites.md`,evidence `Validation/FlameHD/`. Ownerreviewingame. (Codex,2026-11-27)


- Cyclone HD generated+integrated Reimagined-only:80poses/8nativeviews/7actions,body palette mask4LUTs. Dash rotation/whirls/SFX and12tickstretch preserved; no per-frameSprite.Create. Editor896weighted/56action-direction/8LateUpdate/4mode/4palette/48dashwind+stretchchecks and6GPUrenderspassed; Classic/HDwithin1px,80alpha/hash/ZIPCRC. Compile0errors, noPlay. Art/GIF/ZIP `ArtExperiments/CycloneHD/FullSheet-v1/`, docs `Documentation/CycloneRedesignedSprites.md`, evidence `Validation/CycloneHD/`. Ownerin-gamevisualreview. (Codex,2026-11-27)


- Manoeva HD full+integrated Reimagined-only:85baseposes/208expandedcels,7actions8directions; compact90sprites/3840x3456/288PPU and3region palettes. Existing fade/SFX/status/frog/disguisestate preserved; Classic/prefab originals unchanged. Editor896weighted/56action-direction/8LateUpdate/4mode/4palette and6GPU checks passed; Classic/HD bounds identical;24TrollGPUregression pixelerror0. Art/GIF/ZIP `ArtExperiments/ManoevaHD/FullSheet-v1/`; docs `Documentation/ManoevaRedesignedSprites.md`, evidence `Validation/ManoevaHD/`. Owner in-game visual review. (Codex,2026-11-27)


- Manoeva HD reduced proposal:9poses/3views from extracted native30_Manoeva0–8, imagegen. Final `ArtExperiments/ManoevaHD/Manoeva-HD-test-v1-aligned.png`1536x1536/512cells/commonbase464; PNGs/GIF/prompt/reference/validation there. Raw crossing-row recrops corrected,9bounds/alpha verified; runtime unchanged. Design for owner review. (Codex,2026-11-27)


- Troll HD integrated Reimagined-only:4equipment sets/200poses,7actions8directions, masks/LUTs with separate body/orange ramps. Enemy/familiar weapon changes and mode reload select correct HD; Classic/prefab originals preserved. Editor4480weighted/280action-facing/40LateUpdate/10mode/20palette/5equipment checks and24GPUrenders passed, noPlay; compile0errors/Console0new. `Documentation/TrollRedesignedSprites.md`, evidence `Validation/TrollHD/`. Owner visual review in game. (Codex,2026-11-27)


- Troll HD complete art:200baseposes/4equipments(unarmed,sword,spiked hammer,bow),320cells/8directions,7authored actions. Four3840x3072PNGs,JSON,200individuals,walk/attack/all-actions GIFs,ZIP/prompts/raw/README in `ArtExperiments/TrollHD/FullSheet-v1/`.320alpha/736sequence/120mirror/2hash/ZIPCRC checks and4Unitydecodes passed, noPlay; compile0errors/Console0new. Runtime unchanged. Future integration needs equipment selection and separated body/orange palette masks; seeREADME. (Codex,2026-11-27)


- Troll HD reduced proposal:12poses/3views for unarmed,sword,spiked hammer,bow generated with imagegen from extracted original references. Transparent PNG/reference/README/validation in `ArtExperiments/TrollHD/`;12cell bounds and alpha passed. Art proposal only, no runtime replacement; body alignment between equipment rows needs locking before full expansion. (Codex,2026-11-26)


- Kewne HD integrated Reimagined-only:100unique poses/8directions/weighted actions, dedicated KewneSpriteView partial, Classic/prefab/portraits preserved. Native4palettes identical;243PPU body/feet registration, town/carry/status/frog-hide/height-lunge retained. Editor896weighted/48action-direction/8LateUpdate/4mode/4palette/3height checks passed, noPlay; compile0errors. Docs `Documentation/KewneRedesignedSprites.md`, results `Validation/KewneHD/`. In-game visual review by owner. (Codex,2026-11-26)


- Temple2 collision:captured walls/pillars MeshCollider+kinematic collision; continuous ramp and railing-top support, downhill slide/uphill walk. Validation86ramp/80rail/29wall-pillar/112uphill/30slide steps passed,noPlay; compile0errors. NewpartialTempleCollision,Movement/RetailTown/Interiors/ClearGenerated hooks. `Documentation/TempleTwoCollision.md`, `Validation/TempleTwo/result.json`. In-game visual review by owner. (Codex,2026-11-26)

- AuraBikeHD floor contact:2–3soft shadows per visible tire, projected onto terrain under each sprite contact point; generic character shadow replaced onlyHD. Camera/pitch follows, jumps fade,Classic restores.1368Editorprojection checks,maxerror0.012px,airborne/Classic passed,noPlay; compile0errors. `Documentation/AuraBikeGroundContact.md`, validation `Validation/AuraBikeHD/GroundContact/`. Visual in-game review still by user. (Codex,2026-11-26)

- AuraBikeHD trike integrated Reimagined-only:32frames/8directions,10FPS wheels, overlay `Resources/Reimagined/Town/AuraBike/Bike`. Loader handlesHDrects/pivots, mode reload and Booster withsameHDart; ClassicBike/Booster/pilot preserved.80Editorchecks passed,noPlay,compile0errors. `Validation/AuraBikeHD/runtime-result.json`. (Codex,2026-11-26)

- Aura Bike HD trike spritesheet:32cels/8directions/4wheel phases,5generated views+3mirrored. Atlas2048×4096alpha/512cells,individualPNGs/JSON/GIF/ZIP/prompts in `ArtExperiments/AuraBikeHD/SpriteSheet-v1/`. Common scale/baseline464, silhouette spread<2%;32cells/12mirrors/sourceSHA/ZIP/Unitydecode validated. Separate sheet; runtime/pilot unchanged. (Codex,2026-11-26)

- Aura Bike HD trike concept: blue/brass motorcycle with1front/2rear wheels, leather saddle and cyan energy core, generated with imagegen in `ArtExperiments/AuraBikeHD/AuraBike-trike-HD-v1.png`. Transparent alpha/bounds/sourceSHA validated; PROMPT/preview/README there. Separate design proposal, no runtime replacement/directional sheet. (Codex,2026-11-26)

- Pulunpa HD installed Reimagined-only: compact3840×2304/60unique384pxposes,7actions/8directions; matching Classic scale/feet. MonsterTurnSpriteView partial handles mode changes, palettes/status/frog guard. Editor896weighted checks/56action-directions/8LateUpdate facings/4mode switches/4palettes/6GPUrenders passed, compile/Console noerrors; noPlay. Details `Documentation/PulunpaRedesignedSprites.md`, validation `Validation/PulunpaHD/`. Original assets/prefab preserved. (Codex,2026-11-26)

- Kewne portrait per line from the original `1C 02 NN` codes: variant 0 for gate/tutorial/hut; Beldo-scene lines use 9/12/11; the important-item floor hint is a Kewne dialogue window with variant 6 (log cleared) — needs test. (Claude, 2026-11-26)
- Pulunpa HD full gameplay sheet:60baseROMposes0–59,7actions×8directions=168cells384px,8064×3072alpha;5nativeviews+3mirrors. Approved9poses reused,51new imagegen poses. PNG/JSON/individuals/action sheets/GIF/ZIP/prompts in `ArtExperiments/PulunpaHD/FullSheet-v1/`.168cells/176sequence entries/sourcehash validated; Unity decode/recompile/Console OK,noPlay. Separate art experiment, runtime unchanged. (Codex,2026-11-26)

- Kewne HD cels renumbered at the owner's request (Accepted frame1/2/3 → game frame0/1/2; the old frame0 stills moved to `Old Files/Portraits - Reimagined antes da troca (2026-11-26)/`); `KewnePortraits.cs` now cycles 0,1,2,1 (supersedes the 1,2,3,2 note below). (Claude, 2026-11-26)
- Pulunpa HD reduced test:9cels/3views generated with imagegen from ROM frames0–8, transparent1536×1536 atlas (512cells), individual frames/GIF/comparison/prompt/validation in `ArtExperiments/PulunpaHD/`. Original SHA preserved; no runtime replacement. Art proposal for user review. (Codex,2026-11-26)

- Kewne HD wing cycles:13poses ×3newtransparent1024x1536cels, frame0stills preserved, generated with imagegen. Runtime cycle1,2,3,2 only Reimagined; preloads small cycle through existing cache and holds last ready cel. Editor validated39decodes/156selections/13Classic guards, no Play;0compile errors. Preview/GIF/ZIP/prompts in `ArtExperiments/KewneWingAnimation/`, validation in `Validation/KewneWings/`. Per-line variant mapping remains open above. (Codex,2026-11-26)

- Roost: sprite arredondado com sombreamento de volume nas três vistas; escala/pivô preservados. Gerador nativo e atlas atualizados; preview antes/depois e validação Unity sem Play em `Validation/Roost/`. Compilação/Console sem erros novos. (Codex, 2026-11-26)

- Kewne HD dialogue portraits â€”13 variants0â€“12 generated with imagegen,1024x1536 transparent PNG, aligned and copied
  to `_Redesigned assets/Portraits/Accepted/` and Reimagined dialogue folder. Variant12 includes sword. Manifest rebuilt;
  Unity decoded all13 and validated style isolation, Classic preserved. Preview/ZIP/prompts/report in
  `ArtExperiments/KewnePortraitSetHD/`; preparation `Tools/prepare_kewne_portraits.py`, Editor validation
  `Validation/KewnePortraits/Validate.cs`. Exact per-line selection remains open above. (Codex, 2026-11-26)

- Okami / blue cape closed-bar sequence â€” already implemented in `TowerGameController.OkamiBar.cs` (commit 4f93a64b); verified by reading, documented in CLAUDE.md â€” needs test. (Claude, 2026-11-26)
- Code index generator `Tools/build_code_index.py` â†’ `Documentation/CODE_INDEX.md`; this file and `AGENTS.md`. (Claude, 2026-11-26)
- Carry sounds from the original (lift 0x511, failed lift 0x510, throw 0x512, put down 0x50C) in town and tower. (Claude, 2026-11-26)
- Prologue/opening videos: Direct audio output everywhere (fixes the AudioSampleProvider overflow) â€” needs test. (Claude, 2026-11-26)
- Decorative pots: coloured pots on the bar tables, liftable/breakable vases at the general store. (Claude, 2026-11-26)

## Checkpoints de sessÃµes

<!-- workflow:ba1c1c54b5c3a32cc8d8 -->
- [complete] Localizar e extrair porquinho giratÃ³rio do restaurante (2026-11-26T15:00:23-03:00)
  - Onde parou: Busca ainda sem identificaÃ§Ã£o confirmada. Ver HANDOFF bloqueado anterior de Claude: captura town nÃ£o inclui porco. Nesta busca: town_objects176PNGs sem porco; TownGeometrytipo0 tem934listas. Candidato6:4faces/page12clut29446, boundsPSX(-72..-8,-8..8,-112..0). Candidato31:1quad/page13clut32330, boundsPSX(-24..24,0,-24..24); identidade nÃ£o confirmada. Preview Validation/pig-candidate-page.png usaVRAMtownmax e nÃ£o confirma paleta. Nenhum asset novo do porco foi instalado.
  - PrÃ³ximo passo: Retomar pela documentaÃ§Ã£o CODE_INDEX e HANDOFF; rastrear callbacks initialize_sprite_six e initialize_object_data_transform_color (object_id6/31), confirmar pÃ¡ginas/CLUT via VRAM nativa; descartar se nÃ£o for porco. Se ausente nos bancos decodificados, obter captura RAM/VRAM com restaurante visÃ­vel antes de extrair. NÃ£o rotular candidatos como porco sem prova.
  - Resolvido em 2026-12-01 (Claude): é a lista 30 do tipo 0 (objeto 95, initialize_object_appearance_with_delay), não os candidatos 6/31. Ver entrada em Open / blocked.
<!-- /workflow:ba1c1c54b5c3a32cc8d8 -->

<!-- workflow:ccc5ff566135ccb1e4f1 -->
- [complete] Hooks e Ã­ndice obrigatÃ³rio do projeto (2026-11-26T15:03:36-03:00)
  - Onde parou: Hooks configurados nas duas raÃ­zes; AGENTS/HANDOFF e CODE_INDEX marcados obrigatÃ³rios; gerador cobre373 C#,83Python e226pastas. Oito testes passaram, comandos JSON e TOML vÃ¡lidos. Documentado em Documentation/AgentWorkflow.md e CLAUDE.md. ConfianÃ§a de hooks depende revisÃ£o manual em /hooks, nÃ£o foi bypassada.
  - PrÃ³ximo passo: UsuÃ¡rio revisar e confiar nos hooks em /hooks no Codex CLI para ativaÃ§Ã£o automÃ¡tica em novas sessÃµes. Regenerar CODE_INDEX ao criar ou renomear scripts; manter checkpoints por tarefa.
<!-- /workflow:ccc5ff566135ccb1e4f1 -->

<!-- workflow:18223ee375490c7f3f74 -->
- [complete] Gerar e testar sprite sheet HD de movimento do Koh (2026-11-26T15:12:01-03:00)
  - Onde parou: ArtExperiments/KohWalkHD: duas folhas64frames, GIFs, relatÃ³rios e PROMPTS.md. v1 preferida pela transparÃªncia; v2 com nÃ©voa residual. MediÃ§Ãµes executadas, identidade e poses conferidas. Tools/check_koh_hd_sheet.py e CODE_INDEX atualizados. Experimento entregue sem integrar ao runtime.
  - PrÃ³ximo passo: Se aprovado o estilo, refinar por direÃ§Ã£o e alinhar pivÃ´s corporais; ainda hÃ¡ variaÃ§Ãµes de passada e proporÃ§Ã£o. Ver PROMPTS.md para limites dos testes.
<!-- /workflow:18223ee375490c7f3f74 -->

<!-- workflow:c17914bf3217f6ead818 -->
- [complete] Refinar Koh com fidelidade estrita ao original (2026-11-26T15:24:04-03:00) SUPERADO pela folha HD guiada do Koh (2026-12-01/02).
  - Onde parou: Nova tentativa imagegen em ArtExperiments/KohWalkHD/koh-faithful-v3.png e prompt em PROMPTS.md. Ainda altera proporÃ§Ãµes da cabeÃ§a e direÃ§Ãµes, especialmente Ãºltima linha; nÃ£o integrada nem considerada fiel. UsuÃ¡rio rejeitou redesign e quer apenas maior qualidade.
  - PrÃ³ximo passo: Usar refinamento controlado sobre pixels/contornos originais, preservando cada pose e proporÃ§Ã£o; geraÃ§Ã£o livre mostrou desvio. NÃ£o reutilizar v1/v2 como referÃªncia.
<!-- /workflow:c17914bf3217f6ead818 -->

<!-- workflow:48f79d5235dbaab70008 -->
- [complete] Corrigir calÃ§a rosto e mochila de Koh HD (2026-11-26T15:32:55-03:00) SUPERADO pela folha HD guiada do Koh (2026-12-01/02).
  - Onde parou: ArtExperiments/KohWalkHD/koh-details-v4.png, walk-preview-v4.gif e consistency-v4.json. CalÃ§a marrom, mochila compacta e rosto mais regular. Base0â€“1px; centro da silhueta frontal deriva25px. Ainda nÃ£o utilizÃ¡vel sem alinhamento e fidelidade facial adicional; sem integraÃ§Ã£o.
  - PrÃ³ximo passo: Refinar rosto para proporÃ§Ãµes originais e alinhar corpo/pivÃ´s por quadro antes de expandir folha. Preservar calÃ§a marrom e cinza apenas sola, mochila verde fiel.
<!-- /workflow:48f79d5235dbaab70008 -->

<!-- workflow:731b4b16869aa3233590 -->
- [complete] Retrato Kewne HD fiel e transparente (2026-11-26T15:35:08-03:00)
  - Onde parou: ArtExperiments/KewnePortraitHD/Kewne_variant0_frame0_hd-v1.png gerado por imagegen com referÃªncia fornecida. Validado1254x1254 RGBA, alpha transparente e sem corte; README contÃ©m prompt e arquivo validation.json contÃ©m medidas. NÃ£o substituiu retrato runtime.
  - PrÃ³ximo passo: Revisar visualmente a fidelidade dos detalhes antes de eventual substituiÃ§Ã£o no redesigned.
<!-- /workflow:731b4b16869aa3233590 -->

<!-- workflow:5d0db9b6dd945e462168 -->
- [complete] Koh sprites: rosto original e roupa pela referÃªncia HD (2026-11-26T15:38:13-03:00)
  - Onde parou: IteraÃ§Ã£o entregue em ArtExperiments/KohWalkHD/koh-details-v5.png com GIF e relatÃ³rio consistency-v5.json. Roupa/acessÃ³rios baseados na referÃªncia HD; cabelo/rosto guiados pelo original.12 poses conferidas, base0/0/2px. Sem integraÃ§Ã£o ao jogo.
  - PrÃ³ximo passo: Revisar visualmente esta iteraÃ§Ã£o; antes de expansÃ£o/uso, alinhar pivÃ´s corporais e validar rosto/cabelo em escala de jogo.
<!-- /workflow:5d0db9b6dd945e462168 -->

<!-- workflow:f3ed322e1ac84e8b0dc6 -->
- [complete] Expandir Koh v5 para spritesheet completa de teste (2026-11-26T15:44:52-03:00)
  - Onde parou: ArtExperiments/KohWalkHD/FullSheet-v1 contÃ©m raw85poses, packed3264x96017x5 cÃ©lulas192px, walk/run GIF, README e atlas-and-validation.json. Original confirmado por SHA256 inalterado. Arte separada e nÃ£o integrada.
  - PrÃ³ximo passo: Testar visualmente ciclos e Ã¢ngulos. Para usar no Editor, configurar recorte192px e pivÃ´s em asset separado; loader atual assume64px. NÃ£o sobrescrever original.
<!-- /workflow:f3ed322e1ac84e8b0dc6 -->

<!-- workflow:1a9f75c79f26bd9ff88b -->
- [complete] Usar Koh HD apenas no redesigned (2026-11-26T15:55:14-03:00)
  - Onde parou: FolhaHD/JSON em Resources/Reimagined/Tower, KohSpriteView seleciona por AssetMode e suporta troca em sessÃ£o.544poses/direÃ§Ãµes, aÃ§Ãµes/equipamentos e cache validados no Editor sem Play/PlayerPrefs; compilaÃ§Ã£o sem erros. OriginalSHA256 intacto. DocumentaÃ§Ã£o/Ã­ndice e Graphify code-only atualizados;6JSONs preexistentes com AST incompleto preservados.
  - PrÃ³ximo passo: Testar visualmente na partida pelo usuÃ¡rio: locomoÃ§Ã£o HD no redesigned, original no clÃ¡ssico; aÃ§Ãµes sem nova folha mantÃªm sprites existentes. Nenhuma configuraÃ§Ã£o manual pendente.
<!-- /workflow:1a9f75c79f26bd9ff88b -->

<!-- workflow:32d515dc6002f0e9de24 -->
- [complete] Corrigir ritmo e passada do Koh redesigned (2026-11-26T16:13:35-03:00)
  - Onde parou: Curadoria por direÃ§Ã£o e cadÃªncia8/10 no JSONHD; KohSpriteView aplica sÃ³ na locomoÃ§Ã£oHD. Classic10/15 e aÃ§Ãµes especiais preservadas. Compilou sem erros; ValidateGait.cs passou taxas medidas,160seleÃ§Ãµes e544poses/direÃ§Ãµes. PrÃ©vias em Validation/KohHD, docs/Ã­ndice atualizados; sem Play/PlayerPrefs.
  - PrÃ³ximo passo: Conferir visualmente na partida. Poses geradas ainda limitam fluidez; para refinamento adicional redesenhar contatos e passagens anatÃ´micas mantendo identidade aprovada.
<!-- /workflow:32d515dc6002f0e9de24 -->

<!-- workflow:f92e330922e1566185cf -->
- [complete] Teste reduzido Koh adolescente magro e roupas largas (2026-11-26T16:19:26-03:00)
  - Onde parou: ArtExperiments/KohWalkHD/koh-teen-v6.png, walk-preview-v6.gif e consistency-v6.json.1448x1086,12poses e alpha transparente verificados; topete alto, tronco fino, roupas folgadas. Sem substituir versÃ£o em uso.
  - PrÃ³ximo passo: UsuÃ¡rio avaliar proporÃ§Ãµes/roupas/topete antes de eventual expansÃ£o; esta variaÃ§Ã£o nÃ£o estÃ¡ integrada ao jogo.
<!-- /workflow:f92e330922e1566185cf -->

<!-- workflow:7113497389106e278b8f -->
- [complete] Koh teste: cabelo volumoso calÃ§a justa colete curto (2026-11-26T16:24:06-03:00)
  - Onde parou: ArtExperiments/KohWalkHD/koh-teen-v7.png, walk-preview-v7.gif e consistency-v7.json.1448x1086 transparente,12poses. Cabelo arredondado/volumoso, calÃ§a ajustada, colete curto; sem alterar versÃ£o em uso.
  - PrÃ³ximo passo: UsuÃ¡rio avaliar esta variaÃ§Ã£o antes de eventual expansÃ£o ou integraÃ§Ã£o.
<!-- /workflow:7113497389106e278b8f -->

<!-- workflow:7a90c111266be0f083f5 -->
- [complete] Koh teste cabelo original reconstruÃ­do e barra da calÃ§a (2026-11-26T16:28:12-03:00)
  - Onde parou: ArtExperiments/KohWalkHD/koh-teen-v8.png, walk-preview-v8.gif, consistency-v8.json; base careca e referÃªncia5vistas originais preservadas. Cabelo refeito em segunda etapa, colete mantido, dobra pequena da barra sobre bota.1448x1086 transparente12poses; sem runtime.
  - PrÃ³ximo passo: UsuÃ¡rio revisar cabelo reconstruÃ­do; manter colete aprovado e usar esta base se houver nova iteraÃ§Ã£o.
<!-- /workflow:7a90c111266be0f083f5 -->

<!-- workflow:5df2c692f523a00a941b -->
- [complete] Koh teste cabelo original e contorno escuro (2026-11-26T16:39:06-03:00)
  - Onde parou: v9 intermediÃ¡ria e final ArtExperiments/KohWalkHD/koh-teen-v10-dark-outline.png. Pequena elevaÃ§Ã£o direita anatÃ´mica do cabelo; contorno mais escuro mantendo roupa branca.1448x1086 transparente12poses; GIF e relatÃ³rio v10. InspeÃ§Ã£o fundo escuro e medidas de borda concluÃ­das; nenhum asset runtime alterado.
  - PrÃ³ximo passo: UsuÃ¡rio avaliar assimetria e contorno antes de eventual expansÃ£o/integraÃ§Ã£o. Preservar referÃªncia original como autoridade do cabelo.
<!-- /workflow:5df2c692f523a00a941b -->

<!-- workflow:ab006f94f499d2007d6f -->
- [complete] Koh teste limpeza braceletes mochila e camisa (2026-11-26T16:43:50-03:00)
  - Onde parou: ArtExperiments/KohWalkHD/koh-teen-v11.png, walk-preview-v11.gif e consistency-v11.json. JunÃ§Ãµes braÃ§os limpas via imagegen, mochila clara, camisa branca;1448x1086transparente12poses, inspeÃ§Ã£o fundo escuro. Sem substituiÃ§Ã£o runtime.
  - PrÃ³ximo passo: UsuÃ¡rio revisar junÃ§Ãµes e cores; manter cabelo/contorno aprovado em novas iteraÃ§Ãµes.
<!-- /workflow:ab006f94f499d2007d6f -->

<!-- workflow:37a2f3814f9bf5342f5b -->
- [complete] Koh teste braceletes originais botas e passada aberta (2026-11-26T16:47:03-03:00)
  - Onde parou: ArtExperiments/KohWalkHD/koh-teen-v12.png, walk-preview-v12.gif e consistency-v12.json; braceletes maiores detalhados, botas maiores e apoios ajustados.1448x1086transparente12poses; inspeÃ§Ã£o fundo escuro concluÃ­da, cabelo/cores preservados. Sem runtime.
  - PrÃ³ximo passo: UsuÃ¡rio revisar braceletes/botas e separaÃ§Ã£o dos pÃ©s antes de eventual expansÃ£o; continuidade anatÃ´mica da passada ainda precisa avaliaÃ§Ã£o.
<!-- /workflow:37a2f3814f9bf5342f5b -->

<!-- workflow:00aff42e40f5ff08bca3 -->
- [complete] Gerar folha completa do Koh v12 aprovado com diagonais (2026-11-26T16:55:30-03:00)
  - Onde parou: ArtExperiments/KohWalkHD/FullSheet-v12/Koh-v12-full-8directions.png3264x1536,17x8cÃ©lulas192px,136poses. Fontes separadas, GIFs walk/run, prompts/README e atlas JSON. Recortes reais corrigidos; alpha136cÃ©lulas e limites verificados. Tools/pack_koh_directional_atlas.py/Ã­ndice atualizados. Sem substituir runtime.
  - PrÃ³ximo passo: UsuÃ¡rio revisar ciclos/diagonais. IntegraÃ§Ã£o futura requer adaptar loader5linhas para8; nÃ£o sobrescrever original.
<!-- /workflow:00aff42e40f5ff08bca3 -->

<!-- workflow:d6db6177bafec1c4eb01 -->
- [complete] Corrigir animaÃ§Ã£o parcial Koh dentro do jogo (2026-11-26T17:17:45-03:00)
  - Onde parou: Runtime redesenhado atualizado para v12/136poses8direÃ§Ãµes; reproduÃ§Ã£o sequencial completa sem tabelas4poses.544combinaÃ§Ãµes com coluna/linhaexata, ataque/lift/cache,8direÃ§Ãµes equipamento/level-up passaram; compilou e Console sem novos erros, semPlay/PlayerPrefs. Originalhash preservado. Docs/Ã­ndice/Graphifycode-only atualizados; seisJSONs nÃ£o relacionados mantiveram AST anterior.
  - PrÃ³ximo passo: UsuÃ¡rio conferir na partida a animaÃ§Ã£o completa. NÃ£o hÃ¡ configuraÃ§Ã£o manual; Classic original preservado. Eventual falta de fluidez anatÃ´mica da arte Ã© separada da seleÃ§Ã£o de quadros agora validada.
<!-- /workflow:d6db6177bafec1c4eb01 -->

<!-- workflow:9209407175ff31d834af -->
- [complete] Gerar13retratos Kewne conforme HANDOFF (2026-11-26T18:04:35-03:00)
  - Onde parou: 13PNG1024x1536transparentes gerados/alinhados/instalados Accepted e Media/Reimagined;12espada. Fontes/prompts/contato/ZIP/validaÃ§Ãµes/backups em ArtExperiments/KewnePortraitSetHD. Unitydecodificou13, pathsstyleisolados e Classicpreservado, compilaÃ§Ã£o/Console sem erros, semPlay/PlayerPrefs. Manifesto/docs/HANDOFF/Ã­ndice atualizados; arteemDone recently.
  - PrÃ³ximo passo: AssociaÃ§Ã£o factual de variantes por fala permaneceaberta noHANDOFF: cÃ³digo usa0porpadrÃ£o, IDs nativos nÃ£o fornecem mapping por linha. Retratos sÃ£o estÃ¡ticos, semcamadasopcionais de asa/cauda.
<!-- /workflow:9209407175ff31d834af -->

## Checkpoints de sessões

<!-- workflow:fdb910d3798524411649 -->
- [complete] Melhorar aparência 3D do Roost (2026-11-26T18:09:55-03:00)
  - Onde parou: Gerador e atlas refinados com formas arredondadas e sombreamento; três vistas e baseline50 validados. Unity configurou sprite em objeto inativo, recompile0erros/Console0novos. Comparação Validation/Roost/comparison.png; CLAUDE/HANDOFF/índice atualizados.
  - Próximo passo: Conferir aparência na partida pelo usuário; sem pendência de implementação.
<!-- /workflow:fdb910d3798524411649 -->

<!-- workflow:6caf0490bfd41579cda5 -->
- [complete] Animar asas das13poses do Kewne HD (2026-11-26T18:38:04-03:00)
  - Onde parou: 39frames1–3 gerados com imagegen, recortados/alinhados e instalados sóReimagined/Accepted;13frame0 e Classic preservados por hash. Ciclo1,2,3,2 integrado sem alterar seleção por fala. Editor39decodes/156seleções/13Classic guards, compile0erros/Console0novos; warning UAC0005 preexistente. GIF/ZIP/prompts/relatórios em ArtExperiments/KewneWingAnimation; docs/índice/grafo atualizados.
  - Próximo passo: Conferir visual em partida pelo usuário. Mapeamento nativo de variante por fala continua pendência separada no HANDOFF; nenhuma pendência desta geração/animação.
<!-- /workflow:6caf0490bfd41579cda5 -->

<!-- workflow:ab50d0b767aab36a739a -->
- [complete] Spritesheet reduzida HD de teste do Pulunpa (2026-11-26T18:49:30-03:00)
  - Onde parou: Imagegen gerou9poses3x3; atlas1536x1536/células512, PNGs/GIF/comparação/prompt/relatório em ArtExperiments/PulunpaHD.9células alpha<=1/255nos cantos, margens/base464 e hashoriginal validados. A falha de checagem estrita era alpha1/255 em1canto após resampling (não baseline), corrigida tolerância, sem repintar arte. README/CLAUDE/HANDOFF/índice prontos; runtime intacto.
  - Próximo passo: Usuário revisar a proposta visual antes de expandir ou integrar.
<!-- /workflow:ab50d0b767aab36a739a -->

<!-- workflow:7fd62f90dc1c7c38abb3 -->
- [complete] Expandir Pulunpa HD aprovado para spritesheet completa (2026-11-26T19:03:52-03:00)
  - Onde parou: 60poses-base (9aprovadas+51novas imagegen),7ações em5direções+3espelhadas,168células384/8064x3072. Atlas/JSON/PNG512/GIF/ZIP16MB/prompts/docs em ArtExperiments/PulunpaHD/FullSheet-v1.168células/176entradas/ticks/hashoriginal/ZIPCRC validados; Unitydecode/recompile/Console semerros. Runtime intacto, semPlay. Índice/CLAUDE/HANDOFF atualizados.
  - Próximo passo: Revisão visual pelo usuário; integração só quando solicitada. A folha cobre7ações do personagem na paleta verde aprovada; efeitos/partes adicionais do banco bruto não são estados novos desta folha.
<!-- /workflow:7fd62f90dc1c7c38abb3 -->

<!-- workflow:5e577c53a9b52dfd44eb -->
- [complete] Integrar Pulunpa HD somente redesigned (2026-11-26T19:24:48-03:00)
  - Onde parou: Instalado atlasHDcompact3840x2304/60cels384 somenteReimagined, loader7ações/8direções com paletas/status/modos eguarda de sapo.896weighted/56action-directions/8LateUpdate/4mode switches/4palettes/6GPUrenders validados semPlay; escala/pés conferemClassic, originalSHA preservado. Compilação/Console semerros. Docs/índice/grafo atualizados.
  - Próximo passo: Pulunpa já utilizaHD no redesigned. Usuário conferir visual em sua partida; nenhuma configuração ou instalação manual pendente.
<!-- /workflow:5e577c53a9b52dfd44eb -->

<!-- workflow:646499b19dbb61f3d10e -->
- [complete] Gerar AuraBike HD como moto triciclo (2026-11-26T19:28:34-03:00)
  - Onde parou: Imagegen gerou proposta1254x1254RGBA em ArtExperiments/AuraBikeHD/AuraBike-trike-HD-v1.png:1roda dianteira/2traseiras, azul/latão/couro/núcleociano; roda distante parcialmenteoculta. Alpha63,4%zero, margens e SHAoriginal conferidos. Prompt/README/preview/validation salvos, CLAUDE/HANDOFF atualizados; compile/Console0erros. Runtime não modificado.
  - Próximo passo: Proposta entregue para avaliação visual; folha direcional/integração dependem da escolha deste desenho pelo usuário.
<!-- /workflow:646499b19dbb61f3d10e -->

<!-- workflow:a745a317b3df68a1fcf8 -->
- [complete] Spritesheet do triciclo AuraBikeHD aprovado (2026-11-26T19:39:43-03:00)
  - Onde parou: 32cels512,8direções/4fases,20geradosimagegen+12espelhos; atlas2048x4096PNG/JSON/32PNGs/GIFs/ZIP/prompts em ArtExperiments/AuraBikeHD/SpriteSheet-v1. Escala comum/base464; variação silhueta<2%;32células/12espelhos/alpha/metadados/SHAaprovado/ZIPCRC validados comPillow. Compilação/Console semerros. TesteUnity abortou guard NoPlay porque ownerestavaPlay; não foi testado emjogo nem alteradoestado. Docs/índice/HANDOFF atualizados.
  - Próximo passo: Spritesheet entregue. Integração com AuraBikeSpriteView e piloto não foi solicitada nesta tarefa; desenho/atlas original e runtime preservados.
<!-- /workflow:a745a317b3df68a1fcf8 -->

<!-- workflow:56760445405997a55283 -->
- [complete] Nico ciúmes da Selfi: rota destravada (2026-11-27T00:58:18-03:00)
  - Onde parou: TowerGameController.NicoStory.cs; StoryActors.cs
  - Próximo passo: Usuário testar em Play
<!-- /workflow:56760445405997a55283 -->

<!-- workflow:f3a8db5b261b58793343 -->
- [complete] Generate reusable RemainingResidentsHD Unity Editor validation snippets and checker (2026-11-30T11:47:56-03:00)
  - Onde parou: Created Validation/RemainingResidentsHD/{Import,Validate,Render,SpawnRoutes}.cs and Tools/check_remaining_npcs_hd.py. Python AST syntax check passed; executing the checker stopped at missing local numpy dependency. No Unity validation run per task.
  - Próximo passo: Root should run the four Editor snippets after all 73 banks are generated, then run Tools/check_remaining_npcs_hd.py in the project validation environment.
<!-- /workflow:f3a8db5b261b58793343 -->

<!-- workflow:1ae0935ab0b1e355c014 -->
- [complete] Add isolated Editor validation snippet for minigame resident HD aliases and real routes (2026-11-30T11:55:15-03:00)
  - Onde parou: Added Validation/RemainingResidentsHD/Minigames.cs. It requires all 9 source aliases, imports RGBA32+mips, asserts native 128/HD432 and 3 native clips, exercises Casino/Arcade helper mappings for every NPC ID, checks all weighted frames, four art-mode swaps and effective sprite pivots, then renders all directions in Classic/Reimagined and enforces <=2px alpha-bound error. No Unity run.
  - Próximo passo: Root should run this snippet after SlotAttendant HD generation completes; it fails explicitly while any of the nine aliases is absent.
<!-- /workflow:1ae0935ab0b1e355c014 -->

<!-- workflow:e6f7dde630debca71d7d -->
- [complete] Implement ArcadeVisitorArtView adapter for HD visitor visual (2026-11-30T13:03:52-03:00)
  - Onde parou: Created only Assets/AzureDreams/Scripts/ArcadeVisitorArtView.cs. Adapter caches and restores original renderer state, toggles TownHumanoidView, uses the ArcadeVisitor overlay through AssetMode.Load, attaches a local-identity RetailTownResidentSpriteView only when both assets load, routes locomotion, and handles style/enable lifecycle including fail-safe missing art. No Unity run per task.
  - Próximo passo: Root can wire Configure() into arcade visitor creation and validate in Editor.
<!-- /workflow:e6f7dde630debca71d7d -->

<!-- workflow:7c41790dddf363ed4406 -->
- [complete] Create EditMode snippet for Arcade Visitor HD adapter (2026-11-30T13:06:11-03:00)
  - Onde parou: Created Validation/VisitorHD/Validate.cs only. It guards NoPlay, imports/configures the generated 3456x1296 HD texture, instantiates NPC_ArcadeVisitor inactive, manually invokes view lifecycle where needed, tests Classic no-child behavior, all native weighted frames/directions, four mode swaps, original renderer/humanoid restoration, locomotion routing, pivot stability, Configure idempotence, and NPC transform/id preservation. Writes runtime-result.json and restores style with save=false.
  - Próximo passo: Root can run Unity script eval once ArcadeVisitor atlas/JSON generation is complete.
<!-- /workflow:7c41790dddf363ed4406 -->

<!-- workflow:adc581845350d85a8a69 -->
- [complete] Create Editor preview capture snippet for Cherrl window prefab baseline (2026-11-30T13:14:54-03:00)
  - Onde parou: Created Validation/CherrlWindow/Capture.cs only. It guards NoPlay, clones only MonsbaiyaTextured, sets requested position/scale, assigns isolated copies of TownCaptured materials, disables scripts on the clone, previews at requested camera framing, writes baseline.png, and cleans up preview resources/materials/clone in finally. No Unity run.
  - Próximo passo: Root can run the statement block through Editor script eval and inspect baseline.png.
<!-- /workflow:adc581845350d85a8a69 -->

<!-- workflow:2b86047022233d5457b0 -->
- [complete] Implement Cherrl window facade repair partial (2026-11-30T13:25:12-03:00)
  - Onde parou: Added TowerGameController.CherrlFacade.cs with anchor/drop origin, guarded exact 8-triangle front-plane extraction across town mesh filters into cloned meshes, source-renderer texture lookup for the two stone materials, dark recessed backing, stone jamb/sill/header and depth reveals, and identity-world generated mesh root with full cleanup tracking. No collision, Update, or shared mesh mutation.
  - Próximo passo: Root to compile and inspect the repaired facade preview.
<!-- /workflow:2b86047022233d5457b0 -->

<!-- workflow:91e1184197e93afe65db -->
- [complete] Create EditMode validation snippet for repaired Cherrl facade (2026-11-30T13:30:22-03:00)
  - Onde parou: Validation/CherrlWindow/Validate.cs now checks base top at y=1.50 and detects positive XY overlap among same-depth front quads to guard z-fighting, in addition to the earlier eight-triangle/shared-mesh/geometry/anchor/idempotence checks. No Unity execution.
  - Próximo passo: Root to compile and execute the Editor statement block.
<!-- /workflow:91e1184197e93afe65db -->

<!-- workflow:c12889fa0c589c4add9e -->
- [complete] Replace primitive bowling pins with original native sprites and add validation snippet (2026-11-30T15:17:23-03:00)
  - Onde parou: Modified TowerGameController.Bowling.cs to use ArcadeOriginalSpriteView loaded from Town/Minigames/BowlingPins, root scale .55, hit clip once at knock, idle on reset, and no physical root rotation for billboard pins. Added Validation/MushroomHD/Validate.cs with NoPlay, HD import settings, reflection-based all-clip weighted frames, four style swaps, and inactive actual SetupBowling route checks for 16 HD sprites and zero primitive parts. No Unity run.
  - Próximo passo: Root to run validation and compile in Editor.
<!-- /workflow:c12889fa0c589c4add9e -->

- [needs test] (guarda de null adicionada em TickBowlingBall: lane/Ball/Pins nulos -> ResetBowling) Console durante correção Shiela reportou NullReference em TickBowlingBall Bowling.cs:381, HandleBowlingInput:251. Arquivo não alterado; investigar separadamente sem dirigir partida. (Codex,2026-11-30)

<!-- workflow:92dd4d6c93363a1e388a -->
- [complete] Restaurant scene isolated validation fixture (2026-11-30T18:27:24-03:00) CONCLUÍDO em 2026-11-30 (Validation/RestaurantBillScenes).
  - Onde parou: Read project notes/index; inspecting RestaurantBillScenes.cs and preparing Validation/RestaurantBillScenes/Validate.cs
  - Próximo passo: Run no-play isolated script eval; inspect and record result.json
<!-- /workflow:92dd4d6c93363a1e388a -->

<!-- workflow:c48697a1b29942176606 -->
- [complete] Fixture do prefab Ghosh (2026-11-30T23:12:04-03:00)
  - Onde parou: Validation/GhoshSharpness/Prefab.cs criado; cinco assertions para legado, unico renderer, idempotencia e troca Classic/Reimagined
  - Próximo passo: Root deve executar snippet no Unity fora Play e inspecionar prefab-result.json
<!-- /workflow:c48697a1b29942176606 -->

<!-- workflow:fe66acf145bf3bdd9a4f -->
- [complete] Fixture validacao dos icones save HD (2026-11-30T23:18:32-03:00)
  - Onde parou: Validation/SaveIconsHD/Validate.cs cobre importacao,9 icones,4 trocas,cache/fallback/indices invalidos, sem salvar jogo
  - Próximo passo: Root executar a fixture no Unity fora Play e inspecionar result.json
<!-- /workflow:fe66acf145bf3bdd9a4f -->

<!-- workflow:d009cf16a44d1704159f -->
- [complete] Title crystal and title menu validation (2026-12-01T10:09:29-03:00)
  - Onde parou: Created Validation/TitleCrystalHD/Validate.cs and ran it in the Editor outside Play; 3584x1024 HD atlas and 448x128 native atlas passed 8x dimensions, 14-cell UV layout, 7x4-tick native/runtime timing, four style loads/refreshes, three-option menu and invalid option guard; result saved to Validation/TitleCrystalHD/result.json. Graphify query could not run because uv trampoline failed to canonicalize script path.
  - Próximo passo: No remaining validation work in this fixture.
<!-- /workflow:d009cf16a44d1704159f -->

<!-- workflow:e36edc53aafe18c6eee4 -->
- [complete] Tower water overlay validation fixture (2026-12-01T10:25:30-03:00)
  - Onde parou: Created and ran Validation/TowerElementsHD/Water.cs in Unity Editor outside Play. All 26 HD/native atlas pairs imported and checked, 104 style loads/materials and refresh offset retention passed; scrolling matched 16 native two-pixel updates; UpdateRetailWater allocated 0 bytes across 256 direct calls; 8 GPU previews passed and saved to Validation/TowerElementsHD/water-preview.png; report in water-result.json. Graphify query still fails because uv trampoline cannot canonicalize its script path.
  - Próximo passo: No additional water validation work in this fixture; root can run final project compile/Console after tower elements are complete.
<!-- /workflow:e36edc53aafe18c6eee4 -->

<!-- workflow:6a750ffa0742f7446b67 -->
- [complete] Corrigir prévia e altura dos obstáculos HD (2026-12-01T10:36:06-03:00)
  - Onde parou: PreviewRenderUtility.DrawMesh gerou 4 renders (2 ângulos x 2 estilos); malhas HD da rocha e do gelo com piso Y=0; shader 0 erros; removidos 2 objetos Plane e 2 Preview light que eram duplicatas dos dois ciclos de preview anteriores
  - Próximo passo: Sem próxima etapa para esta subtask; resultado em Validation/TowerElementsHD/obstacles-gpu.png e obstacles-gpu.json
<!-- /workflow:6a750ffa0742f7446b67 -->

<!-- workflow:a6bf6a5c4dfb8d0fc72d -->
- [complete] Auditar texturas efetivamente usadas pelas cenas de interiores para catálogo HD (2026-12-01T10:43:24-03:00)
  - Onde parou: Gerado ArtExperiments/InteriorObjectsHD/scene-textures.json com 42 cenas, 1510 texturas únicas, hashes SHA-256, mappings GUID->paths e grupos de página; zero referências pendentes. A varredura leu metadados do Unity e bytes apenas das texturas referenciadas.
  - Próximo passo: Root pode filtrar os grupos page_149 compartilhados e page_21/22 para escolher assets-alvo HD; o contact sheet opcional não foi gerado porque Pillow não está instalado.
<!-- /workflow:a6bf6a5c4dfb8d0fc72d -->

<!-- workflow:ccc3f70ad0b0a1ae9531 -->
- [complete] Town interior HD furniture texture selection (2026-12-01T11:22:48-03:00)
  - Onde parou: Partial runtime integrates AssetMode.Load overlays and style refresh for cloned materials; fixture passes 777 overlays/material assets and 6,044 material selection checks across four mode refreshes. Full-room rerender after shader alpha/fade correction passes 8 style views with geometry/materials; GPU alpha-clip check passes on a mixed-alpha real HD atlas and shows both background-through-holes and opaque atlas pixels. Outputs Validation/InteriorObjectsHD/rooms-full-geometry.png, rooms-furniture-closeup.png, alpha-clip-gpu.png and corresponding JSON.
  - Próximo passo: No remaining work in this subtask; parent handles final docs/index/graph and overall review.
<!-- /workflow:ccc3f70ad0b0a1ae9531 -->

<!-- workflow:64dd3ce1590e5328b63d -->
- [complete] Restaurant dish real-art preview fixture (2026-12-01T11:22:48-03:00)
  - Onde parou: Validation/RestaurantDishesHD/Render.cs passed 15 real dishes x Classic/Reimagined x 2 angles (4 GPU renders), all aligned on tabletop y=.78; preview inspected.
  - Próximo passo: No remaining work in this subtask; parent handles final docs/index/graph and overall review.
<!-- /workflow:64dd3ce1590e5328b63d -->

<!-- workflow:b6d78fc99c3b484afbc6 -->
- [complete] Interior object, floor and wall HD preview validation (2026-12-01T11:34:37-03:00)
  - Onde parou: Generated 42-scene inventory (material texture, UV/world bounds, spatial bins) and six-room overhead Classic overview. Correctly reveals Temple2 pillars, MonsterShop cages, Temple table, Fortune room, library planters, and theater interior; output Validation/InteriorDetailsHD/requested-rooms-classic.png. Need add targeted UV-aware closeups, 42-room overview, and style validation after root installs overlays.
  - Próximo passo: Generate targeted Classic/HD close-up renderer from selected object UV boxes and local geometry; create all-interior style validator checking AssetMode paths/textures and geometry/UV stability; run after root confirms textures installed.
<!-- /workflow:b6d78fc99c3b484afbc6 -->

<!-- workflow:b46e2a7feec46b518cbb -->
- [complete] Auditar pisos e paredes UV das 42 cenas de interiores para preparação de texturas HD (2026-12-01T11:38:06-03:00)
  - Onde parou: Gerado ArtExperiments/InteriorSurfacesHD/interior-floor-wall-uv-catalog.json com 42 geometrias, 84,478 triângulos classificados por normal, altura, plano, tile UV 32x32, page/CLUT e paleta; incluídos 414 CLUTs-fonte, zero ausências. Theater stage floor candidato: surface25 no topo y=3.25, page22 CLUT29326, tile UV (1,5), bounds x9..14.625 z15..24.625; superfícies 25 y3 e 29 y3 mantidas como variantes/overlays. Contato visual gerado.
  - Próximo passo: Root pode selecionar as fontes/paletas e gerar as texturas HD; fazer uma inspeção no Editor da cena do teatro para confirmar o patch visual antes de substituir o piso.
<!-- /workflow:b46e2a7feec46b518cbb -->

- Mapeamento e fixtures de interiores dos subagentes concluídos pelo root após interrupção deles: referências corrigidas, 42salas/7objetos/palco confirmado validados; evidência final nos relatórios Validation/InteriorDetailsHD de2026-12-01. Não usar o primeiro candidato y3 como palco.

<!-- workflow:f7a9153b04dd1eb59e03 -->
- [complete] Inventariar texturas das fachadas e telhados da cidade para redesign HD (2026-12-01T12:22:03-03:00)
  - Onde parou: Gerado ArtExperiments/BuildingExteriorsHD/inventory.json: prefab MonsbaiyaTextured e 123 materiais/texturas reais GUID-resolvidos; min 125 CLUTs e max 155; 42 capturas variantes de edifício com 578 nomes CLUT únicos e grupos/UV32 de OBJ; 88 texturas Construction hash-comparadas; colisões entre variantes catalogadas. Nenhuma referência ausente.
  - Próximo passo: Usar inventory.json para selecionar atlases a redesenhar; preserve os caminhos Construction para quatro conteúdos diferentes de town_max e 16 diferentes de town_min; verificar Unity antes de integrar qualquer atlas.
<!-- /workflow:f7a9153b04dd1eb59e03 -->

<!-- workflow:6920372babb579c7fe5e -->
- [complete] Auditar texturas efetivas em _retailTownMaterials no runtime da cidade (2026-12-01T12:39:47-03:00)
  - Onde parou: Gerado ArtExperiments/BuildingExteriorsHD/runtime-materials.json: arrays de 125 refs em Monsbaiya, ReimaginedDemo e MonsterTower (mesmo conjunto), 125/125 materiais resolvidos, 125 texturas resolvidas, zero missing; cada caminho nativo presente exatamente no inventory.json e material names compatíveis com materiais do prefab.
  - Próximo passo: Inventory já cobre integralmente as textures do material replacement; não precisa acrescentar entradas de identidade.
<!-- /workflow:6920372babb579c7fe5e -->

<!-- workflow:78c1c355c4d4424822d3 -->
- [complete] Factual UV and ramp bounds audit for FountainPlazaHD (2026-12-01T12:56:37-03:00)
  - Onde parou: ArtExperiments/FountainPlazaHD/uv-inventory.json; fountain.bytes ramp slope x57..60 z78..80; town_min slope page_13_clut_30147 tile(4,7) x63..68 z68..73
  - Próximo passo: Root/CSharp agent visually verifies which candidate is the plaza access ramp before applying HD art.
<!-- /workflow:78c1c355c4d4424822d3 -->

<!-- workflow:608a8b743f79a5e8ed5c -->
- [complete] Create isolated TshirtStallHD Unity validation fixture (2026-12-01T18:04:26-03:00)
  - Onde parou: Validation/TshirtStallHD/Validate.cs created; root reports fixture executed successfully and result is in Validation/TshirtStallHD/result.json. No Unity run performed by this agent.
  - Próximo passo: No remaining work for this subtask.
<!-- /workflow:608a8b743f79a5e8ed5c -->

<!-- workflow:a47bef363d27904dd921 -->
- [complete] Create OctopusStallHD Edit Mode validation fixture (2026-12-01T18:14:39-03:00)
  - Onde parou: Created Validation/OctopusStallHD/Validate.cs; fixture validates importer settings/dimensions, Configure idempotence, mode and Ready texture refresh, mesh/UV stability, dumpling tray topology, pure collision rect footprints and shop source guard. Parent will execute fixture/render.
  - Próximo passo: No remaining work for this subtask.
<!-- /workflow:a47bef363d27904dd921 -->

<!-- workflow:7d4d8f37509089c7484b -->
- [complete] Implement streamed HD casino reel art with safe readback and Edit Mode fixture (2026-12-01T18:28:59-03:00)
  - Onde parou: Implemented TowerGameController.CasinoHdArt.cs, minimal hooks in Casino.cs and AssetMode.cs, and Validation/CivicMinigameHD/Slots.cs. Edit Mode fixture and Editor compile/render remain for parent; this agent did not run Unity.
  - Próximo passo: Parent should run unity recompile, then execute Slots.cs and inspect isolated reel rendering and result JSON.
<!-- /workflow:7d4d8f37509089c7484b -->

<!-- workflow:86b6b0cb6c9f3f0b8078 -->
- [complete] Fix native source resolution and interior style update order for casino HD reels (2026-12-01T18:36:42-03:00)
  - Onde parou: TownInteriorScene now exposes its cached native surface texture and emits an after-refresh event; casino slot setup uses the native cache and listens after interior material application. Slots.cs now adds cached-source, GPU-only HD readback, canonical path, callback ordering, style/state/prize checks. Unity validation remains parent-owned.
  - Próximo passo: Parent should compile and run Validation/CivicMinigameHD/Slots.cs; inspect HD source resolution and render.
<!-- /workflow:86b6b0cb6c9f3f0b8078 -->

<!-- workflow:99cf8fd7da925074c0d1 -->
- [complete] Fix reflection and Unity reference warnings in CivicMinigameHD Slots fixture (2026-12-01T18:37:50-03:00)
  - Onde parou: Only Validation/CivicMinigameHD/Slots.cs changed: nonpublic event accessors invoked explicitly and Texture2D references cast for comparisons; classic output size asserted.
  - Próximo passo: Parent to rerun the fixture in Unity.
<!-- /workflow:99cf8fd7da925074c0d1 -->

<!-- workflow:bf0a37da361c742fa541 -->
- [complete] Convert CivicMinigameHD fixtures to eval scripts and improve GPU captures (2026-12-01T18:52:01-03:00)
  - Onde parou: Converted Props.cs and RenderProps.cs to standalone eval statement blocks with Edit Mode guards. Props winding skips degenerate pole triangles and uses BowlingBallHdView. RenderProps builds additive isolated scene, captures general Classic/Reimagined PNGs and elevated oblique roulette PNGs, preserves selection, restores active scene/RenderTexture, and cleans objects/materials/views. Updated Slots.cs with selected-canvas dimension assertions. Parent executes capture.
  - Próximo passo: Parent should run RenderProps.cs and inspect props-roulette-top Classic/Reimagined outputs.
<!-- /workflow:bf0a37da361c742fa541 -->

<!-- workflow:2405e1a5aaf4547b3381 -->
- [complete] Isolate town-HD atlas regression in GPU captures (2026-12-01T18:54:19-03:00)
  - Onde parou: RenderTownIsolated.cs generated town-task-atlases-only.png and result JSON in Edit Mode. Fixed top-down manifest patch Y to Unity bottom-up indexing and sRGB handling. Results isolate 14 town atlases/17 patches.
  - Próximo passo: Root inspect image and decide whether observed bridge defects are pre-existing streamed atlas pixels outside current patch rectangles.
<!-- /workflow:2405e1a5aaf4547b3381 -->

- [needs test] General store clothes: vest/jacket/trousers/shoes are no longer placed as primitives in Koh's house (decomp town_map_mod_yorozu_item: goods types 24-27 hit the default branch and are never placed) and the purchase message is just "Thank you very much!". No script that changes Koh's look was found. (Claude, 2026-12-01)
- [needs test] Ghosh swimsuit portrait now points straight at the retail Ghosh_variant2_frame0 (the HD file never existed -> 404 warning). (Claude, 2026-12-01)
- [needs test] Race Nyuels: PlaceNyuelRacers adds the town height map under each racer (they floated). Heads clipping the bridge NOT separately handled; recheck. (Claude, 2026-12-01)
- [needs test] Colliders added: hospital 1/2, Cherrl house, bar, bowling alley (InteriorColliderRooms) and slot machine+screens (InteriorExtraSolids, casino_1). Rect values measured from geometry.json top-down; check doors/switch at 17.5,13.5. Rhodes: butler (18,17), Ghosh (19,11). (Claude, 2026-12-01)

<!-- workflow:201f951398806a8118e3 -->
- [complete] Integrate HD General Store home goods and style-aware cache/rendering (2026-12-01T19:52:55-03:00)
  - Onde parou: Implemented AssetMode-aware home goods sprites/mesh materials, wallpaper path switching, animation-preserving view frame refresh, icon cache invalidation, normalized music box sprite PPU/release behavior, house-2 wallpaper fallback, Edit Mode validation and isolated sprite render. Parent reports Validate PASS (14 atlases × 4 style swaps, 24 mesh/rank cases, 42 wallpaper pairs, MusicBox) and clean render/compile.
  - Próximo passo: No remaining work for this subtask; parent is updating project docs/HANDOFF.
<!-- /workflow:201f951398806a8118e3 -->

- [complete] Koh HD base utilizado:85poses guiadas criadas e instaladas soRedesigned em ArtExperiments/KohHDBase/FullSheet-v1. Ver Documentation/KohRedesignedLocomotion.md; ferramentas guides/check permanecem referencias para futuras correcoes. (Codex,2026-12-01)
- [complete] Golem rocket punch (wild 1/4, 2-8 tiles aligned, 8 MP; familiar command), Tyrant berserk (wild 1/32, 8 MP, x1.3), Killer psyched-up strike (wild 1/64, 16 MP, x1.5), Stealth invisibility (wild 1/4, spawn 1/4, 8 MP, translucent until it attacks/takes damage) in TowerGameController.MonsterSpecials.cs + hooks in Movement/SpeciesActions/SpeciesAbilities/Floor/MonsterTurnSpriteView.SetGhost; nothing compiled (Claude, 2026-12-01) SUPERADO: valores provisórios trocados pelos do decomp (MonsterAiCorrections, MonsterMechanics/MonsterMechanics2).
- [complete] UNCONFIRMED in the decomp (provisional by owner decision): invisibility duration (until attack/damage), berserk x1.3, psyched-up x1.5, rocket punch power formula/no projectile art, Killer forced-crit not ported; Picket has no manual command (confirmed absent). Revisit if the overlays reveal real values. (Claude, 2026-12-01) RESOLVIDO 2026-12-09: x1,3/x1,5 removidos (decomp), soco do Golem = ataque físico, Stealth só revelado pela Lupa; resta só a arte do projétil (sem fonte).
- [complete] Koh HD part map: `python Tools/koh_hd_parts.py --scale 8` (needs koh_hd_base.py guides run first) writes ArtExperiments/KohHDBase/parts/ with `parts-sheet-x8.png` (flat colour per part: hair, skin, eyes, vest, shirt/gloves, belt, trousers, boots, pouch, outline), `parts-labelled-x8.png`, per-frame maps, `parts-index.png` (part id per pixel) and `parts.json`. Classification is rule based (hue/value plus height in the frame, face window dy 10-16 in views 0-2), visually checked on the idle frames only; walk/run and back views not individually verified. (Claude, 2026-12-01) CONCLUÍDO: usado para gerar as folhas guiadas do Koh.
- [complete] Koh HD guiado: README-GPT aplicado porpose com smooth/parts/outline +idleHD;85/85IoU>=.80 e136cels8direcoes instaladas. Prompts em FullSheet-v1/Prompts; roteiro reutilizavel em README-GPT.md. (Codex,2026-12-01)
- [complete] Silenced warning UAC0005 in Assets/Tests/Editor/PipelineDisconnectedResponseTests.cs (#pragma around AppDomain.GetAssemblies, editor-only lookup by type name); confirm it is gone on next compile (Claude, 2026-12-01) VERIFICADO 2026-12-09 (Claude): Console atual 0 avisos.

- [complete] Kewne HD base, same method as Koh: `python Tools/kewne_hd_base.py guides|parts --sheet both --scale 8` writes ArtExperiments/KewneHDBase/{locomotion,actions}/ (smooth/reference/regions/outline/mask sheets x8, per-frame PNGs, palette, layout JSON, parts/ with the 9-part colour key: indigo, blue, glow, gold, highlight, orange, rosy, shadow, whisker). Sources kewne-locomotion.png (8x5) and kewne-actions.png (9x5), 64 px cells, 15 colours; parts come straight from the palette (no spatial split into head/wings/tail). `check` self-test = IoU 1.0 on all 85 cells. Not used to make any final HD art; the installed Kewne HD (KewneSpriteHD/FullSheet-v2-aligned) is untouched. (Claude, 2026-12-01) CONCLUÍDO: usado no Kewne reduzido (ExperimentalReduced-v1).
- [info] HOW TO GENERATE THE KEWNE HD SHEETS WITH GPT: read ArtExperiments/KewneHDBase/README-GPT.md (attach smooth-sheet-x8 + parts/parts-sheet-x8 + outline-sheet-x8 + parts/parts-labelled-x8 from the sheet's folder; one view row and one frame/small strip at a time; locomotion frame 0 first, reuse as reference; 512 px cells; mirror-safe, no text), then `python Tools/kewne_hd_base.py check <png> --sheet locomotion|actions --snap <out.png>` (target IoU >= 0.80). (Claude, 2026-12-01)

<!-- workflow:2075cc951f7b72882003 -->
- [complete] Corrigir fixtures Koh HD guiado (2026-12-01T21:35:30-03:00)
  - Onde parou: Import.cs e Validate.cs atualizados com instruções do root; não executados no Unity
  - Próximo passo: Root pode revisar/rodar snippets quando atlas e JSON estiverem instalados
<!-- /workflow:2075cc951f7b72882003 -->

- [needs test] Banho da casa do Koh por proximidade: pisar no tapete do banho (raio 0,75, `TryExitInterior` em TowerGameController.Interiors.cs) inicia o banho como as passagens da hut; `_homeBathMatContact` evita reiniciar ao terminar em cima do tapete e zera ao sair do tapete ou ao carregar a casa; interagir no tapete continua funcionando. Nao compilado (Claude, 2026-12-01)
- [needs test] Colliders das paredes da Monster Hut (5 niveis, Interior_25..29) em InteriorColliderRooms: piso entre as paredes laterais e abaixo da parede do fundo, medido na geometria capturada (lateral/fundo de 1 celula; a abertura da porta do fundo fica de fora, tapete em z 9,5); a frente fica aberta (corte da camera) e sem moveis, pads continuam andaveis. Nao compilado (Claude, 2026-12-01)
- [needs test] Colliders nos moveis soltos da casa (mesa, bonsai, planta, Venus/sculpture, something, geladeira, telefone, trofeu): rect = caixa de examine espelhada por HomeLayoutPoint, adicionada a _townBuildings em AddHomeFurnishing e removida em ClearHomeFurnishings (TowerGameController.HomeGoods.cs). 'Volume' visual (3D) NAO feito: continuam sprites billboard; backup em Validation/HomeGoodsVolume/Before. Nao compilado. (Claude, 2026-12-01)
- [needs test] Portas por predio: Tools/build_building_doors.py desenha 8 portas (Restaurant, Rhodes=casa da Selfi, Fortune, Hospital, Temple, Casino, Library, Arcade) com a paleta da textura do exterior (Monsbaiya.obj ou Construction/*.bytes); placements.json usa Restaurant/Rhodes/Hospital/Temple; lotes construidos (library/casino/arcade/hospital) carregam a propria textura em PlaceRetailFacadeDoors (o templo reformado continua sem folha, por pedido). Fortune.png antiga (recorte do video) em Validation/BuildingDoors/Before. Nao compilado. (Claude, 2026-12-01)
- [needs test] Barraca de bolinho do Shin: rotacionada 180 graus (balcao e Shin voltados para +z), colisor unico do balcao ate a parede de fundo (nao da para entrar), conversa com Shin pelo balcao via TownObject (raio 1.65). Conferir de que lado fica a rua; se estiver errado, inverter o sinal de -.9f em CreateOctopusDumplingStall. Nao compilado. (Claude, 2026-12-01)

<!-- workflow:d8083f3f445691fa0133 -->
- [complete] Criar fixture render Koh HD guiado (2026-12-01T22:58:26-03:00)
  - Onde parou: Criado Validation/KohHD/GuidedFull/Render.cs; usa KohSpriteView isolado, seleciona poses idle/walk/run nas 8 direções em Classic/HD e grava contact PNG; não executado no Unity. Graphify indisponível pelo uv trampoline.
  - Próximo passo: Root revisar e executar fixture após instalação do atlas/JSON
<!-- /workflow:d8083f3f445691fa0133 -->

- [needs test] Shin travava o controle: o evento ObjectInteracted poe o fluxo da cidade em TownDialogue e o dialogo (StoryAsk) nunca devolvia para TownIdle; OpenOctopusDumplingStall agora inicia ReleaseTownFlowAfterShin (espera _storySpeaker/_activeTownNpc zerarem). Testar comprar, cancelar e sem dinheiro. Nao compilado. (Claude, 2026-12-01)

- [needs test] Gato cacando passaros perto da arvore: novo TownCatAndBirds.cs + TowerGameController.CatAndBirds.cs (chamado em Town.cs apos CreateOctopusDumplingStall), arte original 'Cat & Bird' (Spriters Resource) recortada em Resources/Town/Critters/CatBird.png (ArtExperiments/CatBird tem a fonte com chroma). Arvore escolhida: (61,47), senao (69,49)/(80,55). O gato espreita, agacha e salta; os passaros voam para a copa e voltam. So apresentacao (sem colisor/NPC/save); as poses laterais do sheet sao as unicas usadas (frente/costas do gato ignoradas). Se a arvore nao for a que voce queria, troque CatAndBirdTrees. Nao compilado. (Claude, 2026-12-01)
- [needs test] Cena U-Boat (andar 2, Selfi): apos 'Woahhhhh...!' o dialogo fecha e o Koh corre livre; o U-Boat vira criatura-gerenciada que so persegue (BFS ate ficar adjacente, nunca ataca; PlanUBoatStep, ramo novo em Movement.cs antes de _landingMonster). Quando o Koh se afasta >= 7 celulas (UBoatArmDistance) e volta a uma celula de gatilho do evento, a Selfi surge de lado, salta para a frente dele (arco 0.5 s), lanca a magia, o U-Boat e empurrado e some, e segue 'Oh!/Selfi!?/S...Selfi.'. Se o U-Boat morrer no caminho o evento ainda termina. A duracao/fuga exata do original nao esta decodificada (opcodes de movimento). Testar: correr longe e voltar, parar perto do inicio sem se afastar, sair do andar durante a perseguicao. Backups Validation/UBoatChase/Before. Nao compilado. (Claude, 2026-12-01)
- [complete] Cajado/escudo no ataque HD: causa confirmada2026-12-05, pivo do corpo3x subtraido em espaco nativo. PositionHand agora converte viaPPU;432anchors e12capturasGPU PASS. Ver Validation/KohAttackEquipment e entrada recente abaixo. (Codex,2026-12-05)
- [needs test] Passaros nas arvores: TownTreeBirds.cs (1-2 passaros na copa de cada arvore da cidade, exceto a do gato; lidos de Reimagined/Town/Vegetation/placements via Resources.Load, funciona nos dois modos). Fogem para longe do Koh a menos de 3.6 unidades, somem, e voltam 25-40 s depois se o Koh estiver afastado. So visual, sem save. Assentos a ~68-88% da altura da arvore; ajustar em CreateTreeBirds se ficarem fora da copa. Nao compilado. (Claude, 2026-12-02)

- [needs test] Pen sumia da carpintaria apos construir o arcade: removi as duas guardas StoryBuilding("arcade") (StoryActors.cs spawn e Construction.cs dialogo). Ele fica em (13,13) e, com o plano pago/obra feita, diz a fala original 'Hi, {name}. Did you bring some work again?'. Validado no TOWN.BIN 0x5EB002-0x5EBCA0: o script do Pen so tem as falas ja usadas (nenhuma de saida nem de pos-arcade); [open] nao ha como saber se o original troca a fala depois de pronto. Nao compilado. (Claude, 2026-12-02)
- [needs test] Nyuels fora da casa do Silver flutuavam e eram atravessaveis: agora o Y vem de TownTerrainHeight (o mesmo chao do Koh) e o TownDisplayMonster acompanha o terreno ao andar (GroundHeight/FootOffset), e cada um ganha um Rect de colisao 1x0.8 em _townBuildings (SpawnSilverTownNyuels). Nao mexi nos Nyuels internos. Se ainda flutuarem, a causa e o SpawnActor (offset do sprite) e nao o terreno. Nao compilado. (Claude, 2026-12-02)

<!-- workflow:c2fd80eeb98e9268c66c -->
- [complete] Koh HD stability validation fixture (2026-12-02T11:33:59-03:00)
  - Onde parou: Validation/KohHD/Stability/Validate.cs executed in Unity Editor outside Play Mode. Result: 544 selections, 4 style swaps, 128 unique locomotion phases, 8 idle cells compared exactly (294912 pixels), 8 equipment directions, GPU alpha bounds measured; no old silhouette tolerance asserted.
  - Próximo passo: Root can review the saved result.json and incorporate fixture outcome into final handoff
<!-- /workflow:c2fd80eeb98e9268c66c -->

<!-- workflow:9806c47183ae8f784d37 -->
- [complete] Integrar armas HD do Koh — concluido pelo root com arte e fixture PASS (2026-12-02)
  - Onde parou: Criado KohSpriteView.EquipmentHD.cs; hooks restritos em KohSpriteView.cs; fixture Validation/KohWeaponsHD/Validate.cs; backup Validation/KohWeaponsHD/Before/KohSpriteView.cs; índice regenerado. Arte 30 atlas ainda não existe; Editor coordenado por root/critter.
  - Próximo passo: Concluido pelo root:30atlases importados e105+900poses validadas; novas armas ficam em Resources, sem modificar blobs existentes de Claude.
<!-- /workflow:9806c47183ae8f784d37 -->

<!-- workflow:4e354ce19e426c767cd2 -->
- [complete] Integrate HD status portraits catalog and Koh face overlay (2026-12-02T13:09:39-03:00)
  - Onde parou: Catalog now resolves Reimagined overlays by native texture name with cached per-index fallback; Koh UI selects Tower/KohStatusFaces via AssetMode while Classic uses serialized native atlas; Validation/StatusPortraitsHD/Validate.cs added. Backups in Validation/StatusPortraitsHD/Before. No Unity/fixture run as requested.
  - Próximo passo: Root runs Validate.cs and Unity compile after PNG import.
<!-- /workflow:4e354ce19e426c767cd2 -->

<!-- workflow:7bd9975227dcdb888b0c -->
- [complete] Fixture repro sombra quadrada Ran HD (2026-12-02T17:20:55-03:00)
  - Onde parou: Validation/ActorShadowFix/Reproduce.cs added with editmode guard, Ran frame2/cell432, disabled ActorGroundShadow invoked via reflection, real shader/material and RenderTexture top-down, center/outside sample, image and JSON outputs; no runtime/assets altered
  - Próximo passo: Root runs Editor script and inspects ran-hd-shadow-repro.png and repro-result.json before fix
<!-- /workflow:7bd9975227dcdb888b0c -->

<!-- workflow:e5901db3147ad3c6a310 -->
- [complete] Implement kiku/miru fountain child shared circle patrol with terrain projection and dialogue pause (2026-12-02T17:30:48-03:00) CONCLUÍDO (Validation/FountainCircle, 2026-12-07).
  - Onde parou: Located FountainTownspeople fixture, story spawn path and NPCController.TickPatrol; kiku is center_hear and Miru needs added as center_miru using existing miru art alias. Graphify query attempted but uv trampoline failed.
  - Próximo passo: Add circular patrol option in NPCController using TownMovementController collision, then wire two fountain residents and add offline trajectory validation.
<!-- /workflow:e5901db3147ad3c6a310 -->

<!-- workflow:9aa70cb2500b3e493b40 -->
- [complete] Integrate Koh HD action pose banks and validate loaders (2026-12-02T17:56:10-03:00) VERIFICADO 2026-12-09 (Claude): Validation/KohActionsHD passou.
  - Onde parou: Mapped six ready action banks and loaders; Graphify failed. No runtime edits yet.
  - Próximo passo: Add AssetMode-aware HD action bank resolver and minimal KohSpriteView render hooks; then isolated validation fixture.
<!-- /workflow:9aa70cb2500b3e493b40 -->

- [needs test] Build-size cuts 2026-12-02 (offline, no Unity run): STAFROLL.STR[0].wav and Assets/AzureDreams/SpritersResource moved to 'Old Files/Reimagined build-size cuts 2026-12-02' (no code references; the OGG stays).
- [needs test] StreamingAssets videos re-encoded (H.264 slow/CRF, same resolution/fps/colour range, 50.3 -> 34.3 MB; originals in Validation/VideoReencode/Before; tool Tools/reencode_streaming_videos.py). Play title, prologue (JO001-003, LOP2) and Beldo credits once. Duplicate lower-res AzureDreams/Videos KONAMI + LOP1_WS moved to Old Files (unreferenced; the game plays StreamingAssets/Title copies).
- [needs test] PNG dedupe: GUID references of 340 byte-identical PNGs (177 groups, identical importer settings, outside Resources/StreamingAssets) repointed to one canonical copy in ~470 .mat/.unity/.anim/.asset files; duplicates left on disk (mtl untouched). Backups Validation/DedupePng/Before, plan.json; revert: python3 Tools/dedupe_png_refs.py --revert. Check town buildings/monster animations render the same, run COMMUNITY_IMPORT_OK.

- [needs test] WAV -> Vorbis (2026-12-02): 330 WAVs converted to .ogg (libvorbis q6) keeping each .meta/GUID; 169 WAVs with an existing same-length OGG twin were retired. Originals in 'Old Files/Reimagined wav originals 2026-12-02'. Assets 116 -> 14 MB on disk; build size barely changes (the AudioImportPostprocessor already compressed WAV to Vorbis at build). Resources.Load by name keeps working; listen to Sfx/Retail (Fusion, traps, arcade), Beldo voices and the Q_GUY_M voice lines once. Tool: Tools/wav_to_vorbis.py.

- [needs test] Collider do escorregador na piscina NAO restaurada (Interior_0d_pool_quest_not_done/heights.bytes): as celulas (30,26),(30,27),(33,26),(33,27) estavam abertas (1.00) no meio da laje do escorregador, deixando o Koh atravessar; agora toda a laje x29-35, z26-27 e bloqueada, igual a piscina restaurada. Backup Validation/PoolSlideCollider/Before. Nao compilado/jogado: entre na piscina fechada e tente passar pelo escorregador (z25/z28 continuam abertos, como na restaurada).

- [needs test] Read/Write desligado (isReadable 1->0 nos .meta) nas texturas de Textures/Town/CapturedScenes e Resources/Town/Retail/Construction/Textures (~5100 metas; o codigo so le pixels de atlas de sprites; as leituras 'isReadable' em Construction/CherrlFacade/HalWell sao de Mesh). Economiza so RAM, nao o tamanho do build. Backup dos metas: Validation/ReadWriteOff/Before; ferramenta Tools/readwrite_off.py. Conferir no Play/WebGL: cidade, interiores e predios sem textura faltando. Auditoria de Resources: nada movido (nomes dinamicos; ver Validation/ResourcesAudit).

<!-- workflow:04ad8e653d26b87dc9f7 -->
- [complete] Remover redundância de atlas Community quando existe RetailActions (2026-12-03T14:13:17-03:00)
  - Onde parou: SpawnActor prioriza RetailActions sem gate Community; 39 PNG+meta arquivados em Validation/MonsterCommunityAtlasDedup/Archived/Community após scan GUIDs sem refs; build_community_monster_atlases.py e build_monster_hd_variants.py atualizados. Manifest hashes/GUIDs e verificação estática passaram; Unity build pendente pelo agente raiz.
  - Próximo passo: Agente raiz executar build Unity e conferir Console.
<!-- /workflow:04ad8e653d26b87dc9f7 -->

- [needs test] Assets/Textures: 378 PNGs sem referencia (369 tim_* + 9 texture_*) movidos com os .meta para 'Old Files/Reimagined unused Assets-Textures 2026-12-03'; ficaram texture_0/6/9 (usados por materiais Player/Wanderer/Familiar/Townsperson). Sem efeito no build (nao estavam referenciados).

- [needs test] Assets/AzureDreams/Textures: 3274 PNGs sem uso (sem GUID em YAML, fora do .mtl de OBJ em uso, sem nome no codigo) movidos com .meta para 'Old Files/Reimagined unused AzureDreams-Textures 2026-12-03' (CapturedScenes de predios 1867, Extracted/VirtualMonsbaia 1252, town_min/max 155; ~32 MB). Removidas de Data/Community/integration_manifest.json as entradas movidas (backup em Validation/UnusedTextures/Before) e contagem de texturas em CppExtractedAssetImporter.Verify 1267 -> novo valor. Sem efeito no build. Conferir que o Unity reimporta sem erro e os OBJ nao usados so perdem textura (so no editor). Ferramenta: Tools/move_unused_textures.py.

- [needs test] OBJs sem uso movidos com .meta/.mtl para 'Old Files/Reimagined unused OBJ models 2026-12-03' (85 OBJ: catalog.obj dos 44 predios + town_max/min + 41 Extracted/VirtualMonsbaia; 48 MB; pastas vazias tambem). Ficou so ad_model_town_min/Monsbaiya.obj + catalog.mtl (usados pela cidade). integration_manifest.json: entradas removidas (backup Validation/UnusedModels/Before); Verify do CommunityAssetImporter agora espera 0 OBJ, do CppExtractedAssetImporter 0 modelos. ATENCAO: Tools/build_interior_scenes.py, extract_koh_home_goods.py, build_construction_lots.py, build_model_catalog.py e import_3dm_captures.py leem esses catalog.obj (e as texturas de predios movidas antes) — para regerar, copie de volta de Old Files. Sem efeito no build.

- [needs test] Audio/VAG (236 OGG, 3 MB, sem GUID em YAML, sem nome/prefixo no codigo, fora de Resources) movido com a pasta e o .meta para 'Old Files/Reimagined unused Audio-VAG 2026-12-03'. Sem efeito no build.

- [needs test] Audio/sfx (79 OGG Q_GUY_M.STR[n], 5,6 MB, sem GUID em YAML nem nome no codigo, fora de Resources; as vozes do Beldo tocam de Resources) movido com pasta e .meta para 'Old Files/Reimagined unused Audio-sfx 2026-12-03'. Sem efeito no build.

- [needs test] Audio/bgm (91 OGG: MERGE.STR 87, M_GAME1.STR 3, STAFROLL.STR 1; 8,6 MB; sem GUID em YAML; nomes so em comentarios; fora de Resources — o jogo toca Sfx/Retail/Fusion e Music/ de Resources) movido com pasta e .meta para 'Old Files/Reimagined unused Audio-bgm 2026-12-03'. Pasta Audio ficou vazia. Tools/build_credits_video.py le STAFROLL.STR[0].wav (ja em Old Files). Sem efeito no build.

- [needs test] Data/Town (CapturedScenes: faces.json + scene_grid.json de 45 capturas, 18,7 MB; sem GUID em YAML, sem uso no codigo, fora de Resources) movido com .meta para 'Old Files/Reimagined unused Data-Town 2026-12-03'; 90 entradas removidas do integration_manifest.json (backup Validation/UnusedDataTown/Before). Tools/extract_scene_captures.py le faces.json (regeracao: copiar de volta). Sem efeito no build.

<!-- workflow:fcacf7b52537234bfd14 -->
- [complete] Auditar mídia embedded e externalização música/vídeos sem modificar seus fluxos (2026-12-03T16:25:04-03:00)
  - Onde parou: Música principal e vídeos já externalizados em StreamingAssets; LevelUp é asset curto Resources com contrato AudioClip, mantido. ReimaginedDemo ainda serializa _prologueAngel por GUID; retratos monster status são references. Nenhuma alteração de runtime segura nesta tarefa.
  - Próximo passo: Próximo: agente principal pode tratar atlas/retratos serializados separadamente; manter KONAMI/LOP1 title e JO/LOP2 prologue paths.
<!-- /workflow:fcacf7b52537234bfd14 -->

<!-- workflow:b3d540740e8cc324a10d -->
- [complete] Create Editor builder for deferred WebGL resource packs (2026-12-03T16:25:36-03:00) CONCLUÍDO (build WebGL com pacotes adiados, 2026-12-03).
  - Onde parou: Read project rules and resource-loading index; Graphify failed. AssetBundle API not yet edited. Root directed boot_shared includes Monsters, Music and shared Tower; tower pack contains selected Tower and matching Reimagined subtrees.
  - Próximo passo: Implement deterministic LZ4 BuildAssetBundles and JSON path/type/address manifest; inspect source and run static diff check only.
<!-- /workflow:b3d540740e8cc324a10d -->

- [needs test] Animations/Monsters (Community: 1191 .anim + 2653 PNG de FrameSources, 6,7 MB; nenhum .anim referenciado por controller/prefab/cena e nada em Resources; os atlas de monstros vem de Resources/Monsters/Community) movido com .meta para 'Old Files/Reimagined unused Animations-Monsters 2026-12-03'. Editor/CommunityMonsterAnimations.cs recria a pasta se for rodado (FrameSources via CopyAsset pode precisar da pasta pai). Sem efeito no build.

<!-- workflow:613a10fae0c9da3b67c9 -->
- [complete] Add transactional WebGL player build wrapper for deferred resource packs (2026-12-03T16:36:00-03:00)
  - Onde parou: Created WebDeferredPlayerBuild.cs with WebGL Build overloads/menu, AssetBundleManifest path, temporary Resources index, GUID-preserving staging/restore, and success-only pack copy. Code index regenerated and git diff --check passed. Graphify failed uv trampoline.
  - Próximo passo: Root runs Unity compile and WebGL build dry validation; inspect manifest Pack hash/types and confirm source paths restore after success/failure.
<!-- /workflow:613a10fae0c9da3b67c9 -->
- [needs test] 2026-12-03: 4.635 arquivos sem referencia (Sprites/Monsters, Portraits, Prefabs/Quarantined|Backgrounds|TowerFloors|NPCs|Ground|FX|Environment|Monsters, Materials Sprite_*/Floor_*/Sky_*/Wall_*, Data/Extracted|Items|Credits|Tilemap_*, Fonts/Community, Models, Animations, Videos/TOP_WS) movidos de Assets/AzureDreams para Old Files/'Reimagined unused AzureDreams-misc 2026-12-03' (com .meta). Mantidos: Sprites/DungeonCreatures, Sprites/Indexed, Data/Community e 9 assets citados por path em Editor/Tests. integration_manifest.json 6.258 -> 1.816 entradas; CommunityAssetImporter.Verify agora exige fonts==0. Compilar/abrir no Unity para validar; builders do Editor (Psx*Builder) que recriam esses assets precisam deles de volta se forem rodados.

- [needs test] 2026-12-03: evento do 2o andar (Selfi x Ghosh): Selfi nao anda mais (TowerEventNpc.SetTurnOnly), so vira para quem fala via Face(); Ghosh continua com approach/depart. Conferir no Play que ela nao gira e que a transicao de saida continua ok.
- [needs test] 2026-12-03: dialogo do Kewne no tutorial (Tutorial.cs) agora usa DrawSpeakerWindow (nome em janela acima), texto via DrawDialogueText ocupando o painel e icone de pagina virando (DrawContinuePrompt) no lugar do botao Continuar. Theater.cs: texto da comedia usa a altura da caixa quando nao ha botoes de resposta. Demais dialogos ja usavam DrawSpeakerWindow.
- [needs test] 2026-12-03: configuracoes > Estilo do jogo: rotulo 'Classico' estava com mojibake no fonte (ClÃ¡ssico) em TowerGameController.AssetMode.cs; corrigido. Tambem corrigidos textos pt-BR com mojibake em ItemCommands.cs:388 e Movement.cs:364/1221/1512 (e um comentario em TowerGameController.cs:45).

- [needs test] 2026-12-03: 'Voltar a cidade' (antes R, remapeavel) agora e debug no Numpad 9, so no editor (removido das configuracoes e da dica de controles). Todos os atalhos de debug do numpad (0,1,2,3,4,6,7,8,9) passam por DebugKeyboard (TowerGameController.cs), que e null fora do Editor (Application.isEditor).

- [needs test] 2026-12-03: erro d3d12 'bind a NULL or empty texture' na cidade: 25 PNGs de Assets/AzureDreams/SpritersResource (movidos em 2026-12-02) ainda eram referenciados por GUID (Resources/Town/Pot_*.prefab _sheet, Resources/Tower/FloorTiles/TowerFloor_*.mat _MainTex, Scenes Monsbaiya/MonsterTower/ReimaginedDemo, NPC_YoungKoh). Restaurados (copia, com .meta/GUID originais) em Assets/AzureDreams/SpritersResource; o resto continua em Old Files. Auditoria de GUIDs soltos dos demais movimentos: 0 referencias pendentes.
- [complete] 2026-12-03: aviso 'First video frame not zero: 2' nos MP4 re-encodados (x264 com B-frames gerava dts negativo). Re-encode refeito a partir dos originais (Validation/VideoReencode/Before) com -bf 0 (Tools/reencode_streaming_videos.py); dts/pts iniciam em 0 nos 7 arquivos. CRFs: JO001=30 JO002=24 JO003=22 LOP2=22 KONAMI=30 LOP1=27 Credits=24. Conferir no Play que os videos tocam sem o aviso e sem dessincronia. VERIFICADO 2026-12-09 (Claude): ffprobe: primeiro DTS 0 em JO001 e KONAMI.

- [needs test] 2026-12-03: retrato da Wreath gravida (Wreath_variant1_frame0) agora tem versao Redesigned (dxt5z em HdArt/Media/Reimagined/Portraits/Dialogue + placeholder PNG/.meta); nao cai mais no classico. Pendencia encerrada. Fonte: _Redesigned assets/Portraits/Accepted/Wreath_variant1_frame0.png.
- [needs test] 2026-12-03: preload do prologo durante a cena do Anjo (TowerGameController.ProloguePreload.cs, chamado em StartPrologue; so quando StreamedTextures.Async, i.e. WebGL): espera a folha do Anjo terminar, aquece PNGs de Title (WreathResting, Newborn, RainCast Aunt/Grandpa), depois blobs streamed da casa do Koh nv1 (Town/InteriorObjects/Interior_01_koh_house_1/) e do elenco (retratos Wreath/Guy/Aunt/Grandpa/Jorda/Weedy/Nico0, Town/Residents/Prologue) um por vez via TryPrefetchInBackground (so quando nada em primeiro plano esta ocupado) e, no WebGL, GET em segundo plano dos 4 filmes para aquecer o cache HTTP. Novo StreamedTextures.CollectPaths. Medir no build web: tempo da transicao Farewell->filme->quarto e se o filme ainda faz buffering; o cache HTTP dos MP4 depende dos headers do host. Nao compilado.

- [needs test] DIAGNOSTICO WebGL (2026-12-03): ProjectSettings webGLExceptionSupport 1->3 (Full With Stacktrace) e webGLDebugSymbols 0->2 (Embedded) para capturar a excecao C# do crash "RuntimeError: unreachable". Reverter antes do build final (backup: ProjectSettings/ProjectSettings.asset.before-diag).

- [needs test] Menu de Editor "Azure Dreams/Simular streaming WebGL (ad_stream_async)" (Assets/Editor/StreamAsyncToggle.cs): liga/desliga PlayerPrefs ad_stream_async para reproduzir o streaming da web no Editor. Obs: o download de filmes do preload do prologo so roda em WebGL real.

- [needs test] Teleporte de interiores (menu) movido de F2 para debug no Numpad 5, so no Editor (DebugKeyboard); Numpad5 adicionado as teclas reservadas do remap; titulo do menu atualizado.

- [needs test] Caixa de dialogo padronizada: novo helper StandardDialogueRect (WindowDesign.cs: x 6.5%, largura 87%, base em 96%, altura minima 23% da tela, cresce so se o conteudo exigir). Agora usado por Beldo (antes 10%/80%/21%), Tutorial do Kewne (antes 104px), Teatro/comedia (antes 140px, 74%) e Prologo (base era 95%). Dialogo de NPC e Homecoming ja seguiam esse padrao. Menus de pista/cassino/ginasio nao mudaram.

- [needs test] Nome do Kewne (reuniao do portao): botao "Confirmar" trocado pelo icone de virar pagina no canto da janela (clique ou Enter); campo ocupa a linha toda. DrawKewneMeetingChoices agora recebe o painel.

- [complete] Console durante preload cidade: NullReferenceException em TownBridgeTop (RetailTown.cs:473), chamado por TownCatAndBirds.Build ao inicializar cidade no prólogo. Sem alteração nessa lógica nesta tarefa. Próximo passo conferir objeto nulo na linha473 e inicialização das pontes antes do gato. (Codex,2026-12-04) CORRIGIDO 2026-12-09 (Claude): mesma causa do Beldo (recompilação no Play apaga os índices de paredes/pontes); LoadTownWallSurfaces refaz índices e tabela de chão. Validation/ReloadRecovery passou.

<!-- workflow:88bd65d2a7f47559595f -->
- [complete] Isolated space input regression fixture (2026-12-05T00:09:48-03:00)
  - Onde parou: Added Validation/SpaceInput/Validate.cs; temporary EditorWindow sends key/mouse events and records raw/helper/CrispButton/textfield results in result.txt; git diff --check clean; not executed by request
  - Próximo passo: Root runs ValidateSpaceInput.Run via script_run with Editor stopped and checks result.txt
<!-- /workflow:88bd65d2a7f47559595f -->

- [complete] Dois atalhos por acao e mapeamento separado de controle: catalogo/UI, gamepad, dicas dinamicas e navegacao integrados. CatalogValidation + ControllerValidation + regressao Jorda/Space PASS no Editor parado; compile/Console sem erros. Documentation/InputMapping.md; detalhes CLAUDE.md. Teste fisico/WebGL nao realizado. (Codex, 2026-12-05)

- [complete] Preload por proximidade: fila por porta/sala18tiles, exteriores por submesh28tiles; cache especulativo256->32MiB, downloads3->2, upload cadenciado e notificacoes Ready filtradas. Compile + Validate/Rooms/Exteriors/Signals PASS no Editor parado; Documentation/ProximityPreload.md. Sem nova build ou medida de fluidez no navegador; proximo teste de experiencia: trajeto comparavel cache frio/quente no WebGL dos testers. (Codex,2026-12-05)

- [complete] Vasos grandes da general store apoiados pela base: pivotY.125->0 no sprite, sem mudar posicao/collider/pegar/arremessar. Classic/HD24casos + GPUantes/depois PASS; previews Validation/VaseGrounding. Compilacao/Console sem erros. (Codex,2026-12-05)

- [complete] Koh com mais peso no piso: contato HD mais compacto/escuro e alinhado sob as botas, fade ao saltar; outros atores/Classic e poses especiais preservados. 24assertions + GPUantes/depois PASS; compile/Console sem erros. Validation/KohGroundContact. (Codex,2026-12-05)

- [complete] Esc default agora abre/fecha configuracoes como O; Q continua cancelar/pular. Overrides explicitos preservados; ControllerValidation e compile PASS. (Codex,2026-12-05)

- [complete] Space default secundario de cancelar/pular junto de Q; O/Esc mantidos para configuracoes. Overrides preservados; compilacao PASS e fixture ControllerValidation cobre Space sem confirmar. (Codex,2026-12-05)

- [complete] Koh hit HD: o hit.png instalado era uma folha antiga de carregar (19 colunas); restaurada a folha aprovada ArtExperiments/KohActionsHD/Guided-v1/Sheets/koh-hit-hd-3x.png (1728x960). Validation/KohActionsHD/Validate.cs passou (441 células; lift/bag conferem só o X do pivô por causa do grounding medido). Backup Validation/KohHitHD/Before (Claude,2026-12-09)

- [complete] Carry Classic: as colunas 12..14 (sem quadros no Classic) agora repetem os quadros nativos 8..10 em KohSpriteView.PresentBody; Validation/KohCarryClassic/Validate.cs passou 128 seleções (HD 64 + Classic 64). Backup Validation/KohCarryClassic/Before (Claude,2026-12-09)

- [complete] 2026-12-05 — Koh carregando: retirar quadril invertido restante
  Tools/pack_koh_carry_guided.py substitui poses inteiras 12/13/14 por 8/9/10 nas cinco vistas, sem espelhar partes. Segunda passada repete a primeira (nao cria passada oposta nova). HD lift.png reinstalado; Classic, GUID, demais poses e timing preservados. Backup/nota: ArtExperiments/KohCarryHDBase/DirectionFix-v2. Loader95 e GuidedRuntime104 PASS; Console sem erros/warnings no Editor parado. Sem teste de partida/build. O PASS testa selecao/contrato; anatomia revisada no contact, nao inferida pelo teste. Graphify falhou uv trampoline.

- [complete] 2026-12-05 — Koh carregando: segunda passada oposta de verdade
  Substitui workaround DirectionFix-v2:20 key poses novas via ImageGen,4 por vista; contatos A/B com perna oposta e sobreposicao corrigida nas vistas lateral/diagonal.40cels HD7..14 instaladas; passing repetido somente dentro de sua passada, nunca alias A->B. Registro corpo inteiro:sola fixa, topo<=1px e cabeloX<.75px;55demaiscels eClassic pixel/hash preservados. Novo Tools/install_koh_carry_opposite_stride.py; packer antigo reaplica v3. Preview/prompts/backups/evidencia em ArtExperiments/KohCarryHDBase/OppositeStride-v3/README.md. Loader95/GuidedRuntime104 PASS no Editor parado,Console0erros0warnings;sem partida/build. Indice regenerado,Graphify indisponivel uv trampoline.

- [complete] 2026-12-05 — Koh carregando HD: apoio no chao e cadencia natural
  Causa reproduzida no KohSpriteView real: HD herdava clearances nativos variaveis e faltava clearance12..14; sola lateralc13 ficava4pixelsnativos abaixo do pivot. HDlift6..14 agora usa pivot por linha medido no alpha (supportBottom55/55/57/56/56, padding.25), sem liftworldup herdado; ancora funciona com billboard inclinado. HdCarryclock8slotsuniformes a6fpsandar/7.5fpscorrer, antes10/15; velocidade do deslocamento intacta. Handbob nativo desativado apenasHDcarry. Classic e outros50pivosHD preservados; pixels do atlas identicos SHA0f441a92. Arquivos KohSpriteView.cs/ActionsHD.cs, novo Reimagined/Tower/KohActionsHD/lift-grounding.json, installer emite metadata eGIF167ms. Compile0erros; Loader95/Guided104/Grounding64direcoesfases x4pitches x2flips e AdvanceClock4casos PASS. Render10capturas5vistas em pisoopacoY0 e56.25graus inspecionado: antes botas cortadas/esquerda, depois completas/direita. Validation/KohCarryGrounding/{Validate,Render}.cs e side13-pivot-comparison.png. Console0erros0warnings,Editorparado,sem partida/build/saves. Graphify consulta falhou uv trampoline; indice regenerado.

- [complete] 2026-12-05 — Auditoria niveis monstros segunda torre
  generate.c setup_dungeon_floor_encounters modo2 e spawn_floor_monster_from_table comparados com SecondTower/Experience/Floor/MonsterDen. Subida continua:4grupos,2herdadospreservamnivel,2novos andar+(rng&1);1F1–2,2F1–3,10F9–11,98F97–99,99F98–99,100F99. Cap99 doport intencional evitaBUGB016S original quepede100 no99e trava;nenhum runtime/balanceamento alterado. Validate.cs noEditorparado PASS32seedsx100floors,12800grupos+25600Actors,957selecoesduplicadas;compileup_to_date,Consolelimpo. Documentation/SecondTowerMonsterLevels.md; Validation/SecondTowerLevels expected-level-ranges.csv100linhas,validation-result.txt,source-hashes.json. Save/restoreoriginalnaoauditado;semROMemulador/Play/saves. Graphifyfalhouuvtrampoline.

- [complete] 2026-12-05 — Cajado e escudo afastados no ataque HD
  ReproEditorreal:bodyHDpivot96,33/144PPU usado como nativo32,11/48PPU deslocava ambos64/22pixelsnativos. PositionHand agora normaliza bodyFrame.pivot por48/bodyFrame.PPU; unicaexpressao de runtime alterada, semarte/atlas/metas. Classic eancoraHDlocomotion preservados. Compile0erros, Validate432anchors(3armasx3escudosx8direcoesx3fasesx2maos) parityClassic.0001PASS, 12capturasGPUantes/esquerda depois/direita inspecionadas. RegressaoKohWeaponsHD105static900wand55shield105fallbackPASS;Console0erros0warnings. Validation/KohAttackEquipment Before/baseline/Validate/Render/README e attack-equipment-anchor-comparison.png. SemPlay/saves/build. Graphifyfalhouuvtrampoline;indice atualizado.

- [complete] 2026-12-05 — Koh tirando itens da bag: apoio das botas corrigido
  HD16quadros8x2 tinham sola4.5/1.5pxHD abaixo do pivot; bag-grounding.json agora mede suporte62/61nativo e padding.25, sem alterar pixels ou timing. Classic tinha o mesmo problema: CreateBagPoseFrames usa pivots nativos0pull/1close, mantendo os recortes originais. ActionsHD compartilha DTO de grounding e limpa cache ao trocar estilo; builders/installers regeneram metadata. CompilePASS; Validate32selections/16frames2flips +alphaClassic e4pitchesPASS;12capturasGPUantes/depois(4HD+2Classic) inspecionadas. RegressaoCarry64 eEquipment432PASS;Console0erros0warnings. Validation/KohBagGrounding; semPlay/saves/build. Graphify indisponivel uvtrampoline;indice regenerado.

- [complete] 2026-12-05 — Familiar salta ao sair da bag
  Summoning.cs agora mantem luz ancorada junto a Koh e revela familiar em meia escala elevado, saltando ate a celula reservada; fecha bag depois de aterrissar. Novo SummoningJump.cs aplica arco e escala, ambos estilos; finally restaura posicao/escala/renderers/input em cancelamento. Fonte original update_familiar_summoning.c case3 (posicaoKoh,altura0x10,escala0x800) e case4 (16ticks); curvatura.65 e interpolacao/tempo de voo16/30 sao adaptacoes de apresentacao, nao port exato do callback nativo. CompilePASS; Validate1320amostras8direcoes5alturas33tempos; Sequence4coroutines reais Classic/HD completar/cancelarPASS;5capturasGPU do trajetoClassic inspecionadas. Console0erros0warnings;semPlay/build/saves. Validation/FamiliarBagJump/Before,Validate,Sequence,Render,jump-stages.png. Indice regenerado;Graphify query falhouuvtrampoline. Revisao automatica da segunda compilacao havia falhado temporariamente por limite de uso; retomada compilou normalmente.

- [complete] 2026-12-05 — Animacao e som ao guardar familiar na bag
  Deselect e troca explicita recolhem familiar vermelho/azul com abertura/fechoKoh, luz reversa e encolhimento rumo a bag; novo FamiliarStoring.cs. Remocao logica continua sincrona; viewretida atefim; mortes/frutas/Beldo/transferencias implicitas mantemremocaoanterior. Som existente Sfx/Retail/704.ogg acionado depoisdaabertura, seletorconfirmado em store_recalled_familiar.c; update_familiar_deployment_change.c espera16ticks. Trajeto/interpolacao de escala e luzreversa sao adaptacoes, callbackvisualoriginalnaoportadoframeaframe. Summoning.cs aguarda recolhimento emtrocas, contador preservablockinput e cleanupfinally; ClearGenerated resetaestado. CompilePASS;Validate1320amostras+4coroutinesClassicHDcompletar/cancelar+audio4checks2stylesPASS;QueuePASSesperaoculto/lock/cleanup;regressaoSummon4PASS;5capturasGPUClassicinspecionadas;Console0erros0warnings. Validation/FamiliarBagStore backup,Validate,Queue,Render,store-stages.png. SemPlay/build/saves/escutaauditiva;indiceatualizado,Graphifyuvtrampolineindisponivel.

- [complete] 2026-12-05 — Ovo HD na funcao aquecer
  BeginEggWarming criava MonsterEgg temporario sem BindGroundItemIcon, omitindo overlayHD ja usado pelos ovos no chao. Agora registra mesmo ItemIconName/GroundIconSlot no cache/loadercompartilhado, preservando Classic, calor, nascimento e warming do ovo no chao. Eggs.cs6linhas,backup Validation/WarmingEggHD/Before. CompilePASS;fixtureBeginEggWarming real3checksPASS:Classicoriginal,HDcachedStreamingAssets/Media/Reimagined/GroundItems/egg.png,groundsemnovaview. SemPlay/rede/build/saves;Consolebaseline4BeldoNullReferenceException Beldo.cs192 oriundosPlaydousuario,semnovosexceptionsdestafixture. Graphifyqueryfalhouuvtrampoline.

- [complete] 2026-12-05 — Queda ao terminar de aquecer ovo sem clipping
  Native eHDwarming tinham14cels(depe/aterrissagem) comsuportealpha2px abaixo dopivo11. LoadWarmingFrames medealpha>=32 uma vez e ajusta apenaspivosabaixodoapoio para8.75;28posesaltas/sentadas pivo11 preservado,6paddingvazios. HdPoseFramewarming recebeFramesnativos e copia pivo normalizado; semliftworldup. CPUtexture descartadaaposmedicao; imagens e timings intocados. KohSpriteView.cs/ActionsHD.cs. CompilePASS;Validate84selecoestemporizadasClassicHD,42nonempty+6blankporbank/4pitches2flipsPASS;12capturasGPUantes/depois sobrepisoopacoinspecionadas;regressoesBag32Carry64PASS;Console0erros0warnings. Validation/KohWarmingGrounding backup,histogramasalpha descritosREADME,hashesarte,Validate/Render efall-pivot-comparison.png. SemPlay/saves/build. Indiceatualizado,Graphifyqueryfalhouuvtrampoline.

- [complete] 2026-12-05 — Portao do primeiro andar ocupa tres tiles
  CreateInnerTowerDoor em Entrance.cs usa span3 no andar1 (anteslargura1ementradaforaTutorial); folhas/jambas ficamcentralizadas; altura eabertura/collisionlogic preservadas. Soleira usa widthlogico emvezdespanvisual paraficarcentralizadaquando corredor1. Tutorialja3inalterado; outrosandarespreservados; ambosestilos. CompilePASS/Console0erros0warnings;checagemestaticafolhas[-1.5,0]/[0,1.5] e soleiracentralwidth0/1/3PASS. Validation/FirstFloorGateSpan backup e layout-check.json. Nao capturadoportaoemcena/semPlay/build/saves. Graphifyqueryuvtrampolinefalhou.

- [complete] 2026-12-05 — Tampo da mesa do Ghosh em pedra
  Interior_21_rhodes_house superficie34 x14..21/z13..15/y.75 usava ilha32px atlaspage_22_clut_29386 comlampadas nasbordas. Novo TownInteriorScene.GhoshTable.cs remapeia somente56verticesUV do tampo para faixa depedralimpa V114.5..126.5native;3linhashooksOnEnable/RefreshHdObjects. HDonly;ClassicrestauraUVoriginais,trocaestilosuportada,semnovastexturas/blobs/downloads,restodasala/colisores/geometriapreservados. CompilePASS;ValidatePreviewScenePASS56UVs/apenasmascara/ClassicHD/verticestrianglescollidersintactos. RenderGPUactualstreamedatlas table-before-after.png inspecionado lampadasremovidas;Console0erros0warnings. Validation/GhoshStoneTable backup,Validate,Render,tile-proposal e table-before-after. tile-proposal imagemintermediaria(naoresultadofinal). SemPlay/saves/build. Indiceatualizado,Graphifyqueryfalhouuvtrampoline.

- [complete] 2026-12-05 — Koh colapsado: apoio no piso
  LoadSleepFrames agora ancora os40quadros pelo suportealpha existente em koh-retail-grounding.json:31pivos corrigidos,9posesaltas preservadas; remove compensacao worldY apenasdeste banco. HdPoseFrame sleep copia pivo normalizado nativo;Classic eHD comsuporteidentico, pixels/timing intactos. CompilePASS;Validate40cels2estilos/160selecoesreais8direcoes/finalretidoPASS;Render12capturasGPU5vistasHD+Classic sobrepisoopaco;Console0erros0warnings. Validation/KohCollapseGrounding Before/art-hashes/Validate/Render/result.txt. Regressao warming48cels42selecoes e bag32PASS. SemPlay/saves/build;nao reproduzida a cena exata do screenshot. Graphifyquery falhouuvtrampoline;indiceatualizado.

<!-- workflow:673962aba0980d098724 -->
- [complete] Create Koh collapse grounding validation fixture (2026-12-05T13:09:30-03:00)
  - Onde parou: Validation/KohCollapseGrounding/Validate.cs created; Graphify query attempted but failed with uv trampoline canonicalization error. No Unity calls were made.
  - Próximo passo: Root runs the Edit Mode snippet and inspects result.txt; Unity validation was intentionally not run by this agent.
<!-- /workflow:673962aba0980d098724 -->

- [complete] 2026-12-05 — Entrada1F:3passos,portao lento e familiares
  Entrance usa ArrivalWalk.cs com3passos seguros depois soleira, celulasActor sincronizadas, fecho.66->1.4s (tempoanimacao), aguardaSummonTowerEntryantesunlock. Tutorial/starterKewne continua invocadoandando; skipdialogagora tambemexecutaentradaape(emvezdesaltararrival). EnterTower colocaoutrosfamiliaresnabag, starterKewnefora. CompilePASS;Validate trajetoreto/curva/ocupante/interpolacao/skipPASS;Layouts tutorial31,62->31,59 e32seedsPASS;Sequence3casoslock/door/cleanupPASS;regressao4summoncoroutinesClassicHD PASS. Validation/TowerArrival Before/Validate/Layouts/Sequence/results. Console0erros;3warningshistoricosfixtureAudioSourcedesativado, corrigidafixture eultimarodadasemnovos. SemPlay/build/saves;naotestadocenarionormalcom2invocacoesvivasnacena. Indice473C#;Graphifyqueryindisponiveluvtrampoline,relatorioexistenteconsultado.

- [complete] 2026-12-05 — Importacao notifier/fontes corrigida: notifier.ogg era80bytesdetexto; restauradode ../audio_cache/notifier.ogg(Opus) convertidoparaVorbisq8,mono48kfonte,GUIDpreservado. ffmpegdecodePASS;UnityForceImport clip10.296s/454053samples44100mono. LiberationSans+WindowFont metasreserializadosviaEditorv4preservandoGUIDs econfiguracaoviva/fallbacks. Fontescarregamacentoã;compileup_to_date;Console3mensagensoriginais16:25semnovasaposreimport16:30+. LoadAudioDataaceito mas ficaLoadingnoEditorparado(backgroundpostprocessor);naoouvido/semPlaybuild. Validation/ImportRepairs Before/fonts-before/result/audio-decode-result/files.json.

- [complete] 2026-12-05 — Moveiscasa generica atlasUV: usuario“generalbuilding”identificadoPreviewcomoInterior_23_generic_house(naoGeneralStore16). Mesa33/34/35 earmarios18/19 remapeadosapenasHD para madeiralimpasemquadros/ornamentosgigantes;208verticesUV,Classicoriginais. NovoTownInteriorScene.GenericFurniture.cs+hooks;semalterartexturasblobs/manifests/geometria/colliders. CompilePASS;ValidatePreviewSceneClassicHD208UVmask/geometrycollidersPASS;GPUgeneric-before-after.pnginspecionado. Validation/GeneralStoreFurniture(nomehistorico)backup/atlas/geometry/Validate/RenderGeneric. Console0erros4warningsIL2CPPdebuilddousuarioanteriores;semnovosdestatarefa. SemPlay/build/saves;indice474C#. Graphifyqueryuvtrampolineindisponivel.

- [complete] 2026-12-05 — Gifticons4presentes:GeneralStoreIconreusaSuppliedItemSprite(gift_box)paraCreme,Rosas,Bolsa,Anel;inventory_textRosasroses->gift_box(outros3jausavam).ClassicHD8checksloja/inventarioPASS;compileConsole0erros0warnings. Validation/GiftIcons Before/result;semassetsduplicados,Playbuildsaves. Pedido“Rodas”interpretadoRosas(itemexistente).

- [complete] 2026-12-05 — Cerca/portao carpintaria atlasHD: page8clut29769/29771/29772 usavam faixasmetalrebites; novoCarpenterFenceUv remapeia208UVs limitadosloteX79.2..88.8Z65.9..69.8 para madeirax36..59v195..220. Hookaposcidadevegetacaomodificadores;ClassicUVoriginais egeometria/colisaopreservadas. CompilePASS;ValidateRender208UVmaskClassicHD/meshPASS;GPUfence-before-after.pnginspecionado. Validation/CarpenterGate backup/resource/atlases/result. Captura inicialpesada timeout(apenasfixture); otimizada eultimarodada~3s. Console0erros0warnings;semPlay/build/saves;indice475C#.

- [complete] 2026-12-05 — Pavimento ao redor das casas unificado com estrada: TownGroundDetail.cginc elimina mistura residual20% do desenho nativo nos pixels neutros do pavimento (pavement*.8 -> pavement). Mesmo padrao mundial/escala/alinhamento, grama e fachadas preservadas pelos filtros existentes; somenteRedesigned. GPU ilha real page13clut30146 UV192.5..223.5/128.5..159.5 inspecionada em Validation/HousePaving/before-after.png; shader sem erros, compilePASS/Console0erros0warnings. SemPlay/build/saves. Tentativa inicial page11 descartada antes da entrega; somentecginc temmudanca runtime final. Graphify query falhouuvtrampoline.

- [complete] 2026-12-05 — Cristal do Vento impede acoes de familiares/inimigos: ScheduleInventoryAction recebe windCrystal apenasCrystal/subtype3, aplica consumo/efeito valido antesdeCommitTowerTurn e iniciaStartReturnMagic diretamente. SemAI/movimento/ataques/custosMPdo turno; uso impedido porstatus continua caminho normal. Outrositens e retorno porfruta preservados. CompilePASS/Console0erros0warnings; Validate.cs testa ramo antesdeplanejar, efeito falho semturno, busy e itemnormal. Animacao de sucesso naoexecutada emfixture/semPlaybuildsaves. Validation/WindCrystalTurn backup/result. Graphifyquery falhouuvtrampoline.

- [complete] 2026-12-05 — Erva medicinal/Pita/BigPita bonus feedback: ApplyInventoryEffect compara MaxHp/MaxMp antes/depois e acrescenta log [unidade] aumentou vida maxima/MP maximo em1, somAttributeIncrease616 (fonte decomp use_item_to_increase_attack.c). Erva de loja subtype15 compartilha bonus de vida cheia, recuperacaoParam preservada. Sem aviso falso quando parcial/limite255. CompilePASS; fixture10casos full/partial/cap PASS,Console0erros0warnings. Validation/ItemStatBonus Before/Validate/result; som naoouvido/semPlaybuildsaves. Graphifyqueryfalhouuvtrampoline.

- [complete] 2026-12-05 — Ghosh duelo torre HD/apoio: SpawnActor speciesGHOSH agora aplica RetailResidentBanks gh o sh (bankgosh) com swapHDstreamed/nativo, como visitantecidade. RetailTownResidentSpriteView FloorAnchorOffset=-.55 compensa CellPosition centralizado semmudarcelula/colisao; filaMonsterSpriteAction ignora viewdesabilitada para naoreativar spriteclassico sobreHD. Locomotionusa residentview. CompilePASS/Console0erros0warnings; ValidateSpawnActor real2estilosPASStexturaHD/offset/semviewconcorrente. Validation/GhoshTowerHD Before/Validate/result. SemcapturaGPU/Playbuildsaves; clipsdecombateHDdedicados nao criados, usa banco de residente existente. Graphifyqueryfalhouuvtrampoline.

- [complete] 2026-12-05 — Inventario mostra saldo ao lado da contagem: Inventory.cs cabecalho Itens/Familiares n/20 seguido de _gold G, usando texto ajustavel existente para reservar Ordenar/configuracoes. CompilePASS/Console0erros0warnings;semcapturaPlaybuildsaves. BackupValidation/InventoryGold. Graphifyqueryfalhouuvtrampoline.

- [complete] 2026-12-05 — Nico doacao fonte mostra marcador ouro: ShowMoneyHud CornerHud habilitado ao falarcomnico retratoscoleta2/contagem3; reusa placatopodireitoicone/saldoHudGoldText atualizado. Fixture4estados coleta/contagem/neutro/fechadoPASS;CompilePASSConsole0erros0warnings. Validation/NicoMoneyHud Before/result;semPlaybuildsaves/captura. Graphifyqueryfalhouuvtrampoline.

- [complete] 2026-12-05 — Koh banhoHD: BuildHomeBathScene usavaPNGnative diretamente eignorava KohActionsHD/bath. Agora AssetMode carrega atlasHD576x864, PixelScale3 conserva tamanho;SetHomeBathPose recorta288 emvez96 apenasHD. Classicnative preservado. Fixture12poses2estilos3casasPASS atlas/recortes/escala;compilePASS. Validation/HomeBathHD Before/Validate/result;semPlaybuildsaves/capturaGPU. Graphifyqueryfalhouuvtrampoline.

- [complete] 2026-12-05 — Engrenagem centralizada: CornerHud DrawCornerSettingsButton desenha icone18 pelo button.center-9 nosdoiseixos (antes margem3 no26,deslocamento1px). CompilacaoPASS;semPlaybuild/captura. Graphifyqueryfalhouuvtrampoline.

- [complete] 2026-12-05 — Icones HD XP/vida/MP: 3 PNG64x64 transparentes em Resources/Reimagined/Tower/Familiar_exp_star,hp,mp; fontes/prompts/preview em ArtExperiments/StatusIconsHD. AssetMode6loadsPASS Editor parado (XPnative8x8,HPMP7x7;HD64x64). Revisao automatica havia bloqueado eval por limite temporario, retomada funcionou. SemPlay/build.
- [complete] Fila visual recebida durante icones/plantas: borda poco pedra (39a3e831); armarios GeneralStore atlas (5ffdc255); plantaFortuneTeller fundo preto (0448cb86); remover4glowslaranja luminaria e coberturas2janelas (b44f32e0/0c2b5680); collider cerca MonsterShop resolvido2026-12-05(verentradaabaixo); plantasClinica1 preto (c3470c89); plantasfloresvermelhas interior preto/pixelado+terra(1e76dcd2); Kohsleep pernaextra perto rosto(009fdb42). Nao alterados ainda. Screenshots em C:/Users/tecbr/AppData/Local/Temp/codex-clipboard-<id completo no chat>.png. Proximo: terminar plantas externas atuais e tratar esta fila. (Codex,2026-12-05) FECHADO 2026-12-09: borda do poço, armários, planta da vidente, brilhos/janelas e cerca já corrigidos (WellStoneRim, GeneralStoreFurniture, FortunePlantAlpha, FortuneDecor); plantas da clínica e perna do Koh dormindo movidas para o item consolidado no topo.

<!-- workflow:92bee2f3ab46ff60b62a -->
- [complete] Geometria HD dos caules das flores (2026-12-05T15:59:23-03:00)
  - Onde parou: TownFlowerStems.cs criado; cada par de triângulos agrupado pelo AABB quantizado, clamp do pé dos caules em y>=0.03; integração parent já conectada; recompile final PASS, diff-check PASS.
  - Próximo passo: Renderizar a cidade no Editor e confirmar que cada flor tem um caule conectado, sem interseção com o chão
<!-- /workflow:92bee2f3ab46ff60b62a -->

- [complete] 2026-12-05 — Plantas externas:13canteiros comterra/raizes dentroborda,92caules branca/rosa/amarela,HDonly. TownPlanterSoil/FlowerStems+NaturalSurfacekind4;originais/colisores preservados. CompilePASS/Console0erros0warnings;Classic0extras eHDgeometry+3previewsGPUinspecionadas,Validation/FlowerStemsSoil. SemPlay/build/saves. Fila de outras correcoes visuais acima continuaaberta.

- [complete] 2026-12-05 — Kewne nao pula comKoh na cidade: UpdateTownKewne subtrai _townJumpHeight;mantemvoo/acompanhamento/alturadoterreno. CompilePASS e6amostrasrealmethodEditorparadoPASS,Console0erros0warnings. SemPlay/build/saves.

- [complete] 2026-12-05 — SelfiHD variantes0/1 frames1/2: olhosredesenhadossemmanchas/cinzasexternos,corpo/cabelo/alphae pixelsforadosolhosidenticos. Accepted+runtimePNGfontes+4blobsDXT5instalados. Pixelchecks eEditor4mipchainuploadsPASS/compileup_to_date/Console0erros0warnings. ArtExperiments/SelfiBlinkCleanup before-after,prompt,backups. SemPlaybuildsaves.

- [complete] 2026-12-05 — Wreath despertar aposdesmaio: removidacontinuacao explicitaWeedyGetupYupPp;conversa termina5falasWreath. Fixture5paginas/callbackantigosubstituido/semWeedyPASS,compileConsolePASS. Validation/DefeatWakeDialogue. SemPlaybuildsaves.

- [complete] 2026-12-05 — Item actions ciclico cima/baixo,mesmocaminho teclado/controle;listavaziafecha submenu. Inventory.cs,compilePASS. SemPlaybuildsaves/testeinterativo. BackupValidation/ItemActionsWrap.

- [complete] 2026-12-05 — ChangeAI agora1Stay2Follow3MixMagic4PreferMagic5AttackDirectly6AttackAggressively;Kewne novo inicia4. Saveenumantigopreservado,configuracoesjásalvasrespeitadas. Menu/atalhos/navegacaoalinham. Compile+6positions/Kewne/navigation/save-roundtripsPASS Editorparado;Validation/FamiliarAiOrder. SemPlaybuildsaves.

<!-- workflow:639a86407a26d197c449 -->
- [complete] Criar fixture standalone para validar fases sequenciais de turno (2026-12-05T16:42:01-03:00) CONCLUÍDO (Validation/SequentialTurns passa).
  - Onde parou: Criado Validation/SequentialTurns/Validate.cs; script Roslyn Edit Mode com 4 cenários. Root apontou que teste 1 precisa Level 99 para não confundir HP ganho por level-up e está assumindo a revisão/execução do fixture.
  - Próximo passo: Root ajusta fixture, executa ScriptEval conectado ao Editor parado e confirma os quatro cenários e counters; corrigir eventual falha evidenciada pelo resultado.
<!-- /workflow:639a86407a26d197c449 -->

- [complete] 2026-12-05 — TurnosKoh->familiaresvivos->monstrosvivos,comefeitos/mortesentrefases. Status/veneno/vitais/contadorturnouma vez;misturaacopladaKohpreservada. Compile+5casos37checks+SmokeMaxDelta+WindCrystal+AIOrderPASS Editorparado;ultimarodadasemnovoserros(fixtureinicialgerouEditorFXerrors,verREADME). Movement/SequentialTurns/Run/RemoveGenerated. Validation/SequentialTurns;semPlaybuildsaves/visualfullgame/suitePlayMode.

`n- [complete] 2026-12-05 — Cristal do Vento: ReturnPose usava colunas0..2 deitado/getup; agora mantem coluna5 em pe durante subida/dissolucao. Ambos estilos, arte/timing/efeitos preservados. CompilePASS; fixture prefab isolado1024selecoes8direcoes64ticks2estilos+releasePASS. Validation/WindCrystalPose; semPlay/build/saves. Graphify indisponivel uvtrampoline.

- [complete] 2026-12-05 — AuditoriaPicket: roubo50%,slotaleatorio/protecao/custo2MP conferidos decomp. Divergencias confirmadas teleporteapos tentativa ausente,fugaape eataqueencurralado(adaptacoespedidas);Quickatualsosegundopasso,naosegundaacao;transferground/heldnaoportadaenemi. Documentation/PicketBehaviorAudit.md;semruntimechanges,compileup_to_date,Console0errors4warnings. Proximo se solicitadoparidade:tracerschedulerQuick e implementarsegundadecisao semrevogarfugaape.

- [complete] 2026-12-05 — AuditoriaAI46especies(excetoPicket): matriz completa Documentation/MonsterBehaviorAudit.md, achadosC1..C7/S1..S20 e fontes. Nenhumruntimealterado;adaptacoesanteriorespreservadas. Validation/MonsterBehaviorAudit:27hashes42samples/cobertura46IDsunicosPASS. Fixture suplementar naoexecutada(EditorPlay);semcontrolarpartida/recompile/build/saves. Proximo se solicitadocorrigir:priorizarselector magias,sono,Garuda/Manoeva/Pulunpa/Barong,habilidadesprovisorias;preservarpedidosanteriores.

- [complete] 2026-12-05 — CercaMonsterShop:56capscolisaoaltura1igualmesh,27groundcleanup;geradoreJSONcorrigidos. Offline280samples/porta/colisaorestantePASS. Validation/MonsterShopFence. C#inalterado;EditorPlaynaocontrolado,semtestepartida/build/saves. Reiniciaraexecucaoatualpararecarregardadoscacheados;conferenciavisualnaopartidarealizada.

- [complete] 2026-12-05 — Vivianvariant0frames0..2Accepted conferidosnoRedesigned:fontes e3payloadsDXT5jaidenticos;sincronizados/verificados1256mipsmanifest,Classicpreservado. Nenhumamudancavisualnecessaria. Validation/VivianPortraitInstall result/Before. EditorPlaynaocontrolado;semGPUtest/build/saves.

- [complete] 2026-12-05 — Clinicas0f/10colisorescamasemesamatchmesh:10camas+mesacentralseparadacadeira;paredes/arte/outrasroomsintactas. Offline104triangles;Editor2rooms8walls14rects12blocked9free+Integration24TownPositionOpenPASS,compileup_to_date/semnovosConsoleerrors(2historicos). Validation/ClinicColliders;semPlaybuildsaves. PodevoltaraPlay.

<!-- workflow:0aff358ac723a871c74b -->
- [complete] Estender fixture IA: Barong, MP nativo e tabelas do relatório (2026-12-05T22:01:47-03:00)
  - Onde parou: Validate.cs compara JSON de extração a metadados runtime, Barong e gastos MP; diff-check limpo; não executado no Unity conforme solicitação do Root
  - Próximo passo: Root executa fixture após compilar runtime e corrige qualquer falha do teste
<!-- /workflow:0aff358ac723a871c74b -->

- [complete] ValoresIAconfirmados:sono/MP/cegueira/chancesunicas/magias/Garuda/direcionais/danoGolemTyrantKiller/Saber/Barong corrigidos;extracaonativa e17134checksPASS+Sequential37/WindCrystal/AIOrder,compilePASS Editorparado. Documentation/MonsterAiCorrections.md,Validation/MonsterAiParity. SemPlaybuildsaves. (Codex,2026-12-05)
- [complete] ParidadeAI mecânicasrestantes:Quicksegundadecisão,Tyranttransformação/status1A,Killerliftvisual,Stealthfloorflag4/ciclo,Manoevacópiavisual/estados,PulunpaA7A8,UBoatemerger,Glacierelemental eoutrosgates;valoresconfirmadoscorrigidos,nãoparidadeintegral. Próximo:portarschedulernativo edepoisestados;fontes eescopo Documentation/MonsterAiCorrections.md. (Codex,2026-12-05) ATUALIZAÇÃO 2026-12-09 (Claude): Quick com segunda decisão completa (fase QuickMonsters) e fúria do Tyrant como estado próprio feitos (Validation/MonsterMechanics/Validate.cs, 26 checagens; regressões SequentialTurns/PartyWalking/MonsterAiParity/FamiliarCommandPriority/WindCrystalTurn/PickupLog passaram). Continuam abertos: Stealth (revelação nativa não localizada no overlay), U-Boat emergir, Pulunpa A7/A8, Manoeva, Killer visual, Garuda warp, Glacier/Blume/Zu/Kraken/Baloon. ATUALIZAÇÃO 2026-12-09b (Claude): Stealth (só a Lupa revela), U-Boat (emerge e golpeia no mesmo turno), Manoeva (nível 10/20, casa à frente, sem sorteio, só sem alvo) e afinidade de água do bloco do Glacier feitos (Validation/MonsterMechanics2, 18 checagens). Sem fonte suficiente/pendentes: Pulunpa A7/A8 (campo ligado por roteiro fora do módulo), sequência visual do Killer e warp do Garuda (precisam de arte), Blume/Zu/Kraken/Baloon (seletor já confere; o restante depende de callbacks visuais). FECHADO 2026-12-09: implementado o que tem fonte (ver CLAUDE.md); restante consolidado no topo.

- [complete] 2026-12-05 — Pausasdos turnos reduzidas: Koh preserva duracao; fasesfamiliares/monstros usam50% dotempo anterior, semespera quandoatoresparados/semacao. Efeitos/mortes/contadores continuamresolvidos. Movement/SequentialTurns;6casos40checks+Smoke+WindCrystalPASS Editorparado;compilePASS. Walk+follow<=245ms antes320ms,medidaisolada Validation/SequentialTurnPacing/timing.txt. SemPlay/build/testevisualdepartida. Theft/throw/FX mantem seus limites;thrownEggs conservadoramenteexigemfase. Graphifyuvtrampolinefalhou. (Codex)

- [complete] Fila visual recebida durante turnos: manchaFortuneTeller corrigida emcodigo,validacaoEditorpendente(verHalWellGrass);criancasarcade/4atoresroleta corrigidos126pivosHD(verMinigameResidentGrounding);armarios/mesaspage22corrigidos(verSharedFurnitureWood);bordasboliche/toupeirascorrigidas(verArcadeEdgeFlicker). Nenhumaalteracaoaindanessafila. Proximo:diagnosticarapoioHDdosresidentes egeometriacoplanararcade,separadamentedaspausascorrigidas. (Codex,2026-12-05) VERIFICADO 2026-12-09 (Claude): HalWellGrass, MinigameResidentGrounding, SharedFurnitureWood (1c e 23) e ArcadeEdgeFlicker passaram.

- [complete] 2026-12-05 — CaminhadaKoh+ambosfamiliaresjuntos,depois monstros;exploracaosegura.081s(antes.245s),movimentodistantesempausa,counters/AIpreservados,raio5incluicolareseaproximacao. Compile+PartyWalking5/424+Sequential6/40+Smoke+WindCrystalPASS Editorparado. Validation/PartyWalking;semPlaybuild/saves/benchmarkWebGL.
- [complete] 2026-12-05 — Qualquer comando diferenteMix bloqueiaTryCastSelectedMixMagicantesMP/efeitos;seletorjarespeitavaordens,executoragoraprotegido. Amboscolares,Mix/PreferMagic,6ordens,turnosreais4tipos,outrocolarpodeassistir;200checksPASS,compile/Console0erros0avisos. Validation/FamiliarCommandPriority baseline/Before/README;semPlaybuildsaves/reproinputaovivo.

- [complete] Grama FortuneTeller:HalWell.cs agora removefundacao4x4 eusa fontelimpa(28,87),naotilemarrom(27,87). Offline152facesraw/32patchPASS eatlasinspecionado. Validation/HalWellGrass/Validate.cs pronto;Pipeline expira emeditorstatus/eval/recompile. Validacao retomada2026-12-05:EditorPASS32triangulos/UVgramalimpa/idempotencia,144facesremovidas;semcapturaGPU;backupemBefore. (Codex,2026-12-05)

- [complete] 2026-12-05 — CriancasArcadeBoy/Girl e4adultosroleta apoiadospelos126pivosHDmedidosnoalphaDXT5>=32,clearance.5pxHD.6JSONs;aliases2metadadosseparados,Classic/atlas/timing/posicoesinalterados. Tools/fix_minigame_resident_grounding.py,Validation/MinigameResidentGrounding Before/result/Validate. Editorcomponente real126PASS,compilePASS/semnovoserrosConsole(4avisosbuildanteriores). SemPlay/build/capturaGPU.

- [complete] 2026-12-05 — Bordastoupeiras/boliche:fasescoplanares sobrepostas removidas/recortadaspreservandoUV. Arcade09 22triangulosafetados(4removidos),boliche0c32removidos;0sobreposicoesaposfix(antes45/64pares). JSONgeometria,Toolfix_arcade_edge_overlaps;ClassicHDcompartilhamfix. Editor2previewscenesPASS+GPUantesdepoisinspecionado;idempotenciaPASS,semnovoserrosConsole. Validation/ArcadeEdgeFlicker Before/analise/render. SemPlay/build;Arcade2a14paresnaotratados(paredeoutroslocais,foradoescopo).

- [complete] 2026-12-05 — Mesas semsimbolos/armariosatlasmadeira:PrepareGenericFurnitureUv deixoudeexigirInterior23;agoraseleciona5materiaispage22dedicadosmoveisreusadosnosgenericbuildings/casas/clinica. Semnovastexturas eClassicpreservado. Editor1c+23 cada208UVsPASS,ClassicHD/colliders/geometriapreservados;GPUfullroom eclosearmarioantesdepoisinspecionados. CompilePASS/semnovoserrosConsole. Validation/SharedFurnitureWood Before/fixtures/capturas. SemPlay/build.

- [complete] 2026-12-06 — Fortune Teller: removida superficie dedicada page181clut28800 (20triangulos:4glowslaranja+2coberturasjanelas). Luminaria opaca/janelas/tablado preservados; ambosestilos. TownInteriorScene.cs; EditorPreview valida8superficiesintactas e0submeshglowextra;GPUantes/depoisinspecionado Validation/FortuneDecor. CompilePASS Console0erros0avisos;semPlay/build/saves.
- [complete] 2026-12-06 — Bordapocos em pedra noRedesigned: TownWellRimUv remapeia216UVs horizontaispage137clut28736 parafaixapedracinceladacinza(1..30,147..158),sembolasdouradas. Classic restauraUVexatos;geometryintacta. HookRetailTown aposCarpenterFence;EditorfixtureeGPU Validation/WellStoneRim PASS;compileConsolelimpos. SemPlay/build/saves. Fonteanterior66..76/232..250descartadaapospreview.
- [complete] 2026-12-06 — PlantasvermelhasHD: atlas1024x512 transparente novo Town/Plants/RedFlowerAtlas, folhas29131/flores29132 comalpha; capvaso29005 terramarromproceduralcomprofundidade,somenteHD. TownInteriorScene.RedPlants.cs/HdObjects eInteriorObjectSurface.shader;Classicpreservado. CompilePASS eGPUClassic/HDinspecionado Validation/RedInteriorPlants/before-after.png. SemPlay/build/saves. Bloqueiodeaprovacaoporquota anteriorresolvido;fixtureexecutou normalnaretomada.

- [complete] 2026-12-06 — Barracas afastadas1tile: camisetas/vendedor center_pop (72,75)->(73,75), esquerda na camera cidade yaw180;bolinhos ancora(37,55)->(36,55),direita. VendedorShin,arte,TownObjectinteracao ecolisao derivadosmesmo centro;camisetasview/colliderseguemvendedor. FountainTownspeople/OctopusDumplingStall/TshirtStall;ClassicHD. CompilePASS;semPlay/build/saves/capturavisual. Backup Validation/StallSpacing/Before. Graphifyqueryfalhouuvtrampoline.

- [complete] 2026-12-06 — PlantaFortuneTeller semfundopreto nasfolhas: page149clut28736 ilhaUV64.5..95.5x64.5..95.5 usa recorte local RGB/alpha>.065 noInteriorObjectSurface (PlantKind4). Nao altera pixels,vaso,mobiliarioouClassic. TownInteriorScene.RedPlants.cs atribui apenasInterior17. PreviewGPUantes/depoisinspecionado Validation/FortunePlantAlpha/before-after.png;compilePASS Console0erros0avisos. SemPlay/build/saves. Backup Before;Graphifyqueryfalhouuvtrampoline.

- [complete] 2026-12-06 — ArmariosGeneralStoreInterior16:superficie9page21clut29062 amostrava painelbronzecomcirculos,UV96.5..127.5/96.5..127.5. PrepareGenericFurnitureUv remapeiasomenteHD para portasdemadeira x.5..31.5,mesmoY(-96pxX). Outrosmoveis/Classic/geometriaintactos. PreviewGPUantes/depoisinspecionado Validation/GeneralStoreCabinet;compilePASS Console0erros0avisos;semPlaybuildsaves. Backup Before;Graphifyqueryuvtrampolinefalhou.

- [complete] 2026-12-07 — Commit do projeto sem ArtExperiments: pasta removida apenasdoindiceGit (arquivoslocaispreservados), .gitignore mantemexclusao. Perfisnavegador/playerslocais Validation/UnityPlayCrashDiagnostic, AssetBundles Validation/WebDeferredResourcePacks e ProjectSettings/*.before-diag tambemexcluidos dopacote. Codigo/assetsruntime/docs/fixtures restantes incluidos. Semreescreverhistorico/remotopush. CompilacaoEditor nao repetida(tarefaGit;pluginUnityindisponivel),ultimasalteracoespassaram2026-12-06.

- [complete] 2026-12-07 — Auditoria/limpeza dos4commitslocais: ab327c9 haviaintroduzidoArtExperiments(20150arquivos) eValidation(69939);dc9950c adicionou409Validation. Recriadas4arvores semambasaspastas,sobrebase1f59145confirmadacommainsRemoto. Codigo/assetsdemaispreservados,arquivoslocaisintactos,ignoreambas. Backup refs/backup/before-art-validation-cleanup. Sempush/forcepush. Evidencia local Validation/GitCleanup/report.json e mapa de hashes;verificacao automatica4trees eparidadedemaispaths.

<!-- workflow:2a92eeda63cf20804340 -->
- [complete] Criar fixture MonsterIdle Classic (2026-12-07T15:25:24-03:00)
  - Onde parou: Validation/MonsterIdle/Classic.cs criado pelo subagente e revisado pelo root; executado no Editor parado:50checksClassic PASS.
  - Próximo passo: Validacao concluida pelo root; evidencia Validation/MonsterIdle/classic-result.txt
<!-- /workflow:2a92eeda63cf20804340 -->

<!-- workflow:baea73fc942df23d2de5 -->
- [complete] Criar fixture de corrida analogica mobile (2026-12-07T18:21:21-03:00)
  - Onde parou: Validation/MobileGestures/Run.cs criado; sem chamadas Unity. Graphify query falhou uv trampoline.
  - Próximo passo: Root revisar/rodar o snippet no Editor parado e ajustar falhas do fixture
<!-- /workflow:baea73fc942df23d2de5 -->

<!-- workflow:6655e3317e2c68067825 -->
- [complete] Adicionar dados e loot da Varinha do Arquimago (2026-12-07T22:46:25-03:00) CONCLUÍDO (commit 8b7b32af4).
  - Onde parou: Consultados AGENTS.md, HANDOFF.md, CODE_INDEX.md; Graphify falhou com uv trampoline; localizados RollRareFloorItem em TowerItemTrapManager.cs, Loot em SecondTowerItems.cs e textos de varinhas no inventory_text.json.
  - Próximo passo: Fazer backup Validation/ArchmageWand/Before, inserir texto e entradas raras, validar JSON/tabela por inspeção e marcar complete.
<!-- /workflow:6655e3317e2c68067825 -->

- [needs test] Engrenagem fornecida128RGBA,CornerHud semchrome+hover;SettingsGearVisual noMenu mobile dos2layouts mantendoinput/rect. OfflinePNG/alpha/diffPASS. Compilacao/Console/previewpendentes:CLIausente,Pipeline toolsnaoexpostos;auto-review rejeitourestaurarCLI(instaladorscriptremoto alteraambiente). Proximo:conectarUnityPipeline/CLIautorizada,compilar e testarhover/clique/touchcitytower;backupValidation/GearButtons/Before. VarinhaArquimagoaindapendente(dados/loot/shader/arte/testes). (Codex,2026-12-07)

- [needs test] Iconesmobile bag/confirm/cancel/bike(cidade)/joystick128RGBA instalados;SettingsGearVisual compartilhado eBuild(towerLayout). Direcionalmantemanalogico/raycast/range comhandleinvisivel. ExcecaoCreateImplKoh corrigidamovendoMPBdeinitializerparaPresentArchmageGemTint;NullRefssubsequentesprovavelmentecascata. OfflinePNG/meta/diffPASS,Validation/MobileIconSet/Before+result.json. Proximo:compilar e conferirConsole/instanciarKoh e2layouts emEditorisoladoquandoPipeline/CLIacessivel;nao controlarPlay. VarinhaArquimagoaindaincompleta. (Codex,2026-12-07)

- [needs test] HUDtorre gear esquerdaouro,moedanoG;mobileoculta4botoescamera,settingstorreinferior;attackatk/waitrestTorre/bikeCidade,PNGs128RGBA. Pinchswipejaambasareas preservados. OfflinePNG/meta/diffPASS. Proximo:validarcompile/Console e layout/taps/gestos noEditorconectado;backupValidation/TowerMobileHud/Before. (Codex,2026-12-07)

- [needs test] Mobile1.5confirmcancelbagbikelift (138x93),liftCidadeantigosettingsinferior;128RGBA novo. Gridmantemgaps6/8;simulacaoprefabsCity/Towerzerooverlap. PressãovisualchildImage90%y-3 semmudarhitbox;joystickinclina16graus/intensidade comretorno e resetfoco. Overlay/SettingsGearVisual;indiceatualizado,diff/PNG/metaPASS. Proximo:compilar/Console e previewinterativo2layouts noEditoracessivel;backupValidation/MobileButtonScale/Before. (Codex,2026-12-07)

<!-- workflow:36bde66f289a35683683 -->
- [complete] Validar layout mobile aumentado (2026-12-07T23:39:12-03:00)
  - Onde parou: Validation/MobileButtonScale/layout-result.json; offline overlap check confirmed minimum gaps 6x/8y, no intersections in City/Tower
  - Próximo passo: Root can continue integration; no further validation in this subtask
<!-- /workflow:36bde66f289a35683683 -->

- [needs test] MobileConfirmThrow: throw128RGBA novo; Confirm vira attack/iconeThrow ao carregar item/monstro/vaso e retorna ao soltar; menus mantemConfirm. CacheBuild,releaseantesrebind,hitboxpreservada. MobileControlsOverlay/SettingsGearVisual/MobileInput. OfflinePNG/meta/revisaocaminhosPASS,Validation/MobileThrowButton/Before+result.json. Proximo:compilar/Console e validar levantar/arremessar/soltar/menusem2layouts noEditorquandoCLI/Pipelineacessivel;semPlaybuildsaves. (Codex,2026-12-07)

- [needs test] BotaoMotoToggle: skipAction cidade usa TryAuraBikeInteraction quando montado, Summon a pe; ambos mobile/teclado, torreWait preservado. Controller.cs; backup Validation/AuraBikeToggle/Before. Proximo: compilar/Console e conferir montar->botaoMoto->desmontar noEditor acessivel, incluindo gate de salto. (Codex,2026-12-07)

- [needs test] BotaoMotoMount: input cidade prioriza TryAuraBikeInteraction antesSummon: proximo<=1.5 monta, pilotando desmonta, longe chama. Controller.cs, backupValidation/AuraBikeMountButton/Before; revisaoestatica. Proximo: validar tres estados teclado/mobile e compilar/Console quandoEditoracessivel. (Codex,2026-12-07)

- [needs test] VideoDoubleTap implementado mouse/touch350ms porclip: Opening avanca1video, Prologue encerra sofilme/proximacena, Credits encerra. VideoInput.cs+Update+Prologue; backupValidation/VideoDoubleTap/Before. Revisaoestatica/diffPASS; proximo: compilar/Console e validar duplo/simples/lento/trocaclip emEditor conectado, semcontrolarpartida. CLI/Pipelineindisponiveis. (Codex,2026-12-07)

- [needs test] TitleDoubleTap: VideoInput reconhece duplo mouse/touch durante subida/chegada menu e conclui animacao viaTitleMainStarted;consome toque para nao abrir opcao. BackupValidation/TitleDoubleTap/Before,revisaoestaticaPASS. Proximo:compilar/Console e testar duplo durante subida,cliqueunico e opcoes aposchegada noEditorconectado. (Codex,2026-12-08)

- [needs test] MobileFacingSwipe: horizontal livre vira Koh esquerda/direita da tela parado,cidade/torre; semturno/Move. MobileTouchGestures+MobileGestures+Update; backupValidation/MobileFacingSwipe/Before. Verticalcamera/pinch/joystick preservados. Proximo:compilar/Console e testar swipehorizontal nosyaws,interacao joystick/menus/pinch emEditorconectado. Revisaoestatica/diffPASS;semPlaybuildsaves. (Codex,2026-12-08)

- [needs test] MobileFamiliarToggle: map/rest/follow/wait128 instalados,FollowWait alterna amboscolares comoverride separadoAI1..6;waitparatudo,followsegue;novocomandoindividual/AI/formacao limpaoverride,autoMixsuprimida;savepreservaAIoriginal. Overlay/MobileInput/Controller/FamiliarOrders/InventoryMenu/SpellPresentation. OfflinePNGmeta/revisaoPASS,Validation/MobileFamiliarToggle/Before+result.json. Proximo:compilarConsole e validar2colares6AIs/manual/save/toggleicons emEditoracessivel;semPlaybuildsaves. (Codex,2026-12-08)

- [complete] MobileInventoryLayout: atalhoFamiliars/Items removido mobile;ConfirmCancelOSBreais posicionados emshortcuts44GUI,gap8;restauram layoutfora. Nomefamiliar abrestatus,CancelvoltaItens,Confirmacoes. Overlay/MobileInput/Inventory;backupValidation/MobileInventoryLayout/Before. Proximo:compilar/Console e validarposicaoSafeArea/escala2layouts/statusbagcolares/submenus/cancel/restore noEditoracessivel. Revisaoestatica,semPlaybuildsaves. (Codex,2026-12-08) VERIFICADO 2026-12-09 (Claude): Validation/MobileInventory2 passou.

- [needs test] MobileButtonSwap: confirm<->inventory/cancel<->lift emCityTower aposArrange,antescapture layoutinventario. Tamanhos/gaps preservados,semrebind/parentchange;inventario aberto mantem botoes nopainel. MobileControlsOverlay.cs,backupValidation/MobileButtonSwap/Before. Proximo:compilar/Console e conferir2layouts+abrirfecharinventario quandoEditoracessivel. (Codex,2026-12-08)

- [needs test] MobileSliders: HudFormSlider/scrollbar antesmouseonly,agora captura touchId/controlID e dragcontinuo GUIinverse,incluivolumegraficos;releaseconsumido/ignoraOSB. MobileInput+HudForm,backupValidation/MobileSliders/Before;diff/revisaoPASS. Proximo:compilar/Console e testar tocararrastarsoltar volumes/graficos/scroll emresolucoes e mobileWebGL noEditoracessivel;naoreproduzidofisicamente/semPlaybuildsaves. (Codex,2026-12-08)

<!-- workflow:5df2d1270aaecad56e4b -->
- [complete] Corrigir sliders touch mobile (2026-12-08T00:51:20-03:00)
  - Onde parou: HudForm sliders/scrollbars touchcaptura implementados; evidencia mouseonly; diffPASS; Editorneeds test
  - Próximo passo: CompilarConsole e validar drag touch volumes graficos scroll noEditoracessivel
<!-- /workflow:5df2d1270aaecad56e4b -->
