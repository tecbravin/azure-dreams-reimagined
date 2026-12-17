"""Deterministic bases for generating HD sprite sheets of characters that still need them.

Same method as Tools/koh_hd_base.py / kewne_hd_base.py (exact original pixels, Scale2x guides, regions,
outline, mask, palette, layout, conformance check), generalised to two source formats:
  grid    resident banks (Resources/Town/Residents/Retail/<bank>.png + .json: cellSize, columns, clips)
  packed  rect-per-frame atlases (Resources/Tower/Retail/Beldo/Boss.png + .json: frames x/y/w/h/px/py, clips)

Every base gets one sheet per clip: rows = directions, columns = the clip's unique frames in play order.
Clips whose frames are all covered by an earlier clip are skipped (the layout records the reuse).

  python Tools/hd_frame_base.py list
  python Tools/hd_frame_base.py guides <base> [--scale 8]
  python Tools/hd_frame_base.py check <base> <clip> HD_SHEET.png [--snap OUT.png] [--min-iou 0.80]
  python Tools/hd_frame_base.py poses nico            # kit for NEW Nico poses modelled on her portraits
  python Tools/hd_frame_base.py poses <kit>      (nico selfi patty mia vivian cherrl cherrl_nurse fur weedy wreath)
  python Tools/hd_frame_base.py posecheck <kit> HD_POSES.png
Output: ArtExperiments/HDBase/<base>/ ; instructions for the image generator in README-GPT.md there.
"""
import argparse
import colorsys
import csv
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
RES = ROOT / 'Assets/AzureDreams/Resources'
OUT = ROOT / 'ArtExperiments/HDBase'
sys.path.insert(0, str(Path(__file__).resolve().parent))
from koh_hd_base import scale2x  # noqa: E402

BASES = {
    'slot81': dict(kind='grid', bank='slot81', title='Casino blue-haired bunny attendant',
                   notes='Slot 81: TOWN.BIN initializer 0x47e18, tables 0x800d52b4/0x800d52bc. '
                         '15 original cels, three unique views; directions 0/2 mirror at runtime. '
                         'Red bunny bodice, black tights, navy-blue side bunches and ivory costume ears. '
                         'HD installed by Tools/install_slot81_hd.py; preserve native idle/walk timing.'),
    'beldo_arm': dict(kind='packed', src='Tower/Retail/Beldo/Boss', canvas=96, pivot=(48, 84),
                      clips=['stand2', 'attack2', 'laugh2', 'fusion', 'summon', 'stand3', 'walk3', 'attack3',
                             'laugh3', 'spell3', 'sword'],
                      title='Beldo with Kewne\'s arm (and the Seraphim-sword form)',
                      notes='Forms: stand2/attack2/laugh2 = Kewne fused as Beldo\'s arm; fusion = the 17-frame merge; '
                            'summon = arm calling the sword (19 frames); stand3/walk3/attack3/laugh3/spell3 = arm holding '
                            'the sword; sword = the planted Seraphim. All 8 directions are drawn (no mirrors). Keep '
                            'Kewne\'s blue fur, cyan glow, gold and orange claws readable on the arm, and the existing '
                            'Beldo HD identity (Resources/Reimagined/Monsters/HD/Beldo.png).'),
    'guy': dict(kind='grid', bank='gy', title='Guy (Koh\'s father, prologue field sprite)',
                notes='8 directions. Identity from _Redesigned assets/Portraits/Accepted/Guy_variant0..2: red ponytail, '
                      'white headband, red vest over a white shirt, baggy mustard trousers, brown boots, metal bracers.'),
    'nikotiti': dict(kind='grid', bank='nikotiti', title='Nico\'s father (nikotiti)',
                     notes='Only resident bank still without an HD version. 4 directions; directions 0 and 2 are mirrors.'),
    'vivian': dict(kind='grid', bank='vivian', title='Vivian (town field sprite)',
                   notes='36 native frames, including the full idle. Seven dialogue views in new-poses.'),
    'patty': dict(kind='grid', bank='paty', title='Patty (town field sprite)',
                  notes='36 original frames. Directions 0 and 2 are mirrors. See new-poses for the seven additional dialogue views.'),
    'nico': dict(kind='grid', bank='niko', title='Nico (town field sprite)',
                 notes='Reference for the existing 48 frames. For new poses use `poses nico` (new-poses/).'),
}


# ---------------------------------------------------------------- sources
def load_bank(name):
    cfg = BASES[name]
    if cfg['kind'] == 'grid':
        data = json.loads((RES / f"Town/Residents/Retail/{cfg['bank']}.json").read_text(encoding='utf-8'))
        atlas = np.array(Image.open(RES / f"Town/Residents/Retail/{cfg['bank']}.png").convert('RGBA'))
        cell, cols = data['cellSize'], data['columns']
        py = data['pivotY'] - data.get('groundingPixels', 0) / cell
        pivot = (round(data['pivotX'] * cell), round((1 - py) * cell))
        frames = [atlas[(i // cols) * cell:(i // cols + 1) * cell, (i % cols) * cell:(i % cols + 1) * cell]
                  for i in range(data['frameCount'])]
        clips = {c['key']: [d['frames'] for d in c['directions']] for c in data['clips']}
        return frames, clips, cell, pivot, f"Town/Residents/Retail/{cfg['bank']}"
    data = json.loads((RES / (cfg['src'] + '.json')).read_text(encoding='utf-8'))
    atlas = Image.open(RES / (cfg['src'] + '.png')).convert('RGBA')
    c, (pxo, pyo) = cfg['canvas'], cfg['pivot']
    frames = []
    for f in data['frames']:
        top = atlas.height - f['y'] - f['h']  # rects are Unity-style (origin bottom-left)
        crop = atlas.crop((f['x'], top, f['x'] + f['w'], top + f['h']))
        canvas = Image.new('RGBA', (c, c))
        canvas.paste(crop, (int(round(pxo - f['px'] * f['w'])), int(round(pyo - (1 - f['py']) * f['h']))))
        frames.append(np.array(canvas))
    clips = {c_['name']: [d['frames'] for d in c_['directions']] for c_ in data['clips']}
    return frames, clips, c, (pxo, pyo), cfg['src']


def clip_layout(name):
    frames, clips, cell, pivot, src = load_bank(name)
    wanted = BASES[name].get('clips') or list(clips)
    seen, sheets = {}, []
    for key in wanted:
        dirs = clips[key]
        rows = []
        for d in dirs:
            order = []
            for i in d:
                if i not in order: order.append(i)
            rows.append(order)
        new = sorted({i for r in rows for i in r} - set(seen))
        if not new:
            continue
        for i in new: seen[i] = key
        sheets.append({'clip': key, 'rows': rows, 'cols': max(len(r) for r in rows)})
    return frames, sheets, cell, pivot, src, seen, clips


# ---------------------------------------------------------------- guides
def upscale(a, scale, smooth):
    if not smooth:
        return np.repeat(np.repeat(a, scale, 0), scale, 1)
    for _ in range(int(np.log2(scale))):
        a = scale2x(a)
    return a


def outline(mask, scale):
    m = np.repeat(np.repeat(mask, scale, 0), scale, 1)
    p = np.pad(m, 1)
    edge = m & ~(p[:-2, 1:-1] & p[2:, 1:-1] & p[1:-1, :-2] & p[1:-1, 2:])
    for _ in range(max(1, scale // 4) - 1):
        q = np.pad(edge, 1)
        edge |= q[:-2, 1:-1] | q[2:, 1:-1] | q[1:-1, :-2] | q[1:-1, 2:]
    out = np.full(m.shape + (4,), 255, np.uint8)
    out[edge] = (20, 20, 20, 255)
    return out


def false_colour(i):
    h = (i * 0.61803398875) % 1.0
    return tuple(int(v * 255) for v in colorsys.hsv_to_rgb(h, 0.55 + 0.2 * (i % 3), 0.8 + 0.2 * (i % 2)))


def guides(name, scale):
    frames, sheets, cell, pivot, src, seen, clips = clip_layout(name)
    out = OUT / name
    (out / 'frames').mkdir(parents=True, exist_ok=True)
    used = sorted(seen)
    colours = np.unique(np.concatenate([f[f[..., 3] > 0][:, :3] for f in (frames[i] for i in used)]), axis=0)
    index = {tuple(c): k for k, c in enumerate(colours)}
    usage = {}
    S = cell * scale
    layout = {'base': name, 'title': BASES[name]['title'], 'source': src, 'cell': cell, 'scale': scale,
              'hdCell': S, 'pivot': {'x': pivot[0], 'y': pivot[1], 'note': 'pixel in the cell (top-left origin); '
                                     'the foot contact point. HD cells keep it at pivot*scale.'},
              'notes': BASES[name]['notes'], 'sheets': [], 'reusedClips': {}}
    for k, v in clips.items():
        if k not in [s['clip'] for s in sheets]:
            layout['reusedClips'][k] = sorted({i for d in v for i in d})
    for sh in sheets:
        R, C = len(sh['rows']), sh['cols']
        imgs = {k: np.zeros((R * S, C * S, 4), np.uint8) for k in ('reference', 'smooth', 'regions', 'outline', 'mask')}
        imgs['outline'][...] = 255
        cells = []
        for r, row in enumerate(sh['rows']):
            for c, i in enumerate(row):
                f = frames[i]
                m = f[..., 3] > 0
                reg = np.zeros_like(f)
                for y, x in zip(*np.where(m)):
                    k = index[tuple(f[y, x, :3])]
                    reg[y, x] = (*false_colour(k), 255)
                    usage[k] = usage.get(k, 0) + 1
                ys, xs = np.where(m)
                bbox = [int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1] if m.any() else None
                cells.append({'row': r, 'col': c, 'frame': i, 'bbox': bbox, 'firstClip': seen[i]})
                parts = {'reference': upscale(f, scale, False), 'smooth': upscale(f, scale, True),
                         'regions': upscale(reg, scale, False), 'outline': outline(m, scale),
                         'mask': upscale(np.where(m[..., None], 255, 0).astype(np.uint8).repeat(4, -1), scale, False)}
                parts['mask'][..., 3] = 255
                for key, img in parts.items():
                    imgs[key][r * S:(r + 1) * S, c * S:(c + 1) * S] = img
                    if key in ('smooth', 'outline', 'regions'):
                        Image.fromarray(img).save(out / 'frames' / f'f{i:03d}_{key}.png')
        for key, img in imgs.items():
            Image.fromarray(img).save(out / f"{sh['clip']}-{key}-x{scale}.png")
        lab = Image.new('RGBA', (C * S, R * S), (70, 90, 110, 255))
        lab.alpha_composite(Image.fromarray(imgs['smooth']))
        d = ImageDraw.Draw(lab)
        for cc in cells:
            x0, y0 = cc['col'] * S, cc['row'] * S
            d.rectangle([x0, y0, x0 + S - 1, y0 + S - 1], outline=(255, 255, 255, 90))
            d.text((x0 + 4, y0 + 2), f"dir{cc['row']} f{cc['frame']}", fill='white')
            px, py = x0 + pivot[0] * scale, y0 + pivot[1] * scale
            d.line([px - 10, py, px + 10, py], fill=(255, 60, 60, 255), width=2)
        lab.save(out / f"{sh['clip']}-labelled-x{scale}.png")
        layout['sheets'].append({'clip': sh['clip'], 'rows': R, 'cols': C,
                                 'hdSize': [C * S, R * S], 'cells': cells})
    palette = [{'index': k, 'hex': '#%02x%02x%02x' % tuple(int(v) for v in colours[k]),
                'regionColour': '#%02x%02x%02x' % false_colour(k), 'pixels': usage.get(k, 0)} for k in range(len(colours))]
    (out / 'palette.json').write_text(json.dumps(palette, indent=2))
    sw = Image.new('RGB', (max(1, len(colours)) * 28, 56), 'white'); d = ImageDraw.Draw(sw)
    for k, c in enumerate(colours):
        d.rectangle([k * 28, 0, k * 28 + 27, 27], fill=tuple(int(v) for v in c))
        d.rectangle([k * 28, 28, k * 28 + 27, 55], fill=false_colour(k))
    sw.save(out / 'palette.png')
    (out / 'layout.json').write_text(json.dumps(layout, indent=2))
    write_readme(name, layout)
    print(json.dumps({'base': name, 'frames': len(used), 'sheets': [s['clip'] for s in sheets],
                      'colours': len(colours), 'out': str(out.relative_to(ROOT))}))


def write_readme(name, layout):
    S = layout['hdCell']
    rows = '\n'.join(f"| `{s['clip']}` | {s['rows']} | {s['cols']} | {s['hdSize'][0]}x{s['hdSize'][1]} |"
                     for s in layout['sheets'])
    text = f"""# HD base: {layout['title']}

Generated by `python Tools/hd_frame_base.py guides {name} --scale {layout['scale']}` from `{layout['source']}`.
Exact original pixels; nothing here is new art. {layout['notes']}

## Sheets to produce (one PNG per clip)
Rows = directions (dir0..), columns = the clip's unique frames in play order. Cell = **{S} px** square,
transparent background, same grid as `<clip>-labelled-x{layout['scale']}.png`.

| clip | rows | cols | HD sheet size |
|---|---|---|---|
{rows}

Clips not listed reuse frames from the sheets above (`layout.json` -> `reusedClips`).

## Files per clip
- `<clip>-reference-x{layout['scale']}.png`: nearest-neighbour, exact pixels.
- `<clip>-smooth-x{layout['scale']}.png`: Scale2x (same silhouette, no invented detail). **Main guide.**
- `<clip>-regions-x{layout['scale']}.png`: one flat false colour per original palette entry (`palette.png`
  top row = original colour, bottom row = its region colour). Use it to keep materials in the same place.
- `<clip>-outline-x{layout['scale']}.png`, `<clip>-mask-x{layout['scale']}.png`: silhouette.
- `<clip>-labelled-x{layout['scale']}.png`: grid, direction/frame labels and the foot pivot (red line).
- `frames/fNNN_{{smooth,regions,outline}}.png`: single frames (NNN = source frame index).

## How to generate (image generator)
1. Attach `<clip>-smooth`, `<clip>-regions` and `<clip>-outline` for ONE direction row (crop it), plus the
   character's identity reference (HD portrait / existing HD sheet named above).
2. Ask for that row only, same number of cells, {S} px cells, transparent background, same pose, silhouette,
   proportions and facing per cell as the guide; painted HD detail is allowed, new limbs/props are not.
3. Generate the first cell first and reuse it as the identity reference for the rest of the row.
4. No text, no frame borders, no ground shadow; feet must touch the red pivot line of the labelled sheet.
5. Assemble the rows into the clip sheet and run:
   `python Tools/hd_frame_base.py check {name} <clip> <sheet.png> --snap <sheet-snapped.png>`
   Target: every cell IoU >= 0.80 (`<sheet>-conformance.json`, overlay: cyan = original only, red = HD only).
"""
    (OUT / name / 'README-GPT.md').write_text(text, encoding='utf-8')


# ---------------------------------------------------------------- check
def check(name, clip, sheet, min_iou, snap):
    frames, sheets, cell, pivot, src, seen, clips = clip_layout(name)
    sh = next((s for s in sheets if s['clip'] == clip), None)
    if not sh: raise SystemExit(f'{clip}: no sheet for this clip (see layout.json)')
    hd = Image.open(sheet).convert('RGBA')
    R, C = len(sh['rows']), sh['cols']
    if hd.width % C or hd.height % R: raise SystemExit(f'{hd.size} is not divisible by {C}x{R}')
    cw, ch = hd.width // C, hd.height // R
    res, snapped = [], Image.new('RGBA', hd.size)
    overlay = np.zeros((R * cell, C * cell, 4), np.uint8)
    for r, row in enumerate(sh['rows']):
        for c, i in enumerate(row):
            ref = frames[i][..., 3] > 0
            part = hd.crop((c * cw, r * ch, (c + 1) * cw, (r + 1) * ch))
            got = np.array(part.resize((cell, cell), Image.BOX))[..., 3] >= 128
            inter, union = (ref & got).sum(), (ref | got).sum()
            iou = float(inter / union) if union else 1.0
            def box(m):
                if not m.any(): return (0, 0, 0, 0)
                ys, xs = np.where(m); return (xs.min(), ys.min(), xs.max() + 1, ys.max() + 1)
            rb, gb = box(ref), box(got)
            res.append({'row': r, 'col': c, 'frame': i, 'iou': round(iou, 3),
                        'height_ratio': round((gb[3] - gb[1]) / max(1, rb[3] - rb[1]), 3),
                        'foot_offset_px': int(gb[3] - rb[3]), 'ok': iou >= min_iou})
            o = overlay[r * cell:(r + 1) * cell, c * cell:(c + 1) * cell]
            o[ref & ~got] = (0, 220, 255, 255); o[got & ~ref] = (255, 40, 40, 255); o[ref & got] = (235, 235, 235, 255)
            if snap:
                m = Image.fromarray((ref * 255).astype(np.uint8)).resize((cw, ch), Image.NEAREST)
                m = m.filter(ImageFilter.MaxFilter(2 * max(1, round(cw / cell)) + 1))
                arr = np.array(part); arr[..., 3] = (arr[..., 3] * (np.array(m) > 0)).astype(np.uint8)
                snapped.paste(Image.fromarray(arr), (c * cw, r * ch))
    stem = str(Path(sheet).with_suffix(''))
    with open(stem + '-conformance.csv', 'w', newline='') as f:
        w = csv.DictWriter(f, res[0].keys()); w.writeheader(); w.writerows(res)
    Image.fromarray(overlay).resize((C * cell * 4, R * cell * 4), Image.NEAREST).save(stem + '-overlay.png')
    summary = {'base': name, 'clip': clip, 'cells': len(res), 'failed': sum(not x['ok'] for x in res),
               'mean_iou': round(float(np.mean([x['iou'] for x in res])), 3),
               'worst': sorted(res, key=lambda x: x['iou'])[:8]}
    Path(stem + '-conformance.json').write_text(json.dumps(summary, indent=2))
    if snap: snapped.save(snap)
    print(json.dumps({k: summary[k] for k in ('cells', 'failed', 'mean_iou')}))


# ---------------------------------------------------------------- new poses modelled on portraits
# Remake-only field-sprite poses (the original game has none). One kit per character:
# id, portrait variant, description, views (direction rows of the bank: 1 front, 0 side, 3 back).
POSE_KITS = {
    'nico': dict(bank='niko', portrait='Nico', name='Nico', poses=[
        ('wave', 0, 'cheerful wave: right hand raised high, palm open; left hand on the hip; slight lean', [1, 0]),
        ('shy', 1, 'shy: both gloved hands clasped low in front, shoulders forward, head slightly down', [1, 0]),
        ('parcel', 2, 'delivery: carrying a cardboard parcel (red target mark) against her side with both arms', [1, 0, 3]),
        ('think', 3, 'thinking: index finger on the chin, other arm across the waist, head tilted', [1, 0]),
        ('pout', 4, 'annoyed pout: arms straight down and stiff, fists closed, eyes half-closed', [1, 0]),
        ('playful', 5, 'playful: leaning to one side, both hands holding something behind her hip', [1, 0]),
        ('look_back', 7, 'over-the-shoulder: back to the camera, head turned back, one hand waving at shoulder height', [3]),
    ], identity='green curly twin buns, blue-white headband and collar with zigzag trim, white crop top and shorts, '
                'brown belt, white gloves with blue-white cuffs, yellow socks, blue shoes.'),
    'selfi': dict(bank='selfy_equipped', portrait='Selfi', name='Selfi', poses=[
        ('hand_hip', 1, 'confident: left hand on the hip, weight on one leg, right hand holding the staff upright '
                        'beside her (portrait 1; portrait 0 is the same pose without the hat)', [1, 0, 3]),
        ('coy', 3, 'coy: right gloved index finger touching her lips/chin, head slightly tilted, staff resting in the '
                   'crook of the left arm (portrait 3; portrait 2 is the same gesture without the hat)', [1, 0]),
        ('giggle', 4, 'giggling: right hand covering her mouth, eyes closed in a smile, left arm out to the side holding '
                      'the staff, shoulders lifted (portrait 4)', [1, 0]),
    ], identity='tall lilac witch hat with a gold band, long wavy blue hair, lilac cape with a gold bell at the collar, '
                'pink knit crop top, lilac skirt with a gold belt, white gloves, and her staff (crescent top with the '
                'orb) as in the current HD field sprite. The portraits show her without staff and partly without hat: '
                'keep the hat and the staff of the field sprite.'),
    'patty': dict(bank='paty', portrait='Patty', name='Patty', poses=[
        ('hands_behind', 0, 'sweet: both hands clasped behind her back, chest forward, small smile, slight head tilt '
                            '(portrait 0)', [1, 0, 3]),
        ('hand_hip', 1, 'sassy: one hand on the hip, body turned three-quarters, chin up, other arm relaxed '
                        '(portraits 1-2)', [1, 0]),
        ('cheeks', 3, 'daydreaming: both hands cupping her cheeks, elbows in, head tilted, eyes soft (portrait 3)', [1, 0]),
    ], identity='pink hair in a big curled ponytail with a gold tie and a loose side lock, red-and-white striped '
                'dress, white apron with lace edge, yellow sash with a big bow at the back, long white gloves, white '
                'socks and pink shoes, as in the current HD field sprite. '
                'The fur muff in portraits 1-2 is not part of the field outfit: leave it out.'),
    'mia': dict(bank='mia', portrait='Miya', name='Mia', poses=[
        ('clasp', 0, 'shy: both hands clasped together at her chest, shoulders drawn in, body turned a little, soft '
                     'smile (portraits 0-1)', [1, 0]),
        ('excited', 2, 'excited: palms pressed together under her chin, mouth open in a happy smile, eyes shining '
                       '(portraits 2-3)', [1, 0]),
        ('bow', 4, 'leaning forward from the waist with both hands on her knees, looking up (portraits 4-5); she is '
                   'shorter here, feet stay on the line', [1, 0]),
    ], identity='long straight green hair with the orange hair clip, round glasses, long blue dress with puffed '
                'sleeves and a white collar, dark shoes, as in the current HD field sprite (keep the glasses: the swirl/no-glasses '
                'faces of the portraits are expressions, not costume changes). Her red book (at her side in the idle) '
                'is left out of these poses, or tucked under an arm when the hands are free.'),
    'vivian': dict(bank='vivian', portrait='Vivian', name='Vivian', poses=[
        ('hands_behind', 0, 'confident: both hands clasped behind her back, chest forward, chin up, warm smile '
                            '(portraits 0-1)', [1, 0, 3]),
        ('cheeks', 'VivianRetail_variant2_frame0.png', 'dreamy: chin resting on both hands, elbows in, head tilted '
                                                        '(portrait 2)', [1, 0]),
        ('dance', 'VivianRetail_variant4_frame0.png', 'dance: both arms raised and crossed above the head, hip pushed '
                                                       'to one side, one knee bent (portrait 4)', [1, 0]),
    ], identity='pink curled bob hair with big gold earrings, grey jacket with gold buttons over a pink dress with '
                'zigzag pattern, dark tights, as in the current HD field sprite.'),
    'cherrl': dict(bank='cheril_window', portrait='Cherrl', name='Cherrl (shawl)', poses=[
        ('cheek', 1, 'shy: one hand resting against her cheek, head tilted, the other hand holding the shawl '
                     '(portrait 1)', [1, 0]),
        ('chappy', 0, 'hugging her grey rabbit plush Chappy against her chest with both arms, cheek leaning on it '
                      '(portrait 0)', [1, 0]),
    ], identity='field outfit of the current HD sprite (cheril_window): short curly blonde hair, plain green '
                'shawl wrapped over her shoulders, white socks, brown shoes. The portraits draw the shawl plaid: '
                'keep the plain green of the sprite.'),
    'cherrl_nurse': dict(bank='cheril', portrait='Cherrl', name='Cherrl (nurse)', poses=[
        ('clasp', 8, 'caring: both hands holding a folded white cloth against her chest, gentle smile '
                     '(portraits 7-8)', [1, 0, 3]),
    ], identity='nurse outfit of the current HD sprite (cheril): tall white cap, short curly blonde hair, grey '
                'collar, green dress, grey shoes (no apron).'),
    'fur': dict(bank='far', portrait='Fur', name='Fur', poses=[
        ('polite', 0, 'polite: both gloved hands clasped at her waist in front, upright, calm smile (portrait 0)',
         [1, 0, 3]),
        ('candy', 1, 'holding a round lollipop up near her mouth, the other hand at her chest (portrait 1)', [1, 0]),
        ('troubled', 2, 'troubled: one hand on her forehead, head lowered, the other arm hanging (portrait 2)', [1, 0]),
        ('chin', 3, 'thinking: gloved hand at her chin, the other arm across her waist (portrait 3)', [1, 0]),
        ('heart', 4, 'touched: both hands pressed over her chest, shoulders up, happy (portrait 4)', [1, 0]),
    ], identity='field outfit of the current HD sprite: short orange-red bob hair, short orange tunic with a belt, '
                'dark grey leggings and grey boots. The portraits show her shop dress (yellow gown, red capelet): '
                'take only the gesture, keep the field outfit.'),
    'weedy': dict(bank='wedy', portrait='Weedy', name='Weedy', poses=[
        ('hands_behind', 0, 'cheeky: hands behind her back, leaning forward, head tilted, big smile (portrait 0)',
         [1, 0, 3]),
        ('book', 1, 'holding the big brown Monster Book with both hands in front of her, showing it off (portrait 1)',
         [1, 0]),
    ], ref_frames={'front': 0, 'side': 1, 'back': 2},  # her idle clip skips; these are her standing cels
        identity='light blue hair tied up in a tall topknot with a stick and a bell, yellow dress with white apron '
                 'and brown shoulder straps, brown shoes, as in the current HD field sprite.'),
    'wreath': dict(bank='rees', portrait='Wreath', name='Wreath', dirs={'front': 2, 'side': 0, 'back': 6}, poses=[
        ('polite', 0, 'gentle: both hands clasped low in front of her, calm smile (portrait 0)', [2, 0, 6]),
        ('hand_chest', 1, 'one hand resting on her chest, the other at her waist, soft smile (portrait 1; she is not '
                          'pregnant in the field sprite)', [2, 0]),
        ('sad', 2, 'grieving: eyes closed, head bowed, one hand clutching at her chest (portrait 2)', [2, 0]),
    ], identity='dark blue hair in buns with side curls, white long-sleeved blouse with a light blue pinafore dress, '
                'as in the current HD field sprite (8-direction bank: front = direction 2, side = 0, back = 6).'),
}


def _kit_bank(kit):
    data = json.loads((RES / f"Reimagined/Town/Residents/Retail/{kit['bank']}.json").read_text(encoding='utf-8'))
    hd = Image.open(ROOT / f"Validation/HdMove/Originals/Town/Residents/Retail/{kit['bank']}.png").convert('RGBA')
    cl = Image.open(RES / f"Town/Residents/Retail/{kit['bank']}.png").convert('RGBA')
    return data, hd, cl


def _pose_measure(img):
    a = np.array(img)[..., 3] >= 128
    ys, xs = np.where(a)
    return {'top': int(ys.min()), 'bottom': int(ys.max()) + 1, 'height': int(ys.max() - ys.min() + 1),
            'width': int(xs.max() - xs.min() + 1)}


def make_poses(name):
    kit = POSE_KITS[name]
    poses = kit['poses']
    out = OUT / name / 'new-poses'
    out.mkdir(parents=True, exist_ok=True)
    data, hd, cl = _kit_bank(kit)
    cell, cols = data['cellSize'], data['columns']
    idle = {d: data['clips'][0]['directions'][d]['frames'][0] for d in range(4)}
    default_py = data['pivotY'] - data.get('groundingPixels', 0) / cell
    pivots = data.get('framePivots') or []
    scales = data.get('frameScales') or []

    def pivot_of(i):
        pv = pivots[i] if i < len(pivots) else {'x': data['pivotX'], 'y': default_py}
        return pv['x'] * cell, (1 - pv['y']) * cell

    def shown_cell(i):
        """The idle cel as the game shows it: frameScales scales it around its pivot, and the pivot is
        moved to the kit's common foot row so every view shares one red line."""
        img = hd.crop(((i % cols) * cell, (i // cols) * cell, (i % cols + 1) * cell, (i // cols + 1) * cell))
        px, prow = pivot_of(i)
        s = scales[i] if i < len(scales) and scales[i] > 0 else 1.0
        if abs(s - 1) > 1e-4:
            big = img.resize((max(1, round(cell * s)), max(1, round(cell * s))), Image.LANCZOS)
            canvas = Image.new('RGBA', (cell, cell))
            canvas.alpha_composite(big, (round(px - px * s), round(prow - prow * s)))
            img = canvas
        return img, prow

    dirs = kit.get('dirs', {'front': 1, 'side': 0, 'back': 3})
    views = {dirs['front']: 'front', dirs['side']: 'side', dirs['back']: 'back'}
    idle = {d: data['clips'][0]['directions'][d]['frames'][0] for d in views}
    for view, frame in kit.get('ref_frames', {}).items():  # a standing cel when the idle clip moves a lot
        idle[dirs[view]] = frame
    shown = {d: shown_cell(idle[d]) for d in views}
    pivot_row = round(sum(r for _, r in shown.values()) / len(shown))
    ref = {}
    strip = Image.new('RGBA', (cell * 3, cell), (70, 90, 110, 255))
    for k, d in enumerate(views):
        img, prow = shown[d]
        shift = pivot_row - round(prow)
        if shift:
            moved = Image.new('RGBA', (cell, cell)); moved.alpha_composite(img, (0, shift)); img = moved
            shown[d] = (img, pivot_row)
        ref[views[d]] = _pose_measure(img)
        strip.alpha_composite(img, (k * cell, 0))
        ImageDraw.Draw(strip).line([k * cell, pivot_row, (k + 1) * cell, pivot_row], fill=(255, 60, 60, 255), width=2)
    strip.save(out / 'identity-hd-idle-front-side-back.png')
    cs = cl.width // 8
    clstrip = Image.new('RGBA', (cs * 3, cs))
    for k, d in enumerate(views):
        i = idle[d]; clstrip.alpha_composite(cl.crop(((i % 8) * cs, (i // 8) * cs, (i % 8 + 1) * cs, (i // 8 + 1) * cs)), (k * cs, 0))
    Image.fromarray(scale2x(scale2x(scale2x(np.array(clstrip))))).save(out / 'identity-classic-idle-x8.png')
    portrait_dirs = [ROOT.parent / '_Redesigned assets/Portraits/Accepted',
                     ROOT / 'Validation/PortraitPngs/Reimagined/Portraits/Dialogue']

    def portrait_name(var):
        return var if isinstance(var, str) else f"{kit['portrait']}_variant{var}_frame0.png"

    def portrait_path(var):
        for folder in portrait_dirs:
            if (folder / portrait_name(var)).exists(): return folder / portrait_name(var)
        return portrait_dirs[0] / portrait_name(var)

    W = 360
    rows = (len(poses) + 3) // 4
    pc = Image.new('RGBA', (W * min(4, len(poses)), int(W * 1.5) * rows), (60, 70, 60, 255)); dr = ImageDraw.Draw(pc)
    for k, (pid, var, desc, _) in enumerate(poses):
        path = portrait_path(var)
        if not path.exists(): continue
        im = Image.open(path).convert('RGBA'); im.thumbnail((W, int(W * 1.5)))
        x, y = (k % 4) * W, (k // 4) * int(W * 1.5)
        pc.alpha_composite(im, (x, y)); dr.text((x + 4, y + 4), f"{pid} <- {portrait_name(var)}", fill='yellow')
        Image.open(path).save(out / f'portrait-{pid}.png')
    pc.save(out / 'portraits-contact.png')
    order = [dirs['front'], dirs['side'], dirs['back']]
    lab = Image.new('RGBA', (cell * 3, cell * len(poses)), (70, 90, 110, 255)); dl = ImageDraw.Draw(lab)
    for r, (pid, var, desc, vs) in enumerate(poses):
        for c, dview in enumerate(order):
            x0, y0 = c * cell, r * cell
            dl.rectangle([x0, y0, x0 + cell - 1, y0 + cell - 1], outline=(255, 255, 255, 80))
            if dview not in vs:
                dl.line([x0, y0, x0 + cell, y0 + cell], fill=(255, 255, 255, 40)); continue
            g = np.array(shown[dview][0]); g[..., 3] = (g[..., 3] * 0.28).astype(np.uint8)
            lab.alpha_composite(Image.fromarray(g), (x0, y0))
            m = ref[views[dview]]
            dl.line([x0, y0 + pivot_row, x0 + cell, y0 + pivot_row], fill=(255, 60, 60, 255), width=2)
            dl.line([x0, y0 + m['top'], x0 + cell, y0 + m['top']], fill=(255, 220, 60, 200), width=1)
            dl.text((x0 + 4, y0 + 2), f'{pid} / {views[dview]}', fill='white')
    lab.save(out / 'template-labelled.png')
    headroom = min(m['top'] for m in ref.values())
    plan = {'character': kit['name'], 'bank': kit['bank'], 'cell': cell, 'pivotRow': pivot_row,
            'pixelsPerUnitScale': data.get('pixelsPerUnitScale'),
            'sheetLayout': 'rows = poses in this order, columns = front, side (facing screen-left), back; '
                           'cells not requested stay transparent',
            'idleMeasure': ref,
            'poses': [{'id': pid, 'portrait': portrait_name(v), 'description': d,
                       'views': [views[x] for x in vs]} for pid, v, d, vs in poses]}
    (out / 'pose-plan.json').write_text(json.dumps(plan, indent=2))
    sheet_size = f'{cell * 3}x{cell * len(poses)}'
    lines = '\n'.join(f"| {k} | `{pid}` | {portrait_name(v)} | {', '.join(views[x] for x in vs)} | {d} |"
                      for k, (pid, v, d, vs) in enumerate(poses))
    head_rule = (f"- The idle's head is only {headroom} px below the top of the {cell} px cell: raised hands go beside "
                 "the head, never above it, or they are cut off. Nothing may cross the cell edges."
                 if headroom < 24 else
                 f"- Headroom above the idle is {headroom} px; nothing may cross the cell edges.")
    (out / 'README-GPT.md').write_text(f"""# {kit['name']}: new HD poses modelled on her portraits

Base for NEW field-sprite poses (the original game has no such frames). Generated by
`python Tools/hd_frame_base.py poses {name}`. Identity and scale come from the current HD sprite
(`identity-hd-idle-front-side-back.png`, shown at its in-game scale) and the original
(`identity-classic-idle-x8.png`); the pose comes from the portrait. The portraits are close-ups: translate the
gesture to the full-body chibi field proportions, do not copy the portrait's body proportions.

## Sheet to produce
One PNG, **{sheet_size} px**, cell **{cell} px**, transparent background. Rows = poses in the table order,
columns = front, side (facing screen-left, it is mirrored for the right), back. Leave cells that are not
requested empty. `template-labelled.png` shows the grid with a faint ghost of the idle in each requested cell:
red line = feet (pivot, row {pivot_row}), yellow line = top of the head in the idle.

| row | id | portrait | views | pose |
|---|---|---|---|---|
{lines}

## Rules
- Same character as the HD sprite: {kit['identity']}
- Same scale: standing height within 6% of the idle of that view; feet on the red line. Leaning poses may be
  shorter but the feet stay on the line.
{head_rule}
- One pose per cell, no text, no borders, no ground shadow, mirror-safe (no lettering or one-sided logo).
- Generate one row at a time, attaching the identity strip, the portrait and the row of `template-labelled.png`.

## Check
`python Tools/hd_frame_base.py posecheck {name} <sheet.png>` reports per cell the height ratio to the idle of the
same view, the foot row offset and the width; target: |height-1| <= 0.06, |foot| <= 4 px.
""", encoding='utf-8')
    print(json.dumps({'out': str(out.relative_to(ROOT)), 'poses': len(poses), 'sheet': sheet_size,
                      'pivotRow': pivot_row, 'headroom': headroom}))


def posecheck(name, sheet):
    plan = json.loads((OUT / name / 'new-poses/pose-plan.json').read_text())
    cell, pivot_row = plan['cell'], plan['pivotRow']
    order = ['front', 'side', 'back']
    img = Image.open(sheet).convert('RGBA')
    k = img.width / (cell * 3)
    img = img.resize((cell * 3, int(round(img.height / k))), Image.LANCZOS)
    res = []
    for r, pose in enumerate(plan['poses']):
        for c, v in enumerate(order):
            if v not in pose['views']: continue
            a = np.array(img.crop((c * cell, r * cell, (c + 1) * cell, (r + 1) * cell)))[..., 3] >= 128
            if not a.any():
                res.append({'pose': pose['id'], 'view': v, 'missing': True, 'ok': False}); continue
            ys, xs = np.where(a); ref = plan['idleMeasure'][v]
            h = int(ys.max() - ys.min() + 1)
            item = {'pose': pose['id'], 'view': v, 'height_ratio': round(h / ref['height'], 3),
                    'foot_offset_px': int(ys.max() + 1 - pivot_row), 'width_ratio': round((xs.max() - xs.min() + 1) / ref['width'], 3)}
            item['ok'] = abs(item['height_ratio'] - 1) <= 0.06 and abs(item['foot_offset_px']) <= 4
            res.append(item)
    out = str(Path(sheet).with_suffix('')) + '-posecheck.json'
    Path(out).write_text(json.dumps(res, indent=2))
    print(json.dumps({'cells': len(res), 'failed': sum(not x['ok'] for x in res)}), '->', out)


def main():
    ap = argparse.ArgumentParser(); sub = ap.add_subparsers(dest='cmd', required=True)
    sub.add_parser('list')
    g = sub.add_parser('guides'); g.add_argument('base'); g.add_argument('--scale', type=int, default=8)
    k = sub.add_parser('check'); k.add_argument('base'); k.add_argument('clip'); k.add_argument('sheet')
    k.add_argument('--snap'); k.add_argument('--min-iou', type=float, default=0.80)
    p = sub.add_parser('poses'); p.add_argument('base', choices=list(POSE_KITS))
    q = sub.add_parser('posecheck'); q.add_argument('base', choices=list(POSE_KITS)); q.add_argument('sheet')
    a = ap.parse_args()
    if a.cmd == 'list':
        for n, c in BASES.items(): print(n, '-', c['title'])
    elif a.cmd == 'guides': guides(a.base, a.scale)
    elif a.cmd == 'check': check(a.base, a.clip, a.sheet, a.min_iou, a.snap)
    elif a.cmd == 'poses': make_poses(a.base)
    else: posecheck(a.base, a.sheet)


if __name__ == '__main__':
    main()
