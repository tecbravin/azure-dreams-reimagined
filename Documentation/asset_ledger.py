"""Which textures, HD blobs and sounds were already looked at for memory, and what is left (AssetLedger.csv).

  python Documentation/asset_ledger.py            what is new or changed since the last review
  python Documentation/asset_ledger.py --update   measures those files again and rewrites their rows

status: otimizado = empty parts already removed (packed, cropped, one byte per texel)
        conferido = measured, nothing worth doing
        pendente  = at least 0.3 MB of GPU memory holds nothing (column wasted_MB)
        externo   = outside Resources/StreamingAssets: only in the build if a scene or prefab uses it; not measured
MB is an estimate for the browser on a PC (DXT 1 byte per texel, RGBA32 4, R8 1; a third more with mipmaps).
"""
import csv
import datetime
import hashlib
import os
import re
import sys
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import numpy as np
from PIL import Image

os.chdir(Path(__file__).resolve().parents[1])
Image.MAX_IMAGE_PIXELS = None
LEDGER = Path('Documentation/AssetLedger.csv')
FIELDS = ['path', 'status', 'MB', 'wasted_MB', 'note', 'sha256', 'date']
RES = 'Assets/AzureDreams/Resources/'
SOUND = {'.ogg', '.mp3', '.wav'}


def inventory():
    for f in Path('Assets').rglob('*'):
        p = f.as_posix()
        if f.suffix in ('.png', '.jpg') or f.suffix in SOUND or f.suffix in ('.dxt1z', '.dxt5z') or \
                ('/BaseGameData/' in p and f.suffix == '.bytes'):
            if '~/' not in p:
                yield p


def sha(p):
    return hashlib.sha256(Path(p).read_bytes()).hexdigest()


def meta(p):
    """mipmaps, imported uncompressed, largest side allowed: what the browser build uses."""
    t = Path(p + '.meta').read_text(encoding='utf-8', errors='replace').replace('\r', '')
    blocks = {b.split('\n')[0].strip(): b for b in t.split('buildTarget: ')[1:]}
    use = blocks.get('DefaultTexturePlatform', t)
    if re.search(r'overridden: 1', blocks.get('WebGL', '')):
        use = blocks['WebGL']
    one = lambda k, d, s: int((re.search(k + r': (-?\d+)', s) or [0, d])[1])
    raw = one('textureFormat', -1, use) == 4 or one('textureFormat', -1, use) == -1 and one('textureCompression', 1, use) == 0
    return one('enableMipMap', 0, t) == 1, raw, one('maxTextureSize', 2048, use)


CROPS = Path('Assets/AzureDreams/Resources/Reimagined/Town/page_crops.txt').read_text(encoding='utf-8', errors='replace')
TILES = Path(RES + 'Tower/Retail/tile_pack.txt').read_text(encoding='utf-8', errors='replace')


def review(p):
    f = Path(p)
    if f.suffix in SOUND:
        return 'conferido', '', '', 'audio: comprimido na memoria ou tocado pelo navegador'
    if '/Resources/' not in p and '/StreamingAssets/' not in p:
        return 'externo', '', '', ''
    if f.suffix in ('.dxt1z', '.dxt5z', '.bytes'):
        name = f.stem
        packed = [q for r in (RES, RES + 'Reimagined/', RES + 'BaseGameData/') for q in Path(r).glob(f'**/{name}_Pack.txt')] \
            if '/Monsters/' in p or '/Residents/' in p else []
        if packed or name.endswith('_VariantMask'):
            return 'otimizado', '', '', 'quadros juntos (_Pack.txt)'
        if name in CROPS:
            return 'otimizado', '', '', 'pagina recortada (page_crops.txt)'
        return 'conferido', '', '', 'folha inteira em uso, agua ou retrato'
    if f.stat().st_size == 0:
        return 'conferido', '', '', 'marcador vazio: a arte esta em HdArt/BaseGameData'
    im = Image.open(f)
    w, h = im.size
    if '/StreamingAssets/' in p:
        return 'conferido', '%.2f' % (w * h * 4 / 1e6), '', 'aberto sob demanda'
    mips, raw, most = meta(p)
    fw, fh = w, h  # size of the file; w and h become the imported size
    k = min(1, most / max(w, h))
    w, h = round(w * k), round(h * k)
    r8 = '/Monsters/RetailActions/' in p or '/Resources/Monsters/Community/' in p
    dxt = not raw and w % 4 == 0 and h % 4 == 0
    mb = w * h * (1 if r8 or dxt else 4) * (4 / 3 if mips else 1) / 1e6
    note = 'R8' if r8 else 'DXT' if dxt else 'RGBA'
    if not dxt and not r8 and not raw and mb > .3:
        note += '; compressao pedida mas o tamanho nao e multiplo de 4'
    a = np.array(im.convert('RGBA'))[..., 3] > 0
    H, W = -(-fh // 16) * 16, -(-fw // 16) * 16
    b = np.zeros((H, W), bool)
    b[:fh, :fw] = a
    used = b.reshape(H // 16, 16, W // 16, 16).any((1, 3)).mean()
    waste = mb * (1 - used)
    pack = f.with_name(f.stem + '_Pack.txt')
    if pack.exists() and pack.read_text().split()[:2] != [str(fw), str(fh)]:
        return 'pendente', '%.2f' % mb, '%.2f' % waste, note + '; voltou a ser grade: python Tools/pack_sheets.py --install'
    if pack.exists():
        return 'otimizado', '%.2f' % mb, '%.2f' % waste, note + '; quadros juntos (pack_sheets.py)'
    if f.stem in TILES and '/Tower/Retail/' in p:
        return 'otimizado', '%.2f' % mb, '%.2f' % waste, note + '; pisos reempacotados (pack_tower_tiles.py)'
    return ('pendente' if waste >= .3 else 'conferido'), '%.2f' % mb, '%.2f' % waste, note


def main():
    rows = {}
    if LEDGER.exists():
        with LEDGER.open(encoding='utf-8') as f:
            rows = {r['path']: r for r in csv.DictReader(f)}
    paths = list(inventory())
    with ThreadPoolExecutor(8) as pool:
        now = dict(zip(paths, pool.map(sha, paths)))
    todo = [p for p in paths if p not in rows or rows[p]['sha256'] != now[p]]
    gone = [p for p in rows if p not in now]
    if '--update' not in sys.argv:
        for p in todo[:60]:
            print('changed' if p in rows else 'new', p)
        for p in gone[:60]:
            print('missing', p)
        print(f'{len(paths) - len(todo)} same, {len(todo)} new or changed, {len(gone)} missing')
        raise SystemExit(bool(todo or gone))
    with ThreadPoolExecutor(8) as pool:
        for p, r in zip(todo, pool.map(review, todo)):
            rows[p] = dict(zip(FIELDS, (p, *r, now[p], datetime.date.today().isoformat())))
    for p in gone:
        del rows[p]
    with LEDGER.open('w', encoding='utf-8', newline='\n') as f:
        w = csv.DictWriter(f, FIELDS, lineterminator='\n')
        w.writeheader()
        w.writerows(rows[p] for p in sorted(rows))
    for s in ('otimizado', 'conferido', 'pendente', 'externo'):
        r = [x for x in rows.values() if x['status'] == s]
        print(s, len(r), 'files,', '%.1f MB wasted' % sum(float(x['wasted_MB'] or 0) for x in r))


if __name__ == '__main__':
    main()
