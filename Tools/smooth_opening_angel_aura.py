"""Rebuild the soft light around the HD opening angel (Reimagined atlas only).

The packed art had a glow whose alpha changed in square blocks, which showed over the
prologue sky. This keeps every pixel of the character and of the painted halo ring and
replaces only the surrounding light with a smooth falloff. Run it once on a freshly
packed atlas (after Tools/PackOpeningAngel.cs), then run
Tools/measure_opening_angel_alignment.py.
Requires Pillow, numpy and scipy.
"""
from pathlib import Path
from PIL import Image
import numpy as np
from scipy import ndimage as ndi

project = Path(__file__).resolve().parents[1]
target = project / 'Assets/StreamingAssets/Media/Reimagined/Title/AngelOpeningFrames.png'
with Image.open(target) as source:
    assert source.size == (3970, 396), 'Review the frame layout if the artwork changes'
    im = np.array(source.convert('RGBA')).astype(np.float64) / 255
H, W, _ = im.shape
fw = W // 10
out = np.zeros_like(im)
yy, xx = np.mgrid[0:H, 0:fw]


def smooth(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


for i in range(10):
    f=im[:,i*fw:(i+1)*fw]
    rgb=f[...,:3]; al=f[...,3]
    lum=rgb@[0.299,0.587,0.114]
    dark=(lum<150/255)&(al>0.5)
    lab,n=ndi.label(dark,structure=np.ones((3,3)))
    sizes=ndi.sum(dark,lab,range(1,n+1))
    dark=np.isin(lab,1+np.where(sizes>=12)[0])
    closed=ndi.binary_closing(np.pad(dark,8),structure=np.ones((3,3)),iterations=2)
    sil=ndi.binary_fill_holes(closed)[8:-8,8:-8]
    lab,n=ndi.label(sil,structure=np.ones((3,3)))
    sizes=ndi.sum(sil,lab,range(1,n+1))
    body=lab==1+np.argmax(sizes)
    ys,xs=np.where(body)
    # halo ring: saturated gold above the head, outside the character outline
    top=ys.min()
    near=ndi.binary_dilation(body,iterations=4)
    gold=(rgb[...,0]>0.55)&(rgb[...,0]-rgb[...,2]>0.38)&(al>0.55)&(~near)&(yy<top+42)
    lab,n=ndi.label(ndi.binary_closing(gold,iterations=2),structure=np.ones((3,3)))
    sizes=ndi.sum(gold,lab,range(1,n+1))
    halo=lab==1+np.argmax(sizes)
    halo=ndi.binary_fill_holes(halo)
    assert body.sum() > 20000 and halo.sum() > 1000, f'Could not separate the artwork in frame {i}'
    shape=(body|halo).astype(float)
    g1=ndi.gaussian_filter(shape,8,mode='constant')
    g2=ndi.gaussian_filter(shape,27,mode='constant')
    a1=0.76*smooth(g1*1.8); a2=0.74*smooth(g2*1.55)
    aura=1-(1-a1)*(1-a2)
    edge=np.minimum(np.minimum(xx,fw-1-xx),np.minimum(yy*1.8,H-1-yy))
    aura*=smooth(edge/26)
    t=smooth(g1*1.6)[...,None]
    nearc=np.array([251,229,166])/255; farc=np.array([253,244,214])/255
    auraRgb=farc*(1-t)+nearc*t
    # halo keeps its own painted ring and golden shine
    hw=ndi.gaussian_filter(ndi.binary_dilation(halo,iterations=5).astype(float),4)
    hw=smooth(hw)*smooth(al*1.6)
    ba=aura*(1-hw)+al*hw
    brgb=auraRgb*(1-hw[...,None])+rgb*hw[...,None]
    aw=ndi.gaussian_filter(ndi.binary_dilation(body,iterations=1).astype(float),0.6)
    aw=np.where(body,1.0,aw)
    oa=al*aw+ba*(1-aw)
    orgb=rgb*aw[...,None]+brgb*(1-aw[...,None])
    out[:,i*fw:(i+1)*fw,:3]=orgb; out[:,i*fw:(i+1)*fw,3]=oa
Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8), 'RGBA').save(target, optimize=True)
print('Smoothed', target.name)
