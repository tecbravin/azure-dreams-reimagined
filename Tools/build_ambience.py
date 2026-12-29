"""Synthesised ambience for the Redesigned style (not from the disc, which has none).

Loops are raw PCM (.bytes: int32 rate, int16 mono samples) because the web player's AAC leaves a gap at the seam; every
layer is periodic in the loop length, so the end joins the start exactly. Bird calls are short .ogg one-shots.
Writes Resources/Reimagined/Sfx/Ambience. Run from the project root: python Tools/build_ambience.py [names]
"""
import struct, subprocess, sys, uuid
from pathlib import Path
import numpy as np

FF = Path('../Tools/ffmpeg-portable/ffmpeg-9.0.2-essentials_build/bin/ffmpeg.exe')
OUT = Path('Assets/AzureDreams/Resources/Reimagined/Sfx/Ambience')
RATE = 22050
rng = np.random.default_rng(1998)


def band(n, low, high, slope=2):
    """Periodic noise between two frequencies, unit RMS."""
    f = np.fft.rfftfreq(n, 1 / RATE)
    gain = 1 / np.sqrt(1 + (low / np.maximum(f, 1e-3)) ** (2 * slope)) / np.sqrt(1 + (f / high) ** (2 * slope))
    x = np.fft.irfft(gain * np.exp(2j * np.pi * rng.random(len(f))), n)
    return x / np.sqrt((x ** 2).mean())


def swell(n, cycles, low=0.0):
    """Slow periodic level between low and 1: a few whole cycles per loop."""
    t = np.arange(n) / n * 2 * np.pi
    x = sum(np.sin(t * c + rng.random() * 6.28) / (i + 1) for i, c in enumerate(cycles))
    x = (x - x.min()) / (x.max() - x.min())
    return low + (1 - low) * x


def add(x, at, y):
    np.add.at(x, (at + np.arange(len(y))) % len(x), y)  # wraps: events may cross the seam


def fire():
    n = RATE * 7
    x = band(n, 60, 260) * swell(n, (5, 11, 23), .45) * .5 + band(n, 900, 4200, 1) * swell(n, (7, 17, 31), .3) * .10
    for _ in range(105):  # crackles
        size = int(RATE * rng.uniform(.002, .018))
        burst = np.diff(rng.standard_normal(size + 1)) * np.exp(-np.linspace(0, 6, size))
        add(x, rng.integers(n), burst * rng.pareto(2.6) * .5)
    for _ in range(6):  # a log settling
        size = int(RATE * .09)
        add(x, rng.integers(n), np.sin(np.arange(size) / RATE * 2 * np.pi * rng.uniform(90, 170)) * np.exp(-np.linspace(0, 7, size)) * 1.6)
    return x


def wander(n, seed, slowest, fastest):
    """Irregular periodic curve from 0 to 1, made of whole cycles per loop."""
    r = np.random.default_rng(seed)
    t = np.arange(n) / n * 2 * np.pi
    x = sum(np.sin(t * c + r.random() * 6.28) * r.uniform(.5, 1) / c ** .6 for c in range(slowest, fastest + 1))
    return (x - x.min()) / (x.max() - x.min())


def moving_wind(seconds, seed, low, dull, bright, whistles=(), leaves=0.0):
    """Air noise whose tone follows its strength: a stronger gust is louder and also brighter, with fast turbulence on top.
    whistles: (lowest Hz, highest Hz, width in octaves, level), a hollow note that rises with the gust."""
    hop, size = 512, 2048
    frames = seconds * RATE // hop
    n = frames * hop
    r = np.random.default_rng(seed)
    noise = r.standard_normal(n)
    gust = wander(frames, seed + 1, 1, 5)
    turbulence = wander(frames, seed + 2, seconds, seconds * 5)  # one to five changes per second
    force = np.clip(.8 * gust + .35 * (turbulence - .5) * (.4 + gust), 0, 1)
    f = np.maximum(np.fft.rfftfreq(size, 1 / RATE), 1)
    window = np.hanning(size + 1)[:-1] ** .5
    x = np.zeros(n)
    for i in range(frames):
        at = (np.arange(size) + i * hop) % n  # wraps: the end joins the start
        cutoff = dull * (bright / dull) ** force[i]
        shape = f ** -.5 / (1 + (low / f) ** 4) / (1 + (f / cutoff) ** 2.6)
        for bottom, top, width, level in whistles:
            note = bottom * (top / bottom) ** force[i]
            shape = shape + level * force[i] ** 1.5 * note ** -.5 * np.exp(-(np.log2(f / note) / width) ** 2)
        if leaves:
            shape = shape + leaves * force[i] ** 2 * (.4 + turbulence[i]) * f ** -.5 / (1 + (2200 / f) ** 4) / (1 + (f / 5500) ** 4)
        x[at] += np.fft.irfft(np.fft.rfft(noise[at] * window) * shape, size) * window * (.3 + .7 * force[i])
    return x


def tower_wind():
    return moving_wind(16, 40, 110, 260, 1100, ((300, 620, .10, 2.2), (520, 1050, .07, 1.0)))


def drops(x, count, low, high, level):
    for _ in range(count):  # bubbles: a short tone rising in pitch
        size = int(RATE * rng.uniform(.012, .055))
        t = np.arange(size) / RATE
        f0 = np.exp(rng.uniform(np.log(low), np.log(high)))
        phase = 2 * np.pi * (f0 * t + f0 * rng.uniform(2, 7) * t * t)
        add(x, rng.integers(len(x)), np.sin(phase) * np.sin(np.linspace(0, np.pi, size)) ** .5 * np.exp(-np.linspace(0, 4, size)) * rng.random() ** 2 * level)


def river():
    n = RATE * 9
    x = band(n, 250, 1500, 1) * swell(n, (3, 8, 13), .7) * .8 + band(n, 1500, 5000, 1) * swell(n, (5, 9, 21), .6) * .22
    drops(x, 420, 380, 1500, 2.2)
    return x


def fountain():
    n = RATE * 7
    x = band(n, 700, 7000, 1) * swell(n, (6, 13, 29), .75) * .8 + band(n, 200, 600) * .3
    drops(x, 520, 900, 3200, 1.7)
    return x


def breeze():
    return moving_wind(16, 71, 150, 350, 1700, leaves=.5)


def lava():
    n = RATE * 8
    # Slow subterranean magma rumble + viscous low-pitched bubbles + faint heat hiss.
    x = band(n, 45, 190, 2) * swell(n, (2, 5, 11), .55) * .72 + band(n, 700, 2600, 1) * swell(n, (3, 7, 13), .35) * .09
    drops(x, 120, 95, 290, 1.9)
    return x


def crystal():
    n = RATE * 9
    # Hollow cavern air + faint resonant crystalline shimmers.
    x = band(n, 130, 520, 2) * swell(n, (2, 5, 9), .5) * .45
    for _ in range(28):
        size = int(RATE * rng.uniform(.35, 1.05))
        t = np.arange(size) / RATE
        f0 = np.exp(rng.uniform(np.log(1200), np.log(3400)))
        env = np.sin(np.linspace(0, np.pi, size)) ** 1.4 * np.exp(-np.linspace(0, 3.2, size))
        tone = (np.sin(2 * np.pi * f0 * t) + .25 * np.sin(2 * np.pi * f0 * 1.498 * t)) * env * rng.uniform(.06, .18)
        add(x, rng.integers(n), tone)
    return x


def forest():
    # Lush foliage rustle + faint distant forest crickets.
    x = moving_wind(10, 113, 180, 420, 1900, leaves=.85)
    n = len(x)
    for _ in range(24):
        size = int(RATE * rng.uniform(.18, .42))
        t = np.arange(size) / RATE
        f0 = rng.uniform(3600, 4900)
        pulse = 0.5 + 0.5 * np.sin(2 * np.pi * rng.uniform(22, 34) * t)
        env = np.sin(np.linspace(0, np.pi, size)) ** 1.2 * pulse
        add(x, rng.integers(n), np.sin(2 * np.pi * f0 * t) * env * rng.uniform(.015, .045))
    return x


def bar():
    n = RATE * 8
    # Warm muffled tavern murmur (no intelligible voices) + sparse soft glass clinks.
    x = band(n, 150, 620, 2) * swell(n, (3, 7, 13), .55) * .55 + band(n, 620, 1400, 2) * swell(n, (5, 11, 17), .4) * .18
    for _ in range(10):
        size = int(RATE * rng.uniform(.045, .11))
        t = np.arange(size) / RATE
        f0 = rng.uniform(1900, 3200)
        tone = (np.sin(2 * np.pi * f0 * t) + .35 * np.sin(2 * np.pi * f0 * 1.37 * t)) * np.exp(-np.linspace(0, 7, size))
        add(x, rng.integers(n), tone * rng.uniform(.05, .13))
    return x


def smithy():
    n = RATE * 8
    # Steady furnace hearth + distant muted anvil taps.
    x = band(n, 65, 250, 2) * swell(n, (3, 9, 17), .55) * .62 + band(n, 850, 3200, 1) * swell(n, (5, 13, 23), .35) * .08
    for _ in range(5):
        size = int(RATE * rng.uniform(.14, .28))
        t = np.arange(size) / RATE
        f0 = rng.uniform(880, 1450)
        ring = (np.sin(2 * np.pi * f0 * t) + .5 * np.sin(2 * np.pi * f0 * 2.18 * t) + .25 * np.sin(2 * np.pi * f0 * 3.41 * t))
        add(x, rng.integers(n), ring * np.exp(-np.linspace(0, 8, size)) * rng.uniform(.09, .18))
    return x


def restaurant():
    n = RATE * 8
    # Gentle kitchen sizzle + cozy low room murmur + faint dish clinks.
    x = band(n, 170, 580, 2) * swell(n, (3, 8, 15), .55) * .45 + band(n, 900, 3600, 1) * swell(n, (4, 11, 19), .5) * .16
    for _ in range(12):
        size = int(RATE * rng.uniform(.035, .085))
        t = np.arange(size) / RATE
        f0 = rng.uniform(1700, 2900)
        tone = np.sin(2 * np.pi * f0 * t) * np.exp(-np.linspace(0, 8, size))
        add(x, rng.integers(n), tone * rng.uniform(.04, .10))
    return x


def bird(notes):
    rate, out = 44100, []
    for start, end, seconds, wobble, gap in notes:
        t = np.linspace(0, 1, int(rate * seconds))
        f = start + (end - start) * t ** 1.4 + wobble * np.sin(2 * np.pi * t * seconds * 38)
        phase = 2 * np.pi * np.cumsum(f) / rate
        envelope = np.sin(np.pi * t ** .6) ** 1.5
        out += [(np.sin(phase) + .12 * np.sin(2 * phase)) * envelope, np.zeros(int(rate * gap))]
    x = np.concatenate(out + [np.zeros(int(rate * .35))])
    for ms, level in ((23, .18), (41, .12), (67, .08)):  # open air: faint reflections
        d = rate * ms // 1000
        x[d:] += x[:-d] * level
    return rate, x / np.abs(x).max() * .5


BIRDS = {
    'Bird1': [(4200, 3300, .09, 0, .05), (4400, 3400, .09, 0, .05), (4600, 3300, .13, 0, 0)],
    'Bird2': [(3000, 4700, .11, 0, .09), (4700, 3600, .16, 0, 0)],
    'Bird3': [(3900, 3700, .34, 260, .06), (4600, 4200, .10, 0, 0)],
    'Bird4': [(5200, 4300, .05, 0, .045)] * 5,
    'Bird5': [(2700, 3300, .17, 60, .11), (3300, 2900, .22, 60, 0)],
}
LEVEL = {
    'Fire': -22, 'TowerWind': -24, 'River': -23, 'Fountain': -23, 'Breeze': -25,
    'Lava': -23, 'Crystal': -25, 'Forest': -24, 'Bar': -27, 'Smithy': -26, 'Restaurant': -27,
}


def meta(path, text):
    target = Path(str(path) + '.meta')
    if not target.exists():
        target.write_text('\n'.join('guid: ' + uuid.uuid4().hex if l.startswith('guid:') else l for l in text.splitlines()) + '\n', encoding='utf8', newline='\n')


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    clip = next(Path('Assets/AzureDreams/Resources/Sfx/Retail').glob('601.*.meta')).read_text(encoding='utf8')
    data = Path('Assets/AzureDreams/Resources/Sfx/Retail/Prologue704RainLoop.bytes.meta').read_text(encoding='utf8')
    only = sys.argv[1:]  # names to redo; the others stay as they are
    for name, make in (
        ('Fire', fire), ('TowerWind', tower_wind), ('River', river), ('Fountain', fountain), ('Breeze', breeze),
        ('Lava', lava), ('Crystal', crystal), ('Forest', forest), ('Bar', bar), ('Smithy', smithy), ('Restaurant', restaurant),
    ):
        if only and name not in only: continue
        x = make()
        x = x - x.mean()
        x *= 10 ** (LEVEL[name] / 20) / np.sqrt((x ** 2).mean())
        x = np.tanh(x * 1.2) / 1.2
        path = OUT / (name + '.bytes')
        path.write_bytes(struct.pack('<i', RATE) + np.round(x * 32767).astype('<i2').tobytes())
        meta(path, data)
        jump, usual = abs(x[0] - x[-1]), np.abs(np.diff(x)).mean()
        f = np.fft.rfftfreq(len(x), 1 / RATE); s = np.abs(np.fft.rfft(x)) ** 2
        print(f'{name:10} {len(x) / RATE:.0f}s rms {20 * np.log10(np.sqrt((x ** 2).mean())):.1f} peak {20 * np.log10(np.abs(x).max()):.1f} dB, '
              f'centroid {(f * s).sum() / s.sum():.0f} Hz, seam {jump / usual:.1f}x a usual step, {path.stat().st_size // 1024} KB')
    for name, notes in BIRDS.items():
        if only and name not in only: continue
        rate, x = bird(notes)
        path = OUT / (name + '.ogg')
        subprocess.run([FF, '-v', 'error', '-y', '-f', 'f32le', '-ar', str(rate), '-ac', '1', '-i', '-', '-map_metadata', '-1', '-c:a', 'libvorbis',
                        '-q:a', '3', '-serial_offset', '1', path], input=x.astype(np.float32).tobytes(), check=True)
        meta(path, clip)


if __name__ == '__main__':
    main()
