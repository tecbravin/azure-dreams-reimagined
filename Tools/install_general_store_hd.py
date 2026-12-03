"""Pack imagegen home goods into native layouts; originals and animation JSON stay intact."""
from pathlib import Path
import hashlib,json,shutil
import numpy as np
from PIL import Image
from install_interior_objects_hd import palette_transfer

P=Path(__file__).resolve().parents[1];A=P/'ArtExperiments/GeneralStoreHD'
N=P/'Assets/AzureDreams/Resources/Town/Home/Goods'
R=P/'Assets/AzureDreams/Resources/Reimagined'
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def bounds(im):return Image.fromarray((np.array(im.getchannel('A'))>24).astype('uint8')*255).getbbox()
def bleed(im):
    arr=np.array(im);valid=arr[:,:,3]>24
    for iteration in range(32):
        before=valid.copy()
        for axis,step in ((0,1),(0,-1),(1,1),(1,-1)):
            moved=np.roll(before,step,axis);pixels=np.roll(arr,step,axis);take=(~valid)&moved
            if axis==0:take[0 if step==1 else -1,:]=False
            else:take[:,0 if step==1 else -1]=False
            arr[take,:3]=pixels[take,:3];valid|=take
        if valid.all():break
    return Image.fromarray(arr)
def save(im,relative,source,rows,kind):
    target=R/relative;target.parent.mkdir(parents=True,exist_ok=True)
    if target.exists():
        backup=A/'Before'/relative
        if not backup.exists():backup.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(target,backup)
    im.save(target);rows.append(dict(source=source.relative_to(P).as_posix(),nativeSha256=sha(source),output=target.relative_to(P).as_posix(),size=list(im.size),kind=kind))
def main():
    rows=[];catalog=json.loads((N/'koh_goods.json').read_text());inventory=json.loads((A/'sprite-inventory.json').read_text());packed=0
    for row in inventory:
        art=next(it['sprite']for it in catalog['items']if it['type']==row['type'])
        generated=A/(row['texture']+'-generated.png')
        if not generated.exists():continue
        sheet=Image.open(generated).convert('RGBA');source=N/(row['texture']+'.png');native=Image.open(source).convert('RGBA');canvas=Image.new('RGBA',(native.width*4,native.height*4))
        for i,frame in enumerate(art['frames']):
            cell=sheet.crop((round(i%row['cols']*sheet.width/row['cols']),round(i//row['cols']*sheet.height/row['rows']),round((i%row['cols']+1)*sheet.width/row['cols']),round((i//row['cols']+1)*sheet.height/row['rows'])))
            box=bounds(cell)
            native_cell=native.crop((frame['x'],frame['y'],frame['x']+art['width'],frame['y']+art['height']));native_box=bounds(native_cell)
            if box is None or native_box is None:raise ValueError((row['texture'],i,'empty cell'))
            cut=cell.crop(box);w=(native_box[2]-native_box[0])*4;h=(native_box[3]-native_box[1])*4
            cut=cut.resize((w,h),Image.Resampling.LANCZOS)
            # Keep imagegen transparency, discard invisible resampling dust, retain dark contour pixels.
            arr=np.array(cut);arr[arr[:,:,3]<8]=0;cut=Image.fromarray(arr)
            canvas.paste(cut,((frame['x']+native_box[0])*4,(frame['y']+native_box[1])*4));packed+=1
        save(canvas,Path('Town/Home/Goods')/source.name,source,rows,'sprite')
    base_outputs={}
    for name in ('home_meshes_h1','home_meshes_h2','home_meshes_h3','home_meshes_h1_wp1','home_meshes_h3_wp1'):
        generated=A/(name+'-generated.png')
        if not generated.exists():continue
        source=N/(name+'.png');native=Image.open(source).convert('RGBA');fold=bleed(Image.open(generated).convert('RGBA').resize((1024,1024),Image.Resampling.LANCZOS));canvas=Image.new('RGBA',(4096,256))
        for i in range(4):canvas.paste(fold.crop((0,i*256,1024,(i+1)*256)),(i*1024,0))
        canvas.putalpha(native.getchannel('A').resize(canvas.size,Image.Resampling.NEAREST))
        base_outputs[name]=canvas
        save(canvas,Path('Town/Home/Goods')/source.name,source,rows,'mesh')
    # Identical native regions share exactly the same HD pixels; wallpaper colour variants derive from one motif.
    for rank in (1,3):
        name='home_meshes_h%d'%rank;wp=name+'_wp1'
        if name not in base_outputs or wp not in base_outputs:continue
        original=Image.open(N/(name+'.png')).convert('RGBA');variant1=Image.open(N/(wp+'.png')).convert('RGBA')
        for number in (1,2,3):
            source=N/(name+'_wp%d.png'%number);variant=Image.open(source).convert('RGBA');canvas=base_outputs[name].copy()
            # Changes are resolved in native texel space so UV borders and shared furniture stay identical.
            mask=np.any(np.array(variant)!=np.array(original),axis=2);mask=np.repeat(np.repeat(mask,4,0),4,1)
            if number==1:coloured=base_outputs[wp]
            else:coloured=palette_transfer(base_outputs[wp].convert('RGB'),variant1,variant).convert('RGBA')
            out=np.array(canvas);other=np.array(coloured);out[mask]=other[mask];canvas=Image.fromarray(out);canvas.putalpha(variant.getchannel('A').resize(canvas.size,Image.Resampling.NEAREST))
            if number==1:rows=[r for r in rows if not r['output'].endswith(source.name)]
            save(canvas,Path('Town/Home/Goods')/source.name,source,rows,'mesh')
    wallpaper=N.parent/'Wallpaper'
    for rank in (1,3):
        generated=A/('wallpaper-h%d-generated.png'%rank)
        if not generated.exists():continue
        refname='page_149_clut_28800.png' if rank==1 else 'page_22_clut_29387.png'
        reference=Image.open(wallpaper/('h%d_wp1'%rank)/refname).convert('RGBA')
        painted=Image.open(generated).convert('RGB').resize((1024,1024),Image.Resampling.LANCZOS)
        for source in wallpaper.glob('h%d_wp*/*.png'%rank):
            native=Image.open(source).convert('RGBA');art=palette_transfer(painted,reference,native).convert('RGBA');art.putalpha(native.getchannel('A').resize(art.size,Image.Resampling.NEAREST))
            save(art,Path('Town/Home/Wallpaper')/source.relative_to(wallpaper),source,rows,'wallpaper')
    # Retail shop categories deliberately share icons; retain that mapping in the HD menu.
    menu=P/'Assets/AzureDreams/Resources/Town/GeneralStore';groups={}
    for source in menu.glob('*.png'):groups.setdefault(sha(source),[]).append(source)
    for key,sources in groups.items():
        representative=next((n for n in ('bed','aura_bike','music_box','vest','remove')if any(s.stem==n for s in sources)),None)
        if representative is None:continue
        generated=A/('menu-'+representative+'-generated.png')
        if not generated.exists():continue
        im=Image.open(generated).convert('RGBA');box=bounds(im)
        if not box:raise ValueError(generated)
        native=Image.open(sources[0]).convert('RGBA');nb=bounds(native);canvas=Image.new('RGBA',(256,256));cut=im.crop(box).resize(((nb[2]-nb[0])*16,(nb[3]-nb[1])*16),Image.Resampling.LANCZOS);canvas.paste(cut,(nb[0]*16,nb[1]*16))
        source=next(s for s in sources if s.stem==representative)
        if representative=='music_box':save(canvas,Path('Tower/MusicBox.png'),source,rows,'inventory')
        else:save(canvas,Path('Town/GeneralStore')/source.name,source,rows,'menu')
    (A/'installed-manifest.json').write_text(json.dumps(dict(assets=rows,frames=packed),indent=2));print(json.dumps(dict(assets=len(rows),frames=packed)))
if __name__=='__main__':main()
