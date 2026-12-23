"""Original spell recordings (CD XA audio) cut to their strongest moment, for the remake's ~1 s spells.

Cue table: spell_audio_cues, DUNGEON.BIN 0x800DD918 (load_spell_effect_code): two words per spell, channel << 24 | first
sector and XA file << 24 | last sector, relative to STR/MERGE.STR (disc LBA 25892; all 49 cues match its subheaders).
Index 1-49 = spells, 52 + spell = the mixture version of that spell (alternate table D_800DDAB8).
On the PS1 the recording accompanies the whole animation (1.4-6.7 s). Here only the loudest onset and what follows it is
kept: up to 1.6 s with a fade. The cut is ours; pitch and stereo are the original's.

Writes Resources/Tower/Spells/Sound<index>.ogg (equal recordings once) and cues.txt (index file, one per line).
Run from the project root: python Tools/extract_spell_sounds.py
"""
import struct, subprocess, uuid
from concurrent.futures import ProcessPoolExecutor, ThreadPoolExecutor
from pathlib import Path
import numpy as np

P = Path(__file__).resolve().parents[1]
FF = P.parent / 'Tools/ffmpeg-portable/ffmpeg-9.0.2-essentials_build/bin/ffmpeg.exe'
OUT = P / 'Assets/AzureDreams/Resources/Tower/Spells'
LBA, RATE = 25892, 37800
MIXTURES, LAST = 52, 100


def table():
    data = (P.parent / 'DUNGEON/DUNGEON.BIN').read_bytes()
    offset = 0xA3000 + 0x800DD918 - 0x80088760
    return [struct.unpack_from('<2I', data, offset + i * 8) for i in range(LAST + 1)]


def decode(cue):
    channel, file, first, last = cue[0] >> 24, cue[1] >> 24, cue[0] & 0xffffff, cue[1] & 0xffffff
    raw = []
    with (P.parent / 'Azure Dreams.bin').open('rb') as disc:
        for sector in range(first, last + 1, 8):
            disc.seek((LBA + sector) * 2352)
            data = disc.read(2352)
            assert (data[16], data[17]) == (file, channel) and data[18] & 4 and data[19] == 1, (cue, sector)
            raw.append(data[24:24 + 18 * 128])
    groups = np.frombuffer(b''.join(raw), np.uint8).reshape(-1, 128)
    words = groups[:, 16:].reshape(-1, 28, 4)
    k0, k1, history, out = (0, 60, 115, 98), (0, 0, -52, -55), [[0, 0], [0, 0]], [[], []]
    for g in range(len(groups)):
        for block in range(8):
            parameter = int(groups[g, 4 + block])
            shift, which = parameter & 15, (parameter >> 4) & 3
            a, b = history[block & 1]
            nibbles = (words[g, :, block // 2] >> (4 * (block & 1))) & 15
            for value in ((((nibbles.astype(int) ^ 8) - 8) << 12) >> shift).tolist():
                value += (a * k0[which] + b * k1[which] + 32) >> 6
                value = max(-32768, min(32767, value))
                a, b = value, a
                out[block & 1].append(value)
            history[block & 1] = [a, b]
    return np.array(out, np.float64).T / 32768


def cut(x):
    step = RATE // 50  # 20 ms
    power = np.array([(x[i:i + step] ** 2).mean() for i in range(0, len(x), step)]) + 1e-9
    level = lambda i, j: 10 * np.log10(power[max(0, i):max(1, j)].mean())
    top = level(0, len(power))
    # Loud from its first moments, still loud a second later, and rising sharply there (silence before it counts little:
    # most recordings swell from nothing long before the blow).
    before = lambda i: max(top - 14, level(i - 8, i)) if i > 2 else top - 14
    score = [level(i, i + 12) + .5 * level(i, i + 45) + .5 * min(14, level(i, i + 6) - before(i)) for i in range(max(1, len(power) - 25))]
    start = int(np.argmax(score))
    end = min(len(power), start + 80)
    while end > start + 15 and power[end - 1] < 10 ** ((top - 32) / 10):
        end -= 1
    y = x[max(0, start * step - RATE // 100):end * step].copy()
    fade_in, fade_out = RATE // 100, min(len(y) // 2, int(RATE * .55))
    y[:fade_in] *= np.linspace(0, 1, fade_in)[:, None]
    y[-fade_out:] *= (np.cos(np.linspace(0, np.pi, fade_out)) * .5 + .5)[:, None]
    # Same loudness as the retail hits (strongest 0.4 s at -16 dB), never above -2 dB peak.
    window = int(RATE * .4)
    loud = max(np.sqrt((y[i:i + window] ** 2).mean()) for i in range(0, max(1, len(y) - window), window // 4))
    y *= min(10 ** (-16 / 20) / loud, 10 ** (-2 / 20) / np.abs(y).max())
    return start * .02, y


def main():
    cues = table()
    OUT.mkdir(parents=True, exist_ok=True)
    first, names = {}, []
    for index, cue in enumerate(cues):
        if cue[1] == 0:
            continue
        first.setdefault(cue, index)
        names.append(f'{index} Sound{first[cue]:02d}')
    template = next((P / 'Assets/AzureDreams/Resources/Sfx/Retail').glob('601.*.meta')).read_text(encoding='utf8').splitlines()
    with ProcessPoolExecutor(12) as pool:
        decoded = list(zip(first.values(), pool.map(decode, first)))

    def write(item):
        index, x = item
        start, y = cut(x)
        path = OUT / f'Sound{index:02d}.ogg'
        subprocess.run([FF, '-v', 'error', '-y', '-f', 'f32le', '-ar', str(RATE), '-ac', '2', '-i', '-', '-map_metadata', '-1', '-c:a', 'libvorbis',
                        '-q:a', '4', '-serial_offset', '1', path], input=y.astype(np.float32).tobytes(), check=True)
        meta = Path(str(path) + '.meta')
        if not meta.exists():
            meta.write_text('\n'.join('guid: ' + uuid.uuid4().hex if l.startswith('guid:') else l for l in template) + '\n', encoding='utf8', newline='\n')
        return f'{index:3d} of {len(x) / RATE:.2f}s: from {start:.2f}s, {len(y) / RATE:.2f}s'
    with ThreadPoolExecutor(8) as pool:
        print('\n'.join(pool.map(write, decoded)))
    (OUT / 'cues.txt').write_text('\n'.join(names) + '\n', encoding='ascii', newline='\n')
    print(len(names), 'cues,', len(first), 'recordings,', sum(p.stat().st_size for p in OUT.glob('*.ogg')) // 1024, 'KB')


if __name__ == '__main__':
    main()
