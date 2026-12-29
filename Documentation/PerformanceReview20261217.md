# Revisão de performance — áreas não analisadas antes (2026-12-17)

Só medição: nenhum arquivo do jogo foi alterado. Editor parado, RTX 3060, sem Play. Scripts em `Validation/SceneDraws`.

## Precisa de medição em celular

**Cidade desenhada inteira o tempo todo.** A malha capturada é um único objeto com 124 superfícies, então a Unity não descarta o que está fora da câmera: 111 chamadas de desenho e 47.523 triângulos por quadro, em qualquer ponto (`Split.cs`, média de 64 posições x 8 direções).

| Divisão | Objetos | Desenhos (média / máx.) | Triângulos (média / máx.) |
|---|---|---|---|
| Hoje | 1 | 111 / 111 | 47.523 / 47.523 |
| Por superfície | 111 | 40 / 79 | 34.056 / 45.092 |
| Superfície x área de 64 | 236 | 42 / 105 | 14.715 / 32.751 |
| Superfície x área de 32 | 462 | 50 / 106 | 7.166 / 13.886 |

- **No PC não compensa** (`RenderTime.cs`): de 0,05 ms a menos até 0,04 ms a mais por quadro, conforme o ponto. A malha inteira custa de 0,05 a 0,21 ms.
- **No celular/WebGL** cada chamada de desenho costuma pesar mais, mas isso não foi medido aqui. É o único candidato desta revisão.
- **Risco:** `TownUvPatches` (índices absolutos), `TownBridgeUv` (troca triângulos e acrescenta superfície), cerca, poço e `TownExteriorArtView` (renderer + índice) dependem dessa malha e reagem à troca de estilo. A divisão teria de ser o último passo da montagem e ser refeita ao trocar de estilo.
- **Verificado (2026-12-27):** reexecutado `Validation/SceneDraws/CullingClassic.cs` no Editor (Edit Mode, sem Play): `TownSurfaceCulling` reduz os desenhos de **124** para **45 méd. / 62 máx.** com **0** vistas invisíveis. Perto da fonte `(64, 0, 72)`, o controle (mesmo modo capturado duas vezes) já varia até **147.412 px** por causa da animação das ondas da água (`AzureWaterRipple` em `_Time.y`). Inspeção visual de `diff1.png` e `diff2.png` confirma geometria, texturas, árvores, flores, blocos e ordem de desenho **idênticos** ao renderizador único (nenhum defeito de culling).

## Medidos e sem ganho relevante

| Área | Resultado |
|---|---|
| Piso da torre | 1 desenho, 7 a 10 mil triângulos; dividir aumentaria os desenhos |
| Gravar o progresso | 12 textos de 2 KB: 0,7 a 1 ms (3,2 ms na primeira vez); o segundo `Save` seguido custa ~0. Só Windows; IndexedDB no navegador não medido |
| Varredura da água da cidade (`ScanTownWater`) | 0,5 ms, só quando a lista de objetos da cidade muda |
| Primeiro uso de um efeito sonoro | 0,3 ms em média, 0,84 ms no pior (93 sons) |
| Componentes por quadro (`MobileGc/Views.cs`) | 0 a 15 µs por tipo, sem alocações. Os moinhos acusam 8 alocações só no Editor parado, onde o cache do save fica desligado |

Lidos no código, sem medição: braseiros, vinhas, selo do Beldo, Holy Scroll, poça do U-Boat, enfeites da casa, Salamander e moradores 3D fazem poucas contas por quadro. Preferências de toque (`MobileControlPreferences`) só são lidas ao aplicar ou abrir as opções.

## Próximo passo

Medir num Android/iPhone o tempo de CPU da cidade. Só dividir a malha se os desenhos pesarem, começando por "superfície x área de 64".
