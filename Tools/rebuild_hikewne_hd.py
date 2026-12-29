"""Cleans the #00E5FF cyan background from the 3 repainted HiKewne 5x5 HD sheets (idle, walk, actions),
backs up the previous raw sheets, saves them into ArtExperiments/HikewneHD/FullSheet-v1/raw/,
runs install_hikewne_hd.py, and packs with pack_monster_atlases.py Hikewne --install.
"""
from collections import deque
from pathlib import Path
import shutil
import subprocess
import sys
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
RAW_DIR = ROOT / "ArtExperiments/HikewneHD/FullSheet-v1/raw"
BACKUP_DIR = ROOT / "ArtExperiments/HikewneHD/RepaintV2/Before"
BRAIN = Path(r"C:/Users/tecbr/.gemini/antigravity/brain/9b27b620-bf66-4165-9a0f-d95d60d28da6")

SOURCES = {
    "idle": BRAIN / "hikewne_5x5_hd_sheet_v3_1798418479235.jpg",
    "walk": BRAIN / "hikewne_5x5_walk_hd_sheet_v3_1798418714918.jpg",
    "actions": BRAIN / "hikewne_actions_5x5_hd_sheet_v3_1798418767100.jpg",
}


def remove_cyan_bg(src: Path, dst: Path) -> None:
    arr = np.asarray(Image.open(src).convert("RGBA"), dtype=np.float32)
    h, w, _ = arr.shape
    r, g, b = arr[..., 0], arr[..., 1], arr[..., 2]

    # Sample exact background colour from the four corners.
    corners = np.vstack([arr[0, 0, :3], arr[0, w - 1, :3], arr[h - 1, 0, :3], arr[h - 1, w - 1, :3]])
    bg = np.median(corners, axis=0)
    dist = np.sqrt((r - bg[0]) ** 2 + (g - bg[1]) ** 2 + (b - bg[2]) ** 2)
    cyan_dom = (g > r + 45) & (b > r + 45)
    is_bg_cand = (dist < 105.0) & cyan_dom

    # Flood-fill from all border pixels so enclosed bright highlights stay opaque.
    visited = np.zeros((h, w), dtype=bool)
    q = deque()
    for x in range(w):
        if is_bg_cand[0, x] and not visited[0, x]:
            visited[0, x] = True; q.append((0, x))
        if is_bg_cand[h - 1, x] and not visited[h - 1, x]:
            visited[h - 1, x] = True; q.append((h - 1, x))
    for y in range(h):
        if is_bg_cand[y, 0] and not visited[y, 0]:
            visited[y, 0] = True; q.append((y, 0))
        if is_bg_cand[y, w - 1] and not visited[y, w - 1]:
            visited[y, w - 1] = True; q.append((y, w - 1))

    while q:
        cy, cx = q.popleft()
        for ny, nx in ((cy - 1, cx), (cy + 1, cx), (cy, cx - 1), (cy, cx + 1)):
            if 0 <= ny < h and 0 <= nx < w and not visited[ny, nx] and is_bg_cand[ny, nx]:
                visited[ny, nx] = True
                q.append((ny, nx))

    alpha = np.where(visited, 0.0, 255.0)

    # Soften and despill pixels adjacent to background.
    near_bg = np.zeros((h, w), dtype=bool)
    near_bg[1:, :] |= visited[:-1, :]
    near_bg[:-1, :] |= visited[1:, :]
    near_bg[:, 1:] |= visited[:, :-1]
    near_bg[:, :-1] |= visited[:, 1:]
    edge = near_bg & (~visited)

    edge_cyan = edge & (g > r + 15) & (b > r + 15)
    soft_a = np.clip((dist - 35.0) / 85.0, 0.0, 1.0) * 255.0
    alpha = np.where(edge_cyan, np.minimum(alpha, soft_a), alpha)

    # Clamp cyan spill on edge pixels.
    max_g = np.where(edge_cyan, np.minimum(g, r + 28.0), g)
    max_b = np.where(edge_cyan, np.minimum(b, r + 40.0), b)
    out = np.stack([r, max_g, max_b, alpha], axis=-1)
    # Zero RGB on fully transparent pixels to avoid compression halos.
    out[alpha < 1.0, :3] = 0.0
    Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGBA").save(dst, optimize=True)
    print(f"Cleaned {dst.name}: {w}x{h}, opaque={((alpha > 128).mean() * 100):.1f}%")


def main() -> None:
    BACKUP_DIR.mkdir(parents=True, exist_ok=True)
    for name in ("idle", "walk", "actions"):
        old = RAW_DIR / f"{name}.png"
        if old.exists() and not (BACKUP_DIR / f"{name}.png").exists():
            shutil.copy2(old, BACKUP_DIR / f"{name}.png")
    old_json = ROOT / "Assets/AzureDreams/Resources/Reimagined/Monsters/HD/Hikewne.json"
    if old_json.exists() and not (BACKUP_DIR / "Hikewne.json").exists():
        shutil.copy2(old_json, BACKUP_DIR / "Hikewne.json")

    for name, src in SOURCES.items():
        if not src.exists():
            raise FileNotFoundError(src)
        remove_cyan_bg(src, RAW_DIR / f"{name}.png")

    print("Running Tools/install_hikewne_hd.py ...")
    subprocess.check_call([sys.executable, str(ROOT / "Tools/install_hikewne_hd.py")], cwd=str(ROOT))
    print("Running Tools/pack_monster_atlases.py Hikewne --install ...")
    subprocess.check_call([sys.executable, str(ROOT / "Tools/pack_monster_atlases.py"), "Hikewne", "--install"], cwd=str(ROOT))


if __name__ == "__main__":
    main()
