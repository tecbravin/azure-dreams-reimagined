"""Export one extra disc-rendered sequence as a Classic music cue, with the same loop cut and loudness as
export_classic.py, reading the rendered .ogg kept in extracted_assets/music_rendered (the .wav renders are
not kept). Example (from the workspace root, Projetos Pessoais/Azure):

    python "Azure Dreams Reimagined/Tools/adsnd/export_extra_cue.py" town_1511 MemoriesOfHerosFather

town_1511 = "Memories of Hero's Father" (OST 2), matched by export_classic.VARIANTS.
"""
import json
import subprocess
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import export_classic as ec  # noqa: E402

RENDERS = Path("extracted_assets/music_rendered")


def main():
    sequence, cue = sys.argv[1], sys.argv[2]
    songs = {Path(s["file"]).stem: s for s in json.loads((RENDERS / "songs.json").read_text())}
    info = songs[sequence]
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(RENDERS / f"{sequence}.ogg"), "-f", "f32le", "-ar",
                          str(ec.RATE), "-ac", "2", "-"], capture_output=True, check=True).stdout
    audio = np.frombuffer(raw, dtype=np.float32).reshape(-1, 2)
    original = ec.read_wav
    ec.read_wav = lambda _path: audio
    try:
        print(ec.export(RENDERS, info, ec.MEDIA_MUSIC / f"{cue}.ogg"))
    finally:
        ec.read_wav = original


if __name__ == "__main__":
    main()
