"""Building blocks for new HD monster poses made from approved cels: cut parts, turn them, and add an atlas row.

Used by ArtExperiments/<Name>HD/DefeatV2/pack.py. The colour-variant mask goes through the same steps as the picture.
"""
import gzip, json, math, shutil
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
import repack_monster_hd_uniform as R
import pack_monster_atlases
ROOT = Path(__file__).resolve().parents[1]; CELL = 288


class Sheet:
    def __init__(self, name):
        src = ROOT / 'ArtExperiments/MonsterUniformScale' / name; self.name = name; pack_monster_atlases.require_grid(name)
        self.d = json.loads((src / f'{name}.json').read_text(encoding='utf-8'))
        self.art = Image.open(src / f'{name}.png').convert('RGBA'); self.mask = Image.open(src / f'{name}_VariantMask.png').convert('RGBA')

    def cut(self, i):
        """The cel and its mask, the mask carrying the cel's alpha."""
        r = self.d['frameRects'][i]; top = self.art.height - r['y'] - r['height']; box = (r['x'], top, r['x'] + r['width'], top + r['height'])
        m = self.mask.crop((box[0] // 2, box[1] // 2, (box[2] + 1) // 2, (box[3] + 1) // 2)).resize((r['width'], r['height']), Image.BILINEAR)
        a = self.art.crop(box); return a, Image.merge('RGBA', (*m.split()[:3], a.getchannel('A')))

    def install(self, cels, here):
        """Adds one row: cels = [(picture, mask, pivotX 0..1, feet row from the top)]."""
        d, art, mask, name = self.d, self.art, self.mask, self.name; H = art.height; first = d['rows'] * d['columns']; assert len(cels) <= d['columns']
        atlas = Image.new('RGBA', (art.width, H + CELL)); atlas.paste(art); masks = Image.new('RGBA', (mask.width, mask.height + CELL // 2), (0, 0, 0, 255)); masks.paste(mask)
        rects = d['frameRects']
        for r in rects: r['y'] += CELL
        for k, (a, m, px, feet) in enumerate(cels):
            assert a.width <= CELL - 4 and a.height <= CELL - 6, (k, a.size); x, y = (k * CELL + (CELL - a.width) // 2) & ~1, (H + CELL - 4 - a.height) & ~1
            atlas.paste(a, (x, y)); masks.paste(m.convert('RGB').resize(((a.width + 1) // 2, (a.height + 1) // 2), Image.BOX), (x // 2, y // 2))
            rects.append(dict(x=x, y=H + CELL - y - a.height, width=a.width, height=a.height, pivotX=px, pivotY=(a.height - feet) / a.height))
        for k in range(len(cels), d['columns']): rects.append(dict(x=k * CELL + 4, y=4, width=8, height=8, pivotX=.5, pivotY=0.0))
        d['rows'] += 1
        colour = R.encode_chain(np.ascontiguousarray(R.bleed(np.asarray(atlas))[::-1]), 1); tint = R.to_dxt1(R.encode_chain(np.ascontiguousarray(np.asarray(masks)[::-1]), 1))
        J, B, O = ROOT / 'Assets/AzureDreams/Resources/Reimagined/Monsters/HD', ROOT / 'Assets/StreamingAssets/HdArt/Monsters/HD', ROOT / 'Validation/HdMove/Originals/Monsters/HD'
        L = ROOT / 'Assets/AzureDreams/Resources/Reimagined/hd_streamed.txt'; (here / 'Before').mkdir(exist_ok=True)
        for f in (J / f'{name}.json', B / f'{name}.dxt5z', B / f'{name}_VariantMask.dxt5z', L):
            if not (here / 'Before' / f.name).exists(): shutil.copy(f, here / 'Before')
        (B / f'{name}.dxt5z').write_bytes(gzip.compress(colour, 9, mtime=0)); (B / f'{name}_VariantMask.dxt5z').write_bytes(gzip.compress(tint, 9, mtime=0))
        (J / f'{name}.json').write_text(json.dumps(d), encoding='utf-8'); atlas.save(O / f'{name}.png'); masks.save(O / f'{name}_VariantMask.png')
        lines = L.read_bytes().split(b'\n')
        for i, line in enumerate(lines):
            c = line.split(b'\t')
            if c[0] == f'Monsters/HD/{name}'.encode(): c[2] = str(atlas.height).encode()
            elif c[0] == f'Monsters/HD/{name}_VariantMask'.encode(): c[2] = str(masks.height).encode()
            else: continue
            lines[i] = b'\t'.join(c)
        L.write_bytes(b'\n'.join(lines)); print('installed', name, 'cells', first, '..', first + len(cels) - 1)

    def replace(self, cels, here):
        """Swaps drawings in their own cells: cels = {cell: (picture, mask, pivotX in pixels, feet row from the top)}."""
        d, name = self.d, self.name; art, mask = self.art.copy(), self.mask.copy(); H = art.height
        for i, (a, m, px, feet) in cels.items():
            b = a.getbbox(); b = (max(0, b[0] - 2), max(0, b[1] - 2), min(a.width, b[2] + 2), min(a.height, b[3] + 2)); a, m, px, feet = a.crop(b), m.crop(b), px - b[0], feet - b[1]
            assert a.width <= CELL - 2 and a.height <= CELL - 2, (name, i, a.size); X, Y = i % d['columns'] * CELL, i // d['columns'] * CELL
            art.paste((0, 0, 0, 0), (X, Y, X + CELL, Y + CELL)); mask.paste((0, 0, 0, 255), (X // 2, Y // 2, (X + CELL) // 2, (Y + CELL) // 2))
            x, y = X + (CELL - a.width) // 2 & ~1, Y + CELL - 2 - a.height & ~1; art.paste(a, (x, y)); mask.paste(m.convert('RGB').resize(((a.width + 1) // 2, (a.height + 1) // 2), Image.BOX), (x // 2, y // 2))
            d['frameRects'][i] = dict(x=x, y=H - y - a.height, width=a.width, height=a.height, pivotX=px / a.width, pivotY=(a.height - feet) / a.height)
        J, B, O = ROOT / 'Assets/AzureDreams/Resources/Reimagined/Monsters/HD', ROOT / 'Assets/StreamingAssets/HdArt/Monsters/HD', ROOT / 'Validation/HdMove/Originals/Monsters/HD'
        (here / 'Before').mkdir(exist_ok=True)
        for f in (J / f'{name}.json', B / f'{name}.dxt5z', B / f'{name}_VariantMask.dxt5z'):
            if not (here / 'Before' / f.name).exists(): shutil.copy(f, here / 'Before')
        colour = R.encode_chain(np.ascontiguousarray(R.bleed(np.asarray(art))[::-1]), 1); tint = R.to_dxt1(R.encode_chain(np.ascontiguousarray(np.asarray(mask)[::-1]), 1))
        for n, data in ((name, colour), (f'{name}_VariantMask', tint)):
            assert len(data) == len(gzip.decompress((here / 'Before' / f'{n}.dxt5z').read_bytes())), n
        for n, data in ((name, colour), (f'{name}_VariantMask', tint)): (B / f'{n}.dxt5z').write_bytes(gzip.compress(data, 9, mtime=0))
        (J / f'{name}.json').write_text(json.dumps(d), encoding='utf-8'); art.save(O / f'{name}.png'); mask.save(O / f'{name}_VariantMask.png'); print('installed', name, len(cels), 'cells')


def premul(im): a = np.asarray(im).astype(np.float32).copy(); a[..., :3] *= a[..., 3:] / 255; return a


def straight(a): al = a[..., 3:]; b = a.copy(); b[..., :3] = np.where(al > 0, a[..., :3] * 255 / np.maximum(al, 1e-3), 0); return Image.fromarray(np.clip(b + .5, 0, 255).astype(np.uint8), 'RGBA')


def sample(a, sx, sy):
    h, w = a.shape[:2]; p = np.pad(a, ((1, 2), (1, 2), (0, 0))); x0, y0 = np.floor(sx).astype(int), np.floor(sy).astype(int); fx, fy = (sx - x0)[..., None], (sy - y0)[..., None]
    def g(y, x): return p[np.clip(y + 1, 0, h + 2), np.clip(x + 1, 0, w + 2)]
    return (g(y0, x0) * (1 - fx) + g(y0, x0 + 1) * fx) * (1 - fy) + (g(y0 + 1, x0) * (1 - fx) + g(y0 + 1, x0 + 1) * fx) * fy


def bend(a, root, along, reach, angle, size, shift):
    """Turns a part around its root, more the further along it goes: a curl instead of a stiff hinge. Output canvas `size`."""
    ys, xs = np.mgrid[0:size[1], 0:size[0]].astype(np.float32); X, Y = xs - shift[0], ys - shift[1]
    ux, uy = math.cos(math.radians(along)), math.sin(math.radians(along)); r = np.hypot(X, Y)
    t = angle * np.clip(r / reach, 0, 1) ** .7 * math.pi / 180  # same distance from the root before and after the turn
    c, s = np.cos(t), np.sin(t); return sample(a, root[0] + X * c + Y * s, root[1] - X * s + Y * c)


def poly(size, pts, soft): m = Image.new('L', size, 0); ImageDraw.Draw(m).polygon([tuple(p) for p in pts], fill=255); return np.asarray(m.filter(ImageFilter.GaussianBlur(soft))).astype(np.float32)[..., None] / 255


def over(top, under): return top + under * (1 - top[..., 3:] / 255)


def close_eye(im, box):
    a = np.asarray(im).astype(int).copy(); x0, y0, x1, y1 = box; part = a[y0:y1, x0:x1]
    lit = (part[..., 0] > part[..., 2] + 30) & (part[..., 1] > 90); ys, xs = np.where(lit); skin = np.median(part[~lit & (part[..., 3] > 200)], 0)
    for y, x in zip(ys, xs): part[y, x, :3] = skin[:3] * (1.05 if y < ys.max() - 1 else .35)
    return Image.fromarray(a.astype(np.uint8), 'RGBA')
