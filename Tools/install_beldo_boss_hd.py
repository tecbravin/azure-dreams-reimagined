"""Pack completed, silhouette-checked Beldo special-form art. Refuses partial installation.

Generated art: ArtExperiments/BeldoArmHD/registered, native layout: Tower/Retail/Beldo/Boss.
No native pixels, frame IDs, clips, ticks or pivots are rewritten.
"""
import argparse
import copy
import gzip
import hashlib
import json
import shutil
import uuid
from pathlib import Path
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
WORK = ROOT / 'ArtExperiments/BeldoArmHD'
BASE = ROOT / 'ArtExperiments/HDBase/beldo_arm'
RES = ROOT / 'Assets/AzureDreams/Resources'
KEY = 'Tower/Retail/Beldo/BossHD'

def main(install):
    native_path = RES / 'Tower/Retail/Beldo/Boss.json'
    native = json.loads(native_path.read_text(encoding='utf-8'))
    source = json.loads((BASE / 'layout.json').read_text(encoding='utf-8'))
    required = sorted({c['frame'] for s in source['sheets'] for c in s['cells']})
    art, checks = {}, []
    for frame in required:
        path = WORK / 'registered' / f'f{frame:03}.png'
        row = dict(frame=frame, present=path.exists(), passed=False)
        if path.exists():
            ref = Image.open(BASE / 'frames' / f'f{frame:03}_smooth.png').convert('RGBA')
            image = Image.open(path).convert('RGBA')
            a, b = np.asarray(ref)[...,3] >= 128, np.asarray(image)[...,3] >= 128
            assert a.shape == b.shape, frame
            iou = float((a & b).sum() / (a | b).sum())
            row.update(iou=round(iou,4), passed=iou >= .8)
            yy, xx = np.where(a)
            cel = native['frames'][frame]
            # Guide bbox is the exact native rectangle (eight times larger), not an artistic crop.
            box = (int(xx.min()), int(yy.min()), int(xx.max()+1), int(yy.max()+1))
            assert box[2]-box[0] == cel['w']*8 and box[3]-box[1] == cel['h']*8, frame
            art[frame] = image.crop(box).resize((cel['w']*4, cel['h']*4), Image.Resampling.LANCZOS)
        checks.append(row)
    report = dict(required=len(required), passed=sum(r['passed'] for r in checks), frames=checks)
    (WORK / 'install-coverage.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
    print(json.dumps(dict(required=len(required), passed=report['passed'],
        missing=[r['frame'] for r in checks if not r['present']],
        failed=[r['frame'] for r in checks if r['present'] and not r['passed']])))
    if not install:
        return
    assert all(r['passed'] for r in checks), 'Full conforming art is required before --install'
    referenced = {i for c in native['clips'] if c['name'] != 'stand0'
                  for direction in c['directions'] for i in direction['frames']}
    assert referenced == set(required), 'HD guide coverage no longer matches native clips'
    width, gap, x, y, row_height = 4096, 4, 4, 4, 0
    positions = {}
    for frame in required:
        image = art[frame]
        if x + image.width + gap > width:
            x, y, row_height = gap, y + row_height + gap, 0
        positions[frame] = (x,y)
        x += image.width+gap
        row_height = max(row_height,image.height)
    height = ((y+row_height+gap+3)//4)*4
    assert height <= 4096, height
    atlas = Image.new('RGBA',(width,height))
    data = copy.deepcopy(native)
    data['pixelsPerUnit'] *= 4
    data['authoredFrames'] = required
    for frame, cel in enumerate(data['frames']):
        if frame not in art:
            cel.update(x=0,y=0,w=1,h=1)
            continue
        image, (px,py) = art[frame], positions[frame]
        atlas.paste(image,(px,py))
        cel.update(x=px,y=height-py-image.height,w=image.width,h=image.height)
    assert data['clips'] == native['clips']
    atlas.save(WORK / 'BossHD.png')
    from build_streamed_hd_art import bleed, encode_chain
    pixels = np.asarray(atlas).copy()
    pixels[pixels[...,3] < 32] = 0
    raw = encode_chain(np.ascontiguousarray(np.flipud(bleed(pixels))),0)
    blob = ROOT / 'Assets/StreamingAssets/HdArt' / (KEY+'.dxt5z')
    metadata = RES / 'Reimagined' / (KEY+'.json')
    manifest = RES / 'Reimagined/hd_streamed.txt'
    for path in (blob,metadata,manifest):
        before = WORK / 'Before' / path.relative_to(ROOT)
        if path.exists() and not before.exists():
            before.parent.mkdir(parents=True,exist_ok=True)
            shutil.copy2(path,before)
        path.parent.mkdir(parents=True,exist_ok=True)
    blob.write_bytes(gzip.compress(raw,compresslevel=6,mtime=0))
    metadata.write_text(json.dumps(data,indent=2)+'\n',encoding='utf-8')
    for path in (blob,metadata):
        meta = Path(str(path)+'.meta')
        if not meta.exists():
            importer = 'TextScriptImporter' if path == metadata else 'DefaultImporter'
            meta.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\n'+importer+
                ':\n  externalObjects: {}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n',encoding='utf-8')
    lines = [line for line in manifest.read_text(encoding='utf-8-sig').splitlines()
             if not line.startswith(KEY+'\t')]
    lines.append(f'{KEY}\t{width}\t{height}\t0\t1\t1\t0')
    manifest.write_text('\n'.join(sorted(lines))+'\n',encoding='utf-8')
    print(json.dumps(dict(installed=str(blob), dimensions=[width,height], bytes=blob.stat().st_size,
        nativeLayoutHash=hashlib.sha256(native_path.read_bytes()).hexdigest())))

if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--install',action='store_true')
    main(parser.parse_args().install)
