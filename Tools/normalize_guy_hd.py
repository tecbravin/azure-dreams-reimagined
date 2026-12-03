"""Normalise the installed Guy HD field atlas (Reimagined gy.png/gy.json).

* Every idle/walk frame is resized (about the foot centre, feet stay put) so the standing body
  height matches the retail ratio (classic idle ~46px, walk ~47px of 96 -> 184px at 4x).
  Idle stills were ~191px and the back-walk row ~200px while the front/side walk was ~170px.
* Walk frames whose height is still more than 4px from the target are clamped individually.
* idle / action_05 now hold a single still per direction (the old 4-frame cycle changed the
  height by up to 26px, which read as bobbing).
Run: python3 Tools/normalize_guy_hd.py   (idempotent only on a fresh copy; keep the backup).
"""
import json, statistics as st, sys
from PIL import Image
R = 'Assets/AzureDreams/Resources/Reimagined/Town/Residents/Retail/'
TARGET = 184
d = json.load(open(R + 'gy.json', encoding='utf-8-sig'))
im = Image.open(R + 'gy.png').convert('RGBA')
cw, cols = d['cellSize'], d['columns']
def cell(f): x=(f%cols)*cw; y=(f//cols)*cw; return (x,y,x+cw,y+cw)
def bbox(f): return im.crop(cell(f)).getbbox()
clips = {c['key']: c for c in d['clips']}
factor = {}
# idle stills: one per direction
for di, dd in enumerate(clips['idle']['directions']):
    base = dd['frames'][0]
    b = bbox(base); factor[base] = TARGET / (b[3] - b[1])
# walk: one constant factor per direction (keeps the walking bob)
for di, dd in enumerate(clips['walk']['directions']):
    fr = list(dict.fromkeys(dd['frames']))
    hs = [bbox(f)[3] - bbox(f)[1] for f in fr]
    k = TARGET / st.mean(hs)
    for f, h in zip(fr, hs):
        # keep the natural walking bob (+-4px) but pull outlier frames (AI-drawn side frames were up to 17px off)
        factor.setdefault(f, min(max(k, (TARGET - 4) / h), (TARGET + 4) / h))
out = im.copy()
for f, k in factor.items():
    c = cell(f); crop = im.crop(c); b = crop.getbbox()
    sub = crop.crop(b); w, h = sub.size
    nw, nh = max(1, round(w * k)), max(1, round(h * k))
    sub = sub.resize((nw, nh), Image.LANCZOS)
    cx = (b[0] + b[2]) / 2; bottom = b[3]
    nx = round(cx - nw / 2); ny = bottom - nh
    assert 0 <= nx and nx + nw <= cw and ny >= 0, (f, nx, ny, nw, nh)
    blank = Image.new('RGBA', (cw, cw), (0, 0, 0, 0)); blank.paste(sub, (nx, ny))
    out.paste(blank, c[:2])
out.save(R + 'gy.png')
for key in ('idle', 'action_05'):
    for dd in clips[key]['directions']:
        dd['frames'] = dd['frames'][:1]; dd['ticks'] = [12]; dd['loop'] = True
json.dump(d, open(R + 'gy.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
print('scaled', {f: round(k, 3) for f, k in sorted(factor.items())})
