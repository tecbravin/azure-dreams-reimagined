# Extração dos efeitos de VRAM — 2026-12-16

Fontes locais NTSC-U autenticadas:

- `DUNGEON/DUNGEON.BIN`: SHA-256 `3b94aaa7b4f54f2fa9486b2b5ce419a8a399e6957b3452b113723460c71ce537`.
- `SLUS_006.14`: SHA-256 `ae19d8d4bdd2db9a933b1e44d70dd61be670781e441d7cb37da85250a7aed31f`.

## Killer: recuperação concluída

O extrator antigo ignorava partes cuja página não era o atlas local. Isso não significa que os pixels estejam ausentes do disco: essas partes são uploads dinâmicos. A cadeia percorre os offsets `u16` anteriores ao frame **somente quando flags & 0x60 == 0**. A imagem vem de `bank + header[3] + offset`, com codec de `engine/resource/decode_or_copy_resource_pixels.c` e carregamento de `upload_entry_textures`/`decode_upload_image_from_wrapping_buffer`.

| Dado | Endereço/valor |
|---|---|
| Banco Killer | `DUNGEON.BIN + 0x16A6800` |
| Base de imagens comprimidas | `header[3] = 0x375C`, relativa ao banco |
| Textura local | `bank + 0xD000` |
| CLUT local | `bank + 0x15000`, 256 palavras |
| Tabelas do golpe | `0xFFE890`, `0xFFE898`, `0xFFE8A0` |
| Grupos da animação | 50–54 preparação, 55–59 giro, 60–64 recuperação |
| Giro | frames 105–129: 108 partes dinâmicas e sete partes locais |
| Pesos | preparação 4; giro 2/4/8/2/22/2/2; recuperação 2 ticks |

As cinco poses de preparação são os frames 30/33/36/39/42. O atlas entregue coloca essas cinco primeiro, seguidas dos cinco cels de cada uma das cinco vistas. Os índices da paleta são preservados em R, alpha vem da palavra de cor; isso permite usar as paletas existentes de inimigos e familiares.

O canvas antigo de 96 px/origem (47,74) corta retângulos das lâminas em X=-14 e Y=-13. Foi adicionada margem de 16 px em todos os lados: **30 cels de 128 px, atlas 768×640, origem (63,90)**. Coordenadas nativas e escala de pixels permanecem intactas. O exportador recusa partes fora do canvas.

Reproduzir a extração e conferir o asset instalado:

```powershell
python Tools/extract_killer_shared_effect.py --check
```

Saídas em `Validation/SpecialEffects/KillerVram`: `KillerSpecial30.png`, `KillerSpecial30Indexed.png` e `KillerSpecial30.json` (hash por frame, pointers, partes, CLUTs e tabelas). `Resources/Monsters/NativeEffects/KillerSpecial.png` é o atlas indexado instalado, protegido no pacote base. A integração Classic usa `MonsterTurnSpriteView.KillerNative.cs`; HD ainda utiliza poses existentes adaptadas. Estas imagens agora são referências para criar a sequência HD exata.

## Golem: animação recuperada

Animação **0x3F**, não frame 0x3F, do banco 44_Golem: frames 303–318, dois ticks por cel. Os 16 quadros instalados foram comparados com a folha extraída: zero diferenças de pixels.

```powershell
python Tools/extract_golem_rocket_punch.py --check
```

Manifesto com hashes e mapeamento em `Validation/SpecialEffects/GolemExtraction/manifest.json`. Atlas instalado: `Resources/Monsters/NativeEffects/GolemRocketPunch.png`.

## Holy Scroll: dados recuperados, contexto visual ainda incompleto

As entradas são registros inline de 12 bytes, consumidos por `draw_sprite_clipped.c`; o filho recebe uma cópia de três palavras. Texels e cores foram reconstruídos a partir dos comandos de upload, sem palavras ou índices CLUT faltantes.

| Recorte | Descriptor e arquivo | TPAGE / UV / tamanho | CLUT |
|---|---|---|---|
| Centro | `D_800777E8`, SLUS offset `0x4AFE8` | `000F`, (64,128), 16×16 | `7B44`, X64/Y493 |
| Filho | `D_800DF3B4`, DUNGEON offset `0xF9C54` | `003A`, (0,128), 64×16 | `7E0F`, X240/Y504 |

Uploads relevantes:

- Centro: descriptor `0x80080E30`, LBA14739, container `DUNGEON + 0x4BE800`, comando `+0x10`, retângulo em palavras `[960,128,32,128]`.
- Sua paleta: mesmo banco, comando `+0x60`, linha completa `[0,493,256,1]`; CLUT começa em X64.
- Filho: descriptor `0x80080E20`, LBA14721, container `+0x4B5800`, comando `+0x80`, retângulo `[640,384,32,128]`.
- Sua paleta: descriptor `0x80080E18`, LBA14700, container `+0x4AB000`, comando `+0xA0`, linha `[0,504,256,1]`; CLUT começa em X240.

```powershell
python Tools/extract_holy_scroll_vram.py
```

O script usa o decoder local `../extracted_assets/verified_decode/verify_container_reports.py`. Saídas e proveniência em `Validation/SpecialEffects/HolyVram`.

**Limite observado:** renderizados como quads comuns, os recortes produzem um pequeno ícone colorido e uma faixa de quatro formas claras, não a composição circular completa. A prévia GPU desse protótipo foi inspecionada; os recortes ampliados e os arquivos de importação do protótipo estão arquivados em `HolyVram/PrototypeImport`. Não está instalada no build. É necessário recuperar o draw callback/contexto completo e comparar com uma captura do original antes de ativá-la. O jogo mantém o círculo procedural estável de onze glows, com caches separados por estilo.

As primeiras tentativas de ler diretamente os UVs do Killer no atlas local e os recortes Holy ainda sem CLUT foram diagnósticos, não arte aprovada. Permanecem em Validation para rastreabilidade. Não houve Play Mode, build ou escrita de saves.

## Holy Scroll atualizado em 19/12/2026

O protótipo anterior foi substituído no jogo. Tools/extract_holy_scroll_vram.py recupera o centro 16×16 e a faixa 64×208. HolyScrollCircleView e HolyBeam.shader usam o centro e 11 faixas verticais tangentes com cores nos vértices inferiores e topo preto. Fonte em dungeon/effect/dispatch.c, create_central_and_child_effects, callback 0x800D0774 e transform_sprite_parts_to_quads. O giro de 0x40 por tick, V inicial 55−5i, avanço (V−4)&0xBF e pulso de 64 ticks seguem update_timed_tile_effect e update_pulsing_color_fade. Adaptação a 30 Hz, sem comparação quadro a quadro com o console. HolyNative e Holy passaram no Editor parado.
