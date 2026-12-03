# Patty HD no Redesigned
NativaF_act_paty slot8,TOWN.BINinitializer0x4d95c,tabelas0x800d6988/6990,packages6/1. BancoTown/Residents/Retail/paty36cels/12clips4direções/60ticks. OverlayReimagined mantémIDs/sequências/ticks/loops.
Arteimagegen36poses,3vistas+espelhodireito,3456x2160/cells432/160PPU(scale6),pivô ajustado pela margem24px eground30,âncora original preservada. Cabelo/roupaguiadospelasposesextraídas e retratoAccepted. EspeciaisHDreconstruídos,nãoarteHDextraída.
HasHdResidentArt adicionanomeexatopaty;AssetMode.Load/reloadcompartilhado comNico/Selfi preservaclip/ticks/facing/moving/seated/material/MPB/renderer. Semnovasalocaçõesnosloops. Nãoalteraretratos/quests/serviço/IA/música/colisores/piscina.
ArtExperiments/PattyHD/FullSheet-v1,Tools/install_patty_hd.py/check_patty_hd.py,Validation/PattyHD. Validação concluída2026-11-30:import3456x2160/12mips/160PPU;384seleções ponderadas dos12clips4direções;4trocasmodo/estado/renderer;2guardslegacy;ApplyBankreal/idempotência/remoçãolegadopassaram.8GPUrendersClassic-HD<=1px. Servir selecionawalk evoltaidle comHD. RegressõesNico384weighted/4modos eSelfi64weighted/4modos passaram. Offline36alpha/atlas/clips/ticks/hashes/ZIPCRC;compile/Console atuais0erros0warnings. Graphifyatualizado. SemPlay/saves;usuáriorevisarna partida.
Margem técnica24px porlado mantém pontasfinas docabelo dentrodocel:conteúdo384nominalem432,PPUscale6continua160,pivôrecalculadopelamargem. Alturafrontal+1%calibradapeloGPU.


## 2026-11-30 — Consistência de tamanho

O usuário reportou diferenças nas laterais e na vista para cima. O atlas tinha alturas distintas entre poses neutras e de piscar: laterais294/319/320px, costas264/239/241px, frente297/292/294px. O manifest HD agora calibra27poses de caminhada/piscar para297px de altura equivalente com `frameScales` e `framePivots`;9gestos/agachamentos/saltos permanecem intactos. A correção é feita ao criar os sprites a partir da folha, sem redesenhar/resamplear o PNG ou alocar por frame. Âncora vertical dos pés e animações/tempos nativos preservados; bancos sem calibração continuam1x. `install_patty_hd.py` conserva a calibração ao reempacotar. Fonte/backup/medições em ArtExperiments/PattyHD/ScaleConsistency-v2.

Offline:27alturas/âncoras e36entradas/metadados passaram. Validação Editor desta revisão pendente por Play Mode ativo; não usar resultados antigos como evidência desta alteração. Snippets em Validation/PattyHD/ScaleConsistency e Validate.cs atualizado para PPU por cel.


## Stable frontal hair — 2026-12-01
Owner selected left cel/frame3 as correct. Frame3 is untouched. Frontwalk0..6 and idle3/21/22 now share that exact head/hair, registered using existing scale/pivot metadata. Built-in imagegen supplied only a closed-eye blink patch for22; no new hairstyle replaces the approved reference. Eight frontcels changed,28other cels and bodiesbelowneck preserved; entireJSON,calibration,clips/ticks/Classic unchanged. Specialactions23..25 and all side/back poses preserved. Tools/stabilize_patty_front_hair.py +install/checkentrypoints retain update. Sources/prompts/backups/preview inArtExperiments/PattyHD/StableFrontHair-v2.

Import/general384weighted/4modes/2Classicguards,actual ApplyBank/idempotence/serving,old27cel scale/foot calibration and8GPUheightspread2px passed. The general test's legacyguard was stale because nikotiti/pool_paty now alsohaveHD; it now explicitly checks their original scale inClassic. No runtimeC# change. Front-hair GPU evidence recorded separately under Validation/PattyHD/StableFrontHair.


Final GPU check:9frontcels rendered at512px with productionActorSpriteDepth; hairmaskIoU minimum0.9624 vsapproved3, maximumsilhouettebounddifference2px(1px equivalent at256preview). Remainingdifferencecomesfromper-cel resampling/mips againstpreservedPPUcalibration; nohairstylevariation. Rawapproved3unchanged,28othercels/bodies/JSON/Classicpassed. Compile/currentConsole0errors0warnings; noPlay/saves.
