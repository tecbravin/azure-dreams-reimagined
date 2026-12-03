# Pulunpa HD no redesigned

A arte aprovada em `ArtExperiments/PulunpaHD/FullSheet-v1/` está integrada apenas ao Reimagined. `MonsterTurnSpriteView.Reimagined.cs` carrega `Monsters/HD/Pulunpa` por `AssetMode.Load`, quando a espécie é 21 e a unidade não está usando a apresentação de sapo. O caminho clássico e os sprites originais foram preservados.

## Assets e escala

- Runtime: `Assets/AzureDreams/Resources/Reimagined/Monsters/HD/Pulunpa.png` e `.json`.
- O atlas compacto tem 3840 × 2304: 60 poses de 384 pixels, guardadas uma única vez. As sete ações e oito direções referenciam essas poses; três direções usam o mesmo espelhamento do jogo. A definição das células é a mesma da folha aprovada de 8064 × 3072.
- Importação pelo Editor: cor sRGB, alpha, mipmaps, Trilinear/Clamp, limite 4096, RGBA32 sem compressão, sem cópia CPU legível. A textura é compartilhada entre os Pulunpas; cada view cria e libera seus 60 sprites.
- 324 PPU correspondem ao renderer existente de monstros, que usa 64 PPU na fonte. O export artístico usava uma estimativa de 48 PPU; a integração corrige a escala sem alterar os pixels da arte aprovada.
- O chão usa a linha 63 da fonte. Recortes por pose removem padding vazio e preservam uma âncora comum, para que os bounds usados por profundidade e sombra não avancem sob os pés. Pulos e alongamentos mantêm seus deslocamentos relativos.

Instalação reproduzível: `python Tools/install_pulunpa_hd.py`. A configuração de importação fica em `Validation/PulunpaHD/ImportRuntime.cs`, executada pelo Unity CLI; os arquivos `.meta` foram gerados pelo Editor.

## Animação, cores e troca de modo

O novo partial usa os índices e pesos de ticks exportados. Movimento, ataque e dano acompanham o progresso da ação controlado pelo jogo. Idle, sono e derrota mantêm a cadência anterior de oito cels por segundo, com os pesos relativos da sequência; a derrota mantém o limite de espera existente. O fallback antigo continua disponível.

`AssetMode.Changed` atualiza atores existentes. O modo clássico libera os sprites HD e restaura os sprites antigos, inclusive a paleta já atribuída. O `Start` preserva essa paleta em vez de substituí-la por Enemy.

O shader de profundidade ganhou duas propriedades opt-in, ambas desativadas por padrão: `_HdSprite` usa a filtragem normal para a pintura HD, e `_HdBodyHueShift` ajusta apenas a região verde para as famílias rosa, azul/violeta e âmbar dos familiares. É um ajuste artístico de matiz, não uma conversão exata da paleta indexada. Partes claras, luz, cor do renderer, status, flash de dano, recorte de água e profundidade continuam funcionando. Outros atores e o clássico mantêm os defaults anteriores.

## Validação

Sem Play e sem escrever PlayerPrefs, com objetos temporários inativos:

- 896 verificações de seleção de quadro por peso de ticks; 56 combinações de ação e direção; oito direções pelo `LateUpdate` real.
- Quatro trocas entre Classic e Reimagined, quatro paletas, preservação da paleta no Start, guardas para outras espécies e sapo, efeitos de exaustão e paralisia.
- Seis renders de GPU: clássico, HD verde, Fire, Water, Wind e flash de dano. O clássico ocupou as linhas 64–189 e o HD 65–189 no mesmo enquadramento, confirmando escala e apoio dos pés.
- Compilação e Console sem erros novos. SHA256 da fonte original preservado. O Graphify foi atualizado em modo code-only; seis JSONs grandes preexistentes continuam com AST incompleto, sem substituir seus registros salvos.

Relatórios e scripts em `Validation/PulunpaHD/`; comparação renderizada em `runtime-palette-render.png`. Não houve teste em uma partida na máquina do proprietário.
