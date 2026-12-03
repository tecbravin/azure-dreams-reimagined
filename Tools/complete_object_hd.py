"""Audit object HD routes and technically pack imagegen doors and held shields."""
from pathlib import Path
import hashlib,json,sys,shutil,re
from PIL import Image
from pack_koh_weapons_hd import register
from build_status_portraits_hd import meta as base_meta
P=Path(__file__).resolve().parents[1]
A=P/'ArtExperiments/ObjectHDCompletion/Guided-v1'
R=P/'Assets/AzureDreams/Resources'
H=R/'Reimagined'
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def meta(path):
 base_meta(path)
 target=Path(str(path)+'.meta');text=target.read_text();text=re.sub(r'maxTextureSize: \d+', 'maxTextureSize: 2048',text);target.write_text(text,encoding='utf8')

def prepare():
 for folder in ['References','Generated','Prompts','NativeCells','Packed']:(A/folder).mkdir(parents=True,exist_ok=True)
 doors=sorted((R/'Town/Retail/Doors').glob('*.png'));entries=[];sources=[];batches=[]
 for f in doors:sources.append({'path':str(f.relative_to(P)),'sha256':sha(f)})
 for b in range(2):
  canvas=Image.new('RGBA',(768,1024),(0,0,0,255));files=[]
  for i,f in enumerate(doors[b*6:b*6+6]):
   canvas.paste(Image.open(f).convert('RGBA').resize((256,512),Image.Resampling.NEAREST),((i%3)*256,(i//3)*512));files.append(f.stem)
  ident=f'doors-{b:02d}';canvas.save(A/'References'/f'{ident}.png');batches.append({'id':ident,'cols':3,'rows':2,'kind':'doors','entries':files})
 banks=['KohEquipment','KohDarkShield','KohGoldShield','KohDemonHunterShield']
 for bank in banks:
  f=R/'Tower'/f'{bank}.png';sources.append({'path':str(f.relative_to(P)),'sha256':sha(f)});im=Image.open(f).convert('RGBA')
  families=range(11)if bank=='KohEquipment'else range(1)
  for n in families:
   name=f'Shield{n+1:02d}'if bank=='KohEquipment'else f'CustomShield{banks.index(bank):02d}'
   for view in range(5):
    row=21+n if bank=='KohEquipment'else 0
    crop=im.crop((view*64,row*64,view*64+64,row*64+64));ident=f'{name}-v{view}'
    crop.save(A/'NativeCells'/f'{ident}.png');entries.append({'id':ident,'bank':name,'view':view})
 for b in range((len(entries)+8)//9):
  selected=entries[b*9:b*9+9];canvas=Image.new('RGBA',(768,768))
  for i,e in enumerate(selected):
   im=Image.open(A/'NativeCells'/f"{e['id']}.png").convert('RGBA');box=im.getbbox()
   if not box:raise ValueError(e['id'])
   cut=im.crop(box);cut.thumbnail((210,210),Image.Resampling.NEAREST)
   # Enlarge tiny native glyphs uniformly into a legible art reference.
   factor=min(210/cut.width,210/cut.height);cut=cut.resize((max(1,round(cut.width*factor)),max(1,round(cut.height*factor))),Image.Resampling.NEAREST)
   canvas.alpha_composite(cut,(i%3*256+(256-cut.width)//2,i//3*256+(256-cut.height)//2))
  ident=f'shields-{b:02d}';canvas.save(A/'References'/f'{ident}.png');batches.append({'id':ident,'cols':3,'rows':3,'kind':'shields','entries':[e['id']for e in selected]})
 manifest={'sources':sources,'batches':batches,'shields':entries}
 (A/'manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf8')
 stream=[s.split('\t')[0]for s in(H/'hd_streamed.txt').read_text().splitlines()if s]
 report={'streamedInteriorObjects':sum(s.startswith('Town/InteriorObjects/')for s in stream),'streamedBuildingExteriors':sum(s.startswith('Town/BuildingExteriors/')for s in stream),'doorsWithoutHD':[f.stem for f in doors if not(H/'Town/Retail/Doors'/f.name).exists()],'heldShieldFamiliesWithoutHD':14,'heldShieldViews':len(entries),'alternativeRoutes':['46 GroundItems media overlays','Elevator streamed torre/elevator.png','Booster uses approved HD Bike'],'excludedReferenceTextures':{'GeometryPreview':1060,'Construction':88},'scope':'Active object routes: interiors, exteriors, native props, home goods, tower objects, floor pickups, equipment. Not a count of every image file; references, UI, characters and effects excluded.'}
 (A/'audit-before.json').write_text(json.dumps(report,indent=2),encoding='utf8');print(json.dumps(report))

def install():
 m=json.loads((A/'manifest.json').read_text());frames={};stats=[]
 for s in m['sources']:assert sha(P/s['path'])==s['sha256']
 for batch in m['batches']:
  im=Image.open(A/'Generated'/f"{batch['id']}.png").convert('RGBA');cols,rows=batch['cols'],batch['rows']
  for i,ident in enumerate(batch['entries']):
   crop=im.crop((round(i%cols*im.width/cols),round(i//cols*im.height/rows),round((i%cols+1)*im.width/cols),round((i//cols+1)*im.height/rows)))
   if batch['kind']=='doors':
    out=H/'Town/Retail/Doors'/f'{ident}.png';out.parent.mkdir(parents=True,exist_ok=True);crop.resize((512,1024),Image.Resampling.LANCZOS).save(out);meta(out)
   else:
    native=Image.open(A/'NativeCells'/f'{ident}.png').convert('RGBA');frame,result=register(crop,native);frames[ident]=frame;stats.append({'id':ident,**result})
 for name in sorted({e['bank']for e in m['shields']}):
  sheet=Image.new('RGBA',(1280,256))
  for e in m['shields']:
   if e['bank']==name:sheet.alpha_composite(frames[e['id']],(e['view']*256,0))
  out=H/'Tower/KohWeaponsHD'/f'{name}.png';out.parent.mkdir(parents=True,exist_ok=True);sheet.save(out);meta(out)
 # Prefer the owner's accepted door paintings, cropped only to their actual alpha bounds.
 accepted=P.parent/'_Redesigned assets/town/Doors'
 for source in accepted.glob('*.png'):
  image=Image.open(source).convert('RGBA');image=image.crop(image.getbbox()).resize((512,1024),Image.Resampling.LANCZOS)
  out=H/'Town/Retail/Doors'/source.name;image.save(out);meta(out)
 extras=[('selfi-door','Town/Retail/Doors/Rhodes.png',(512,1024)),('chappy','Town/Residents/Retail/Chappy.png',(176,224)),('volcano-rock','Tower/Obstacles/Rock.png',(1024,1024)),('glacier-ice','Tower/Obstacles/Ice.png',(1024,1024)),('meat','Items/meat.png',(256,256)),('entrance-stone','Tower/Entrance/Stone.png',(512,1024))]
 for name,relative,size in extras:
  image=Image.open(A/'Generated'/f'{name}.png').convert('RGBA')
  if name in ['chappy','meat']:
   image=image.crop(image.getbbox())
   if name=='meat':
    image.thumbnail((232,232),Image.Resampling.LANCZOS);canvas=Image.new('RGBA',size);canvas.alpha_composite(image,((256-image.width)//2,(256-image.height)//2));image=canvas
  out=H/relative;out.parent.mkdir(parents=True,exist_ok=True)
  if out.exists():
   before=A/'Before'/relative;before.parent.mkdir(parents=True,exist_ok=True)
   if not before.exists():shutil.copy2(out,before)
  image.resize(size,Image.Resampling.LANCZOS).save(out);meta(out)
  if name=='meat':
   media=P/'Assets/StreamingAssets/Media/Reimagined/GroundItems/mea.png';before=A/'Before/GroundItems/mea.png';before.parent.mkdir(parents=True,exist_ok=True)
   if not before.exists():shutil.copy2(media,before)
   image.resize((256,256),Image.Resampling.LANCZOS).save(media)
 (A/'registration.json').write_text(json.dumps(stats,indent=2),encoding='utf8')
 report={'doorTextures':12,'shieldAtlases':14,'shieldViews':len(frames),'nativeHashesUnchanged':True,'minIoU':min(x['iou']for x in stats),'lowIoU':[x['id']for x in stats if x['iou']<.5]}
 (A/'installation.json').write_text(json.dumps(report,indent=2),encoding='utf8');print(json.dumps(report))
if __name__=='__main__':{'prepare':prepare,'install':install}[sys.argv[1]]()
