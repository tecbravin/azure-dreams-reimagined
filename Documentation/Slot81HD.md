# Coelhinha azul do cassino em HD

Pendência recente do HANDOFF concluída. O Beldo com braço já tinha 233 cels HD
instalados em 12/12 (ArtExperiments/BeldoArmHD/README.md); as anotações anteriores
foram atualizadas para evitar gerar novamente arte já concluída.

## Origem e instalação

Slot81: TOWN.BIN inicializador `0x47e18`, tabelas `0x800d52b4/0x800d52bc`,
15 quadros, célula Classic64. A aparência segue o cabelo azul, corpete vermelho,
meia preta e orelhas claras da captura original, no estilo pintado do SlotAttendant HD.

`Tools/hd_frame_base.py guides slot81` prepara o kit original. Geração pela ferramenta
integrada image_gen, guias em `ArtExperiments/HDBase/slot81` e prompts finais em
`ArtExperiments/Slot81HD/PROMPTS.md`. `Tools/install_slot81_hd.py --install` registra
os quinze quadros por escala e translação; não recorta arte contra a máscara original.
Usa as dependências já locais de `ArtExperiments/HDBase/python-deps` e `Tools` no PYTHONPATH.

Instalados: `Resources/BaseGameData/Town/Residents/Retail/slot81.bytes` (228997bytes,
DXT5 gzip,2592×648,mip1), JSON em `Resources/Reimagined/Town/Residents/Retail/slot81.json`,
entrada do manifesto e registros `HasHdResidentArt`/`BaseGameBlobKeys`. Incluído no
pacote base, protegido pela regra existente de WebDeferredResourcePacks. Mantém os
12 clipes, IDs, ticks, loops e 60ticks/s; Classic PNG/JSON/metas intactos por SHA256.
Pivôs medidos no DXT5 preservam o levantamento dos pés original, com margem de meio
pixel acima do piso. Metadados de altura evitam readback em runtime.

## Validação

15/15 silhuetas acima de IoU0,80, mínimo0,804615; checagem oficial do kit: idle12/12,
walk20/20, zero falhas. Previews PNG/GIF usando textura decodificada pela GPU
inspecionados em `ArtExperiments/Slot81HD`.

`Validation/Slot81HD/Validate.cs`:1535 verificações,296 apresentações cobrindo todos
os12clipes e4direções, carregamento real pelo pacote local, layout correto, apoios
acima do piso, sem recortar orelhas/pés, espelhamento nativo e Classic↔HD mantendo
o relógio. Editor parado, sem Play/saves. Unity6000.6.7f1 compilou com0erros/0avisos;
Console atual0/0 (erros históricos já resolvidos permanecem no buffer).

Falta observar o percurso integral no cassino em uma build WebGL; nenhuma build
ou medição de desempenho em aparelho foi feita nesta tarefa. Graphify CLI falha
no uv trampoline; os caminhos foram conferidos diretamente nos arquivos atuais.
