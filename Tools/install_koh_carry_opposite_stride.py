"""Register ImageGen grounded, alternating carry poses as complete cels; preserve other atlas pixels."""
from pathlib import Path
import hashlib
import json
import shutil
import sys

P = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(P / '.agent-python'))
import numpy as np
from PIL import Image, ImageDraw
from pack_koh_carry_guided import clean, bbox

O = P / 'ArtExperiments/KohCarryHDBase/OppositeStride-v3'
DST = P / 'Assets/AzureDreams/Resources/Reimagined/Tower/KohActionsHD/lift.png'
CLASSIC = P / 'Assets/AzureDreams/Sprites/Characters/Koh/koh-retail-lift.png'
# Existing eight-slot runtime cadence: passing/contact/passing, then opposite leg.
# Only passing poses repeat within their OWN half; second half is separately drawn.
SLOTS = [0, 0, 1, 0, 2, 2, 3, 2]


def hair_x(im):
    a = np.array(im)
    ylimit = bbox(im)[1] + round((bbox(im)[3] - bbox(im)[1]) * .40)
    yy, xx = np.indices(a.shape[:2])
    mask = (a[:, :, 3] > 128) & (a[:, :, 0] > a[:, :, 1] * 1.5) & (a[:, :, 0] > a[:, :, 2] * 1.8) & (yy < ylimit)
    return float(xx[mask].mean())


def build(install=False):
    original_hash = hashlib.sha256(CLASSIC.read_bytes()).hexdigest()
    atlas = Image.open(O / 'Before/lift.png').convert('RGBA')
    before = atlas.copy()
    (O / 'registered').mkdir(exist_ok=True)
    records = []
    for row in range(5):
        ref = before.crop((6 * 192, row * 192, 7 * 192, (row + 1) * 192)).resize((512, 512), Image.Resampling.LANCZOS)
        rb = bbox(ref)
        anchor = hair_x(ref)
        sheet = Image.open(O / f'row{row}-four.png').convert('RGBA')
        poses = []
        for slot in range(4):
            w = sheet.width / 4
            raw = sheet.crop((round(slot * w), 0, round((slot + 1) * w), sheet.height))
            if (row, slot) in ((1, 3), (2, 1)):
                raw = Image.open(O / f'row{row}-contact-fixed.png').convert('RGBA')
            raw = clean(raw)
            cut = raw.crop(bbox(raw))
            scale = (rb[3] - rb[1]) / cut.height
            cut = cut.resize((round(cut.width * scale), rb[3] - rb[1]), Image.Resampling.LANCZOS)
            cel = Image.new('RGBA', (512, 512))
            dx = round(anchor - hair_x(cut))
            cel.paste(cut, (dx, rb[1]))
            assert 0 <= dx and dx + cut.width <= 512, (row, slot, dx)
            cel.save(O / 'registered' / f'r{row}_pose{slot}.png')
            poses.append(cel.resize((192, 192), Image.Resampling.LANCZOS))
        assert len({p.tobytes() for p in poses}) == 4, f'View {row} repeats opposite stride'
        bounds = [bbox(p) for p in poses]
        assert max(b[1] for b in bounds) - min(b[1] for b in bounds) <= 1
        assert len({b[3] for b in bounds}) == 1, f'View {row} changes supporting sole height'
        assert max(hair_x(p) for p in poses) - min(hair_x(p) for p in poses) < .75
        for phase, slot in enumerate(SLOTS):
            atlas.paste(poses[slot], ((phase + 7) * 192, row * 192))
        records.append({'row': row, 'slots': SLOTS, 'registeredBounds': [list(bbox(p)) for p in poses],
                        'hairX': [round(hair_x(p), 2) for p in poses],
                        'oppositeContactDifferent': poses[1].tobytes() != poses[3].tobytes()})
    # Every pixel outside the carrying walk remains untouched, including idle/lift/push.
    for row in range(5):
        for col in list(range(7)) + list(range(15, 19)):
            rect = (col * 192, row * 192, (col + 1) * 192, (row + 1) * 192)
            assert atlas.crop(rect).tobytes() == before.crop(rect).tobytes()
    atlas.save(O / 'lift.png')
    # Author support metadata from the actual HD alpha, not the retail cel's feet.
    # Quarter-native-pixel padding keeps the AA sole above an opaque floor.
    support = []
    for row in range(5):
        bottoms = []
        for col in range(6, 15):
            cel = atlas.crop((col * 192, row * 192, (col + 1) * 192, (row + 1) * 192))
            alpha_bounds = cel.getchannel('A').point(lambda a: 255 if a >= 32 else 0).getbbox()
            bottoms.append(alpha_bounds[3])
        support.append(max(bottoms) / 3)
    layout = {'columns': 19, 'rows': 5, 'nativeCellSize': 64,
              'supportBottomPixels': support, 'solePaddingPixels': .25}
    (O / 'lift-grounding.json').write_text(json.dumps(layout, indent=2), encoding='utf-8')
    contact = Image.new('RGB', (256 * 8, 256 * 5), '#2a313b')
    draw = ImageDraw.Draw(contact)
    for row in range(5):
        for phase in range(8):
            cel = atlas.crop(((phase + 7) * 192, row * 192, (phase + 8) * 192, (row + 1) * 192)).resize((256, 256), Image.Resampling.LANCZOS)
            contact.paste(cel, (phase * 256, row * 256), cel)
            draw.text((phase * 256 + 8, row * 256 + 8), f'{row}/{phase + 7}: {"A" if phase < 4 else "B"}', fill='white')
    contact.save(O / 'carry-contact.png')
    frames = []
    for phase in range(8):
        frame = Image.new('RGB', (256 * 8, 256), '#2a313b')
        for d, row in enumerate([0, 1, 2, 3, 4, 3, 2, 1]):
            cel = atlas.crop(((phase + 7) * 192, row * 192, (phase + 8) * 192, (row + 1) * 192))
            if d >= 5:
                cel = cel.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
            cel = cel.resize((256, 256), Image.Resampling.LANCZOS)
            frame.paste(cel, (d * 256, 0), cel)
        frames.append(frame)
    frames[0].save(O / 'carry-eight-directions.gif', save_all=True, append_images=frames[1:],
                   duration=[167] * 8, loop=0, disposal=2)
    report = {'result': 'PASS', 'newUniquePoses': 20, 'runtimeCarryCells': 40,
              'otherCellsPixelIdentical': True, 'classicSha256': original_hash,
              'rows': records, 'atlasSha256': hashlib.sha256((O / 'lift.png').read_bytes()).hexdigest()}
    (O / 'result.json').write_text(json.dumps(report, indent=2), encoding='utf-8')
    assert hashlib.sha256(CLASSIC.read_bytes()).hexdigest() == original_hash
    if install:
        shutil.copyfile(O / 'lift.png', DST)
        shutil.copyfile(O / 'lift-grounding.json', DST.with_name('lift-grounding.json'))
    print(json.dumps(report))


if __name__ == '__main__':
    build('--install' in sys.argv)
