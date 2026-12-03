# General Store e objetos da casa HD

2026-12-01. Arte imagegen instalada somente no Redesigned. Classic e dados de compra, posicionamento, exame e animação continuam nas fontes originais.

## Cobertura

- 14 folhas de sprites, 134 quadros: mesa, bonsai, planta, cabeça da pele de tigre, cervo empalhado, escultura, Something (69 quadros), TV, geladeira, máquina de lavar, fogão, luminária, telefone e troféu.
- Nove atlas de malha `Town/Home/Goods/home_meshes_*`, ampliados uniformemente em 4×: camas/dosséis, três tapetes, corpo da pele de tigre, quadros com a reação de alternância, pergaminhos e pôster. Mantidas as 28 malhas nativas dos três níveis da casa.
- 21 texturas de papel de parede para os três estilos nas casas 1 e 3. A casa 2 conserva o único conjunto nativo; não possui variantes de papel de parede.
- 33 ícones da loja em 256², preservando as categorias visuais compartilhadas do menu original. Caixa de música HD também em `Tower/MusicBox`; seu tamanho no mundo é compensado pela densidade de pixels.

Total: 78 PNGs. Roupas, AuraBike e booster fazem parte do catálogo, mas não são novos enfeites colocados na casa pelo original. A arte direcional da AuraBike já existia e não foi substituída. Os quatro presentes acrescentados ao estoque do remake não fazem parte desta conversão dos objetos da casa.

A cabeça HD do tigre possui exatamente dois olhos, conforme correção do usuário; o olho da testa da primeira geração foi removido com imagegen.

## Referências e geração

Fontes extraídas por `Tools/extract_koh_home_goods.py`: `Town/Home/Goods/koh_goods.json`, folhas nativas e `Town/Home/Wallpaper`. O catálogo conserva a fonte TOWN.BIN e os comentários de endereços nos scripts existentes. Os ícones da loja vêm de `Tools/extract_general_store_items.py`.

Referências e gerações são preservadas em `ArtExperiments/GeneralStoreHD`, com `generation-provenance.json` e `PROMPTS.md`. Cada objeto animado foi gerado como folha com ordem de quadros nativa. O empacotamento registra o recorte gerado na caixa alpha de cada quadro nativo, sem alterar o JSON. Os atlas largos de malha foram dobrados em quatro faixas para geração e depois remontados. Alpha original é restaurado nas malhas/papéis de parede; variantes cromáticas derivam dos mesmos motivos HD, por transferência de paleta. Isto é arte recriada, não nova extração do original.

## Integração

`TowerGameController.HomeGoodsHdArt.cs` mantém a troca de estilo e Ready; `HomeGoodsFrames` e `HomeGoodsMaterial` usam `AssetMode.Load`. Retângulos e pixels por unidade acompanham a escala da textura, enquanto pivôs e dimensões no mundo permanecem iguais. `KohHomeGoodsView.RefreshSpriteFrames` conserva clip, frame, tick e tempo decorrido. A troca não recomeça reações ou animações de objetos já colocados.

`TownInteriorScene.ApplyHomeWallpaper` resolve sobreposições pelo mesmo caminho sob Reimagined. As caches de ícones da loja e caixa de música são invalidadas na troca/Ready. A casa 2 normaliza a escolha de papel de parede para sua textura base, inclusive ao trocar estilo.

PNG local em Resources: esta tarefa não alterou o encoder ou o carregador de blobs de Claude. Importação: NPOT preservado, bilinear, sem mipmaps para evitar vazamento entre quadros adjacentes, sRGB/alpha de entrada, Standalone RGBA32 e WebGL DXT5, limite 8192.

## Reprodução e evidência

`Tools/install_general_store_hd.py` monta a arte e registra hashes nativos/saídas em `installed-manifest.json`; `Tools/check_general_store_hd.py` confere os 78 recursos, 134 quadros, hashes e alpha de malhas/papéis. `Validation/GeneralStoreHD/Import.cs` importa somente HD.

`Validate.cs` testa resolução por estilo, quatro trocas de cada folha, pivôs/escala/dimensões, estado de animação, materiais das três casas, variantes de parede, cache do menu e caixa de música. `Render.cs` captura sprites e `RenderMeshes.cs` captura 56 vistas das 28 malhas originais nos dois estilos. Prévias dos 16 ciclos de reação em `Validation/GeneralStoreHD/Animations`.

Validações executadas fora do Play, com objetos isolados, sem compras, progresso ou escrita de PlayerPrefs. Editor/compilação e Console verificados. Não foi executado build WebGL nem partida do proprietário; compressão e primeiro carregamento em navegador permanecem fora desses testes.
