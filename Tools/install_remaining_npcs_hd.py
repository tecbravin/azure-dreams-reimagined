"""Install generated NPC sheets and pixel-identical native aliases, keeping original timing."""
from pathlib import Path
import json,shutil,hashlib,math
from install_remaining_residents_hd import install,P,N,O,G

CONFIG=P/'ArtExperiments/RemainingResidentsHD/config.json'

def alias(bank,source):
    r=P/f'ArtExperiments/Resident_{bank}HD/FullSheet-v1';(r/'frames').mkdir(parents=True,exist_ok=True)
    native=json.loads((N/f'{bank}.json').read_text());base=json.loads((O/f'{source}.json').read_text())
    for key in ['cellSize','columns','pivotX','pivotY','groundingPixels','pixelsPerUnitScale']:native[key]=base[key]
    shutil.copyfile(O/f'{source}.png',O/f'{bank}.png');(O/f'{bank}.json').write_text(json.dumps(native,indent=2),encoding='utf-8')
    from PIL import Image
    im=Image.open(O/f'{bank}.png')
    for f in range(native['frameCount']):im.crop((f%8*432,f//8*432,f%8*432+432,f//8*432+432)).save(r/'frames'/f'Resident_{bank}_pose{f:03d}.png')
    im.save(r/f'Resident_{bank}-HD-complete.png');(r/f'Resident_{bank}-HD-complete.json').write_text(json.dumps(native,indent=2),encoding='utf-8')
    (r/'source-hashes.json').write_text(json.dumps({str(N/f'{bank}.{e}'):hashlib.sha256((N/f'{bank}.{e}').read_bytes()).hexdigest()for e in ['png','json']},indent=2))
    (r/'README.md').write_text(f'Pixel-identical native bank alias of {source}; reused HD art, own native clips/source retained.\n',encoding='utf-8')

def main():
    for item in json.loads(CONFIG.read_text()):
        bank=item['bank']
        if item['existing']:
            for b in item['aliases']:
                if not(O/f'{b}.json').exists():alias(b,item['existing'])
            continue
        if not item['source']:continue
        if not(O/f'{bank}.json').exists():
            r=P/f'ArtExperiments/Resident_{bank}HD/FullSheet-v1';r.mkdir(parents=True,exist_ok=True)
            count=json.loads((N/f'{bank}.json').read_text())['frameCount']
            from PIL import Image
            import numpy as np
            pixels=np.array(Image.open(G/item['source']).convert('RGBA'));pixels[pixels[:,:,3]<200]=0
            prepared=r/'prepared-source.png';Image.fromarray(pixels).save(prepared)
            try:install('Resident_'+bank,bank,math.ceil(count/6),str(prepared),6,normalize_heads=False)
            except (ValueError,AssertionError) as error:
                print('NEEDS REPAIR',bank,str(error));continue
            shutil.copyfile(G/item['source'],r/'raw/accepted-generation.png')
            (r/'PROMPTS.md').write_text('Built-in imagegen: faithful HD redraw from original.png, recent Master/Coppe painted JRPG style; native poses/order/views, colors, costume, age, consistent scale, alternating legs, 6 columns with native occupied cells, zero-alpha background and generous margins. Technical packing/alpha cleanup only.\n',encoding='utf-8')
        for b in item['aliases']:
            if b!=bank and not(O/f'{b}.json').exists():alias(b,bank)

if __name__=='__main__':main()
