# Preload por proximidade e orçamento de trabalho

Implementado em 2026-12-05 após relatos de travadas ao andar. Não altera resolução, formatos dos blobs, arte ou Player Settings.

## Diagnóstico

O preload antigo percorria uma lista fixa de mais de 1.500 caminhos de interiores/residentes, acrescida dos exteriores. Guardava até 256 MiB de blobs especulativos, admitia três downloads simultâneos e não considerava a posição do jogador. A descompressão WebGL já acontecia em worker, mas a transferência dos bytes, upload da textura e reconstrução das apresentações ainda usam a thread principal. A chegada de arte também disparava `ArtChanged` global, fazendo consumidores não relacionados reconsultar seus assets.

Referência consultada: [Memory in Unity Web, Unity 6000.6](https://docs.unity.com/en-us/engine/6000.6/manual/platform-specific/webgl/develop/memory), especialmente as diferenças de coleta de lixo no fim do frame e o custo de manter dados de assets em memória.

## Mudanças

- `StreamedTextures`: dois downloads simultâneos; cache de blobs comprimidos limitado estritamente a **32 MiB** (87,5% menos que o limite anterior). Um blob maior que o limite não fica no cache especulativo. Downloads concluídos são copiados um por frame; esse frame não faz outro upload. A fila de decodificação reduz a admissão de novos downloads quando acumula trabalho.
- Um `Get` de blob pré-carregado em modo assíncrono sempre enfileira a decodificação, inclusive na simulação do Editor. Uploads são espaçados em 200 ms durante entrada de movimento, e podem aguardar até 500 ms por um frame melhor quando o anterior passou de 25 ms. Parado, o fluxo volta a aproximadamente um upload por frame. Estes números são políticas iniciais, não tempos de GPU garantidos.
- O limite para retenção de texturas decodificadas no WebGL passou de 700 para **320 MiB**. A limpeza continua ocorrendo por geração/área, protegendo texturas recentemente usadas. É um limite de retenção de áreas antigas, **não um teto para toda a RAM ou para texturas ainda necessárias na área ativa**. Não foi acrescentado `Resources.UnloadUnusedAssets`, que já causou objetos cinza no projeto.
- `TowerGameController.ProximityPreload.cs`: seleciona a construção mais próxima em até 18 tiles, revisando a cada 0,5 s, usando portas reais e entradas dos lotes construídos. Pré-carrega residentes conhecidos, paredes/piso, móveis e detalhes dessa sala; dentro de um interior, foca nele. Mudar de porta muda o plano. As cenas aditivas continuam sendo carregadas somente ao entrar.
- Os recursos prioritários de Kewne/Nico/Jorda e do primeiro andar continuam no início da fila. Ground items cedem ao plano do interior próximo. Preloads de assets embutidos esperam o jogador parar antes de iniciar a próxima carga.
- `TownExteriorArtView`: solicita arte de superfícies a até 28 tiles do jogador, considerando os **bounds de cada submesh/material**, não os bounds do renderer inteiro da cidade. A fila considera essa distância. A apresentação Classic permanece até o HD chegar.
- Residentes, objetos, AuraBike e sprites do arcade agora escutam `StreamedTextures.Ready` e filtram o caminho recebido. A chegada de uma textura não dispara mais `ArtChanged` global; a troca explícita de estilo continua atualizando todos.

O catálogo de residentes por sala usa `TownResidentPlacementCatalog` e `RetailResidentBanks`. Personagens condicionais que não constam desse catálogo seguem carregando sob demanda; não são inventadas associações entre bancos e salas.

## Evidências e limites

Compilação Unity passou. Fixtures em `Validation/ProximityPreload`, executadas com o Editor parado e objetos isolados:

- `Validate.cs`: orçamento, rejeição de blobs grandes, descarte FIFO, prioridade de demanda/proximidade, foco expirado, cooldown e `Get` assíncrono. A preferência de simulação assíncrona é temporariamente ajustada e restaurada, sem salvar ou alterar progresso.
- `Rooms.cs`: restaurante/biblioteca trocam de prioridade conforme posição, preservam cursor quando a sala não muda, excluem salas distantes e não solicitam HD em Classic.
- `Exteriors.cs`: modelo real da cidade, 123 superfícies com bounds localizados; amostra no centro admitiu 96 e excluiu 27 pelo raio. AABBs de superfícies compartilhadas são conservadoras e podem incluir regiões vazias.
- `Signals.cs`: uma chegada gera uma notificação específica e nenhuma atualização global.

Resultados `*-result.txt` e `result.txt` na mesma pasta. Backups em `Validation/ProximityPreload/Before`. Não foi gerada nova build WebGL nem medida a mudança de FPS/p95 nos aparelhos dos testers. O próximo teste de experiência é comparar o mesmo trajeto com cache vazio e cache aquecido no navegador; os uploads individuais ainda podem custar mais em GPUs lentas. O tamanho do pacote não foi alterado por estas políticas de runtime.
