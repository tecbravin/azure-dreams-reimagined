# Aura Bike HD: contato com o terreno

A moto usa um sprite voltado para a câmera, com os pneus desenhados em alturas diferentes na imagem. A sombra genérica de personagem ficava concentrada no pivô inferior; não marcava os outros pontos de apoio. Isso pode dar sensação de flutuação mesmo com o pivô inferior alinhado.

`Rendering/AuraBikeGroundContact.cs` adiciona sombras suaves sob os2ou3pneus visíveis de cada direção HD. Os pontos de contato, medidos visualmente na arte aprovada e compartilhados pelas quatro fases de roda, ficam no campo `contacts` dos32frames em `Resources/Reimagined/Town/AuraBike/Bike.json`. São coordenadas locais relativas ao pivô, já na escala280PPU. As direções espelhadas possuem pontos correspondentes espelhados.

A cada apresentação, `AuraBikeSpriteView` informa o quadro atual ao componente. NoLateUpdate, cada ponto é projetado pelo raio da câmera no chão amostrado por `ActorGroundShadow.GroundSampler`, válido para câmera ortográfica e perspectiva. As sombras são pequenos sprites planos com queda suave dealpha, ligeiramente acima do chão para evitar conflito de profundidade. Objetos são irmãos da moto para não entrarem na busca de profundidade/pivô. Recursos são criados uma vez e liberados ao destruir; loop semGetComponent/Camera.main/LINQ ou coleções novas.

`ActorGroundShadow.ContactOverride` desliga o blob/silhueta genéricos apenas durante o contatoHD. NoClassic, sem fonte visível ou ao desativar o componente, restaura a rota anterior. Sombras específicas enfraquecem conforme a moto sobe e desaparecem a0,5unidade de elevação, preservando a leitura de saltos. Posição lógica, colisões, velocidade e arte original não foram alteradas.

Validação semPlay em `Validation/AuraBikeHD/GroundContact/Validate.cs`: oito direções ×quatro fases ×três inclinações ×três rotações ×dois tipos de câmera, pontos projetados no mesmo pixel (tolerância0,1pixel), plano de chão, desaparecimento no ar e restauraçãoClassic. Relatório emresult.json. Não houve teste visual em uma partida; a posição dos contatos é uma aproximação artística medida no sprite, não um modelo3D de pneus.
