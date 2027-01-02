"""Builds Documentation/CODE_INDEX.md: a searchable map of the project for any agent (Claude, ChatGPT/Codex)
or person. For every C# script it lists the first line of its class <summary> (or the leading comment) and
its method names; for every Tools/*.py script, the first line of its docstring; plus the Resources folders.

Usage (from the Unity project root):  python Tools/build_code_index.py
Re-run after adding or renaming scripts. The output is generated: do not edit it by hand.
"""
import ast
import os
import re
from pathlib import Path

PROJECT = Path(__file__).resolve().parents[1]
OUT = PROJECT / 'Documentation' / 'CODE_INDEX.md'
SCRIPT_DIRS = ['Assets', 'Tools']
EXCLUDED = {'library', 'temp', 'obj', 'builds', 'logs', '.git', '__pycache__', 'node_modules', '.venv'}

METHOD = re.compile(r'^[ \t]*(?:(?:public|private|internal|protected|static|override|virtual|sealed|async|unsafe|new|extern|partial|abstract)\s+)*'
                    r'[A-Za-z_][\w<>\[\],.?() :]*?\s+(\w+(?:\.\w+)*)(?:<[^>\n]+>)?\s*\(', re.M)
SUMMARY = re.compile(r'///\s*<summary>\s*(.*?)\s*(?:</summary>|$)', re.S)


def walk(root):
    """Prune forbidden/cache folders before enumerating them."""
    if not root.exists(): return
    for parent, directories, files in os.walk(root):
        directories[:] = sorted(d for d in directories if d.casefold() not in EXCLUDED and not (Path(parent)/d).is_symlink())
        yield Path(parent), sorted(files)


def script_files(root, suffix):
    return sorted(parent/name for parent, names in walk(root) for name in names if name.endswith(suffix))


def inferred_description(path):
    return 'Função inferida do nome: ' + re.sub(r'(?<=[a-z0-9])(?=[A-Z])', ' ', path.stem).replace('_', ' ').replace('.', ' / ')


def python_methods(path):
    try:
        tree = ast.parse(path.read_text(encoding='utf-8-sig', errors='replace'))
    except SyntaxError:
        return ['[revisar sintaxe Python]']
    return [f'{node.name}:{node.lineno}' for node in ast.walk(tree) if isinstance(node, (ast.FunctionDef, ast.AsyncFunctionDef))]


def first_sentence(text):
    text = re.sub(r'<[^>]+>', '', text)
    text = ' '.join(line.strip(' /') for line in text.splitlines()).strip()
    m = re.match(r'(.{1,220}?[.!?])(\s|$)', text)
    return (m.group(1) if m else text[:220]).strip()


def describe_cs(path):
    src = path.read_text(encoding='utf-8', errors='replace')
    masked = re.sub(r'//[^\n]*|/\*[\s\S]*?\*/|@"(?:""|[^"])*"|"(?:\\.|[^"\\])*"',
                    lambda m: ''.join('\n' if c == '\n' else ' ' for c in m[0]), src)
    first_type = re.search(r'\b(class|struct|interface|enum)\s+\w+', masked)
    header = src[:first_type.start()] if first_type else src
    lines = header.splitlines()
    summary = ''
    for i, line in enumerate(lines):
        if '/// <summary>' in line:
            block = []
            for nxt in lines[i:i + 30]:
                block.append(nxt.strip().lstrip('/').strip())
                if '</summary>' in nxt: break
            summary = first_sentence(' '.join(block))
            break
    if not summary:
        comments = [l.strip()[2:].strip() for l in lines[:40] if l.strip().startswith('//') and not l.strip().startswith('///')]
        if comments: summary = first_sentence(' '.join(comments[:3]))
    methods = []
    stack, pairs, depths = [], {}, {}
    for position, char in enumerate(masked):
        if char == '{':
            depths[position] = len(stack) + 1
            stack.append(position)
        elif char == '}' and stack:
            pairs[stack.pop()] = position
    types = []
    for declaration in re.finditer(r'\b(?:class|struct|interface|record)\s+\w+', masked):
        opening = masked.find('{', declaration.end())
        if opening in pairs:
            types.append((opening, pairs[opening], depths[opening]))
    for m in METHOD.finditer(masked):
        first = re.match(r'\w+', m[0].lstrip())[0]
        keywords = {'if', 'for', 'foreach', 'while', 'switch', 'using', 'lock', 'catch', 'return', 'throw', 'new', 'await', 'yield', 'else', 'case', 'default', 'checked', 'unchecked', 'readonly', 'static'}
        enclosing = [entry for entry in types if entry[0] < m.start() < entry[1]]
        member_depth = max(enclosing, default=(0, len(masked), 0), key=lambda item: item[0])[2]
        actual_depth = masked.count('{', 0, m.start()) - masked.count('}', 0, m.start())
        if actual_depth == member_depth and first not in keywords and m.group(1) not in keywords:
            methods.append(f'{m.group(1)}:{src.count(chr(10), 0, m.start()) + 1}')
    return summary or inferred_description(path), methods


def describe_py(path):
    src = path.read_text(encoding='utf-8', errors='replace')
    m = re.match(r'\s*(?:#![^\n]*\n)?\s*[rRuU]?("""|\'\'\')(.*?)\1', src, re.S)
    if m: return first_sentence(m.group(2))
    comments = [l[1:].strip() for l in src.splitlines()[:10] if l.startswith('#') and not l.startswith('#!')]
    return first_sentence(' '.join(comments)) if comments else inferred_description(path)


def main():
    out = ['# CODE_INDEX — índice oficial do projeto (gerado)', '',
           '**OBRIGATÓRIO:** leia AGENTS.md e HANDOFF.md antes de cada tarefa; pesquise uma palavra neste índice para localizar o arquivo responsável, depois consulte Graphify.',
           'Generated by `python Tools/build_code_index.py`. Do not edit by hand: re-run it after adding or renaming files.',
           'Busca: `rg -n -i "palavra" Documentation/CODE_INDEX.md` ou Ctrl+F. Project rules: `AGENTS.md`',
           'and `CLAUDE.md`; history: `Documentation/HISTORY.md`. Work in progress between agents: `HANDOFF.md`.', '']
    cs_count = 0
    for folder in SCRIPT_DIRS:
        root = PROJECT / folder
        if not root.exists(): continue
        files = script_files(root, '.cs')
        cs_count += len(files)
        out += [f'## {folder} ({len(files)} files)', '']
        for f in files:
            summary, methods = describe_cs(f)
            rel = f.relative_to(PROJECT).as_posix()
            out.append(f'- **`{rel}`**' + (f' — {summary}' if summary else ''))
            if methods:
                for start in range(0, len(methods), 25):
                    out.append('  - Métodos (nome:linha): ' + ', '.join(f'`{m}`' for m in methods[start:start+25]))
        out.append('')
    tools = script_files(PROJECT / 'Tools', '.py')
    out += [f'## Tools ({len(tools)} Python scripts)', '']
    for f in tools:
        d = describe_py(f)
        out.append(f'- **`{f.relative_to(PROJECT).as_posix()}`**' + (f' — {d}' if d else ''))
        methods = python_methods(f)
        if methods: out.append('  - Funções/métodos (nome:linha): ' + ', '.join(f'`{method}`' for method in methods))
    out.append('')
    out += ['## Pastas de recursos (sem limite de profundidade)', '',
            '`AssetMode.Load`: Resources. `AssetMode.ResolveMedia`: StreamingAssets. Assets/AzureDreams/Data: fontes e dados do projeto.', '']
    purposes = {'Town':'Cidade, moradores, construções e interiores', 'Monsters':'Monstros, animações e paletas',
                'Sfx':'Efeitos sonoros', 'Music':'Músicas', 'Portraits':'Retratos', 'Reimagined':'Sobreposições redesigned',
                'Retail':'Dados originais extraídos', 'Prologue':'Prólogo', 'Title':'Título/abertura', 'Shaders':'Renderização e efeitos',
                'UI':'Interface e fontes', 'GroundItems':'Ícones no chão', 'Items':'Itens', 'Videos':'Vídeos'}
    folder_count = 0
    for resource in ('Assets/AzureDreams/Resources', 'Assets/Resources', 'Assets/StreamingAssets', 'Assets/AzureDreams/Data'):
        for d, names in walk(PROJECT/resource):
            n = sum(not name.endswith('.meta') for name in names)
            relative = d.relative_to(PROJECT)
            purpose = ' / '.join(dict.fromkeys(purposes[part] for part in relative.parts if part in purposes)) or 'Recursos do tema indicado no caminho'
            out.append(f'- `{relative.as_posix()}` — {purpose} ({n} arquivos diretos)')
            folder_count += 1
    out += ['', f'Cobertura: {cs_count} scripts C#, {len(tools)} ferramentas Python e {folder_count} pastas de recursos.',
            'Métodos C# são detectados por declaração (inclusive sem modificador e sobrecargas); não substituem análise semântica. Funções Python usam AST.', '']
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text('\n'.join(out) + '\n', encoding='utf-8')
    print(f'wrote {OUT.relative_to(PROJECT)} — {cs_count} C#, {len(tools)} Python, {folder_count} pastas')


if __name__ == '__main__':
    main()
