# Grandpa HD no Redesigned

Banco original `gigi`, TOWN.BIN inicializador `0x49740`, tabelas `0x800D5AC8/0x800D5AD0`. 21 IDs de quadro,12 clips/4direcoes com ticks nativos preservados. AtlasHD3456x1296/celulas432 com24px margem, escala6/160PPU. Recursos em `Resources/Reimagined/Town/Residents/Retail/gigi`; Classic preservado.

Arte imagegen guiada pela extracao nativa e estilo Patty/Guy, com recorte/limpeza alpha e ancoragem tecnica pelo banco original. Fontes, prompts,21PNGs,atlas,JSON,GIF,ZIP e validacao em `ArtExperiments/GrandpaHD/FullSheet-v1`. Grandpa corrigido apos usuario identificar oculos escuros indevidos; olhos visiveis na versao final.

Tres overlays adicionais `StreamingAssets/Media/Reimagined/Title/RainCast/GrandpaFront/Side/Back.png` cobrem prologo e fallback; canvas/limites do original ampliados6x, altura mundial mantida pelo loader existente. Manifesto atualizado. Roupa de piscina e retratos separados preservados. A cena de homecoming existente usa banco `silver` para o personagem com IDgrandpa; esse banco de outro morador nao foi alterado nesta tarefa.

Validacao sem Play/PlayerPrefs:384selecoes ponderadas/4trocas de estilo/2guardas de banco/ApplyBank real idempotente/8rendersGPU passaram por personagem (erro maximoGrandpa2px,Aunt0px);6stills/12selecoes de estilo passaram. Compilacao e Console atuais0erros0warnings. Nao foi conduzida uma partida ou cena completa.

## 2026-11-30 — Escala frontal do Grandpa e laterais da Aunt (Codex)

Corrigidos somente metadados HD: gigi.frames0..6 (frente) e obasan.frames7..13 (perfil usado em esquerda/direita). Tools/calibrate_elders_hd.py mede alpha>=128 e usa média das poses neutras não afetadas: Grandpa211.5px equivalentes/160PPU=1.321875unidades; Aunt267px/160PPU=1.66875. frameScales uniformiza altura nos7frames de cada grupo; framePivots compensa escala mantendo exatamente o deslocamento original dos pés em cada pose. Não altera pixels/cores, largura relativa da anatomia,12clips/ticks ou os14quadros restantes de cada personagem. JSONs runtime Redesigned e FullSheet-v1 sincronizados; Classic, Silver azul, retratos e RainCast preservados.

Backup e relatórios em ArtExperiments/EldersHD/ScaleConsistency-v2. Instalador elders reaplica calibração quando houver manifesto v2. Validation/EldersScale/Validate.cs passou42sprites/14corrigidos/âncoras, ambos estilos no Editor foraPlay. Validate existentes:768weighted/8trocas/4guardas passaram; SpawnRoute2passaram;16GPU renders comerro máximo2px emrelação ao Classic. check_elders_hd.py:42poses/alpha/hash/clips/ZIP passaram. Índice399C#/248Python/239pastas atualizado; compilação/Console0erros0avisos. Não dirigiu partida/saves.

Na preparação, fixture nova assinou manualmente OnEnable duas vezes e deixou callback de objeto já destruído. Corrigido para assinatura única e removido somente esse callback morto via CleanupFixture.cs (1removido); rodadas finais passaram. As guardas legadas das fixtures antigas pressupunham que nikotiti/pool_niko não tinhamHD; agora selecionam Classic explicitamente para testar preservação da escala original. Nenhuma alteração em código runtime decorrente dessas falhas das fixtures.
