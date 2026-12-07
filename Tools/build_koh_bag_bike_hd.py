"""Koh HD kit for the two banks with their own costume/pose sources: opening the bag (summoning pull/close) and riding the AuraBike.
Writes native-cell source sheets to ArtExperiments/KohBagBikeHD/Guided-v1/Sources, then reuses build_koh_action_hd.prepare/assemble.
Usage (from Tools/): python build_koh_bag_bike_hd.py prepare | assemble [--previews]"""
import sys, json
from pathlib import Path
from PIL import Image
import build_koh_action_hd as A
import build_koh_extra_hd as X
P = A.P
O = P / 'ArtExperiments/KohBagBikeHD/Guided-v1'
A.O = O; X.A.O = O
CELL = 96   # rider cell; the bag frames (32 px wide natively) use a 64 px cell
BAGCELL = 64
BAG_ROWS = [('pull', 35, 79), ('close', 211, 256)]   # native 256px rows = Summoning.CreateBagPoseFrames rects (authored for 512) / 2; pivot (13, h-1.5) in a 32 x h crop
def make_sources():
    (O / 'Sources').mkdir(parents=True, exist_ok=True)
    sheet = Image.open(P / 'Assets/AzureDreams/Resources/Tower/SummoningSheet.png').convert('RGBA')
    assert sheet.size == (256, 256), sheet.size
    bag = Image.new('RGBA', (BAGCELL * 8, BAGCELL * 2)); layout = []
    for r, (name, top, bottom) in enumerate(BAG_ROWS):
        h = bottom - top; ox, oy = 32 - 13, 62 - h   # native pivot (13, h-1.5) -> about (32, 60.5) of the 64 cell
        for c in range(8):
            crop = sheet.crop((c * 32, top, c * 32 + 32, bottom)); bag.alpha_composite(crop, (c * BAGCELL + ox, r * BAGCELL + oy))
        layout.append(dict(row=r, phase=name, sheetTopNative=top, sheetBottomNative=bottom, height=h, pivotInNativeCrop=[13, h - 1.5], cellOffset=[ox, oy]))
    bag.save(O / 'Sources/koh-bag-native.png')
    rider = Image.open(P / 'Assets/AzureDreams/Resources/Town/AuraBike/Rider.bytes').convert('RGBA'); assert rider.size == (768, 192)
    rider.save(O / 'Sources/koh-rider-native.png')
    (O / 'layout.json').write_text(json.dumps(dict(
        bag=dict(source='Tower/SummoningSheet.png (256px native)', cell=BAGCELL, columns=8, rows=layout, timing='pull 0.07s/frame, close 0.06s/frame (8 frames each)',
                 note='rows are phases (pull the familiar out / close the bag), not directions; the pose is mirrored by the game (flip) toward the familiar'),
        rider=dict(source='Town/AuraBike/Rider.bytes + RiderTimings.json', cell=CELL, columns=8, rows=2, pivot=[0.5, 27 / 96], ppu='RetailPixelsPerUnit',
                   note='16 frames = 8 directions x 2-frame loop (2 ticks each); groups 225,224,223,224,225,226,227,226; flipX for directions 3..5; rider only, the bike is a separate sprite (Town/AuraBike/Bike)')), indent=1))
A.BANKS = [
 ('bag', 'ArtExperiments/KohBagBikeHD/Guided-v1/Sources/koh-bag-native.png', BAGCELL, 8, 2, list(range(8))),
 ('rider', 'ArtExperiments/KohBagBikeHD/Guided-v1/Sources/koh-rider-native.png', CELL, 8, 2, list(range(8))),
]
if __name__ == '__main__':
    cmd = sys.argv[1] if len(sys.argv) > 1 else 'prepare'
    if cmd == 'prepare':
        make_sources(); A.prepare(); X.identity()
    else:
        make_sources(); A.assemble('--previews' in sys.argv)
        # Grounding is authored from the assembled alpha, never from the Classic pivot.
        from build_koh_bag_grounding import build
        build(O / 'Sheets/koh-bag-hd-3x.png')
