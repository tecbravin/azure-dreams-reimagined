# Selfi HD no Redesigned
Selfi da cidade e torre usaRetailResidentBanks/selfy_equipped. FonteDUNGEONresource50/bank0x177d800,Tools/build_selfi_equipped.py,clipesidle33/walk18. Civilselfy e piscina pool_selfy são bancos distintos.
Nova arteimagegen mantém versãoequipada dechapéu/cajado;rosto/roupaguiadospelo retratoAccepted.48IDs/36posesúnicas/2clips4direções,ticks/loops originais30Hz preservados. Atlas3072x2304/cells384/PPU106.6667,scale4(96→384),ground16,pivotoriginal. Hatmasknormalizaescala,apoio/bouncenativo preservados. ArteHD autoral,nãodadosHDextraídos.
PartialRetailTownResidentSpriteView.Reimagined agora suporta nomesexatosniko/selfy_equipped,AssetMode.Load e reloaddeestilo preservamclip/ticks/facing/moving/seated/material/MPB/renderer. PPUopcionaljáexistente;filtragemTrilinearsóHDdessasduas. Semalocaçõesnovas emloops. Nico/legacyguards incluídos. Semalterarquests/IA/diálogos/música/colisores/retratos/piscina.
ArtExperiments/SelfiHD/FullSheet-v1;Tools/install_selfi_hd.py/check_selfi_hd.py;Validation/SelfiHD. Validação concluída2026-11-30:import3072x2304/12mips/106.6667PPU;64seleções ponderadas/2clips4direções;4trocasmodo preservandoestado/renderer;3guardslegacy(NicoDad,piscinaSelfi,civilSelfi);ApplyBankreal/idempotência/remoçãolegadopassaram.8GPUrenderscomClassic-HD<=1px;48alpha/atlas/clips/ticks/hashes/ZIPCRC passaram. Nico regressão384weighted/4modos/2guards passou. Compile eConsole atuais0erros0warnings. Graphifyatualizado. SemPlay/saves;usuário revisar na partida.
Perfil da caminhada gerado separadamente em8poses a partir doidle corrigido paraevitar esferaextra no cajado;empacotamento técnico combina essasposes com frente/costas.


## Idle discreto — 2026-11-30
Somente o idle HD foi alterado a pedido do usuario: repouso3.4s, variacao curta0.133s e retorno0.6s (ciclo4.133s); costas ficam na mesma pose. Nico usa42/43frente,44/45perfil e46costas; Selfi usa0/2perfil,4/6frente,8/10espelho e12costas. Caminhada,demais gestos,PNG,pivos,Classic preservados. Tools/calm_heroine_idle.py e instaladores retem ajuste; backups/GIFs em ArtExperiments/CalmHeroinesIdle. EditorNico384/Selfi64selecoes e8trocas/5guards passaram. Offlinehash/clips preservados/checkersZIP passaram. GPUhistorico continua valido apenaspara geometria PNG inalterada, nao como revisao visualdo novo ritmo. SemPlay/saves.


## Revisao 2026-12-10: roupa por area
A cidade usa agora `RetailResidentBanks/selfy`, sem chapeu/cajado, com33quadrosrefeitos e7posesdialogocivis. A torre aplica explicitamente `selfy_equipped` em SpawnVisitor; mantem55quadrosanteriores. Piscina permanecepool_selfy. Isto substitui a selecao compartilhada descrita anteriormente. Evidencia e prompts: ArtExperiments/SelfiProportions/README.md/result.json. ValidacaoEditorpendente.
