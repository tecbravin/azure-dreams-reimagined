"""Pack silhouette-guided Nico's father art; preserve retail frame IDs and timing.

Input instructions: ArtExperiments/HDBase/nikotiti/README-GPT.md.
Run without --install to prepare/review; --install requires all 21 conforming cells.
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

P = Path(__file__).resolve().parents[1]
WORK = P / 'ArtExperiments/NikotitiHD'
BASE = P / 'ArtExperiments/HDBase/nikotiti'
RES = P / 'Assets/AzureDreams/Resources'
KEY = 'Town/Residents/Retail/nikotiti'

def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def box(image):
    yy, xx = np.where(np.asarray(image)[..., 3] >= 128)
    if not len(xx):
        raise ValueError('Empty generated cell')
    return int(xx.min()), int(yy.min()), int(xx.max()+1), int(yy.max()+1)

def prepare():
    layout = json.loads((BASE / 'layout.json').read_text(encoding='utf-8'))
    native = Image.open(RES / (KEY+'.png')).convert('RGBA')
    frames, report = {}, []
    (WORK / 'frames').mkdir(exist_ok=True)
    for sheet in layout['sheets']:
        for direction in (0, 1, 3):
            raw = WORK / 'raw' / f"{sheet['clip']}-d{direction}.png"
            if not raw.exists():
                continue
            image = Image.open(raw).convert('RGBA')
            cells = sorted((c for c in sheet['cells'] if c['row'] == direction), key=lambda c:c['col'])
            for c in cells:
                frame, col = c['frame'], c['col']
                if frame in frames:  # Walk deliberately reuses the exact accepted idle cel.
                    continue
                override = WORK / 'raw' / f'f{frame:03}.png'
                part = Image.open(override).convert('RGBA') if override.exists() else image.crop(
                    (round(col*image.width/sheet['cols']), 0,
                     round((col+1)*image.width/sheet['cols']), image.height))
                ref = Image.open(BASE / 'frames' / f'f{frame:03}_smooth.png').convert('RGBA')
                target = box(ref)
                width, height = target[2]-target[0], target[3]-target[1]
                px, py = target[:2]
                if frame == 7:
                    # Small registration correction to the generated trailing-step cel:
                    # +3% height, half a native texel right/up. No silhouette clipping/painting.
                    height = round(height*1.03)
                    px += 4
                    py = target[3]-height-4
                part = part.crop(box(part)).resize((width, height), Image.Resampling.LANCZOS)
                out = Image.new('RGBA', (512, 512))
                out.paste(part, (px,py))
                # Same measurement as hd_frame_base.check: original 64px alpha > 0,
                # versus HD downsampled with BOX then thresholded at 128.
                original = native.crop((frame%8*64, frame//8*64, (frame%8+1)*64, (frame//8+1)*64))
                a = np.asarray(original)[..., 3] > 0
                b = np.asarray(out.resize((64,64), Image.Resampling.BOX))[..., 3] >= 128
                iou = float((a & b).sum()/(a | b).sum())
                frames[frame] = out
                out.save(WORK / 'frames' / f'f{frame:03}.png')
                report.append(dict(frame=frame, clip=sheet['clip'], direction=direction, iou=round(iou, 4),
                                   passed=iou>=.8, source=override.name if override.exists() else raw.name))
    for sheet in layout['sheets']:
        image = Image.new('RGBA', (sheet['cols']*512, sheet['rows']*512))
        for c in sheet['cells']:
            if c['frame'] in frames:
                image.paste(frames[c['frame']], (c['col']*512, c['row']*512))
        image.save(WORK / f"{sheet['clip']}.png")
    (WORK / 'conformance.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
    print(json.dumps(dict(frames=len(frames), failed=[r for r in report if not r['passed']])))
    return frames, report

def install(frames, report):
    assert set(frames) == set(range(21)), 'All 21 unique frames are required'
    assert all(r['passed'] for r in report), 'Review/regenerate nonconforming art before installing'
    from build_streamed_hd_art import bleed, encode_chain
    from fix_minigame_resident_grounding import measure
    classic = [RES / (KEY+'.png'), RES / (KEY+'.json')]
    hashes = {str(p.relative_to(P)):digest(p) for p in classic}
    # Keep the existing streamed dimensions/memory footprint. 512px guide cells become 324px runtime cells.
    cell, width, height = 324, 2592, 972
    atlas = Image.new('RGBA', (width, height))
    for frame, image in frames.items():
        atlas.paste(image.resize((cell, cell), Image.Resampling.LANCZOS), (frame%8*cell, frame//8*cell))
    atlas.save(WORK / 'nikotiti.png')
    pixels = np.asarray(atlas).copy()
    pixels[pixels[...,3] < 32] = 0  # Same low-alpha cleanup used by the existing resident installers.
    raw = encode_chain(np.ascontiguousarray(np.flipud(bleed(pixels))), 1)
    bottoms = measure(raw, width, height, cell, 21)
    data = json.loads(classic[1].read_text(encoding='utf-8'))
    data.update(cellSize=cell, pixelsPerUnitScale=cell/64, groundingPixels=0,
                framePivots=[dict(x=.5, y=(b-.5)/cell) for b in bottoms])
    blob = P / 'Assets/StreamingAssets/HdArt' / (KEY+'.dxt5z')
    metadata = RES / 'Reimagined' / (KEY+'.json')
    aliases = RES / 'DeduplicatedResources.txt'
    before = WORK / 'Before'
    for path in (blob, Path(str(blob)+'.meta'), metadata, Path(str(metadata)+'.meta'), aliases):
        dest = before / path.relative_to(P)
        if path.exists() and not dest.exists():
            dest.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(path, dest)
    blob.write_bytes(gzip.compress(raw, compresslevel=6, mtime=0))
    metadata.write_text(json.dumps(data, indent=2)+'\n', encoding='utf-8')
    meta = Path(str(metadata)+'.meta')
    if not meta.exists():
        meta.write_text('fileFormatVersion: 2\nguid: '+uuid.uuid4().hex+'\nTextScriptImporter:\n  externalObjects: {}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n', encoding='utf-8')
    # Metadata formerly aliases ArcadeVisitor. Only this bank needs its new measured foot pivots.
    lines = aliases.read_text(encoding='utf-8-sig').splitlines()
    aliases.write_text('\n'.join(line for line in lines if not line.startswith('text\tReimagined/'+KEY+'\t'))+'\n', encoding='utf-8')
    assert all(digest(P/path)==value for path,value in hashes.items()), 'Classic modified'
    result = dict(status='offline PASS; Editor pending', uniqueFrames=21, dimensions=[width,height],
                  classicHashes=hashes, clipsUnchanged=data['clips']==json.loads(classic[1].read_text())['clips'],
                  blobBytes=blob.stat().st_size, framePivots=data['framePivots'])
    (WORK / 'result.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
    print(json.dumps({k:v for k,v in result.items() if k not in ('classicHashes','framePivots')}))

if __name__ == '__main__':
    parser=argparse.ArgumentParser(); parser.add_argument('--install', action='store_true')
    args=parser.parse_args(); frames,report=prepare()
    if args.install:
        install(frames,report)
