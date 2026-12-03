"""Extract the original Mushrom bowling pins and Takopoo arcade sprites.

Uses authenticated TOWN resident sprite chains and captured scene VRAM.
Requires Pillow. Keeps native placement, CLUT colors, flips and animation ticks.
No gameplay or redesigned artwork is changed.
"""
from pathlib import Path
import json,sys,hashlib,struct,uuid
P=Path(__file__).resolve().parents[1]; W=P.parent
sys.path.insert(0,str(W/'Validation/python-packages'))
import extract_vivian_town_sprites as native
from PIL import Image

def extract(name,scene,tables):
    town=(W/'TOWN/TOWN.BIN').read_bytes()
    vram_path=W/f'extracted_assets/azure_dreams_3d_models/ad_model_building_{scene}/vram.bin'
    vram=vram_path.read_bytes()
    native.CELL=64;native.ORIGIN_X=32;native.ORIGIN_Y=48
    sequences={key:native.read_sequence(town,address) for key,address in tables.items()}
    chains=sorted({int(entry['chain'],16) for seq in sequences.values() for entry in seq['entries']})
    out=P/'Assets/AzureDreams/Resources/Town/Minigames'/name
    out.mkdir(parents=True,exist_ok=True)
    atlas=Image.new('RGBA',(512,((len(chains)+7)//8)*64))
    indices={address:i for i,address in enumerate(chains)}
    bounds=[]
    for address,index in indices.items():
        parts=native.read_chain(town,address)
        image=native.render(parts,vram,bytes([1])*524288)
        image.save(out/f'frame_{index:02d}.png')
        atlas.alpha_composite(image,((index%8)*64,(index//8)*64))
        bounds.append(dict(frame=index,address=hex(address),bounds=image.getbbox(),parts=parts))
    atlas.save(out/'Sprites.png')
    clips=[]
    for key,sequence in sequences.items():
        frames=[indices[int(entry['chain'],16)] for entry in sequence['entries']]
        ticks=[entry['ticks'] for entry in sequence['entries']]
        clips.append(dict(name=key,address=sequence['address'],frames=frames,ticks=ticks,loop=sequence['loop']))
        cells=[]
        for index in frames:
            cell=atlas.crop(((index%8)*64,(index//8)*64,(index%8+1)*64,(index//8+1)*64))
            cells.append(cell)
        cells[0].save(out/(key+'.gif'),save_all=True,append_images=cells[1:],duration=[max(10,round(t*1000/60)) for t in ticks],loop=0 if sequence['loop'] else 1,disposal=2)
    manifest=dict(name=name,cellSize=64,columns=8,frameCount=len(chains),originX=32,originY=48,
        ticksPerSecond=60,source='TOWN/TOWN.BIN',townSha256=hashlib.sha256(town).hexdigest(),
        vramSource=str(vram_path.relative_to(W)),vramSha256=hashlib.sha256(vram).hexdigest(),clips=clips,frames=bounds)
    (out/'Animations.json').write_text(json.dumps(manifest,indent=2)+'\n')
    template=(P/'Assets/AzureDreams/Resources/Town/Minigames/BowlingMushrom.png.meta').read_text()
    import re
    for path in out.iterdir():
        if path.suffix not in ('.png','.json'):continue
        meta=Path(str(path)+'.meta')
        if meta.exists():continue
        guid=uuid.uuid5(uuid.NAMESPACE_URL,'azure/original/'+name+'/'+path.name).hex
        if path.suffix=='.png':
            text=re.sub(r'guid: [a-f0-9]+','guid: '+guid,template,count=1)
            text=re.sub(r'filterMode: \d+','filterMode: 0',text)
            text=re.sub(r'enableMipMap: \d+','enableMipMap: 0',text)
        else:text=f'fileFormatVersion: 2\nguid: {guid}\nTextScriptImporter:\n  externalObjects: {{}}\n'
        meta.write_text(text)
    print(name,len(chains),'frames;',len(clips),'animations;',out)

if __name__=='__main__':
    extract('BowlingPins','0c_alley',dict(idle=0x800F29B4,settle_a=0x800F2A34,settle_b=0x800F2A5C,
        hit=0x800F2AC4,reaction_a=0x800F2B04,reaction_b=0x800F2B2C))
    extract('TakopooOriginal','2a_arcade_2',dict(idle=0x800F7968,reaction=0x800F79E8))
    extract('SoilclawOriginal','09_arcade_1',dict(idle=0x800F7DFC,reaction=0x800F7D64,emerge=0x800F7DD4))
