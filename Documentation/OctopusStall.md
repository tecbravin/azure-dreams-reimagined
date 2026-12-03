# Barraca de bolinhos de polvo

2026-12-01. `TowerGameController.OctopusDumplingStall.cs` substitui o toldo e o ícone suspenso de primitivas por `TownOctopusStallView`: fachada volumétrica baixa, vão recuado atrás do Shin, balcão e três bandejas. O conjunto aparece nos dois modos quando a quest dos moinhos está concluída, na posição existente (37,55).

Classic é uma reconstrução pela captura fornecida pelo usuário: recortes de fachada, madeira e bandeja com máscara documentada. A malha retail exata não foi identificada. Sprites antigos f8f14/f8f20/f8f44 não tiveram composição/paleta confirmadas para as bandejas verde-amarelas; não são apresentados como extração validada deste objeto. Redesigned usa arte Imagegen correspondente, com madeira pintada e três bolinhos em cada bandeja. Fontes e prompts: `ArtExperiments/OctopusStallHD/PROMPTS.md`.

Doze PNGs em `Resources/Town/Retail/OctopusStall` e no mesmo caminho sob `Reimagined`, por `Tools/install_octopus_stall_hd.py`. `AssetMode.Load`, Changed e StreamedTextures.Ready atualizam os materiais. Recursos pequenos permanecem em Resources como InteriorProps; não há mudanças no sistema de blobs do Claude. O balcão compartilha a geometria da barraca de camisetas, sem compartilhar materiais mutáveis.

A fachada ocupa4,1×1,85tiles atrás do vendedor; o balcão2,4×0,7. Os dois retângulos de `_townBuildings` bloqueiam a passagem. Shin fica a0,9tile do centro, olhando para o balcão, com a mesma interação TownObject e raio1,65m. Rotação do conjunto180°. O fundo do vão foi recuado a zLocal=-2,1 para evitar cobrir a cabeça do sprite inclinado pelo billboard.

Preço100G, flag de presente4811, disponibilidade, falas e lógica de compra continuam byte-equivalentes ao trecho anterior a partir de `TakoyakiGiftFlag`. Não foram criadas falas, preços ou serviços de entrada na construção.

Validação fora de Play:12imports, dimensões NPOT preservadas,4trocas de estilo/Ready,3filhos idempotentes,3bandejas (12vértices/18índices), geometria/UV estáveis, footprints do balcão/fachada e guard da quest;6prévias GPU com `sinn` em3ângulos×2modos. Resultados em `Validation/OctopusStallHD`. Compilação e Console verificados; sem gravação de PlayerPrefs. Não foi executada partida nem buildWebGL.
