# Guia de Criação de Biomas na Torre (`Documentation/TowerBiomeCreationGuide.md`)

Este guia documenta a arquitetura real dos tilesets da torre no **Azure Dreams Reimagined** e todas as armadilhas e boas práticas descobertas ao implementar o **Bioma Vulcânico** (`tiles_volcanic`).

---

## 1. Geometria: `geometry_29` vs `geometry_2b`

A torre utiliza dois conjuntos principais de geometria de células em `RetailTowerGeometry`:

- **`geometry_29` (Obrigatório para andares aleatórios — `Generator`):**
  - Usado por `RetailTowerFloor.CreateRandom(...)`.
  - O gerador procedural emite índices `Kind` próprios de `geometry_29` (ex.: `19..38` para pisos de salas).
  - Suas folhas de textura são `tiles_v00.png` até `tiles_v23.png` (`1024×1024` no Classic, `2048×2048` no Reimagined).
- **`geometry_2b` / `geometry_2a` (Apenas para layouts fixos):**
  - Usados por `CreateFixed(...)`, `CreateGuyArena()` e arenas específicas (`tiles_t1`, `tiles_t2`, `1024×512` / `2048×1024`).
  - **Armadilha:** nunca passe `geometry_2b` para um andar gerado por `Generator` — os índices `Kind` não batem e o andar inteiro nasce invisível (sem chão e sem elementos).

> **Regra de ouro:** todo novo bioma procedural deve derivar seu layout UV de um `tiles_vXX` (ex.: `tiles_v00`) e manter `geometry_29`.

---

## 2. Arquivos Obrigatórios de um Tileset (`TextureSet`)

Para um `TextureSet` chamado `tiles_<nome>` funcionar nos dois estilos (Classic e Reimagined) e no build diferido WebGL:

1. **Atlas Classic:** `Assets/AzureDreams/Resources/Tower/Retail/tiles_<nome>.png` (`1024×1024`).
2. **Atlas Reimagined (HD):** `Assets/AzureDreams/Resources/Reimagined/Tower/Retail/tiles_<nome>.png` (`2048×2048`).
3. **Mapa de combos/UV (`.bytes`) — CRÍTICO:**
   - `Assets/AzureDreams/Resources/Tower/Retail/tiles_<nome>.bytes` (cópia do `.bytes` da variante base, ex.: `tiles_v00.bytes`, 66 bytes).
   - **Armadilha:** sem `tiles_<nome>.bytes`, `RetailAtlasCombos(set)` em `TowerGameController.RetailFloorMesh.cs` retorna vazio e **nenhum tile é desenhado na malha**, mesmo com os `.png` importados.
4. **Bordas Seamless:**
   - Ao recolorir ou gerar tiles em `tiles_<nome>.png`, aplique blend suave (~4 px) entre bordas opostas de cada célula opaca (`64×64` no Classic, `128×128` no Reimagined) para evitar costuras visíveis no chão. Veja `make_tiles_seamless` em `Tools/build_volcanic_tileset.py`.
5. **Empacotamento WebGL:**
   - Como os arquivos ficam sob `Tower/Retail/` e `Reimagined/Tower/Retail/`, eles já entram automaticamente no pacote diferido `tower` (`WebDeferredResourcePacks.TowerPackSubtrees`), armazenados como bytes `.png` compactos.

---

## 3. Relevo (`Value`) e Fluidos Caminháveis (Água / Lava)

- **Unidade de altura:** cada degrau de altura na torre vale `0x20` (`32` unidades internas; `TowerFloorManager.TerrainBlockHeight`).
- **Esculpindo bacias e platôs pós-geração:**
  - Após `new Generator(...).Run()` e `result.ApplyTileFlags()`, pode-se esculpir as salas em `Rooms`:
    - Rebaixar bacias internas: `Value[i] -= 0x20`.
    - Elevar bordas/platôs: `Value[i] += 0x20`.
  - **Caminhabilidade:** o bit `0x0400` em `Flags[i]` marca água bloqueante. Para perigos caminháveis (como lava), limpe esse bit (`Flags[i] &= ~0x0400`) e registre as coordenadas em um `HashSet<Vector2Int>` no `RetailTowerFloor` (ex.: `VolcanicLavaCells`).
- **Bloqueio de Spawns:**
  - Adicione a checagem das células do fluido perigoso em `TowerItemTrapManager.IsElevatorCell(cell)` (ou filtro equivalente) para impedir que itens, ovos e armadilhas nasçam dentro da lava.

---

## 4. Superfície de Fluido Customizada, Quedas Laterais e Z-Fighting

Ao renderizar uma malha própria sobre células de fluido (ex.: `BuildVolcanicLavaVisuals` em `TowerGameController.VolcanicBiome.cs`):

1. **UVs em coordenadas do mundo:**
   - Use UVs contínuas (`u = cell.x * 0.25f`, `v = cell.y * 0.25f`) com `TextureWrapMode.Repeat` em uma textura *seamless* (`1024×1024` com blend toroidal nas bordas). Isso elimina qualquer divisão entre tiles adjacentes.
2. **Escorrimento para blocos mais baixos (cachoeiras):**
   - Para cada célula de fluido na altura `y`, verifique os 4 vizinhos ortogonais `(±1, 0)` e `(0, ±1)`.
   - Se `neighborY < y - 0.04f`, gere um quad vertical conectando `y` até `neighborY`.
3. **Eliminando Z-Fighting e Frestas Cinzas nas Quinas:**
   - **Problema 1 (Flicker / Z-fighting):** se a face vertical ficar exatamente em `±0.5f`, ela disputa profundidade com a parede lateral do bloco de pedra. Empurre a face vertical **`0.015f` para fora** na direção da normal (`outward = new Vector3(dx, 0, dz) * 0.015f`).
   - **Problema 2 (Fresta cinza na quina):** ao empurrar a face vertical `0.015f` para fora, se o quad do topo terminar em `±0.5f`, sobra uma fresta de `0.015f` mostrando a quina cinza da pedra. **Solução:** estenda também o vértice do quad do topo em **`0.015f`** apenas nas bordas onde há queda (`fallN`, `fallS`, `fallW`, `fallE`), encontrando perfeitamente o topo da queda vertical.
4. **Animação de Fluido Viscoso (Lava vs Água):**
   - Evite rolagem linear contínua (`t * speed`), que parece esteira rolante.
   - Prefira **ondulação estacionária focada em volume**:
     - Oscilação UV lateral mínima (`±0.008f` com `Sin`/`Cos`).
     - Pulso vertical sutil na malha (`localPosition.y = baseY + Sin(t * 1.15f) * 0.018f`).
     - Leve respiração de brilho/cor (`0.94 ± 0.08`).

---

## 5. Dano / Efeitos de Terreno por Turno

- Aplique o efeito de terreno ao final da resolução do turno em `TowerGameController.Movement.cs` (`ResolveTowerTurnEffects`).
- **Armadilha em `RecordTowerHit`:** nunca passe `attacker: null` para `RecordTowerHit(attacker, target, ...)`, pois `TowerCombatName(attacker)` desreferencia `actor` e lança `NullReferenceException`. Para dano ambiental (lava, terreno), desconte diretamente de `_health` / `_playerActor.Hp` (respeitando `_testInvulnerable`) e publique a mensagem com `AddSpeciesMessage(...)`.

---

## 6. Checklist Rápido para um Novo Bioma

- [ ] Criar script gerador em `Tools/build_<bioma>_tileset.py` partindo de um `tiles_vXX.png` (`geometry_29`) com `make_tiles_seamless`.
- [ ] Gerar `Resources/Tower/Retail/tiles_<bioma>.png` e `Resources/Reimagined/Tower/Retail/tiles_<bioma>.png`.
- [ ] Copiar `tiles_vXX.bytes` para `Resources/Tower/Retail/tiles_<bioma>.bytes`.
- [ ] Criar `TowerGameController.<Bioma>Biome.cs` (partial class) com regras de terreno, visuais extras e música.
- [ ] Selecionar o `TextureSet` em `RetailTowerFloor.CreateRandom` mantendo `geometry_29`.
- [ ] Bloquear spawn de itens/armadilhas em tiles perigosos em `TowerItemTrapManager.cs`.
- [ ] Rodar `python Tools/build_code_index.py` e `unity recompile` para validar 0 erros.

## Reempacotar a folha (obrigatório desde 2026-12-29)

O jogo usa folhas reempacotadas, só com os pedaços que os pisos desenham. Depois de gerar um `tiles_<bioma>.png` em grade (1024 ou 2048 de largura):

1. Acrescente o conjunto em `Tools/tower_tile_rects.txt` (mesma linha de `tiles_v00` se usar `geometry_29` e a mesma tabela `.bytes`).
2. `python Tools/pack_tower_tiles.py --adopt` guarda a grade em `../extracted_assets/tower_tiles_grid`.
3. `python Tools/pack_tower_tiles.py --install` grava as folhas do jogo e `tile_pack.txt`.

Para editar uma folha existente, comece com `--unpack`.
