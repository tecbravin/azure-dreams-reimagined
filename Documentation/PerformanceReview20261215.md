# Revisão de performance — 15/12/2026

Auditoria estática do código atual, sem alterações de runtime, arte ou opções.
Não houve Play, build, acesso a saves ou perfil em aparelho. O status oficial
Unity não encontrou Editor/Pipeline acessível. Não há ganho de FPS ou memória
medido. O índice foi consultado antes das fontes; Graphify CLI falhou com
`uv trampoline failed to canonicalize script path`. O GRAPH_REPORT histórico
não substitui a confirmação nas fontes atuais.

## Próximos candidatos

### 1. Minimapa: evitar trabalho quando a revelação não muda

`TowerGameController.MiniMap.cs:160–202` evita atualização parado, mas, a cada
mudança de célula, repinta a sala, busca corredores e executa SetPixels32 + Apply
na textura inteira. `_revealedMapRooms.Add(roomIndex)` não condiciona esse
trabalho ao resultado. Isso também ocorre ao voltar por uma área já conhecida.
Os andares com mapa integral (2/40) já retornam antes desse caminho.

Proposta em duas etapas:

- Comparar os pixels antes de escrever e só enviar a textura se algum mudou.
- Memorizar a revelação por célula/sala e versão do terreno para evitar repetir
  a busca. Alteração de altura/passagem deve invalidar a versão; simplesmente
  deixar de processar salas conhecidas pode conservar informação incorreta.

Separar medição da busca e do upload. O mapa é pequeno: não presumir que seu
upload seja o maior gargalo. Validar ida/volta em sala e corredor, revelação de
armadilhas, alterações de terreno, cegueira, troca de andar e mapas integrais.

### 2. Minimapa: separar visibilidade de inimigos do desenho

`MiniMap.cs:66–76,359–363` percorre os inimigos a cada Repaint e chama
`FamiliarHasSight` para cada inimigo elegível. Esse método
(`TowerGameController.FamiliarOrders.cs:759–777`) percorre o caminho entre
células e testa as passagens. Não é só um teste de distância.

Guardar a parte lógica da visibilidade por posição de Koh/inimigo, estado de
invisibilidade e versão do terreno; manter frustum dependente da câmera e pulso
visual atualizados. Não reduzir a cadência da IA nem alterar as regras de visão.
Comparar custo parado/andando, muitos monstros, câmera girando, Monster Loupe,
invisibilidade, morte, teleporte e mudança do piso. Aumentar o cache sem limites
não é necessário: resultados podem pertencer somente aos inimigos deste andar.

### 3. Atores parados: reduzir atualizações redundantes de propriedades

`Rendering/ActorSpriteDepth.cs:212–285` já ignora atores fora da câmera e usa
invalidação da hierarquia com recuperação rara. Porém, para cada peça visível,
ainda lê e escreve MaterialPropertyBlock em todo LateUpdate, inclusive quando
âncora, sprite e parâmetros permanecem iguais.

Candidato condicionado ao Profiler: atualizar só se mudarem âncora, sprite,
material, flash, água, modo gráfico, parâmetros de rosto ou classificação.
Preservar propriedades escritas por outros componentes: por exemplo,
`RetailTownResidentSpriteView.cs:340–342` também altera o bloco na piscina.
Um cache local ingênuo pode sobrescrever ou ignorar mudanças externas. Preferir
invalidação compartilhada ou dono explícito do bloco antes de remover leituras.

Validar oclusão de Vivian, armas/escudo, Aura Bike, flash, sombras do rosto,
troca de sprites e água. Não alterar ZWrite/ordenamento para obter performance.

### 4. Cidade: candidatos anteriores ainda presentes

- `Movement.cs:293–294`: todas as portas de fachada são consultadas por teste
  de posição. Os prédios já possuem índice; não repetir a recomendação antiga
  de indexá-los como se ainda faltasse. Considerar índice das portas somente se
  sua duração aparecer no perfil, preservando abertura/remoção dinâmica.
- `TownCollisionBudget.cs:25–41`: o snapshot de NPCs continua reconstruído por
  chamada síncrona de movimento. Buckets incrementais são uma possibilidade,
  mas exigem invalidação em movimento, empurrão, teleporte, spawn e remoção.
  Medir `Azure.Town.CollisionSnapshot` e `Azure.Town.CollisionQuery` primeiro.

## Melhorias anteriores conferidas como já presentes

- Joystick oculto/parado deixa de atualizar o visual; geometria possui cache.
- Retratos HD têm leases e período de retenção; PNGs passam pela fila comum.
- Hierarquia dos atores usa invalidação/recuperação rara, não scan a cada poucos
  quadros. Este não é um novo item pendente.
- Compra da moto possui cache e os caches de medidas da UI expulsam por lote.
- Carregamento local tem admissão e orçamento; pacote base não significa
  decodificar todos os residentes simultaneamente.

## Ordem sugerida e critério de conclusão

Primeiro instrumentar terreno/visibilidade do minimapa e blocos de propriedades;
comparar rota fria e quente, parado e andando, a 30/60 FPS em WebGL/mobile.
Registrar CPU/GPU, GC por quadro, P95/P99 e pico de memória. Priorizar a etapa
com custo medido; redução de chamadas não prova fluidez melhor. Para o minimapa,
um contrato útil é zero uploads ao atravessar apenas pixels já revelados, com
invalidadores de terreno preservados. Para atores, contar leituras/escritas e
comparar a imagem antes/depois. Índices da cidade continuam condicionais ao perfil.


## Implementação aplicada — 15/12/2026

MinimapBudget invalida revelação/LOS por mutações de paredes, reservas NPC e
terreno; porta/origem são verificadas na consulta. Revelação reaproveita células
/salas e só envia pixels novos. ActorSpriteDepth.Properties guarda entradas e
revisões por renderer; os escritores de atlas/paleta/piscina/sombras notificam
mudanças, incluindo múltiplos donos e reset sem domain reload.
TownCollisionBudget conserva a grade dos NPCs iguais e sincroniza bounds reais
antes de cada movimento; TownDoorCollisionBudget consulta portas próximas nos
subpassos, com fallback para geometrias grandes e consultas fora do lote.
A varredura síncrona de NPCs permanece por segurança contra teleportes/roteiros.

Validation/Performance15 contém 10.000 comparações de colisão contra linear,
testes de propriedades/revisões/ciclo de vida e métodos reais de minimapa/visão
executados com tipos Unity simplificados. Passaram. Sintaxe Roslyn passou;
Unity integral, GPU/oclusão e métricas em aparelho pendentes (Editor sem conexão).
Marcadores Azure.Minimap.Terrain/Upload/Sight, Azure.Actors.DepthProperties e
Azure.Town.DoorQuery e contadores permitem aferir o trabalho evitado.
