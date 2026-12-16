"""Install imagegen slot81 art, registered to its fifteen original silhouettes.

Source: TOWN.BIN initializer 0x47e18, tables 0x800d52b4/0x800d52bc.
Generation, prompts and review: ArtExperiments/Slot81HD. No silhouette masking,
inpainting or generated animation: only alpha threshold, scale and translation.
Use the project's ArtExperiments/HDBase/python-deps and Tools on PYTHONPATH.
"""
import argparse
import gzip
import hashlib
import json
import shutil
import uuid
from pathlib import Path

import numpy as np
from PIL import Image
from install_patty_hd import split

PROJECT = Path(__file__).resolve().parents[1]
WORK = PROJECT / 'ArtExperiments/Slot81HD'
RES = PROJECT / 'Assets/AzureDreams/Resources'
KEY = 'Town/Residents/Retail/slot81'
# Registration to the original alpha only. No mesh or silhouette clipping.
# Width/height factors and subpixel translations in an 8x native guide.
REGISTRATION = [
    (1, .98, 0, 0), (1.05, .96, 0, 0), (1.05, 1, 0, 0),
    (1.05, 1, 0, 4), (1.1, .98, 0, 0), (182/184, 436/432, -3, 3),
    (.95, .98, 0, 0), (.95, 1, -4, 0), (.95, .98, -4, 0),
    (.95, 1, 0, 0), (1, .96, 0, 0), (1.025, .96, 0, 4),
    (1, .98, 0, 0), (1.05, .96, 0, 0), (1, .96, 0, 0),
]


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def metadata(path):
    sidecar = Path(str(path) + '.meta')
    if not sidecar.exists():
        sidecar.write_text('fileFormatVersion: 2\nguid: ' + uuid.uuid4().hex +
                          '\nTextScriptImporter:\n  externalObjects: {}\n  userData: '\
                          '\n  assetBundleName: \n  assetBundleVariant: \n', encoding='utf-8')


def backup(path):
    dest = WORK / 'Before' / path.relative_to(PROJECT)
    if path.exists() and not dest.exists():
        dest.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(path, dest)


def prepare(source=None):
    raw = WORK / 'raw/selected.png'
    raw.parent.mkdir(parents=True, exist_ok=True)
    if source:
        image = Image.open(source).convert('RGBA')
        pixels = np.asarray(image).copy()
        pixels[pixels[..., 3] < 32] = 0
        Image.fromarray(pixels).save(raw)
        (WORK / 'source.json').write_text(json.dumps(dict(
            source=str(Path(source).resolve()), sha256=digest(Path(source)),
            method='built-in image_gen; technical alpha<32 cleanup only'), indent=2)+'\n')
    generated, _ = split(raw, 3, 5, 15)
    original = Image.open(RES / (KEY + '.png')).convert('RGBA')
    data = json.loads((RES / (KEY + '.json')).read_text(encoding='utf-8'))
    frames, report, native_boxes = {}, [], []
    (WORK / 'frames').mkdir(exist_ok=True)
    for frame in range(15):
        ref = original.crop((frame % 8*64, frame // 8*64,
                             frame % 8*64+64, frame // 8*64+64))
        bounds = ref.getbbox()
        native_boxes.append(bounds)
        sx, sy, dx, dy = REGISTRATION[frame]
        width = round((bounds[2]-bounds[0])*8*sx)
        height = round((bounds[3]-bounds[1])*8*sy)
        left = round((bounds[0]+bounds[2])*4-width/2)+dx
        top = bounds[3]*8-height+dy
        image = generated[frame//5, frame%5].resize((width, height), Image.Resampling.LANCZOS)
        # Padding preserves complete ear tips, even when the original touches its cell edge.
        cel = Image.new('RGBA', (576, 576))
        assert min(left+32, top+32) > 0
        assert left+width+32 < 576 and top+height+32 < 576
        cel.paste(image, (left+32, top+32))
        compare = cel.crop((32,32,544,544)).resize((64,64), Image.Resampling.BOX)
        a = np.asarray(ref)[...,3] > 0
        b = np.asarray(compare)[...,3] >= 128
        iou = float((a & b).sum() / (a | b).sum())
        assert iou >= .8, (frame, iou)
        cel.save(WORK / 'frames' / f'f{frame:03}.png')
        frames[frame] = cel
        report.append(dict(frame=frame, iou=iou, passed=True,
                           registration=[width,height,left,top], nativeBounds=bounds))
    layout = json.loads((PROJECT/'ArtExperiments/HDBase/slot81/layout.json').read_text())
    for sheet in layout['sheets']:
        out = Image.new('RGBA',(sheet['cols']*512,sheet['rows']*512))
        for entry in sheet['cells']:
            out.paste(frames[entry['frame']].crop((32,32,544,544)),
                      (entry['col']*512,entry['row']*512))
        out.save(WORK / (sheet['clip']+'.png'))
    (WORK/'conformance.json').write_text(json.dumps(report,indent=2)+'\n')
    return frames, data, native_boxes, report


def install(frames, data, native_boxes, report):
    from build_streamed_hd_art import bleed, encode_chain
    from build_resident_visible_heights import dxt5_heights
    from fix_minigame_resident_grounding import measure
    before = {str(RES/(KEY+ext)):digest(RES/(KEY+ext)) for ext in ('.png','.json','.png.meta','.json.meta')}
    cell, scale = 324, 4.5  # 576px padded guide scaled to324; native64px art at4.5x.
    atlas = Image.new('RGBA',(cell*8,cell*2))
    for frame,image in frames.items():
        atlas.paste(image.resize((cell,cell),Image.Resampling.LANCZOS),(frame%8*cell,frame//8*cell))
    atlas.save(WORK/'slot81-HD.png')
    pixels = np.asarray(atlas).copy()
    pixels[pixels[...,3] < 32] = 0
    raw = encode_chain(np.ascontiguousarray(np.flipud(bleed(pixels))),1)
    bottoms = measure(raw,atlas.width,atlas.height,cell,15)
    hd = dict(data)
    hd.update(cellSize=cell,pixelsPerUnitScale=scale,groundingPixels=0,
              pivotY=.125,framePivots=[])
    # Preserve native vertical motion relative to the lowest foot of each view.
    # This deliberately does not normalize every cel to the floor.
    for frame,bottom in enumerate(bottoms):
        group = frame//5
        support = max(b[3] for b in native_boxes[group*5:group*5+5])
        lift = (support-native_boxes[frame][3])*scale
        hd['framePivots'].append(dict(x=.5,y=(bottom-.5-lift)/cell))
    blob = RES / 'BaseGameData' / (KEY+'.bytes')
    bank = RES / 'Reimagined' / (KEY+'.json')
    manifest = RES / 'Reimagined/hd_streamed.txt'
    for path in (blob,bank,manifest):
        backup(path)
        backup(Path(str(path)+'.meta'))
    blob.parent.mkdir(parents=True,exist_ok=True)
    blob.write_bytes(gzip.compress(raw,compresslevel=6,mtime=0))
    hd['frameOpaqueTopPixels'] = dxt5_heights(blob,cell,8,15)
    bank.write_text(json.dumps(hd,indent=2)+'\n',encoding='utf-8')
    metadata(blob)
    metadata(bank)
    lines = manifest.read_text(encoding='utf-8-sig').splitlines()
    lines = [line for line in lines if not line.startswith(KEY+'\t')]
    lines.append(f'{KEY}\t{atlas.width}\t{atlas.height}\t1\t2\t1\t0\t0')
    manifest.write_text('\n'.join(sorted(lines))+'\n',encoding='utf-8')
    # Existing manifest exporter uses these sidecars; keep future rebuilds coherent.
    info = PROJECT / 'Validation/HdMove/Info' / (KEY+'.dxt5z.info')
    info.parent.mkdir(parents=True,exist_ok=True)
    info.write_text(f'{atlas.width}\t{atlas.height}\t1\t2\t1\t0',encoding='utf-8')
    assert all(digest(Path(path))==value for path,value in before.items()), 'Classic changed'
    assert hd['clips']==data['clips'] and hd['ticksPerSecond']==data['ticksPerSecond']
    result=dict(frames=15,conformanceMin=min(r['iou'] for r in report),
                dimensions=[atlas.width,atlas.height],blobBytes=blob.stat().st_size,
                nativeHashes=before,nativeClipsPreserved=True,localBasePackage=True)
    (WORK/'result.json').write_text(json.dumps(result,indent=2)+'\n')
    print(json.dumps(result))


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--source',type=Path)
    parser.add_argument('--install',action='store_true')
    args=parser.parse_args()
    prepared=prepare(args.source)
    if args.install:
        install(*prepared)
    else:
        print(json.dumps(dict(frames=15,minimumIoU=min(r['iou'] for r in prepared[-1]))))
