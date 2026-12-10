"""Calibrate Patty HD locomotion size, torso axis and floor contact in JSON only.

The streamed pixels, native clips/timing and portrait pose frames stay untouched.
Uses the actual compressed alpha, not an obsolete source PNG. Run once; the
frozen Before JSON makes subsequent runs deterministic.
"""
import gzip
import hashlib
import json
import shutil
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw
from install_resident_new_poses_hd import decode
from fix_minigame_resident_grounding import measure

P = Path(__file__).resolve().parents[1]
W = P / 'ArtExperiments/PattyWalkAlignment'
META = P / 'Assets/AzureDreams/Resources/Reimagined/Town/Residents/Retail/paty.json'
BLOB = P / 'Assets/StreamingAssets/HdArt/Town/Residents/Retail/paty.dxt5z'


def main():
    W.mkdir(exist_ok=True)
    before = W / 'paty-before.json'
    if not before.exists():
        shutil.copy2(META, before)
    old = json.loads(before.read_text())
    data = json.loads(META.read_text())
    assert data['clips'] == old['clips'] and data['frameCount'] == 43
    raw = gzip.decompress(BLOB.read_bytes())
    atlas = decode(raw, 2592, 1944, False)
    cell = data['cellSize']
    feet = measure(raw, 2592, 1944, cell, data['frameCount'])
    cels = []
    stats = []
    for i in range(data['frameCount']):
        im = atlas.crop((i % 8 * cell, i // 8 * cell, (i % 8 + 1) * cell, (i // 8 + 1) * cell))
        a = np.asarray(im)[..., 3]
        yy, _ = np.where(a >= 128)
        top = int(yy.min())
        height = int(yy.max()) - top + 1
        # Central torso band excludes the ponytail and the alternating feet.
        y0, y1 = round(top + height * .48), round(top + height * .64)
        _, xx = np.where(a[y0:y1] >= 128)
        stats.append((height, float(np.median(xx))))
        cels.append(im)
    clips = {c['key']: c for c in data['clips']}
    changed = set()
    metrics = []
    for d in (0, 1, 3):  # Right uses the same mirrored side frames.
        ref = clips['idle']['directions'][d]['frames'][0]
        target_height = stats[ref][0] * old['frameScales'][ref]
        target_axis = (stats[ref][1] - old['framePivots'][ref]['x'] * cell) * old['frameScales'][ref]
        ids = sorted(set(clips['walk']['directions'][d]['frames'] + clips['idle']['directions'][d]['frames']))
        for i in ids:
            height, axis = stats[i]
            scale = target_height / height
            data['frameScales'][i] = scale
            # Preserve the idle's torso position; remove spurious per-cel sideways shifts.
            # feet[] is measured bottom-up, as expected by Sprite.Create's pivot.
            data['framePivots'][i] = {'x': (axis - target_axis / scale) / cell,
                                     'y': (feet[i] - .5 / scale) / cell}
            changed.add(i)
            metrics.append({'frame': i, 'direction': d, 'scale': scale,
                            'heightBefore': height * old['frameScales'][i],
                            'heightAfter': height * scale,
                            'clearanceBefore': (feet[i] - cell * old['framePivots'][i]['y']) * old['frameScales'][i],
                            'clearanceAfter': (feet[i] - cell * data['framePivots'][i]['y']) * scale})
    for i in set(range(data['frameCount'])) - changed:
        assert data['frameScales'][i] == old['frameScales'][i]
        assert data['framePivots'][i] == old['framePivots'][i]
    assert {k:v for k,v in data.items() if k not in ('frameScales','framePivots')} == {
        k:v for k,v in old.items() if k not in ('frameScales','framePivots')}
    assert all(abs(m['clearanceAfter'] - .5) < 1e-8 for m in metrics)
    for label, bank in [('before', old), ('after', data)]:
        out = Image.new('RGB', (8 * 220, 4 * 290), (70,80,75))
        draw = ImageDraw.Draw(out)
        animation = []
        for d, sequence in enumerate(clips['walk']['directions']):
            for j, i in enumerate(sequence['frames']):
                sc = bank['frameScales'][i]; pv = bank['framePivots'][i]
                im = cels[i].resize((round(cell*sc),round(cell*sc)), Image.Resampling.LANCZOS)
                x = j*220+110-round(pv['x']*cell*sc)
                y = d*290+255-round((1-pv['y'])*cell*sc)
                out.paste(im,(x,y),im)
                draw.text((j*220,d*290+2), str(i), fill='white')
            draw.line((0,d*290+255,8*220-1,d*290+255),fill='yellow')
        out.save(W / f'walk-{label}.png')
        for j in range(8):
            panel = Image.new('RGB',(4*220,290),(70,80,75))
            for d in range(4):
                panel.paste(out.crop((j*220,d*290,(j+1)*220,(d+1)*290)),(d*220,0))
            animation.append(panel)
        animation[0].save(W/f'walk-{label}.gif',save_all=True,append_images=animation[1:],duration=100,loop=0)
    META.write_text(json.dumps(data,indent=2)+'\n',encoding='utf-8')
    result = dict(passed=True,changedFrames=sorted(changed),metrics=metrics,
                  newPoseFramesPreserved=list(range(36,43)),pixelsAndClipsUnchanged=True,
                  blobSha256=hashlib.sha256(BLOB.read_bytes()).hexdigest(),editor='pending')
    (W/'result.json').write_text(json.dumps(result,indent=2))
    print(json.dumps({k:v for k,v in result.items() if k!='metrics'}))


if __name__ == '__main__':
    main()
