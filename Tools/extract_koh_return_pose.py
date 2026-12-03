"""Recover Koh's unequipped body sprites from the retail dungeon sprite bank."""
from pathlib import Path
import json
import struct
import sys

from PIL import Image

workspace = Path(__file__).resolve().parents[2]
sys.path[:0] = [
    str(workspace / 'extracted_assets/verified_decode'),
    str(workspace / 'azure-dreams-decomp-master/tools/decoded'),
]
from extract_verified_sprites import color, parse_metadata
from lz import decode

BANK_OFFSET = 0x4DB800
CELL = 64


def opaque_bottoms(atlas):
    """Return the bottom edge of each pose's opaque pixels, in atlas order."""
    bottoms = []
    for y in range(0, atlas.height, CELL):
        for x in range(0, atlas.width, CELL):
            bounds = atlas.crop((x, y, x + CELL, y + CELL)).getbbox()
            bottoms.append(bounds[3] if bounds else 0)
    return bottoms


def main():
    dungeon = (workspace / 'DUNGEON/DUNGEON.BIN').read_bytes()
    assert dungeon[0xF7858:0xF7868] == bytes([2, 1, 0, 1, 2, 3, 4, 3, 7, 6, 5, 6, 7, 8, 9, 8])
    bank = dungeon[BANK_OFFSET:]
    meta = parse_metadata(bank)
    assert meta['animation_count'] == 216
    texture_offset = meta['header_words'][3]
    palette_offset = meta['header_words'][7]
    palette = [color(word) for word in struct.unpack_from('<64H', bank, palette_offset)]
    chains = {chain['pointer']: chain['parts'] for chain in meta['chains']}

    def frames(group):
        offset = struct.unpack_from('<I', bank, meta['animation_table_offset'] + group * 4)[0]
        while True:
            ticks, kind, pointer = struct.unpack_from('<HHI', bank, offset)
            if kind != 2 or ticks == 0:
                break
            yield pointer
            offset += 8

    def body(pointer):
        # These groups contain one compressed body tile and optional shared
        # equipment parts. Koh's unequipped appearance uses the body alone.
        parts = [part for part in chains[pointer] if not part['flags'] & 0x60]
        assert parts
        for part_index in reversed(range(len(parts))):
            part = parts[part_index]
            assert part['clut_raw'] == 0x7A00 and part['texture_mode'] == 1
            width, height = part['width'], part['height']
            offset = struct.unpack_from('<I', bank, pointer - (part_index + 1) * 4)[0]
            stream, _ = decode(bank[texture_offset + offset:], 8192)
            indices = bytearray()
            for i, token in enumerate(stream):
                if token == 1 and stream[i + 1:i + 2] == b'\x01':
                    break
                indices.extend(bytes([token & 63]) * (1 + (token >> 6)))
            stride = (width + 1) // 2 * 2
            assert len(indices) >= stride * height
            tile = Image.new('RGBA', (width, height))
            tile.putdata([palette[indices[y * stride + x]] for y in range(height) for x in range(width)])
            yield tile, CELL // 2 + part['x'], 53 + part['y']

    output=workspace/'Azure Dreams Reimagined/ArtExperiments/KohReturnPoseHD/Guided-v1'
    output.mkdir(parents=True,exist_ok=True)
    groups=list(range(54,59));seqs=[];timings=[]
    for group in groups:
        seq=list(frames(group));seqs.append(seq)
        off=struct.unpack_from('<I',bank,meta['animation_table_offset']+group*4)[0]
        timings.append([struct.unpack_from('<H',bank,off+i*8)[0]for i in range(len(seq))])
    columns=max(map(len,seqs));atlas=Image.new('RGBA',(CELL*columns,CELL*5))
    for row,seq in enumerate(seqs):
        for col,pointer in enumerate(seq):
            for tile,x,y in body(pointer):atlas.alpha_composite(tile,(col*CELL+x,row*CELL+y))
    atlas.save(output/'native.png')
    data=dict(source='DUNGEON.BIN bank0x4DB800; return_magic_frames0x800DD0F8/file0xF7898',groups=groups,columns=columns,rows=5,cell=64,ticks=timings,pivot=[32,11],ppu=48)
    (output/'layout.json').write_text(json.dumps(data,indent=2))
    print(data)
if __name__=='__main__':main()
