# Silver HD azul-claro

Variante de cor do GrandpaHD solicitada pelo usuario; roupa verde trocada por azul-celeste via imagegen. Versao azul-royal inicial rejeitada por ser escura; final `exec-ff971bd7-0c8e-409a-b7b5-e3e197f4befb.png`. Rostos/olhos visiveis, bengala, mangas brancas e demais cores mantidos como referencia.

Banco `silver`, F_act_silver slot21/TOWN.BIN0x4EAF0, tabelas0x800D6C4C/6C54, CLUT576.21quadros/12clips/4direcoes, ticks e grounding nativos. Overlay em Resources/Reimagined/Town/Residents/Retail/silver;3456x1296/celulas432/160PPU. AllowlistHD reconhece silver, troca de estilo preserva estado. Rotas usam Apply(instance,"silver"); homecomingGrandpa usa esse banco preexistente e recebe a variante azul. RaceLobby remapeia race_silver para race_host/der; esse outro atendente nao foi alterado. Nao existem aliases construction_silver/race_silver em BankFor; teste passou apenas com a rota silver real.

Grandpa verde gigi e Classic silver preservados por SHA256, assim como seus JSONs. Sem alteracoes em retratos ou roupa de piscina. Fontes/PNG/JSON/21quadros/GIF/ZIP/prompts em ArtExperiments/SilverHD/FullSheet-v1. Tools/install_silver_hd.py e check_silver_hd.py permitem reproduzir/validar.

Editor: import3456x1296/12mips,384selecoes ponderadas/4trocas/2guardas de bancos/Apply real removendo SilverSpriteView/idempotencia/8rendersGPU passaram; limitesHD ate2px do Classic. Offlinealpha/atlas/clips/sourcehashes/protectedhashes/ZIPCRC passaram. Compilacao eConsole atuais semerros. SemPlay/PlayerPrefs; nao testado em partida.
