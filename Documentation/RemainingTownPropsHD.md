# Moinhos, placa do restaurante e detalhes interiores HD

2026-12-01. Arte imagegen baseada nos UVs, motivos e cores dos recursos extraídos. Somente Redesigned; geometria, colisores e texturas Classic preservados.

- Moinhos: sete motivos redesenhados aplicados a 51 atlases existentes, madeira e lona das pás em duas texturas 512². O shader TownNaturalSurface amostra a textura pintada apenas quando `_UsePaintedTexture` está habilitado. Oito rotores mantêm posição e regra da quest de Isaac (flag0x1460); a aparência não altera a rotação.
- Porquinho giratório do restaurante: atlas1024×512 sobre os mesmos246vértices/82triângulos extraídos e animação existente.
- Interiores:246motivos de16folhas geradas, aplicados a13.137regiões em965atlases de42salas. Inclui painéis de armários/balcões, ferragens, madeira, ornamentos e materiais adicionais presentes nas capturas. Copos/garrafas já HD permanecem nos recursos InteriorProps existentes. O inventário usa altura/normal dos triângulos como heurística de seleção, portanto também inclui superfícies arquitetônicas associadas. Não representa um inventário semântico de todos os objetos possíveis do jogo.

Fontes, prompts, folhas, backups e manifests estão em `ArtExperiments/RemainingTownPropsHD`. `Tools/prepare_remaining_*_hd.py` prepara referências; `Tools/install_remaining_*_hd.py` aplica a arte sem mudar UVs, alpha nativo ou regiões HD previamente trabalhadas fora dos novos patches. Instaladores agora consultam as fontes arquivadas pela migração de streaming.

## Integração com blobs

`Tools/stream_remaining_town_props_hd.py` usa as funções do encoder compartilhado `build_streamed_hd_art.py`, sem modificar esse arquivo ou `StreamedTextures.cs`. Reconstrói somente1016blobs desta tarefa (965interiores+51exteriores); manifesto compartilhado atualizado, PNGs e `.meta` pareados arquivados em `Validation/HdMove/Originals` e `Metas`. Repetição: instalar PNGs, importar no Unity, executar o wrapper e depois `--archive`. O wrapper substitui blobs já existentes, ao contrário do CLI original que os pula.

A comparação GPU do blob compartilhado anterior mostrou inversão vertical (erro médio59,085; invertendo Y2,699). O wrapper desta tarefa envia as linhas na ordem bottom-up exigida por `LoadRawTextureData`. A correção dos demais blobs é uma pendência separada para Claude no HANDOFF. Não rodar o encoder genérico sobre estes arquivos sem corrigir essa orientação primeiro.

## Evidências

`Validation/RemainingTownPropsHD`: importações, oito rotores, quatro ângulos do porquinho nos dois estilos, comparação dos moinhos, comparação GPU de orientação e validação/render das42salas. Fixtures isoladas fora de Play; nenhuma gravação de PlayerPrefs. `Tools/check_remaining_town_props_hd.py` verifica1016hashes nativos, alpha exato e preservação das regiões HD anteriores em989atlases com backup.

Os relatórios JSON são a autoridade sobre quais execuções concluíram; arte gerada e comparação de materiais não substituem a conferência pelo usuário em uma partida WebGL. Nenhum build WebGL foi executado nesta tarefa.
