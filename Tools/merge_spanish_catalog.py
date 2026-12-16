"""Merge locally authored Spanish translations; no network or translation API.

The reviewed batches live in Validation/SpanishLocalization. The initial merged
catalog preserves their template corrections and speaker-specific formal variants.
"""
import argparse
import json
import re
from pathlib import Path


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--project", type=Path, default=Path(__file__).resolve().parents[1])
    args = parser.parse_args()
    root = args.project
    work = root / "Validation/SpanishLocalization"
    base = json.loads((work / "merged.json").read_text(encoding="utf-8"))
    entries = {entry["en"]: entry for entry in base["entries"]}
    for name in ("book-es.json", "schema-extras-es.json", "general-store-es.json", "lexer-fix-es.json", "helpers-1-es.json", "helpers-2-es.json", "helpers-3-es.json"):
        path = work / name
        if path.exists():
            for entry in json.loads(path.read_text(encoding="utf-8"))["entries"]:
                if entry.get("formal") is True:
                    entry["formal"] = entry["es"]
                elif entry.get("formal") is False:
                    entry.pop("formal")
                entries[entry["en"]] = entry
    issues = []
    # Two source spellings can already resolve to the same Spanish sentence
    # before the speaker-specific pass. Keep that reverse lookup unambiguous.
    formal_by_spanish = {}
    for entry in entries.values():
        if entry.get("formal"):
            entry["formal"] = formal_by_spanish.setdefault(entry["es"], entry["formal"])
    slots = re.compile(r"\{(?:\d+|name)(?:[^{}]*)\}")
    tags = re.compile(r"</?[^>]+>")
    for source, entry in entries.items():
        for field in ("es", "formal"):
            if field not in entry:
                continue
            translated = entry[field]
            if not translated or sorted(slots.findall(source)) != sorted(slots.findall(translated)):
                issues.append({"en": source, "field": field, "issue": "empty or placeholders differ"})
            if tags.findall(source) != tags.findall(translated):
                issues.append({"en": source, "field": field, "issue": "tags differ"})
    output = root / "Assets/AzureDreams/Resources/Localization/Spanish.json"
    final = {"provenance": base["provenance"], "entries": sorted(entries.values(), key=lambda entry: entry["en"])}
    report = {"entries": len(entries), "formal": sum(bool(e.get("formal")) for e in entries.values()), "issues": issues}
    (work / "final-qa.json").write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    if issues:
        raise SystemExit(json.dumps(report, ensure_ascii=False))
    output.write_text(json.dumps(final, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(report, ensure_ascii=False))


if __name__ == "__main__":
    main()
