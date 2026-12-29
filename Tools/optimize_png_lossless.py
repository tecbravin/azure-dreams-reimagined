"""Rewrites PNG files smaller without changing a single pixel (colour under transparent pixels included).
Usage: optimize_png_lossless.py [folder-or-glob ...]   default: the tower tile sheets, which travel as PNG in the web pack
Run after baking new tile art: the .NET encoder used by the bake leaves them about 35% larger than needed."""
import glob, io, os, sys, zlib
from multiprocessing import Pool
from pathlib import Path
from PIL import Image
ROOT = Path(__file__).resolve().parents[1]
DEFAULT = [str(ROOT / 'Assets/AzureDreams/Resources' / p / 'tiles_*.png') for p in ('Tower/Retail', 'Reimagined/Tower/Retail')]

def one(path):
    old = Path(path).read_bytes(); image = Image.open(io.BytesIO(old)); image.load()
    best = old
    for strategy in (zlib.Z_DEFAULT_STRATEGY, zlib.Z_FILTERED):
        out = io.BytesIO(); image.save(out, 'PNG', optimize=False, compress_level=9, compress_type=strategy)
        if len(out.getvalue()) < len(best): best = out.getvalue()
    if len(best) > len(old) * .98: return path, len(old), len(old)
    check = Image.open(io.BytesIO(best)); check.load()
    if (check.mode, check.size, check.tobytes(), check.getpalette(), check.info.get('transparency')) != \
       (image.mode, image.size, image.tobytes(), image.getpalette(), image.info.get('transparency')):
        raise SystemExit('pixels changed: ' + path)
    temp = path + '.tmp'; Path(temp).write_bytes(best); os.replace(temp, path)
    return path, len(old), len(best)

if __name__ == '__main__':
    files = [f for a in (sys.argv[1:] or DEFAULT) for f in glob.glob(a + '/*.png' if os.path.isdir(a) else a)]
    with Pool(8) as pool: rows = pool.map(one, files, chunksize=1)
    print(f'{len(files)} files, {sum(r[1] for r in rows)/1e6:.1f} -> {sum(r[2] for r in rows)/1e6:.1f} MB,',
          sum(r[1] != r[2] for r in rows), 'rewritten')
