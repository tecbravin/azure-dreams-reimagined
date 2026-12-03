"""Validate every generated RemainingResidentsHD bank and its Editor evidence."""
from __future__ import annotations

import hashlib
import json
import math
import sys
import zipfile
from pathlib import Path

import numpy as np
from PIL import Image

PROJECT = Path(__file__).resolve().parents[1]
BANKS_FILE = PROJECT / "ArtExperiments/RemainingResidentsHD/banks.json"
NATIVE = PROJECT / "Assets/AzureDreams/Resources/Town/Residents/Retail"
REDESIGNED = PROJECT / "Assets/AzureDreams/Resources/Reimagined/Town/Residents/Retail"
EVIDENCE = PROJECT / "Validation/RemainingResidentsHD"


def require(condition: bool, message: str) -> None:
    if not condition:
        raise AssertionError(message)


def read_json(path: Path):
    require(path.is_file(), f"Missing required file: {path.relative_to(PROJECT)}")
    return json.loads(path.read_text(encoding="utf-8"))


def main() -> int:
    banks = read_json(BANKS_FILE)
    require(isinstance(banks, list) and banks, "banks.json must be a non-empty list")
    require(len(banks) == len(set(banks)), "banks.json contains duplicate IDs")
    results = []
    for bank in banks:
        native_json_path = NATIVE / f"{bank}.json"
        native_png_path = NATIVE / f"{bank}.png"
        hd_json_path = REDESIGNED / f"{bank}.json"
        hd_png_path = REDESIGNED / f"{bank}.png"
        native = read_json(native_json_path)
        hd = read_json(hd_json_path)
        count = int(native["frameCount"])
        require(count > 0, f"{bank}: invalid native frameCount")
        clips = native["clips"]
        require(clips and all("directions" in c for c in clips), f"{bank}: no native clips/directions")
        directions = len(clips[0]["directions"])
        require(all(len(c["directions"]) == directions for c in clips), f"{bank}: direction count changed")
        require(hd["clips"] == clips and hd["source"] == native["source"], f"{bank}: native source/clips changed")
        require(hd["cellSize"] == 432 and hd["pixelsPerUnitScale"] == 6, f"{bank}: HD cell/scale mismatch")
        require(hd["groundingPixels"] == native["groundingPixels"] * 6, f"{bank}: ground anchor changed")

        artifact = PROJECT / f"ArtExperiments/Resident_{bank}HD/FullSheet-v1"
        hashes = read_json(artifact / "source-hashes.json")
        require(hashes, f"{bank}: empty source hash manifest")
        for source, expected in hashes.items():
            path = Path(source)
            if not path.is_absolute():
                path = PROJECT / path
            require(path.is_file(), f"{bank}: missing hashed source {source}")
            digest = hashlib.sha256(path.read_bytes()).hexdigest()
            require(digest == expected, f"{bank}: source hash changed for {source}")

        atlas_path = hd_png_path
        require(atlas_path.is_file(), f"{bank}: missing required HD atlas")
        with Image.open(atlas_path) as atlas:
            require(atlas.size == (3456, math.ceil(count / 8) * 432), f"{bank}: atlas dimensions {atlas.size}")
            atlas_rgba = np.asarray(atlas.convert("RGBA"))
        frame_dir = artifact / "frames"
        for frame in range(count):
            frame_path = frame_dir / f"Resident_{bank}_pose{frame:03d}.png"
            if not frame_path.exists():
                frame_path = frame_dir / f"{bank}_pose{frame:03d}.png"
            require(frame_path.is_file(), f"{bank}: missing frame {frame:03d}")
            with Image.open(frame_path) as image:
                pixels = np.asarray(image.convert("RGBA"))
            require(pixels.shape == (432, 432, 4), f"{bank}: bad frame dimensions at {frame}")
            alpha = pixels[:, :, 3] >= 128
            ys, xs = np.where(alpha)
            require(len(xs) > 0, f"{bank}: empty frame {frame}")
            require(xs.min() > 0 and ys.min() > 0 and xs.max() < 431 and ys.max() < 431,
                    f"{bank}: frame {frame} touches a cell edge")
            x, y = (frame % 8) * 432, (frame // 8) * 432
            require(np.array_equal(pixels, atlas_rgba[y:y + 432, x:x + 432]),
                    f"{bank}: atlas/frame mismatch at {frame}")

        runtime = read_json(EVIDENCE / bank / "runtime-result.json")
        imported = read_json(EVIDENCE / bank / "import-result.json")
        gpu = read_json(EVIDENCE / bank / "gpu-result.json")
        spawn = read_json(EVIDENCE / bank / "spawn-result.json")
        require(imported["width"] == 3456 and imported["height"] == math.ceil(count / 8) * 432,
                f"{bank}: import dimensions mismatch")
        require(imported["format"] == "RGBA32" and imported["mipmaps"] > 1 and not imported["readable"],
                f"{bank}: importer settings mismatch")
        expected_weighted = sum(len(seq["frames"]) for clip in clips for seq in clip["directions"])
        require(runtime["weightedChecks"] == expected_weighted, f"{bank}: incomplete native weighted-frame checks")
        require(runtime["modeChecks"] == 4, f"{bank}: expected four style-mode swaps")
        require(runtime["nativeClipsPreserved"], f"{bank}: native clips not preserved")
        require(runtime["legacyBankGuards"] == (1 if bank in {"nikotiti", "pool_niko"} else 0),
                f"{bank}: unexpected legacy guard count")
        require(gpu["maxBoundsError"] <= 2, f"{bank}: GPU bounds error >2px")
        require(spawn["hdOnActualBankRoute"] and spawn["legacyBodyRemoved"] and spawn["idempotent"],
                f"{bank}: actual spawn route validation failed")
        results.append({"bank": bank, "poses": count, "directions": directions,
                        "clips": len(clips), "weightedChecks": expected_weighted,
                        "gpuMaxBoundsError": gpu["maxBoundsError"], "passed": True})

    # The two legacy-bank assertions are required once across the suite.
    guards = {r["bank"] for r in results if r["bank"] in {"nikotiti", "pool_niko"}}
    require(guards == {"nikotiti", "pool_niko"}, "Both legacy guard banks must be present and validated")
    summary = {"bankCount": len(results), "banks": results, "legacyBankGuards": sorted(guards), "passed": True}
    EVIDENCE.mkdir(parents=True, exist_ok=True)
    (EVIDENCE / "validation-result.json").write_text(json.dumps(summary, indent=2), encoding="utf-8")
    print(f"Remaining resident HD validation passed: {len(results)} banks")
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except Exception as exc:
        print(f"Remaining resident HD validation failed: {exc}", file=sys.stderr)
        raise
