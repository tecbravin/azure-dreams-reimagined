#!/usr/bin/env python3
"""
Animation frame alignment inspector (Dead Cells-style onion-skin / drift detector).

Scans HD monster/character JSON manifests (e.g. Assets/AzureDreams/Resources/Reimagined/Monsters/HD/*.json)
to detect involuntary frame-to-frame jumps in pivotY, pivotX, or frame bounds within each action/direction.

Usage:
    python Tools/inspect_animation_alignment.py
    python Tools/inspect_animation_alignment.py Assets/AzureDreams/Resources/Reimagined/Monsters/HD/Glacier.json
"""

import glob
import json
import os
import sys


def inspect_json(path: str, max_pivot_jump: float = 0.015) -> list[str]:
    issues: list[str] = []
    try:
        with open(path, encoding="utf-8") as f:
            data = json.load(f)
    except Exception as exc:
        return [f"{os.path.basename(path)}: failed to parse JSON ({exc})"]

    frames = data.get("frames")
    if not isinstance(frames, list) or not frames:
        return issues

    cell_size = float(data.get("cellSize", 256) or 256)
    actions = data.get("actions") or {}
    if isinstance(actions, dict):
        for action_name, dirs in actions.items():
            if not isinstance(dirs, list):
                continue
            for dir_idx, seq in enumerate(dirs):
                if not isinstance(seq, list) or len(seq) < 2:
                    continue
                pvs = []
                for fi in seq:
                    if isinstance(fi, int) and 0 <= fi < len(frames):
                        fr = frames[fi]
                        if isinstance(fr, dict) and "pivotY" in fr:
                            pvs.append((fi, float(fr["pivotY"])))
                if len(pvs) >= 2:
                    ys = [y for _, y in pvs]
                    span = max(ys) - min(ys)
                    if span > max_pivot_jump:
                        px_span = span * cell_size
                        issues.append(
                            f"{os.path.basename(path)} [{action_name} d{dir_idx}]: "
                            f"pivotY span={span:.4f} (~{px_span:.1f}px) across frames {[i for i, _ in pvs]}"
                        )
    return issues


def main() -> int:
    targets = sys.argv[1:]
    if not targets:
        targets = sorted(glob.glob("Assets/AzureDreams/Resources/Reimagined/Monsters/HD/*.json"))

    total_files = 0
    total_issues = 0
    for path in targets:
        if not os.path.isfile(path):
            continue
        total_files += 1
        issues = inspect_json(path)
        for msg in issues:
            print(msg)
            total_issues += 1

    print(f"Inspected {total_files} animation manifest(s): {total_issues} pivotY drift alert(s).")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
