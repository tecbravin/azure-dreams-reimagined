"""Original evolution effect: Kid's drawn change, the spinning star and the CD recording.

Sequence: advance_actor_replacement_sequence (Kid module, DUNGEON.BIN 0xA13000 = 0x80170800); image list at 0x801751F8
(3 sectors at DUNGEON.BIN 0x989800), animation offsets at 0x80175200 (fire, wind, water), star texture entry at 0x8017520C, CD cue 0x04000AD4 / 0x05000CC4.
Writes Resources/Tower/Retail/Evolution/{Star.png, Sound.ogg} and, as reference only, Validation/Evolution/kid.png: the drawn change
of Kid into Dragon, 3 rows (fire, water, wind) of 20 cels (19 for fire) of 4 frames.
  python Tools/extract_evolution_effect.py
"""
import struct, subprocess, uuid
from pathlib import Path
import numpy as np
from PIL import Image
import extract_spell_obstacles as O, extract_spell_sounds as S
P = Path(__file__).resolve().parents[1]; OUT = P / 'Assets/AzureDreams/Resources/Tower/Retail/Evolution'; CELL, ORIGIN = 80, (40, 64)
disc = (P.parent / 'DUNGEON/DUNGEON.BIN').read_bytes(); blob = disc[0x989800:0x989800 + 3 * 2048]
u16 = lambda o: struct.unpack_from('<H', blob, o)[0]
u32 = lambda o: struct.unpack_from('<I', blob, o)[0]


def lz(p):
    out = bytearray(); flags = bits = 0
    def bit():
        nonlocal flags, bits, p
        if bits == 0: flags = blob[p]; p += 1; bits = 8
        b = flags & 1; flags >>= 1; bits -= 1; return b
    while True:
        if not bit(): out.append(blob[p]); p += 1; continue
        if not bit():
            v = blob[p] << 8 | blob[p + 1]; p += 2
            if v == 0: return bytes(out)
            n = v & 15
            if n: n += 2
            else: n = blob[p] + 1; p += 1
            back = v >> 4
        else:
            n = bit() << 1; n = (n | bit()) + 2; back = blob[p]; p += 1
            if back == 0: back = 256
        for _ in range(n): out.append(out[-back])


def colour(w): return (0, 0, 0, 0) if w == 0 else ((w & 31) * 255 // 31, (w >> 5 & 31) * 255 // 31, (w >> 10 & 31) * 255 // 31, 255)


def main():
    page = np.zeros((256, 256), np.uint8); at = 0
    while True:  # image commands: 4-bit pictures of texture page 0x0B
        kind, step, source, x, y, w, h = struct.unpack_from('<HHIHHHH', blob, at)
        if kind == 6: palettes = source
        if kind == 1:
            raw = np.frombuffer(lz(source), np.uint8); assert len(raw) == w * h * 2, (len(raw), w, h); page[y:y + h, (x - 0x2C0) * 4:(x - 0x2C0 + w) * 4] = np.dstack([raw & 15, raw >> 4]).reshape(h, w * 4)
        if step == 0 or kind == 9: break
        at += step
    burst = Image.new('RGBA', (20 * CELL, 3 * CELL)); ticks = []
    for row, start in enumerate((0x59C, 0x63C, 0x6DC)):
        o, n = start, 0
        while u16(o + 2) == 2:
            part = u32(o + 4); ticks.append(u16(o)); chain = []; o += 8
            while True:
                flags, px, py, tp, clut, u, v, pw, ph = struct.unpack_from('<BxbbHHBBBB', blob, part); chain.append((flags, px, py, clut, u, v, pw, ph)); part += 12
                if flags & 0x80: break
            for flags, px, py, clut, u, v, pw, ph in reversed(chain):
                pal = [colour(u16(palettes + (clut - 0x7880) * 32 + 2 * i)) for i in range(16)]; im = Image.new('RGBA', (pw, ph)); im.putdata([pal[i] for i in page[v:v + ph, u:u + pw].ravel()])
                if flags & 1: im = im.transpose(Image.FLIP_LEFT_RIGHT)
                if flags & 2: im = im.transpose(Image.FLIP_TOP_BOTTOM)
                burst.alpha_composite(im, (n * CELL + ORIGIN[0] + px, row * CELL + ORIGIN[1] + py))
            n += 1
        assert n in (19, 20), n  # the fire burst has one cel less
    OUT.mkdir(parents=True, exist_ok=True); (P / 'Validation/Evolution').mkdir(exist_ok=True); burst.save(P / 'Validation/Evolution/kid.png'); assert set(ticks) == {4}, set(ticks)
    vram = O.tower.Vram()
    for descriptor in O.tower.SHARED: vram.load(O.tower.read_desc(descriptor))
    _, _, _, tp, clut, u, v, w, h = struct.unpack_from('<BxbbHHBBBB', disc, 0xA13000 + 0x8017520C - 0x80170800); Image.fromarray(vram.page(tp & 0x9F, clut)[v:v + h, u:u + w]).save(OUT / 'Star.png')
    x = S.decode((0x04000AD4, 0x05000CC4)); level = np.abs(x).max(1) > .003; x = x[level.argmax():len(level) - level[::-1].argmax()]
    window = int(S.RATE * .4); loud = max(np.sqrt((x[i:i + window] ** 2).mean()) for i in range(0, len(x) - window, window // 4)); x = x * min(10 ** (-16 / 20) / loud, 10 ** (-2 / 20) / np.abs(x).max())
    subprocess.run([S.FF, '-v', 'error', '-y', '-f', 'f32le', '-ar', str(S.RATE), '-ac', '2', '-i', '-', '-map_metadata', '-1', '-c:a', 'libvorbis', '-q:a', '5', '-serial_offset', '1', OUT / 'Sound.ogg'], input=x.astype(np.float32).tobytes(), check=True)
    for name, like in (('Star.png', 'Tower/Retail/Obstacles/HolyScrollCenter.png'), ('Sound.ogg', 'Tower/Spells/Sound01.ogg')):
        meta = OUT / (name + '.meta')
        if not meta.exists():
            lines = (P / 'Assets/AzureDreams/Resources' / (like + '.meta')).read_text(encoding='utf8').splitlines()
            meta.write_text('\n'.join('guid: ' + uuid.uuid4().hex if l.startswith('guid:') else l for l in lines) + '\n', encoding='utf8', newline='\n')
    print(burst.size, 'sound', round(len(x) / S.RATE, 2), 's')


if __name__ == '__main__': main()
