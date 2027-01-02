# AGENTS.md — Azure Dreams Reimagined

This project is worked on by more than one AI agent (Claude Code and ChatGPT/Codex) and by its owner.
This file is the shared entry point. **Read it first, then follow the links.** Reply to the user in **Portuguese**.

## Obrigatório antes de cada tarefa e ao interromper

1. Leia este `AGENTS.md` e `HANDOFF.md` antes de investigar ou alterar o projeto, inclusive após retomar/compactar contexto.
2. **`Documentation/CODE_INDEX.md` é o índice oficial e obrigatório** dos scripts C#, seus métodos, ferramentas Python e pastas de recursos. Pesquise uma palavra nele para localizar o arquivo responsável antes de abrir vários scripts. Depois cumpra a consulta Graphify exigida pelo AGENTS do workspace. Não leia o índice inteiro.
3. Antes de alterar arquivos, registre um checkpoint `in-progress` com `Tools/agent_workflow_hook.py checkpoint` (o hook informa o `--session`). Atualize `--where` com arquivos/evidência e `--next` com o próximo passo verificável.
4. Se parar no meio, trocar de tarefa, encontrar bloqueio ou encerrar uma sessão com trabalho pendente, registre `paused`: onde parou, arquivos alterados, comandos/endereço encontrados, validação pendente e próximo passo. Não marque trabalho incompleto como concluído. Ao terminar use `complete` e atualize o histórico abaixo indicado.
5. Hooks locais em `.codex/hooks.json` carregam estas notas, lembram checkpoints no Stop e preservam o último checkpoint em interrupções. Eles dependem da revisão/confiança de hooks do Codex; as regras deste arquivo continuam obrigatórias mesmo sem hooks ativos. Não bypassar a confiança.

## Where things are

| Need | File |
|---|---|
| Rules in force, workspace map, owner decisions | `CLAUDE.md` (short: read it all, keep it short) |
| History of every system (why it is the way it is) | `Documentation/HISTORY.md` (1.5 MB: search it, never read it all) |
| Which script owns a feature (one line per file + its methods) | `Documentation/CODE_INDEX.md` (generated: `python Tools/build_code_index.py`) |
| Work in progress, pending items, hand-offs between agents | `HANDOFF.md` |
| Topic notes (tower, town residents, render, WebGL...) | `Documentation/*.md` |
| HD monster art and its colour variants (enemy/fire/water/wind from ONE sheet) | `Documentation/MonsterHDColorVariants.md` |

## Golden rules (short version of CLAUDE.md)

- Unity 6000.6.7f1 project (URP, target WebGL). Remake of the PS1 game Azure Dreams (NTSC-U `SLUS_006.14`).
- **"Original" means extracted from the source**, never invented. Look in this order: `../azure-dreams-decomp-master/`
  (C decompilation), `../extracted_assets/`, the disc folders `../TOWN`, `../DUNGEON`, `../MAIN`, `../SLUS_006.14`, then
  `../community/` (provisional). If there is no evidence, say so and mark the guess as an inference.
- **Classic vs Reimagined:** originals live at the normal path; redesigned art uses the same relative path under a
  `Reimagined/` folder and is loaded with `AssetMode.Load` (never `Resources.Load` at runtime). Graphics extras are Reimagined-only.
- `TowerGameController` is a `partial` class split into `TowerGameController.<Feature>.cs`: add a new partial file
  for a new feature instead of growing an existing one.
- Never move or rename an asset in `Assets/` without its `.meta`. Back up a file before a risky edit in `~/edits/orig/`.
- Do not drive gameplay in Play mode on the owner's machine: it writes the owner's saves (PlayerPrefs).
- Compile check: `unity recompile --project-path <project> --format json` (Unity CLI), or open the Editor.

## Hand-off protocol (so another agent can continue)

1. **Before starting**, read `HANDOFF.md` and the matching sections of `Documentation/HISTORY.md` (search the feature name).
2. **When you finish a change**, append a dated section to the end of `Documentation/HISTORY.md`, **not** to `CLAUDE.md` (what changed, why, which files, what was
   *not* tested, what is inference), and update `HANDOFF.md`: move the item to "Done recently" or update its status.
3. **If you stop mid-task**, write in `HANDOFF.md` exactly where you stopped: files touched, the next step,
   addresses/offsets found, and commands to reproduce.
4. After adding or renaming scripts, re-run `python Tools/build_code_index.py`.
5. Name things after the original game (Koh, Kewne, Nico, Cherrl, Selfi, Wreath...) and cite the source of any original
   value (decomp file/function, TOWN.BIN offset, SLUS address) in a comment next to it.

## Installed HD sheets are packed
- Monsters: `Tools/pack_monster_atlases.py`; townspeople: `Tools/pack_resident_atlases.py`. Reading an installed sheet needs `--unpack` first; after installing art run `--install`.
- Interior and facade pages (`Town/InteriorObjects`, `Town/BuildingExteriors`) hold only the box the game uses: `Tools/crop_interior_pages.py` (`--restore` before editing a page or a room's UVs, then rescan and `--install`).
