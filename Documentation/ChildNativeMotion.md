# Crianças: movimento nativo de idle e skipping — 15/12/2026

Correção de seis bancos HD: Retail/miru, Retail/kiku, ArcadeBoy, ArcadeGirl e as duas variantes Retail/pool_*. São114cels no total.

## Causa e fonte

A calibração anterior alinhava o pixel inferior de cada cel à mesma altura e estabilizava a altura do corpo. Assim, apagava a trajetória vertical e o balanço do original. Os clipes já estavam corretos: patrulha isolada selecionou walk, atravessou os7cels únicos do ciclo8entradas e não reiniciou a animação por quadro.

NTSC-U TOWN.BIN SHA256 `907725012d8d9e1deab18c28b62f4d304057e86a6415df605b9ffb87cfb2fe18`. Kiku inicializador0x49d6c e tabelas0x800d5e80/0x800d5e88; Miru0x4b9a4 e0x800d63bc/0x800d63c4. PoolKiku0x51690/0x800d739c/0x800d73a4; PoolMiru0x516ec/0x800d7410/0x800d7418.

Decomp: initialize_object_and_register_slot guarda as tabelas em+0x7C/+0x80. initialize_person_object (`town/person/person_object_lifecycle_g00659.c`) começa na primeira entrada de s16; choose_random_movement_direction seleciona a segunda. initialize_object_entries faz a seleção direcional. idle normal usa4entradas×8ticks; walk usa8entradas×8ticks em60ticks/s, com o cel de apoio repetido no fim. As versões da piscina preservam seus ticks variáveis.

## Mudança

`Tools/restore_child_native_motion.py` lê as sequências do TOWN.BIN autenticado e confirma IDs/tempos/loops contra os JSONs Classic e HD. Mede alpha>16 nos PNGs nativos e nos blocos BC3 atuais. Recalibra apenas framePivots/frameScales: reproduz diferenças de altura do corpo, deslocamento lateral e distância dos pés ao apoio por cel, usando uma pose de apoio como referência de tamanho existente. Conserva meio pixel HD de margem no piso. Espelhamento e cels partilhados são preservados.

Pixels, paletas, atlas, clips/ticks, frameOpaqueTopPixels, caminhos, GUIDs e arquivos Classic permanecem iguais. O salto pertence à apresentação do sprite; não desloca a posição lógica da criança nem muda sua órbita/colisão. ArcadeBoy/Girl usam seus próprios atlas e as mesmas sequências-base.

Após regenerar ou realinhar estas folhas, executar:

```powershell
python Tools/restore_child_native_motion.py
python Tools/restore_child_native_motion.py --check
```

Uma calibração genérica que prenda todos os pés no chão deve ser seguida deste comando para preservar os saltos. O check é idempotente e recusa uma tabela/ROM diferente, evitando adivinhar quadros. Fontes, hashes, trajetórias e backups em Validation/ChildrenAnimations/.

## Validação

- Seis bancos/114cels; tabelas e tempos comparados diretamente à ROM; segunda execução --checkPASS.
- Editor Unity6000.6.7f1 parado:702checks de todos os ciclos e facings, seleção moving/rest, altura proporcional ao nativo e trajetória dos pés. Erro máximo de trajetória~1.23e-7world; margem mínima~0.00416659world; nenhum pé abaixo do apoio.
- Preservação semântica dos campos restantes e hashes dos.meta:6/6PASS. ASTPython/diff-checkPASS; índice557C#/390Python.
- Prévia antes/depois inspecionada: motion-before-after.png (linhas Miru antes/depois, Kiku antes/depois).
- Unity recompile up_to_date,0erros; Console atual0erros/0avisos e nenhuma entrada de erro desde cursor107/session1dda44ce7cf44e18b285e954d4827cf3.

Nenhum Play, save ou partida do dono controlada. Falta observar o percurso inteiro da fonte/arcade/piscina numa partida e em WebGL; o teste visual e numérico foi isolado.
