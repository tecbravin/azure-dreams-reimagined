# Roleta: moedas e câmera

As moedas de prêmio usavam somente TownTerrainHeight, enquanto Koh pisa no MeshCollider da roda. Na roleta elevada as moedas atravessavam a superfície e ficavam escondidas dentro do modelo. TickCasinoCoins agora considera RouletteObstacleTop + 0.15 na física e no repouso das moedas. Não altera chance de vitória, multiplicadores ou exigência de recolher as moedas.

A câmera padrão podia cruzar as paredes altas da sala Interior_06_casino_2. CasinoCamera calcula interseções de segmento com triângulos verticais da geometria capturada e mantém a câmera 0.35 unidades antes da primeira parede. A lista é preparada em SetupRouletteRoom; consulta sem alocação por frame. Outros interiores preservados. Nenhuma cena ou material foi editado.

Validação isolada em Validation/CasinoPrizes: os três pagamentos para aposta1000 resultaram6000/3000/2000; moedas continuam acima do collider real da roda após60ticks. Sem PlayerPrefs, saves ou PlayMode. Teste da câmera e Console: consultar relatórios JSON. O ponto específico reportado pelo usuário ainda não foi identificado; a obstrução por paredes é uma causa reproduzível, não uma confirmação de todos os casos de tela preta.


## 2026-11-30 — Cores, coleta, caminhada e tablado

O cálculo antigo usava o ângulo positivo da roda como ângulo local da textura. RoulettePadAtLanding agora subtrai a rotação da roda do ângulo mundial de Koh. Referência: RouletteWheel.json mesh0x2D, CLUT28743 azul/x6,28744 amarelo/x3,28745 vermelho/x2.384casos do método C# real foram comparados às faces/UVs nativas e passaram, por cálculo puro sem objetos ou gameplay.

Prêmios da roleta marcam CasinoCoin.Persistent: o estado de repouso não progride para piscar/desaparecer, e Paying permanece até a coleta de todas as moedas. O timer de240ticks da rodada foi removido. As moedas continuam coletadas ao encostar nelas; sair da sala mantém a limpeza anterior. Premiações das slots conservam comportamento anterior. Multiplicadores6x/3x/2x preservados.

Roleta ganha MeshCollider superior de64segmentos, com aro y1,r2..3 e centro y2. Suporte radial contínuo usa esse perfil para evitar falhas/juntas e antecipação de altura pelas amostras da borda. TownPlayerPositionOpen permite subidas graduais de até.4 apenas quando Koh já está sobre a superfície; não permite subir do piso ao aro andando. Perfil suavizado é reconstrução baseada nas dimensões nativas, não geometria extraída nova. NoUpdateallocations.

CasinoCamera inclui superfícies elevadas e inclinadas da geometria capturada, antes excluídas pelo teste de normal vertical. Isso cobre o tablado de madeira; pisos no nível do chão seguem ignorados. A hipótese da tela preta será conferida perto da junção roda/tablado. Os testes geométricos não substituem a revisão visual da área reportada.

Compile0erros/1warningUAC0005preexistente. Editor permanecePlay; aguardando usuário sair para executar Validation/RouletteCorrections/{Validate,Camera}.cs (10000ticks por prêmio, collider/rampas, comparação câmera antiga/nova) e revisão visual. Não usar os resultados da revisão anterior como evidência da nova câmera/superfície. Correções Weedy/Patty têm validação separada pendente no HANDOFF.
