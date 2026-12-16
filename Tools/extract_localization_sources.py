#!/usr/bin/env python3
"""Extract reviewable English localization sources from Azure Dreams assets.

This is a lightweight lexical C# reader, not a C# compiler. It intentionally
focuses on explicit localization APIs (T and StoryTalk) and well-known English
JSON fields so identifiers and internal asset names do not become translations.
Interpolated expressions are converted to positional placeholders and retained
in `format_args` for later review/reconstruction.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import re
from pathlib import Path
from typing import Any, Iterator

SKIP_DIRS = {"Library", "Temp", "Obj", "Builds", "Logs", ".git"}
ENGLISH_KEYS = {"en", "english", "descriptionen"}
PT_KEYS = {"pt", "ptbr", "portuguese", "descriptionpt", "descriptionptbr"}
FORMAL_FILE_RE = re.compile(r"(?:^|[._])(?:ghosh|jorda|beldo|drhal|halwell)(?:[._]|$)", re.I)


def read_source_text(path: Path) -> str:
    data = path.read_bytes()
    try:
        return data.decode("utf-8-sig")
    except UnicodeDecodeError:
        # A portion of the original scripts predates UTF-8 and is Windows-1252.
        return data.decode("cp1252")


def decode_csharp(raw: str) -> str:
    """Decode common C# escapes without corrupting non-ASCII source text."""
    out: list[str] = []
    i = 0
    escapes = {"n": "\n", "r": "\r", "t": "\t", "0": "\0", "\\": "\\", '"': '"', "'": "'", "a": "\a", "b": "\b", "f": "\f", "v": "\v"}
    while i < len(raw):
        if raw[i] != "\\" or i + 1 >= len(raw):
            out.append(raw[i]); i += 1; continue
        c = raw[i + 1]
        if c in escapes:
            out.append(escapes[c]); i += 2; continue
        if c in ("u", "U"):
            count = 4 if c == "u" else 8
            digits = raw[i + 2:i + 2 + count]
            try:
                out.append(chr(int(digits, 16))); i += 2 + count; continue
            except (ValueError, OverflowError):
                pass
        if c == "x":
            m = re.match(r"[0-9a-fA-F]{1,4}", raw[i + 2:])
            if m:
                out.append(chr(int(m.group(), 16))); i += 2 + len(m.group()); continue
        # C# accepts escaped punctuation as an identity escape in some contexts.
        out.append(c); i += 2
    return "".join(out)


def parse_string_token(source: str, start: int) -> tuple[dict[str, Any], int] | None:
    """Parse C# normal/verbatim/interpolated/raw string beginning at start."""
    n = len(source); i = start
    # Optional interpolation and verbatim prefixes in either order: $@" / @$".
    interpolated = False; verbatim = False
    while i < n and source[i] in "$@" and source[i] not in "\r\n":
        if source[i] == "$": interpolated = True
        else: verbatim = True
        i += 1
    if i >= n or source[i] != '"':
        return None
    q = 1
    while i + q < n and source[i + q] == '"': q += 1
    raw_string = q >= 3 and not verbatim
    if not raw_string:
        q = 1  # Two quotes are an empty ordinary string, not a delimiter of two.
    delimiter = '"' * q
    i += q
    chunks: list[str] = []
    args: list[dict[str, Any]] = []
    literal: list[str] = []

    def flush() -> None:
        if literal:
            chunks.append("".join(literal)); literal.clear()

    while i < n:
        if verbatim and source.startswith('""', i):
            literal.append('"'); i += 2; continue
        if source.startswith(delimiter, i):
            i += q
            break
        c = source[i]
        if not raw_string and c == "\\" and not verbatim and i + 1 < n:
            # Keep escaped braces out of interpolation parsing; decode after.
            literal.extend((c, source[i + 1])); i += 2; continue
        if interpolated and not raw_string and source.startswith("{{", i):
            literal.append("{"); i += 2; continue
        if interpolated and not raw_string and source.startswith("}}", i):
            literal.append("}"); i += 2; continue
        if interpolated and c == "{":
            # Parse expression until matching brace, respecting strings and nesting.
            flush(); i += 1; expr_start = i; depth = 1; in_quote = None; escaped = False
            while i < n and depth:
                ch = source[i]
                if in_quote:
                    if escaped: escaped = False
                    elif ch == "\\": escaped = True
                    elif ch == in_quote: in_quote = None
                elif ch in ('"', "'"):
                    in_quote = ch
                elif ch == "{": depth += 1
                elif ch == "}": depth -= 1
                i += 1
            expression = source[expr_start:i - 1].strip()
            # Alignment and format clauses are retained separately.
            expression, fmt = split_interpolation_expression(expression)
            index = len(args)
            args.append({"index": index, "expression": expression, "format": fmt})
            chunks.append("{" + str(index) + "}")
            continue
        literal.append(c); i += 1
    # Preserve trailing prose after the final interpolation (e.g. `$"Hi {name}."`).
    if interpolated:
        flush()
    decoded = "".join(chunks + (["".join(literal)] if literal else [])) if interpolated else "".join(literal)
    if interpolated:
        # Chunks need their own decoding before joining; preserve inserted formats.
        decoded = "".join(decode_csharp(x) for x in chunks)
    elif not verbatim and not raw_string:
        decoded = decode_csharp(decoded)
    decoded = decoded.replace("\r\n", "\n").replace("\r", "\n")
    return {"value": decoded, "format_args": args, "interpolated": interpolated}, i


def split_interpolation_expression(expression: str) -> tuple[str, str | None]:
    # Split a top-level format suffix (e.g. amount:N0); ignore ternary colons.
    depth = 0; quote = None; escaped = False
    for i, ch in enumerate(expression):
        if quote:
            if escaped: escaped = False
            elif ch == "\\": escaped = True
            elif ch == quote: quote = None
        elif ch in ('"', "'"): quote = ch
        elif ch in "([{": depth += 1
        elif ch in ")]}" and depth: depth -= 1
        elif ch == ":" and depth == 0:
            # A ternary has a matching colon; only treat trailing simple spec as format.
            suffix = expression[i + 1:].strip()
            if suffix and not re.search(r"\?[^:]*$", expression[:i]):
                return expression[:i].strip(), suffix
    return expression.strip(), None


def lex_csharp(source: str) -> Iterator[dict[str, Any]]:
    """Yield code tokens while skipping comments and preserving string tokens."""
    i = 0; n = len(source)
    while i < n:
        c = source[i]
        if c.isspace(): i += 1; continue
        if source.startswith("//", i):
            end = source.find("\n", i); i = n if end < 0 else end + 1; continue
        if source.startswith("/*", i):
            end = source.find("*/", i + 2); i = n if end < 0 else end + 2; continue
        if c == "'":
            # Character literal: skip it so a contained quote cannot start a string token.
            i += 1; escaped = False
            while i < n:
                ch = source[i]; i += 1
                if escaped: escaped = False
                elif ch == "\\": escaped = True
                elif ch == "'": break
            continue
        parsed = parse_string_token(source, i)
        if parsed:
            token, end = parsed
            token.update(kind="string", start=i, end=end)
            yield token; i = end; continue
        if c.isalpha() or c == "_":
            start = i; i += 1
            while i < n and (source[i].isalnum() or source[i] == "_"): i += 1
            yield {"kind": "ident", "value": source[start:i], "start": start, "end": i}; continue
        yield {"kind": "punct", "value": c, "start": i, "end": i + 1}; i += 1


def line_of(source: str, offset: int) -> int:
    return source.count("\n", 0, offset) + 1


def enclosing_method(source: str, offset: int) -> str | None:
    prefix = source[:offset]
    matches = list(re.finditer(r"(?:^|\n)\s*(?:(?:private|public|protected|internal|static|async|override|virtual|sealed|new|partial)\s+)*(?:[\w<>?.\[\],]+\s+)+(?P<name>\w+)\s*\([^;{}]*\)\s*(?:where\s+\w+[^{}]*)?\{", prefix))
    return matches[-1].group("name") if matches else None


def split_call_args(tokens: list[dict[str, Any]], open_idx: int) -> tuple[list[list[dict[str, Any]]], int]:
    args: list[list[dict[str, Any]]] = [[]]; depth = 0; i = open_idx + 1
    while i < len(tokens):
        t = tokens[i]; v = t["value"]
        if v in "([{":
            depth += 1
        elif v in ")]}" and depth:
            depth -= 1
        elif v == ")" and depth == 0:
            if len(args) == 1 and not args[0]: args.clear()
            return args, i
        elif v == "," and depth == 0:
            args.append([]); i += 1; continue
        args[-1].append(t); i += 1
    return args, len(tokens)


def arg_string(arg: list[dict[str, Any]]) -> dict[str, Any] | None:
    if len(arg) == 1 and arg[0]["kind"] == "string":
        return arg[0]
    # Concatenated literal strings: preserve each segment joined as C# does.
    if arg and all(t["kind"] == "string" or t["value"] == "+" for t in arg):
        strings = [t for t in arg if t["kind"] == "string"]
        if strings:
            return {"value": "".join(t["value"] for t in strings), "format_args": sum((t.get("format_args", []) for t in strings), []), "interpolated": any(t.get("interpolated") for t in strings)}
    return None


def string_tokens(arg: list[dict[str, Any]]) -> list[dict[str, Any]]:
    """String templates embedded in an expression, e.g. either side of a ternary."""
    return [t for t in arg if t["kind"] == "string" and t.get("value", "").strip()]


def add_entry(entries: dict[str, dict[str, Any]], text: str, source: dict[str, Any], pt: str | None = None, format_args: list[dict[str, Any]] | None = None) -> None:
    text = text.strip()
    if not text or not re.search(r"[A-Za-z]", text):
        return
    if len(text) > 3000: return
    key = text
    item = entries.get(key)
    if item is None:
        digest = hashlib.sha1(text.encode("utf-8")).hexdigest()[:12]
        item = {"id": "src_" + digest, "english": text, "pt_br": pt, "format_args": format_args or [], "sources": []}
        entries[key] = item
    elif not item.get("pt_br") and pt:
        item["pt_br"] = pt
    if source not in item["sources"]:
        item["sources"].append(source)


def cs_sources(project: Path, entries: dict[str, dict[str, Any]]) -> dict[str, Any]:
    root = project / "Assets" / "AzureDreams" / "Scripts"
    files = sorted(root.rglob("*.cs"))
    call_counts = {"T": 0, "StoryTalk": 0, "Dialogue": 0}; literal_counts = {"T": 0, "StoryTalk": 0, "Dialogue": 0}; unresolved = []; rejected_tuples = []
    formal_files = []
    general_stock_rows = 0
    for path in files:
        rel = path.relative_to(project).as_posix(); source = read_source_text(path)
        tokens = list(lex_csharp(source))
        lower_path = path.name.lower()
        file_tokens = re.split(r"[._]", lower_path)
        formal_candidate = any(t.startswith(("ghosh", "jorda", "beldo")) or t in ("drhal", "halwell") for t in file_tokens)
        if formal_candidate: formal_files.append(rel)
        # Local cutscene helpers (Past/Kewne in BeldoScript, for example)
        # declare their language arguments explicitly. Follow those signatures
        # rather than guessing from helper names or adjacent string literals.
        language_signatures = {}
        for i, token in enumerate(tokens[:-1]):
            if token["kind"] != "ident" or tokens[i + 1]["value"] != "(":
                continue
            parameters, _ = split_call_args(tokens, i + 1)
            names = {}
            for parameter_index, parameter in enumerate(parameters):
                words = [part["value"] for part in parameter if part["kind"] == "ident"]
                if "string" in words and words.index("string") + 1 < len(words):
                    names[words[words.index("string") + 1].lower()] = parameter_index
            en_index = next((names[name] for name in ("english", "en") if name in names), None)
            pt_index = next((names[name] for name in ("portuguese", "pt", "ptbr") if name in names), None)
            if en_index is not None and pt_index == en_index + 1:
                language_signatures[token["value"]] = (en_index, names.get("speaker"))
        # GeneralStock is displayed via T(item.English, item.Portuguese), but
        # those fields are selected dynamically and the ordinary call scanner
        # cannot associate the source literals. Read only this known tuple table.
        if path.name == "TowerGameController.GeneralStore.cs":
            for i, token in enumerate(tokens[:-2]):
                if (token["kind"] != "ident" or token["value"] != "GeneralStock"
                        or tokens[i + 1]["value"] != "="):
                    continue
                j = i + 2
                while j < len(tokens) and tokens[j]["value"] != "}":
                    if tokens[j]["value"] != "(":
                        j += 1
                        continue
                    args, close_idx = split_call_args(tokens, j)
                    if len(args) >= 3:
                        item_id = arg_string(args[0]); en = arg_string(args[1]); pt = arg_string(args[2])
                        if item_id and en and pt:
                            context = {"file": rel, "line": line_of(source, tokens[j]["start"]),
                                       "method": None, "call": "GeneralStock", "field": "English",
                                       "item_id": item_id["value"], "extraction": "general_stock_tuple"}
                            add_entry(entries, en["value"], context, pt["value"], en.get("format_args"))
                            general_stock_rows += 1
                    j = close_idx + 1
                break
        for i, token in enumerate(tokens[:-1]):
            if token["kind"] != "ident" or token["value"] not in ("T", "StoryTalk", "Dialogue"): continue
            if tokens[i + 1]["value"] != "(": continue
            call = token["value"]; call_counts[call] += 1
            args, close_idx = split_call_args(tokens, i + 1)
            english_idx = 0 if call == "T" else 1
            if len(args) <= english_idx: continue
            en = arg_string(args[english_idx]); pt = arg_string(args[english_idx + 1]) if call == "T" and len(args) > 1 else (arg_string(args[2]) if len(args) > 2 else None)
            line = line_of(source, token["start"])
            if not en:
                branches = string_tokens(args[english_idx]) if len(args) > english_idx else []
                pt_idx = english_idx + 1
                pt_branches = string_tokens(args[pt_idx]) if len(args) > pt_idx else []
                if branches:
                    for branch_idx, branch in enumerate(branches):
                        pt_branch = pt_branches[branch_idx] if len(pt_branches) == len(branches) else None
                        context = {"file": rel, "line": line, "method": enclosing_method(source, token["start"]), "call": call, "extraction": "literal_branch_in_dynamic_expression", "branch_index": branch_idx, "expression": "".join(t["value"] for t in args[english_idx])}
                        if call in ("StoryTalk", "Dialogue"): context["speaker_expression"] = "".join(t["value"] for t in args[0])
                        if formal_candidate:
                            context["formal_candidate"] = True
                            context["formality_review"] = "Confirm speaker; file is a formal-character candidate."
                        add_entry(entries, branch["value"], context, pt_branch["value"] if pt_branch else None, branch.get("format_args"))
                    literal_counts[call] += 1
                else:
                    unresolved.append({"file": rel, "line": line, "call": call, "method": enclosing_method(source, token["start"]), "english_argument_expression": "".join(t["value"] for t in args[english_idx]) if len(args) > english_idx else "<missing>"})
                continue
            literal_counts[call] += 1
            context = {"file": rel, "line": line, "method": enclosing_method(source, token["start"]), "call": call}
            if call in ("StoryTalk", "Dialogue"):
                context["speaker_expression"] = "".join(t["value"] for t in args[0])
            if formal_candidate:
                context["formal_candidate"] = True
                context["formality_review"] = "Confirm speaker; this file may contain wrapped dialogue from other characters."
            add_entry(entries, en["value"], context, pt["value"] if pt else None, en.get("format_args"))

        # Some story scripts keep (speaker, English, Portuguese) tuples or use
        # character-specific Talk/Say helpers instead of T/StoryTalk. Capture
        # those literal pairs with provenance rather than assuming every string
        # in these files is dialogue.
        for i, token in enumerate(tokens[:-1]):
            if token["kind"] != "ident" or token["value"] in ("T", "StoryTalk") or tokens[i + 1]["value"] != "(":
                continue
            call = token["value"]
            is_dialogue_helper = call == "Say" or call == "VisitorLine" or call.endswith("Talk") or call in language_signatures
            if not is_dialogue_helper:
                continue
            args, close_idx = split_call_args(tokens, i + 1)
            if not args: continue
            # Locate adjacent English/Portuguese string args. Character helpers
            # often include NPC/portrait arguments before those two strings.
            for a in ([language_signatures[call][0]] if call in language_signatures else range(len(args) - 1)):
                if a + 1 >= len(args): continue
                left = string_tokens(args[a]); right = string_tokens(args[a + 1])
                if len(left) != 1 or len(right) != 1: continue
                en, pt = left[0], right[0]
                if en["value"].strip().startswith("[????") or not re.search(r"[A-Za-z]{2}", en["value"]): continue
                line = line_of(source, token["start"])
                context = {"file": rel, "line": line, "method": enclosing_method(source, token["start"]), "call": call, "extraction": "dialogue_helper_pair"}
                if call.endswith("Talk") and call != "StoryTalk": context["speaker_hint"] = call[:-4]
                elif call == "Say" and "beldo" in lower_path: context["speaker_hint"] = "Beldo"
                if call in language_signatures and language_signatures[call][1] is not None:
                    speaker_index = language_signatures[call][1]
                    speaker_arg = arg_string(args[speaker_index]) if speaker_index < len(args) else None
                    if speaker_arg: context["speaker_hint"] = speaker_arg["value"]
                explicit_formal_speaker = context.get("speaker_hint", "").lower() in {"ghosh", "hal", "drhal", "jorda", "beldo"}
                if formal_candidate or explicit_formal_speaker:
                    context["formal_candidate"] = True
                    context["formality_review"] = "Confirm speaker; helper may forward dialogue from another character."
                add_entry(entries, en["value"], context, pt["value"], en.get("format_args"))
                # Do not reinterpret PT plus a literal inside its callback as another pair.
                break

        if path.name == "TowerGameController.BeldoScript.cs":
            for i, token in enumerate(tokens[:-2]):
                if token["value"] not in ("_beldoFirstChoice", "_beldoSecondChoice") or tokens[i + 1]["value"] != "=" or tokens[i + 2]["value"] != "(": continue
                args, _ = split_call_args(tokens, i + 2)
                if len(args) != 2: continue
                en, pt = arg_string(args[0]), arg_string(args[1])
                if en and pt:
                    add_entry(entries, en["value"], {"file": rel, "line": line_of(source, token["start"]), "call": "BeldoChoice", "extraction": "explicit_choice_en_pt_tuple"}, pt["value"])

        if "PrologueLines" in source or "VisitorLine[]" in source or re.search(r"\(\s*string\s+Speaker\s*,\s*string\s+En\s*,\s*string\s+Pt", source):
            for i, token in enumerate(tokens):
                if token["value"] != "(": continue
                args, close_idx = split_call_args(tokens, i)
                if len(args) < 3: continue
                # These data rows are intentionally simple triple-literal tuples.
                # Requiring literal-only EN/PT args prevents a nested call or
                # conditional expression from swallowing neighboring C# syntax.
                en_tuple = args[1][0] if len(args[1]) == 1 and args[1][0]["kind"] == "string" else None
                pt_tuple = args[2][0] if len(args[2]) == 1 and args[2][0]["kind"] == "string" else None
                speaker = arg_string(args[0]); speaker_expr = "".join(t["value"] for t in args[0])
                valid_speaker_literal = bool(speaker and (speaker["value"] in ("", "{name}") or re.fullmatch(r"[A-Za-z][A-Za-z0-9 _'-]{0,31}", speaker["value"])))
                tuple_shape = bool(en_tuple and pt_tuple and (valid_speaker_literal or "VisitorSpeaker." in speaker_expr or speaker_expr in ("true", "false")))
                if not tuple_shape:
                    # Keep a compact audit trail for syntax-like false candidates,
                    # but never send them to translators as dialogue.
                    if any(t["kind"] == "string" for arg in args[:3] for t in arg) and ("BlessingCue." in speaker_expr or len(speaker_expr) > 80):
                        rejected_tuples.append({"file": rel, "line": line_of(source, token["start"]), "reason": "Tuple speaker was not a short literal/name/enum; likely lexical parser residue.", "speaker_expression_prefix": speaker_expr[:120]})
                    continue
                line = line_of(source, token["start"])
                resolved_speaker = speaker["value"] if speaker else ({"true": "Selfi", "false": "Ghosh"}.get(speaker_expr, speaker_expr.rsplit(".", 1)[-1]))
                context = {"file": rel, "line": line, "method": enclosing_method(source, token["start"]), "call": "tuple", "speaker_expression": speaker["value"] if speaker else speaker_expr, "speaker_hint": resolved_speaker, "extraction": "speaker_en_pt_tuple"}
                if formal_candidate or resolved_speaker.lower() in {"ghosh", "hal", "drhal", "jorda", "beldo"}:
                    context["formal_candidate"] = True
                    context["formality_review"] = "Confirm speaker from the tuple; formal register is a review hint."
                add_entry(entries, en_tuple["value"], context, pt_tuple["value"], en_tuple.get("format_args"))
    return {"files_scanned": len(files), "calls_seen": call_counts, "calls_with_literal_english": literal_counts, "unresolved_call_count": len(unresolved), "unresolved_calls": unresolved, "rejected_tuple_count": len(rejected_tuples), "rejected_tuple_candidates": rejected_tuples, "formal_candidate_files": formal_files, "general_stock_rows": general_stock_rows}


def iter_json_files(project: Path) -> Iterator[Path]:
    assets = project / "Assets"
    for p in sorted(assets.rglob("*.json")):
        if not any(part in SKIP_DIRS for part in p.parts): yield p


def flatten_text(value: Any) -> list[str]:
    if isinstance(value, str): return [value]
    if isinstance(value, list): return [s for x in value for s in flatten_text(x)]
    return []


def json_sources(project: Path, entries: dict[str, dict[str, Any]]) -> dict[str, Any]:
    files = list(iter_json_files(project)); strings_seen = 0; fields_seen: dict[str, int] = {}
    for path in files:
        rel = path.relative_to(project).as_posix()
        is_general_store_catalog = rel.endswith("/Resources/Town/GeneralStore/catalog.json")
        is_weedy_book = rel.endswith("/Resources/Town/WeedyBook/pages.json")
        is_monster_shop = rel.endswith("/Resources/Town/Retail/monster_shop.json")
        is_egg_catalog = rel.endswith("/Resources/Town/Retail/egg_catalog.json")
        # Output catalogs are not independent source evidence. The book's retail
        # schema predates descriptionEn and explicitly pairs descriptionPtBr.
        if "/Resources/Localization/" in rel:
            continue
        try: data = json.loads(read_source_text(path))
        except (UnicodeError, json.JSONDecodeError): continue

        def walk(node: Any, json_path: str = "$", parent: dict[str, Any] | None = None) -> None:
            nonlocal strings_seen
            if isinstance(node, dict):
                norm = {str(k).lower().replace("_", ""): k for k in node}
                for key, value in node.items():
                    low = str(key).lower().replace("_", "")
                    childpath = f"{json_path}.{key}"
                    is_general_store_alias = is_general_store_catalog and low == "name"
                    is_visible_name = low == "name" and (
                        (is_weedy_book and json_path.startswith("$.pages["))
                        or (is_monster_shop and json_path.startswith("$.eggs["))
                        or (is_egg_catalog and json_path.startswith("$.species["))
                    )
                    if (low in ENGLISH_KEYS
                            or (low == "description" and "descriptionptbr" in norm)
                            or is_general_store_alias or is_visible_name):
                        values = flatten_text(value)
                        pt_key = (norm.get("nameptbr") if is_weedy_book and low == "name"
                                  else next((norm[k] for k in PT_KEYS if k in norm), None))
                        pt_values = flatten_text(node.get(pt_key)) if pt_key is not None else []
                        fields_seen[low] = fields_seen.get(low, 0) + len(values)
                        for idx, text in enumerate(values):
                            strings_seen += 1
                            pt = pt_values[idx] if idx < len(pt_values) else (pt_values[0] if len(pt_values) == 1 else None)
                            context = {"file": rel, "json_path": childpath, "field": str(key), "array_index": idx if isinstance(value, list) else None}
                            if is_general_store_alias:
                                context["extraction"] = "general_store_catalog_alias"
                            elif is_visible_name:
                                context["extraction"] = "runtime_display_name"
                            add_entry(entries, text, context, pt)
                    elif low == "lines" and isinstance(value, list):
                        # Lines is considered user-facing only when paired with a language hint
                        # or its resource path names the relevant dialogue payload.
                        has_language = any(k in norm for k in ("en", "english", "pt", "ptbr", "portuguese"))
                        path_hint = any(h in rel.lower() for h in ("dialogue", "inventory_text", "restaurant_meals", "monster_shop", "gift", "story"))
                        if has_language or path_hint:
                            vals = flatten_text(value); fields_seen[low] = fields_seen.get(low, 0) + len(vals)
                            pt_key = next((norm[k] for k in PT_KEYS if k in norm), None)
                            pt_values = flatten_text(node.get(pt_key)) if pt_key is not None else []
                            for idx, text in enumerate(vals):
                                strings_seen += 1
                                add_entry(entries, text, {"file": rel, "json_path": childpath, "field": str(key), "array_index": idx}, pt_values[idx] if idx < len(pt_values) else None)
                    walk(value, childpath, node if isinstance(value, (dict, list)) else None)
            elif isinstance(node, list):
                for idx, value in enumerate(node): walk(value, f"{json_path}[{idx}]")
        walk(data)
    return {"files_scanned": len(files), "english_fields_seen": fields_seen, "english_strings_seen": strings_seen}


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--project", type=Path, default=Path(__file__).resolve().parents[1], help="Unity project root")
    parser.add_argument("--output", type=Path, default=None, help="Output JSON path (defaults to Validation/SpanishLocalization/sources.json)")
    args = parser.parse_args()
    project = args.project.resolve()
    output = (args.output or project / "Validation" / "SpanishLocalization" / "sources.json").resolve()
    entries: dict[str, dict[str, Any]] = {}
    csharp = cs_sources(project, entries)
    json_report = json_sources(project, entries)
    for item in entries.values():
        item["sources"].sort(key=lambda x: (x.get("file", ""), x.get("line", x.get("json_path", ""))))
    sorted_entries = sorted(entries.values(), key=lambda x: x["english"].casefold())
    output.parent.mkdir(parents=True, exist_ok=True)
    result = {
        "schema_version": 1,
        "locale_target": "es",
        "purpose": "English source strings for human-reviewed Spanish localization; no translations are generated here.",
        "summary": {"unique_english_strings": len(sorted_entries), "english_word_count": sum(len(re.findall(r"\b[\w’'-]+\b", x["english"])) for x in sorted_entries), "with_portuguese_pair": sum(bool(x.get("pt_br")) for x in sorted_entries), "with_interpolation": sum(bool(x.get("format_args")) for x in sorted_entries), "formal_review_candidates": sum(bool(any(s.get("formal_candidate") for s in x["sources"])) for x in sorted_entries)},
        "scan": {"csharp": csharp, "json": json_report, "excluded_directories": sorted(SKIP_DIRS), "limits": ["C# extraction intentionally targets explicit T(...) and StoryTalk(...) calls; unwrapped dialogue and dynamically assembled strings are not guaranteed to be found.", "Only JSON fields en/english/descriptionEn and selected lines arrays are candidates; other schema-specific language fields may need an explicit rule.", "Formal candidates are file-level hints for Ghosh, Dr. Hal, Jorda and Beldo; each speaker must be confirmed in context."]},
        "entries": sorted_entries,
    }
    output.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({"output": str(output), "summary": result["summary"], "csharp": csharp, "json": json_report}, ensure_ascii=False, indent=2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
