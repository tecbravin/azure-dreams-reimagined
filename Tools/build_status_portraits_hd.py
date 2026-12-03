"""Prepare imagegen reference grids and technically pack the HD status portraits.

Uses the authored native portrait order/identity; never paints replacement artwork.
Run with the bundled Python containing Pillow: prepare | install.
"""
from pathlib import Path
import hashlib, json, sys, uuid
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / 'Assets/AzureDreams/Sprites/Portraits/ADStateDisplay'
ART = ROOT / 'ArtExperiments/StatusPortraitsHD/Guided-v1'
DEST = ROOT / 'Assets/AzureDreams/Resources/Reimagined/Tower'

def meta(path):
    p = Path(str(path)+'.meta')
    guid=uuid.uuid5(uuid.NAMESPACE_URL, 'azure/status-hd/'+str(path.relative_to(ROOT))).hex
    size=2048 if path.stem=='KohStatusFaces' else 256
    if not p.exists() or 'TextureImporter:' not in p.read_text():
        p.write_text(f'''fileFormatVersion: 2
guid: {guid}
TextureImporter:
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
  isReadable: 0
  maxTextureSize: {size}
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  textureType: 0
  textureShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: {size}
    textureFormat: -1
    textureCompression: 2
    overridden: 0
  - serializedVersion: 4
    buildTarget: WebGL
    maxTextureSize: {size}
    textureFormat: 12
    textureCompression: 2
    overridden: 1
''',encoding='utf8')

def prepare():
    for folder in ['References', 'Generated', 'Prompts']:
        (ART/folder).mkdir(parents=True, exist_ok=True)
    monsters = sorted(p for p in SOURCE.glob('*.png') if not p.stem.startswith('portrait_koh'))
    koh = sorted(p for p in SOURCE.glob('portrait_koh*.png'))
    groups = [monsters[i:i+12] for i in range(0,len(monsters),12)] + [koh]
    result=[]
    for i, group in enumerate(groups):
        # 3x4 independent cells; fixed canvas gives imagegen unambiguous boundaries.
        sheet=Image.new('RGBA',(768,1024))
        for cell,p in enumerate(group):
            image=Image.open(p).convert('RGBA')
            image=image.resize((256,256),Image.Resampling.NEAREST)
            sheet.alpha_composite(image,((cell%3)*256,(cell//3)*256))
        name=f'batch-{i:02d}'
        sheet.save(ART/'References'/f'{name}.png')
        result.append({'id':name,'files':[p.name for p in group],'sha256':[hashlib.sha256(p.read_bytes()).hexdigest() for p in group]})
    (ART/'batches.json').write_text(json.dumps(result,indent=2),encoding='utf8')
    print(json.dumps({'batches':len(result),'portraits':len(monsters)+len(koh),'monstersAndFrog':len(monsters),'koh':len(koh)}))

def install():
    batches=json.loads((ART/'batches.json').read_text())
    out=DEST/'StatusPortraits';out.mkdir(parents=True,exist_ok=True)
    contact=Image.new('RGBA',(12*128,12*128))
    count=0
    for batch in batches:
        source=ART/'Generated'/f"{batch['id']}.png"
        image=Image.open(source).convert('RGBA')
        for i,name in enumerate(batch['files']):
            x,y=i%3,i//3
            crop=image.crop((round(x*image.width/3),round(y*image.height/4),round((x+1)*image.width/3),round((y+1)*image.height/4)))
            crop=crop.resize((256,256),Image.Resampling.LANCZOS)
            path=out/name;crop.save(path);meta(path)
            contact.alpha_composite(crop.resize((128,128),Image.Resampling.LANCZOS),((count%12)*128,(count//12)*128));count+=1
    # Keep all ten native state slots, even the first (frog is rendered through a separate path).
    states=['cursed','', 'poison','slow','blind','bind','confused','sleep','angry','haste']
    sheet=Image.new('RGBA',(1280,512))
    for i,state in enumerate(states):
        name='portrait_koh'+('_'+state if state else '')+'.png'
        sheet.alpha_composite(Image.open(out/name).convert('RGBA'),((i%5)*256,(i//5)*256))
    sheet.save(DEST/'KohStatusFaces.png');meta(DEST/'KohStatusFaces.png')
    for name in ['portrait_koh_frog.png','portrait_monster_frog.png']:
        Image.open(out/name).save(DEST/name);meta(DEST/name)
    contact.save(ART/'all-hd-portraits.png')
    native_unchanged=all(hashlib.sha256((SOURCE/name).read_bytes()).hexdigest()==h for b in batches for name,h in zip(b['files'],b['sha256']))
    report={'portraits':count,'nativeUnchanged':native_unchanged,'kohSheet':[1280,512],'nativeStateOrder':states}
    (ART/'installation.json').write_text(json.dumps(report,indent=2),encoding='utf8')
    print(json.dumps(report))

if __name__=='__main__':
    {'prepare':prepare,'install':install}[sys.argv[1]]()
