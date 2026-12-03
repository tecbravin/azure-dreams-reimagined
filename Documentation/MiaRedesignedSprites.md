# Mia Redesigned sprites

HD field art uses `mia` through AssetMode.Load and the existing retail resident player, only in Reimagined. Classic PNG/JSON are unchanged.

Source: `{'slot': 10, 'act_symbol': 'F_act_mia', 'initializer_file_offset': '0x4ac64', 'tables': ['0x800d62d8', '0x800d62e0'], 'clut_offset': 0, 'packages': [6, 1]}`. 36 authored poses, 12 native clips, 4 directions. Native frame IDs/ticks/loops preserved. 432px padded cells, 6x pixels-per-unit and transformed pivot maintain the original foot anchor.

Art, raw sources, individual frames, alignment, hashes and previews: `ArtExperiments/MiaHD/FullSheet-v1`. Isolated Editor checks: `Validation/MiaHD`. No gameplay/PlayerPrefs used. Final validation results are recorded there. Swimming costumes and portraits use their existing separate resources.

## Validation — 2026-11-30

Import passed; 384 weighted selections,4 mode switches,2 legacy guards, actual ApplyBank/idempotence, 8 GPU renders (max bounds error 1px), alpha/atlas/source hashes/ZIP passed. Nico/Selfi/Patty regression passed. Compile and current Console:0errors/0warnings. No Play Mode or saved game validation.

## 2026-11-30 — Mia HD refeita com escala e movimento estáveis (Codex)

Nova arte imagegen de36poses em ArtExperiments/MiaHD/StableAnimation-v2, baseada no HD aprovado e na ordem da folha original. Fonte gerada preservada; atlas técnico substituiu apenas Resources/Reimagined/Town/Residents/Retail/mia.png e mia.json, mantendo metas. FullSheet-v1 permanece arquivado. O empacotamento antigo normalizava a largura da cabeça por pose/direção e reaplicava as posições dos pés nativos, permitindo variação vertical/tamanho percebido. Agora as poses têm altura equivalente264px/160PPU=1.65, centro e pés calibrados por frameScales/framePivots já suportados pelo renderer; nenhuma mudança C# runtime.

Idle HD anterior alternava braço abaixado/mão nos óculos a cada8ticks (0.133s). Novo idle só usa neutro/piscada [80,80,8,80]ticks; movimentos de braços ficam nas ações explícitas. Os outros11clips, IDs/direções e tempos de caminhada são iguais aos nativos; a arte nova usa passos menores e tronco estável. Classic e retratos/piscina preservados. Esta animação idle HD é autoria solicitada, não extração da cadência original.

Tools/install_mia_stable_hd.py reproduz empacotamento e metadados; instalador antigo de moradores respeita v2. Tools/check_mia_stable_hd.py confere36células, atlas/JSON publicados idênticos aos artefatos, hashes Classic,11ações, idle e tamanho/âncoras: dispersão de altura e desvio dos pés/centro zero (tolerância numérica1e-6). Variação bruta de3px da imagem é compensada por metadados; não confundir tamanho em pixels com tamanho em unidades do jogo. Checker batch agora exige evidência da nova versão e não reutiliza os resultados antigos. Índice399C#/247Python/239pastas atualizado.

Editor: importação3456x2160 RGBA32/mip12 passou; compilação e Console0erros0avisos. Validation/MiaHD/StableAnimation/Validate.cs e Validate.cs existente atualizado compilaram dry-run. Objetos isolados/36Spritebounds/GPU/ApplyBank NÃO executados, Editor ainda Play. Próximo: sair Play, executar StableAnimation/Validate.cs, Validate.cs, Spawn.cs e Render.cs, revisar GIFs/partida; não usar resultados antigos de MiaHD como evidência do novo atlas. Backups de PNG/JSON/ferramentas/fixture em StableAnimation-v2/backup; prompts/instaladores/GIFs arquivados. Sem controlar partida ou saves.
