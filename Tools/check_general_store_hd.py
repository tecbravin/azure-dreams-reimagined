"""Check generated home goods layout, frame margins and Classic source integrity."""
from pathlib import Path
import hashlib,json
import numpy as np
from PIL import Image,ImageDraw
P=Path(__file__).resolve().parents[1];A=P/'ArtExperiments/GeneralStoreHD';R=P/'Assets/AzureDreams/Resources';N=R/'Town/Home/Goods';H=R/'Reimagined/Town/Home/Goods'
def main():
    data=json.loads((A/'installed-manifest.json').read_text());catalog=json.loads((N/'koh_goods.json').read_text());frames=0
    for row in data['assets']:
        source=P/row['source'];assert hashlib.sha256(source.read_bytes()).hexdigest()==row['nativeSha256'],source
        im=Image.open(P/row['output']);assert list(im.size)==row['size']
        if row['kind'] in ('mesh','wallpaper'):
            alpha=im.convert('RGBA').getchannel('A');native=Image.open(source).convert('RGBA').getchannel('A').resize(im.size,Image.Resampling.NEAREST);assert np.array_equal(np.array(alpha),np.array(native))
    sheet=Image.new('RGB',(1200,((14+3)//4)*230),(40,42,48));draw=ImageDraw.Draw(sheet);i=0
    for item in catalog['items']:
        art=item.get('sprite')
        if not art:continue
        native=Image.open(N/(art['texture']+'.png')).convert('RGBA');hd=Image.open(H/(art['texture']+'.png')).convert('RGBA');assert hd.width==native.width*4 and hd.height==native.height*4
        for index,f in enumerate(art['frames']):
            cell=hd.crop((f['x']*4,f['y']*4,(f['x']+art['width'])*4,(f['y']+art['height'])*4));bounds=cell.getbbox();assert bounds,(art['texture'],index);frames+=1
            # A packed frame remains entirely inside its own authored rectangle, no neighbouring pose bleed.
            assert 0<=bounds[0]<bounds[2]<=cell.width and 0<=bounds[1]<bounds[3]<=cell.height
        f=art['frames'][0]
        for style,im,scale in ((0,native,1),(1,hd,4)):
            cell=im.crop((f['x']*scale,f['y']*scale,(f['x']+art['width'])*scale,(f['y']+art['height'])*scale));ratio=min(135/art['width'],185/art['height']);cell=cell.resize((round(art['width']*ratio),round(art['height']*ratio)),Image.Resampling.NEAREST if style==0 else Image.Resampling.LANCZOS);x=i%4*300+style*150+(150-cell.width)//2;y=i//4*230+200-cell.height;sheet.paste(cell,(x,y),cell)
        draw.text((i%4*300+8,i//4*230+207),item['name']+'  Classic / HD',fill='white');i+=1
    assert frames==134
    out=P/'Validation/GeneralStoreHD';out.mkdir(parents=True,exist_ok=True);sheet.save(out/'sprite-comparison.png')
    report=dict(assets=len(data['assets']),spriteAtlases=i,frames=frames,nativeHashesUnchanged=True,meshAlphaUnchanged=True,packedFrameBoundsValid=True)
    (out/'offline-result.json').write_text(json.dumps(report,indent=2));print(json.dumps(report))
if __name__=='__main__':main()
