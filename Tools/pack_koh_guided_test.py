"""Register/review the reduced imagegen Koh test; never writes runtime assets or native guides."""
from pathlib import Path
import json,hashlib,csv
import numpy as np
from PIL import Image,ImageFilter,ImageDraw
import koh_hd_base as base
from prepare_koh_guided_test import COLS
P=Path(__file__).resolve().parents[1];B=P/'ArtExperiments/KohHDBase';O=B/'ExperimentalReduced-v1'
def bbox(im):return Image.fromarray((np.array(im.getchannel('A'))>64).astype('uint8')*255).getbbox()
def register(im,ref):
    im=im.convert('RGBA');box=bbox(im);rb=bbox(ref)
    if not box or not rb:raise ValueError('Empty generated frame')
    cut=im.crop(box);ratio=(rb[3]-rb[1])/cut.height
    cut=cut.resize((max(1,round(cut.width*ratio)),rb[3]-rb[1]),Image.Resampling.LANCZOS)
    out=Image.new('RGBA',(512,512));out.paste(cut,(round((rb[0]+rb[2]-cut.width)/2),rb[1]));return out
def scores(ref,im):
    a=np.array(ref.resize((64,64),Image.Resampling.BOX))[:,:,3]>=128;b=np.array(im.resize((64,64),Image.Resampling.BOX))[:,:,3]>=128
    iou=(a&b).sum()/max(1,(a|b).sum())
    def measure(x):
        y,z=np.where(x);return (int(z.min()),int(y.min()),int(z.max())+1,int(y.max())+1)
    rb,gb=measure(a),measure(b)
    return dict(iou=round(float(iou),3),heightRatio=round((gb[3]-gb[1])/(rb[3]-rb[1]),3),widthRatio=round((gb[2]-gb[0])/(rb[2]-rb[0]),3),footOffset=int(gb[3]-rb[3]),centerOffset=round((gb[0]+gb[2]-rb[0]-rb[2])/2,2))
def main():
    O.mkdir(parents=True,exist_ok=True);(O/'Frames').mkdir(exist_ok=True);selection=json.loads((O/'selection.json').read_text());assert hashlib.sha256((P/selection['source']).read_bytes()).hexdigest()==selection['sourceSha256']
    for path,digest in selection.get('runtimeAssetsBefore',{}).items():assert hashlib.sha256((P/path).read_bytes()).hexdigest()==digest,path
    reduced=Image.new('RGBA',(2560,1536));snappedReduced=Image.new('RGBA',reduced.size);finalReduced=Image.new('RGBA',reduced.size);nativeReduced=Image.new('RGBA',reduced.size);carrier=Image.open(B/'reference-sheet-x8.png').convert('RGBA');records=[]
    for row in range(3):
        stripPath=O/('row%d-generated.png'%row);strip=Image.open(stripPath).convert('RGBA')if stripPath.exists()else None
        for slot,col in enumerate(COLS):
            ref=Image.open(B/'frames'/('r%02d_c%02d_ref.png'%(row,col))).convert('RGBA')
            override=O/('individual-r%d-c%d-generated.png'%(row,col))
            if override.exists():generated=Image.open(override).convert('RGBA')
            elif slot==0:generated=Image.open(O/('idle-row%d-generated.png'%row)).convert('RGBA')
            elif strip:generated=strip.crop((round(slot*strip.width/5),0,round((slot+1)*strip.width/5),strip.height))
            else:continue
            resized=generated.resize((512,512),Image.Resampling.LANCZOS);aligned=register(generated,ref)
            mask=ref.getchannel('A').point(lambda value:255 if value else 0).filter(ImageFilter.MaxFilter(17))
            clipped=np.array(aligned);clipped[:,:,3]*=(np.array(mask)>0);clipped=Image.fromarray(clipped)
            snappedReduced.paste(clipped,(slot*512,row*512))
            record=dict(row=row,nativeColumn=col,reducedColumn=slot,raw=scores(ref,resized),registered=scores(ref,aligned),snapped=scores(ref,clipped));records.append(record)
            # Preserve already conforming artwork; clip only when needed to meet the guide.
            useClip=record['registered']['iou']<.80
            final=clipped if useClip else aligned
            record['finalProcessing']='registered+guide-alpha-clip' if useClip else 'registered'
            record['final']=scores(ref,final);finalReduced.paste(final,(slot*512,row*512))
            aligned.save(O/'Frames'/('r%d-c%d.png'%(row,col)));reduced.paste(aligned,(slot*512,row*512));nativeReduced.paste(ref,(slot*512,row*512));carrier.paste(aligned,(col*512,row*512))
        if strip:
            frames=[]
            for slot in range(1,5):
                frame=reduced.crop((slot*512,row*512,(slot+1)*512,(row+1)*512));bg=Image.new('RGBA',frame.size,(42,49,59,255));bg.alpha_composite(frame);frames.append(bg.convert('RGB'))
            frames[0].save(O/('walk-row%d.gif'%row),save_all=True,append_images=frames[1:],duration=180,loop=0,disposal=2)
    reduced.save(O/'koh-hd-reduced.png');snappedReduced.save(O/'koh-hd-reduced-snapped.png');finalReduced.save(O/'koh-hd-reduced-final.png');nativeReduced.save(O/'native-reduced.png');carrier.save(O/'validation-carrier.png')
    preview=[]
    for slot in range(1,5):
        canvas=Image.new('RGBA',(1536,512),(42,49,59,255))
        for row in range(3):canvas.alpha_composite(finalReduced.crop((slot*512,row*512,(slot+1)*512,(row+1)*512)),(row*512,0))
        preview.append(canvas.resize((1152,384),Image.Resampling.LANCZOS).convert('RGB'))
    preview[0].save(O/'walk-three-views.gif',save_all=True,append_images=preview[1:],duration=180,loop=0,disposal=2)
    contact=Image.new('RGBA',(1536,1536),(42,49,59,255))
    for row in range(3):
        for slot,col in enumerate((0,1,3)):
            src=nativeReduced if slot==0 else reduced;cell=0 if slot<2 else 1;contact.alpha_composite(src.crop((cell*512,row*512,(cell+1)*512,(row+1)*512)),(slot*512,row*512))
    contact.convert('RGB').save(O/'comparison.png')
    report=dict(selectedCells=len(records),targetIou=.80,registeredMeanIou=round(float(np.mean([x['registered']['iou']for x in records])),3),registeredFailures=sum(x['registered']['iou']<.80 for x in records),snappedMeanIou=round(float(np.mean([x['snapped']['iou']for x in records])),3),snappedFailures=sum(x['snapped']['iou']<.80 for x in records),cells=records,nativeUnchanged=True,runtimeUntouched=True,carrierNotice='70 unselected cells contain retail references solely for existing 17x5 checker; they are not generated HD')
    report.update(finalMeanIou=round(float(np.mean([x['final']['iou']for x in records])),3),finalFailures=sum(x['final']['iou']<.80 for x in records))
    (O/'registration-result.json').write_text(json.dumps(report,indent=2));print(json.dumps({k:v for k,v in report.items()if k!='cells'}))
if __name__=='__main__':main()
