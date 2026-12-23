"""Bakes the tower's echo for the dry retail effects (Redesigned only; not from the disc).

The web player has no reverb, so each effect gets a separate stereo file with only the echo, played together with the
untouched original (TowerGameController.SpatialSound.cs). Trap817/818 already carry the SPU reverb and are skipped.
Run from the project root: python Tools/build_tower_room_tails.py
"""
import subprocess, uuid
from pathlib import Path
import numpy as np

FF = Path('../Tools/ffmpeg-portable/ffmpeg-9.0.2-essentials_build/bin/ffmpeg.exe')
SRC = Path('Assets/AzureDreams/Resources/Sfx/Retail')
OUT = Path('Assets/AzureDreams/Resources/Reimagined/Sfx/TowerRoom')
SR = 44100
NAMES = ('601 602 605 606 608 60F 612 700 705 804 805 806 807 80E 80B 808 816 50A 50C 511 512 '
         'Trap50D Trap601 Trap608 Trap611 Trap612 Trap613 Trap614 Trap615 Trap701 Trap705 Trap70A Trap520').split()
WET_DB = -13.0   # echo energy relative to the dry sound
RT60 = 1.0       # stone room, short enough for quick combat


def impulse():
    n = int(SR * 1.15)
    t = np.arange(n) / SR
    rng = np.random.default_rng(1997)
    noise = rng.standard_normal((n, 2))
    f = np.fft.rfftfreq(n, 1 / SR)
    # Stone keeps the middle; no rumble (it would blur the impacts) and no hiss.
    shape = 1 / np.sqrt(1 + (260 / np.maximum(f, 1)) ** 4) / np.sqrt(1 + (f / 3600) ** 4)
    noise = np.fft.irfft(np.fft.rfft(noise, axis=0) * shape[:, None], n, axis=0)
    ir = noise * (10 ** (-3 * t / RT60))[:, None] * np.clip((t - .016) / .012, 0, 1)[:, None]
    for ms, left, right in ((19, .9, .35), (27, .3, .85), (38, .6, .3), (49, .25, .55)):  # first walls
        i = int(SR * ms / 1000)
        ir[i] += np.array([left, right]) * np.abs(noise).max() * 1.4
    return ir


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    ir = impulse()
    template = next(SRC.glob('601.*.meta')).read_text(encoding='utf8')
    done = 0
    for name in NAMES:
        source = next((p for p in SRC.glob(name + '.*') if p.suffix != '.meta'), None)
        if not source:
            print('missing', name)
            continue
        raw = subprocess.run([FF, '-v', 'error', '-i', source, '-ac', '1', '-ar', str(SR), '-f', 'f32le', '-'], capture_output=True, check=True).stdout
        dry = np.frombuffer(raw, np.float32).astype(float)
        n = len(dry) + len(ir)
        spectrum = np.fft.rfft(dry, n)[:, None] * np.fft.rfft(ir, n, axis=0)
        wet = np.fft.irfft(spectrum, n, axis=0)
        # Per ear: the original plays at the same level in both.
        wet *= np.sqrt((dry ** 2).sum() * 10 ** (WET_DB / 10) / ((wet ** 2).sum() / 2))
        loud = np.nonzero(np.abs(wet).max(1) > 10 ** (-62 / 20))[0]
        wet = wet[:loud[-1] + 1]
        fade = min(len(wet), int(SR * .05))
        wet[-fade:] *= np.linspace(1, 0, fade)[:, None]
        assert np.abs(wet).max() < 1
        target = OUT / (name + '.ogg')
        subprocess.run([FF, '-v', 'error', '-y', '-f', 'f32le', '-ar', str(SR), '-ac', '2', '-i', '-', '-map_metadata', '-1',
                        '-c:a', 'libvorbis', '-q:a', '4', '-serial_offset', '1', target], input=wet.astype(np.float32).tobytes(), check=True)
        meta = Path(str(target) + '.meta')
        if not meta.exists():
            guid = uuid.uuid4().hex
            meta.write_text('\n'.join('guid: ' + guid if l.startswith('guid:') else l for l in template.splitlines()) + '\n', encoding='utf8', newline='\n')
        done += 1
    print(done, 'echoes,', sum(p.stat().st_size for p in OUT.glob('*.ogg')) // 1024, 'KB')


if __name__ == '__main__':
    main()
