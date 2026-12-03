# Barraquinha de camisetas

2026-12-01. Vendedor `center_pop`, banco nativo `oyaji`, diálogo TOWN.BIN0x2CEE5A, já existia junto à fonte construída. `SpawnFountainTownspeople` agora cria o balcão em ambos os modos. Mantém a célula atual do vendedor e orienta o balcão no eixo cardinal em direção à praça. A posição precisa do original não foi identificada.

`TowerGameController.TshirtStall.cs` cria e registra a barraquinha em `_generated`. `TownSouvenirStallView` constrói uma malha volumétrica de balcão, tampo e duas camisetas verticais. Assets via `AssetMode.Load` em `Town/Retail/TshirtStall/{Shirt,CounterFront,CounterTimber}`. Eventos de troca de arte/streaming atualizam só materiais; malhas e colisão permanecem iguais.

Classic usa a camiseta nativa da cadeia0x800F8F08. O balcão foi reconstruído pela captura do usuário; a textura Classic usa recortes da própria referência. Não foi encontrado um modelo retail correspondente. HD tem madeira pintada e estampa de Koh de frente, corrigida após a primeira tentativa rejeitada. Fontes, prompts, manifest e script de instalação estão em `ArtExperiments/TshirtStallHD` e `Tools/install_tshirt_stall_hd.py`.

Colisão retangular analítica em `TownPositionOpen`, transformada ao espaço local do balcão, impede atravessar o tampo sem alocações por quadro. `TryTownConversation` permite falar com `center_pop` até3m quando o balcão está presente, como os outros atendentes. Nenhuma compra, preço ou fala nova foi inventada; mantém o diálogo existente.

Validação: `Validation/TshirtStallHD/Validate.cs` importa6PNGs (ClassicPoint/RGBA32, HDTrilinear/mips/WebGLDXT5), verifica4trocas de estilo, Configure idempotente, geometria/UV invariáveis e6pontos de colisão. `Render.cs` produz6prévias GPU com o vendedor real em3ângulos ×2modos, fora de Play e sem gravar preferências. Não foi jogada uma partida nem executado buildWebGL.
