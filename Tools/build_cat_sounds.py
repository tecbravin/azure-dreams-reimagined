"""Cuts the town cat's voice and the birds' wings from real CC0 recordings (../_Redesigned assets/SFX/critters, see
LICENCAS.txt there). A remake addition, not from the disc. Writes Resources/Sfx/Critters (both styles).
Run from the project root: python Tools/build_cat_sounds.py
"""
import subprocess
from pathlib import Path
import numpy as np
from build_ambience import FF, meta

RATE = 44100
SOURCE = Path('../_Redesigned assets/SFX/critters')
OUT = Path('Assets/AzureDreams/Resources/Sfx/Critters')
# name: (recording, start s, end s, low cut Hz, fade out s)
CUTS = {
    'Meow1': ('584895', .40, 1.10, 150, .06), 'Meow2': ('584895', 4.08, 4.80, 150, .06), 'Meow3': ('584895', 7.85, 8.60, 150, .06),
    'Growl': ('682076', .28, 1.12, 120, .12), 'Pounce': ('668825', .10, .72, 380, .08), 'Wings': ('528250', .03, 1.70, 120, .70),
}


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    clip = next(Path('Assets/AzureDreams/Resources/Sfx/Retail').glob('601.*.meta')).read_text(encoding='utf8')
    for name, (source, start, end, low, fade) in CUTS.items():
        raw = subprocess.run([FF, '-v', 'error', '-i', next(SOURCE.glob(source + '-*')), '-ac', '1', '-ar', str(RATE),
                              '-af', f'highpass=f={low}:poles=2,highpass=f={low}:poles=2', '-f', 'f32le', '-'], capture_output=True, check=True).stdout
        x = np.frombuffer(raw, np.float32)[int(start * RATE):int(end * RATE)].copy()
        x[:RATE // 100] *= np.linspace(0, 1, RATE // 100, dtype=np.float32)
        n = int(fade * RATE)
        x[-n:] *= (np.cos(np.linspace(0, np.pi / 2, n)) ** 2).astype(np.float32)
        x *= .6 / np.abs(x).max()
        path = OUT / (name + '.ogg')
        subprocess.run([FF, '-v', 'error', '-y', '-f', 'f32le', '-ar', str(RATE), '-ac', '1', '-i', '-', '-map_metadata', '-1', '-c:a', 'libvorbis',
                        '-q:a', '5', '-serial_offset', '1', path], input=x.astype(np.float32).tobytes(), check=True)
        meta(path, clip)
        print(f'{name:7} {len(x) / RATE:.2f}s rms {np.sqrt((x ** 2).mean()):.3f} {path.stat().st_size} B')


if __name__ == '__main__':
    main()
