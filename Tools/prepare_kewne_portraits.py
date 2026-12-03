"""Validate, align and install the 13 generated Kewne still portraits from HANDOFF."""
import argparse
import hashlib
import json
import shutil
from pathlib import Path
from PIL import Image, ImageDraw

PROJECT = Path(__file__).resolve().parents[1]
STAGING = PROJECT/'ArtExperiments/KewnePortraitSetHD'
ACCEPTED = PROJECT.parent/'_Redesigned assets/Portraits/Accepted'
RUNTIME = PROJECT/'Assets/StreamingAssets/Media/Reimagined/Portraits/Dialogue'


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--install', action='store_true')
    args = parser.parse_args()
    prepared = STAGING/'prepared'
    prepared.mkdir(parents=True, exist_ok=True)
    images, report = [], []
    for variant in range(13):
        name = f'Kewne_variant{variant}_frame0.png'
        source = STAGING/'raw'/name
        if not source.is_file():
            raise FileNotFoundError(f'Missing requested variant: {source}')
        image = Image.open(source).convert('RGBA')
        if image.size != (1024, 1536):
            # Technical canvas normalization only, preserve aspect/alpha.
            factor = min(1024/image.width, 1536/image.height)
            image = image.resize((round(image.width*factor), round(image.height*factor)), Image.Resampling.LANCZOS)
            canvas = Image.new('RGBA', (1024, 1536))
            canvas.alpha_composite(image, ((1024-image.width)//2, (1536-image.height)//2))
            image = canvas
        alpha = image.getchannel('A')
        if alpha.histogram()[0] < 1024*1536//10:
            raise ValueError(f'{name}: insufficient clear alpha; regenerate background')
        bounds = alpha.point(lambda a: 255 if a >= 128 else 0).getbbox()
        if not bounds or bounds[0] <= 0 or bounds[1] <= 0 or bounds[2] >= 1024 or bounds[3] >= 1536:
            raise ValueError(f'{name}: character touches canvas boundary; inspect clipping')
        images.append(image)
        report.append({'variant': variant, 'name': name, 'size': image.size,
                       'bounds': bounds, 'transparent_pixels': alpha.histogram()[0],
                       'source_sha256': hashlib.sha256(source.read_bytes()).hexdigest()})
    # Same scale across the whole set, with a shared framing envelope. Keep the
    # original poses; only translate the canvas so feet and overall centre agree.
    max_width = max(r['bounds'][2]-r['bounds'][0] for r in report)
    max_height = max(r['bounds'][3]-r['bounds'][1] for r in report)
    scale = min(1.0, 960/max_width, 1408/max_height)
    for image, row in zip(images, report):
        if scale < 1.0:
            image = image.resize((round(1024*scale), round(1536*scale)), Image.Resampling.LANCZOS)
        bounds = image.getchannel('A').point(lambda a: 255 if a >= 128 else 0).getbbox()
        offset = (round(512-(bounds[0]+bounds[2])/2), 1472-bounds[3])
        canvas = Image.new('RGBA', (1024, 1536))
        canvas.alpha_composite(image, offset)
        canvas.save(prepared/row['name'])
        row['shared_scale'] = scale
        row['canvas_offset'] = offset
        row['aligned_bounds'] = canvas.getchannel('A').point(lambda a: 255 if a >= 128 else 0).getbbox()
    contact = Image.new('RGB', (5*256, 3*408), '#424d59')
    draw = ImageDraw.Draw(contact)
    for row in report:
        image = Image.open(prepared/row['name']).convert('RGBA')
        image.thumbnail((256, 384), Image.Resampling.LANCZOS)
        x, y = row['variant']%5*256, row['variant']//5*408+24
        contact.paste(image, (x, y), image)
        draw.text((x+8, y-20), f"Kewne {row['variant']}", fill='white')
    contact.save(STAGING/'Kewne-all-13-preview.jpg', quality=95)
    (STAGING/'validation.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
    if args.install:
        ACCEPTED.mkdir(parents=True, exist_ok=True)
        backup = STAGING/'before-install'
        backup.mkdir(exist_ok=True)
        for row in report:
            name = row['name']
            for prefix, folder in [('accepted', ACCEPTED), ('runtime', RUNTIME)]:
                target = folder/name
                if target.exists():
                    saved = backup/f'{prefix}-{name}'
                    if not saved.exists():
                        shutil.copy2(target, saved)
                shutil.copy2(prepared/name, target)
    print(json.dumps({'variants': len(report), 'size': [1024, 1536], 'shared_scale': scale,
                      'installed': args.install, 'preview': str(STAGING/'Kewne-all-13-preview.jpg')}))


if __name__ == '__main__':
    main()
