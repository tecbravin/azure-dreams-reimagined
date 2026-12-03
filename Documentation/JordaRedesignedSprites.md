# Jorda HD no Redesigned

Banco original `yoda`, F_act_yoda, TOWN.BIN inicializador0x47EA8, tabelas0x800D53C4/53CC. 33quadros/12clips/4direcoes. Atlas3456x2160/celulas432/escala6/160PPU. Clips/ticks/grounding/fontes originais preservados. Overlay em Resources/Reimagined/Town/Residents/Retail/yoda; selecao/troca de estilo pelo RetailTownResidentSpriteView.

Arte imagegen guiada pelo banco extraido, retrato aprovado e estilo Patty/Guy. Fontes/prompts/atlas/PNGs/GIF/ZIP/validacao em ArtExperiments/JordaHD/FullSheet-v1. Ferramentas Tools/install_jorda_fon_hd.py e check_jorda_fon_hd.py. Jorda usa escala por vista sem normalizador de cabeca porque o topo da silhueta e o cajado, calibracao de altura1.015/ancora+2px. Fon conserva variantes de acao semoculos nosquadros21-30.

PlacePrologueActor aplica o banco yoda somente quando Jorda e criado no Redesigned; testeisolado da rota real confirmou bancoHD, ocultacao de primitivas, colliders desligados e prefabClassic preservado. A troca paraClassic numJorda iniciadoemHD restaura banco nativo. Rotas normais de cidade/construcao/homecoming ja usam Apply/ApplyBank. Fon aceita IDsfon ou terminados_em_fon viaBankFor. SemnovosRainCaststills, retratos/dialogos/questsinalterados.

Editor semPlay:384selecoes ponderadas/4trocas/2guardas/ApplyBankidempotente/8GPU porpersonagem passaram,erro limitesJorda1px/Fon2px. PrologueRouteJorda passou; regressaoPatty384passed.69quadrosalpha/atlas/hash/fontes/clips/ZIPCRC passaram. Compilacao eConsole atuais semerros. TesteinicialCLI excedeutimeout masresultado foi gravado; aposEditor estabilizar teste foi repetido comsucesso. Nao dirigimos partida/cena completa nemPlayerPrefs.


## Idle somente sobrancelhas — 2026-11-30
RevisaoHD BrowIdle-v2: corpo/pes/cajado sao a mesma pose2frente/7perfil; apenas regiao superior das sobrancelhas usa4variantesimagegen em novosframes33..36. Costas usam12fixo. Atlasdimensoes/pivo/PPU mantidos;33quadrosHDanteriores eClassic byteidenticos. Idle tem repouso2s e arco/retorno breves, demais11clips inalterados. Tools/install_jorda_brow_idle.py e --check reproduzem/verificam; wrapperinstall_jorda_fon_hd preserva ajuste. Offlinezeroalteracoesforaregiao/33originais/hashClassic;Editor37frames/384weighted/4modos/2guards/ApplyBankidempotente passaram. Compile0erros;Console0erros/1warningpreexistente. SemPlay/saves. Fontes/backups/GIF emArtExperiments/JordaHD/BrowIdle-v2.
