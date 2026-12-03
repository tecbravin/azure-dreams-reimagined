# Noise HD integrado ao Reimagined

Runtime em Resources/Reimagined/Monsters/HD/Noise.png/.json:55poses384px mais uma célula de preenchimento,3072×2688,288PPU. Tools/install_noise_hd.py recorta bordas vazias e fixa o apoio dos pés pela base59 do quadroROM0, origem36,54; não modifica as fontes aprovadas.

MonsterTurnSpriteView.Reimagined generalizado por HdSpeciesName:Pulunpa21 eNoise23. Caminhos por espécie, validador de dimensões variável, descarte de sprites ao trocar espécie, guardas de Classic e sapo. As7ações/8direções usam os ticks e IDs de origem, com3direções espelhadas.

Uma máscara R/G e4LUTs acompanham a folha:roxo6–11 eouro2–5 no bancoNoise23. Tools/build_monster_hd_variants.py separa explicitamente essas duas rampas contíguas. Sem isso a interpolação misturaria roxo/dourado. Mesma folha base para as quatro paletas.

Validação Editor semPlay em Validation/NoiseHD:896seleções ponderadas,56ações/direções,8LateUpdate,4trocasmodo,4paletas, guardas sapo/outras espécies e regressão de troca Pulunpa/Noise.6rendersGPU verificam original/HD/4paletas eflashdano; resultado epreview registrados. Importação RGBA32, sRGB,alpha,mipmaps,Trilinear/Clamp,semcópiaCPU; máscara linear,LUTs semmips. Compilação0erros; nenhum save ou PlayerPrefs acessado. Revisão visual na partida ainda depende do usuário.

Limitação herdada da folha aprovada:poses de impacto com partes ausentes na extração foram reconstruídas artisticamente, documentadas no FullSheet-v1/README.md.
