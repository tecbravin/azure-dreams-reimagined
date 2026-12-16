# Auditoria estática da reprodução de vídeos — 2026-12-14

## Escopo

Revisei as rotas do título, dos quatro filmes do prólogo e dos créditos finais, a pré-carga dos filmes e o service worker PWA. Não rodei Play Mode, build, browser ou perfil de aparelho.

## Como funciona hoje

- O título usa um `VideoPlayer` e troca o URL dos clipes em sequência; falha ou timeout de preparação (12 s) termina a abertura. Usa `APIOnly` e URL sob `StreamingAssets/Title`.
- Cada filme do prólogo cria um `VideoPlayer`, prepara por até 8 s, desenha por uma `RenderTexture` dimensionada à resolução do filme e destrói player/textura ao terminar. Falha/timeout continua a próxima etapa da cena.
- Os créditos também criam/destruem player e `RenderTexture`, com até 12 s para preparar. Erros são registrados no Console.
- O áudio cinematográfico usa saída `Direct`; a rota antiga `AudioSource` foi removida após overflow de amostras. WebGL não configura `DSPTime`/`skipOnDrop` neste código.
- O `VideoInput` já trata duplo clique/toque e o Cancel segurado. A limpeza de player/RenderTexture e os limites de preparação estão presentes.
- Existem 7 MP4 em StreamingAssets, aproximadamente 33,0 MiB no total. Os 4 filmes do prólogo somam aproximadamente 13,3 MiB; o maior tem aproximadamente 5,7 MiB.
- Durante a fase do anjo, `PreloadPrologueAssets` faz `UnityWebRequest.Get` sequenciais para os quatro filmes completos, cada um com prioridade baixa e timeout de 60 s. A rota default de `Get` usa um `DownloadHandlerBuffer`; o código descarta a requisição depois de cada filme.
- O service worker guarda apenas o shell PWA. Não guarda os vídeos; requisições com `Range` passam direto. Portanto, o benefício do GET especulativo para o `VideoPlayer` depende do cache HTTP do navegador e ainda não foi medido.

## Melhorias que valem investigar

1. **Reduzir a pré-carga especulativa dos filmes (prioridade alta).** No momento ela pode transferir os quatro arquivos enquanto o jogador ainda está na fase do anjo, embora o primeiro filme só venha depois do diálogo de despedida e os demais sejam usados em etapas bem posteriores. `DownloadHandlerBuffer` também retém o corpo completo daquele filme enquanto a resposta é processada. Limitar a pré-carga ao próximo clipe, ou deixar o `VideoPlayer.Prepare` fazer a busca sob demanda, reduz tráfego e pico de memória temporário. Antes de mudar, medir no WebGL se a resposta dessa pré-carga realmente é reutilizada por `VideoPlayer`; os pedidos `Range` não passam pelo cache próprio do service worker.
2. **Medir o pico de memória da superfície de vídeo (prioridade média).** Prólogo e créditos criam `RenderTexture` ARGB32 em tamanho integral. Isso é intencional para evitar a camada nativa obsoleta observada no prólogo, então não reduzir resolução sem comparar a imagem e o uso de GPU. Capturar dimensão, memória GPU e frame time em aparelho WebGL durante filme e ao sair; confirmar liberação após skip, erro e transição.
3. **Validar recuperação em rede lenta/interrompida.** Os tempos máximos (8/12 s) são diferentes; prólogo pode avançar sem diagnóstico quando o player falha. Testar rede lenta, offline, resposta interrompida, seek/range e retorno do fundo/aba. Só alterar timeout/retry se houver falha ou espera mensurada.
4. **Verificar frame pacing e sincronia de áudio no WebGL real.** `skipOnDrop` e `DSPTime` não são configurados no WebGL neste código. Medir dropped frames, atraso áudio/vídeo e CPU/GPU em Android/iPhone e desktop; não há evidência atual de que isso cause problema.

## Conclusão

Há uma oportunidade concreta para reduzir a pré-carga dos quatro filmes do prólogo. Os vídeos são pequenos em armazenamento comparados ao pacote do jogo, mas sua descarga completa é especulativa e o cache efetivo não foi provado. As demais sugestões dependem de perfil em aparelho. Nenhum ganho de FPS, memória ou cache hit foi alegado.
