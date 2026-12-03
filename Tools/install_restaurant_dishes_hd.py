"""Import the locally archived Davias rip and register matching imagegen HD meals.

Mappings are visual inferences, not decoded retail dish IDs. Sushi shares one
native platter; no unverified palette variants are fabricated for Classic.
"""
from pathlib import Path
import hashlib,json
import numpy as np
from PIL import Image
from install_vivian_grounded_walk import clean_cell

P=Path(__file__).resolve().parents[1]
ART=P/'ArtExperiments/RestaurantDishesHD'
SOURCE=P.parent/'extracted_assets/spriters_resource/PlayStation - Azure Dreams - Miscellaneous - Restaurant Dishes.png'
MAP=[2,9,10,11,0,5,7,4,8,6,3,1,1,1,1]
BOXES=[(2,3,29,18),(33,2,64,21),(66,3,94,20),(98,2,126,19),
       (2,19,29,36),(67,20,94,35),(100,19,124,36),(2,36,30,53),
       (31,24,64,54),(63,36,80,51),(80,36,96,51),(98,35,126,54)]


def originals():
    image=Image.open(SOURCE).convert('RGBA');data=np.asarray(image).copy()
    colours,counts=np.unique(data[:,:,:3].reshape(-1,3),axis=0,return_counts=True)
    background=colours[counts.argmax()]
    distance=np.max(np.abs(data[:,:,:3].astype(int)-background),axis=2)
    data[:,:,3]=np.where(distance<=3,0,255);keyed=Image.fromarray(data)
    (ART/'native').mkdir(parents=True,exist_ok=True)
    canvas=Image.new('RGBA',(1024,768));groups=[]
    for i,box in enumerate(BOXES):
        cel=keyed.crop(box);bounds=cel.getbbox();cel=cel.crop(bounds)
        cel.save(ART/'native'/('group%02d.png'%i))
        enlarged=cel.resize((cel.width*7,cel.height*7),Image.Resampling.NEAREST)
        canvas.alpha_composite(enlarged,(i%4*256+(256-enlarged.width)//2,i//4*256+222-enlarged.height))
        groups.append(dict(group=i,sourceBox=box,bodyBounds=bounds,nativeSize=list(cel.size)))
    canvas.save(ART/'native-12-reference.png')
    output=P/'Assets/AzureDreams/Resources/Town/Restaurant/Dishes';output.mkdir(parents=True,exist_ok=True)
    for dish,group in enumerate(MAP):
        cel=Image.open(ART/'native'/('group%02d.png'%group))
        frame=Image.new('RGBA',(64,64));frame.alpha_composite(cel,(32-cel.width//2,52-cel.height));frame.save(output/('Dish%02d.png'%dish))
    report=dict(source=str(SOURCE),sourceSha256=hashlib.sha256(SOURCE.read_bytes()).hexdigest(),
                sourceSize=list(image.size),backgroundRgb=background.tolist(),groups=groups,menuToGroup=MAP,
                mappingEvidence='Visual inference against native menu descriptions; four sushi orders share the one ripped platter; native palette variants not confirmed.')
    (ART/'native-manifest.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
    print('12 ripped graphics imported for 15 menu IDs; native sushi platter shared.')


def hd():
    source=Image.open(ART/'dishes-volume-generated.png').convert('RGBA')
    output=P/'Assets/AzureDreams/Resources/Reimagined/Town/Restaurant/Dishes';output.mkdir(parents=True,exist_ok=True)
    bodies={}
    for group in range(12):
        col,row=group%4,group//4
        raw=source.crop((round(col*source.width/4),round(row*source.height/3),round((col+1)*source.width/4),round((row+1)*source.height/3)))
        bodies[group]=clean_cell(raw)
    previews=[];records=[]
    for dish,group in enumerate(MAP):
        native=Image.open(P/'Assets/AzureDreams/Resources/Town/Restaurant/Dishes'/('Dish%02d.png'%dish)).convert('RGBA')
        bounds=native.getbbox();body=bodies[group].resize(((bounds[2]-bounds[0])*8,(bounds[3]-bounds[1])*8),Image.Resampling.LANCZOS)
        frame=Image.new('RGBA',(512,512));frame.alpha_composite(body,(bounds[0]*8,bounds[1]*8));frame.save(output/('Dish%02d.png'%dish));previews.append(frame)
        records.append(dict(dish=dish,group=group,nativeBounds=bounds,size=list(frame.size),nativeSha256=hashlib.sha256((P/'Assets/AzureDreams/Resources/Town/Restaurant/Dishes'/('Dish%02d.png'%dish)).read_bytes()).hexdigest()))
    sheet=Image.new('RGBA',(5*256,3*256))
    for i,frame in enumerate(previews):sheet.alpha_composite(frame.resize((256,256),Image.Resampling.LANCZOS),(i%5*256,i//5*256))
    sheet.save(ART/'installed-preview.png')
    (ART/'hd-manifest.json').write_text(json.dumps(records,indent=2),encoding='utf-8')
    print('15 HD dish canvases registered at the original sizes and plate contact baseline.')


if __name__=='__main__':
    originals()
    if (ART/'dishes-volume-generated.png').exists():hd()
