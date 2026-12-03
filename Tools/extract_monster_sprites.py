"""Extract all 46 regular monster sprite banks directly from an NTSC-U disc.

Original sheets retain every local sprite-chain pose and the native animation
commands/timings. Shared VRAM effects/callbacks are recorded, never fabricated.
--install also rebakes the existing validated tower action profiles from ROM.
"""
import argparse, hashlib, json, math, struct
from pathlib import Path
from PIL import Image, ImageDraw
from psx_disc import DiscImage

PROJECT = Path(__file__).resolve().parents[1]
EXPECTED_DUNGEON_SHA = '3b94aaa7b4f54f2fa9486b2b5ce419a8a399e6957b3452b113723460c71ce537'

def decode_bank(dungeon, species):
    bank = (0x56D6 - 12310 + (species - 1) * 43) * 2048
    if species == 49: bank = 0x1768000
    if species == 56: bank = 0x904800
    header = struct.unpack_from('<10I', dungeon, bank)
    anchor = header[9]
    start, end = header[0] - anchor + header[1] * 4, header[2] - anchor
    chains = {}
    for offset in range(start, end, 8):
        ticks, kind, ptr = struct.unpack_from('<HHI', dungeon, bank + offset)
        if kind != 2 or ptr in chains: continue
        parts = []
        pos = ptr - anchor
        for _ in range(512):
            f, code, x, y, page, clut, u, v, w, h = struct.unpack_from('<BBbbHHBBBB', dungeon, bank + pos)
            parts.append(dict(flags=f, x=x, y=y, width=w, height=h, u=u, v=v,
                clut_raw=clut, texture_mode=(page >> 7) & 3, is_callback=bool(f & 32),
                source_page='resource_atlas' if f & 64 else 'alternate_shared_page'))
            pos += 12
            if f & 128: break
        else: raise ValueError(f'Unterminated sprite chain {species}:{ptr:x}')
        chains[ptr] = parts
    image = bank + 26 * 2048
    if species == 56: image = bank + 0x2F000 - 0x8000
    if species == 49: image = bank + 0x15000 - 0x8000
    raw = dungeon[image:image + 0x8000]
    pixels = bytearray(256 * 256)
    for block in range(4):
        ox, oy = block // 2 * 128, block % 2 * 128
        for y in range(128):
            for x in range(64):
                value = raw[block * 8192 + y * 64 + x]
                at = (oy + y) * 256 + ox + x * 2
                pixels[at], pixels[at + 1] = value & 15, value >> 4
    indices = Image.frombytes('L', (256,256), bytes(pixels))
    words = struct.unpack_from('<256H', dungeon, image + 0x8000)
    return bank, header, chains, indices, words

def local(part):
    return not part['is_callback'] and part['source_page'] == 'resource_atlas' and part['texture_mode'] == 0

def bounds(part):
    x, y, w, h = (part[k] for k in ('x','y','width','height'))
    return (-x-w if part['flags'] & 1 else x, -y-h if part['flags'] & 2 else y, w, h)

def export_species(dungeon, species, name, output):
    bank, header, chains, indices, words = decode_bank(dungeon, species)
    drawable = [p for parts in chains.values() for p in parts if local(p) and p['width'] and p['height']]
    boxes = [bounds(p) for p in drawable]
    left, top = min(p[0] for p in boxes), min(p[1] for p in boxes)
    right, bottom = max(p[0]+p[2] for p in boxes), max(p[1]+p[3] for p in boxes)
    cell = math.ceil(max(96,right-left+16,bottom-top+16)/16)*16
    origin = (8-left,8-top)
    poses = sorted(chains)
    sheet = Image.new('RGBA',(16*cell,math.ceil(len(poses)/16)*cell))
    omitted = 0
    for index, ptr in enumerate(poses):
        frame = Image.new('RGBA',(cell,cell))
        for part in reversed(chains[ptr]):
            if not local(part): omitted += 1; continue
            x,y,w,h = bounds(part);u,v,row = (part[k] for k in ('u','v','clut_raw'))
            if not w or not h: continue
            if row >= 16 or u+w>256 or v+h>256: raise ValueError(f'Invalid source tile {species}:{ptr:x}')
            tile = Image.new('RGBA',(w,h))
            colors=[]
            for value in indices.crop((u,v,u+w,v+h)).get_flattened_data():
                word=words[row*16+value]
                colors.append(tuple(((word>>s&31)*255//31) for s in (0,5,10))+(255 if word else 0,))
            tile.putdata(colors)
            if part['flags']&1: tile=tile.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
            if part['flags']&2: tile=tile.transpose(Image.Transpose.FLIP_TOP_BOTTOM)
            frame.alpha_composite(tile,(origin[0]+x,origin[1]+y))
        sheet.paste(frame,((index%16)*cell,(index//16)*cell))
    frames={ptr:i for i,ptr in enumerate(poses)}
    animations=[]
    for animation in range(header[1]):
        offset=struct.unpack_from('<I',dungeon,bank+header[0]-header[9]+animation*4)[0]-header[9]
        entries=[]
        for _ in range(1024):
            ticks,kind,ptr=struct.unpack_from('<HHI',dungeon,bank+offset)
            entries.append(dict(ticks=ticks,kind=kind,pointer=ptr,frame=frames.get(ptr) if kind==2 else None))
            offset+=8
            if kind!=2:break
        else:raise ValueError(f'Animation {species}:{animation} did not end')
        animations.append(entries)
    stem=f'{species:02d}_{name}'
    sheet.save(output/(stem+'.png'))
    record=dict(species=species,name=name,sheet=stem+'.png',cell_size=cell,columns=16,
        origin=origin,frame_pointers=poses,animations=animations,omitted_shared_parts=omitted,
        source_bank_offset=bank,note='Native local body poses; shared VRAM effects/callbacks retained as commands.')
    (output/(stem+'.json')).write_text(json.dumps(record,separators=(',',':')))
    return record,sheet.crop((0,0,cell,cell))

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('rom',type=Path)
    parser.add_argument('--output',type=Path,default=PROJECT.parent/'extracted_assets/rom_monster_sprites')
    parser.add_argument('--install',action='store_true')
    args=parser.parse_args()
    dungeon,source=DiscImage(args.rom).read_file('DUNGEON/DUNGEON.BIN')
    digest=hashlib.sha256(dungeon).hexdigest()
    if digest!=EXPECTED_DUNGEON_SHA:raise ValueError('ROM is not the authenticated NTSC-U source')
    args.output.mkdir(parents=True,exist_ok=True)
    names={s['id']:s['name'] for s in json.loads((PROJECT/'Assets/AzureDreams/Resources/Town/Retail/egg_catalog.json').read_text())['species']}
    records=[];contact=Image.new('RGB',(8*140,6*150),'#24272c');draw=ImageDraw.Draw(contact)
    for species in range(1,47):
        record,picture=export_species(dungeon,species,names[species],args.output);records.append(record)
        picture.thumbnail((130,120),Image.Resampling.NEAREST);x=(species-1)%8*140;y=(species-1)//8*150
        draw.text((x+4,y+4),f'{species:02d} {names[species]}',fill='white');contact.paste(picture,(x+5,y+24),picture)
        print(f'{species:02d} {names[species]}: {len(record["frame_pointers"])} poses, {len(record["animations"])} banks')
    contact.save(args.output/'contact-sheet.png')
    installed=[]
    if args.install:
        from build_retail_monster_actions import ACTIONS, ADDITIONAL_ACTIONS, bake
        native=PROJECT/'Assets/AzureDreams/Resources/Monsters/RetailActions';native.mkdir(parents=True,exist_ok=True)
        for species,profile in {**ACTIONS,**ADDITIONAL_ACTIONS}.items():
            if species in (2,46):continue # Keep Kewne/Frog's specialized RGB sprite players.
            atlas=bake(dungeon,species,profile,cell=128)
            atlas.save(native/f'monster_{species:02x}.png',optimize=True);installed.append(species)
    manifest=dict(source=str(args.rom),dungeon_sha256=digest,iso_record=source,
        species_count=len(records),pose_count=sum(len(r['frame_pointers']) for r in records),
        runtime_native_species=installed,sheets=[dict(species=r['species'],name=r['name'],sheet=r['sheet']) for r in records])
    (args.output/'manifest.json').write_text(json.dumps(manifest,indent=2))
    print(f'Extracted {len(records)} species; installed {len(installed)} native action sheets.')

if __name__=='__main__':main()
