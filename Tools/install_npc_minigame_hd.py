"""Reuse pixel-verified retail HD art with each minigame's original clips and pivot."""
from pathlib import Path
import json,hashlib,shutil
import numpy as np
from PIL import Image
from install_remaining_residents_hd import P,O

N=P/'Assets/AzureDreams/Resources/Town/Residents'
MAP={'ArcadeBoy':('miru',32,67),'ArcadeGirl':('kiku',32,67),'CasinoWoman':('kicca',32,60),'CasinoOldMan':('romi',32,67),'CasinoLoser':('setumeiin',32,60),'CasinoGambler':('bet',32,56),'RouletteAttendant':('der',32,67),'CasinoBroke':('dai',32,59)}
reports=[]
for name,(bank,ox,oy) in MAP.items():
    if not(O/f'{bank}.json').exists():continue
    native=json.loads((N/f'{name}.json').read_text());retail=json.loads((N/f'Retail/{bank}.json').read_text());a=Image.open(N/f'{name}.png').convert('RGBA');b=Image.open(N/f'Retail/{bank}.png').convert('RGBA')
    for f in range(native['frameCount']):
        assert np.array_equal(np.array(a.crop((f%8*128+ox,f//8*128+oy,f%8*128+ox+64,f//8*128+oy+64))),np.array(b.crop((f%8*64,f//8*64,f%8*64+64,f//8*64+64)))),(name,f)
    hd=dict(native);hd.update(cellSize=432,columns=8,pivotX=((128*native['pivotX']-ox)*6+24)/432,pivotY=1-((128*(1-native['pivotY'])-oy)*6+24)/432,pixelsPerUnitScale=6)
    shutil.copyfile(O/f'{bank}.png',O.parent/f'{name}.png');(O.parent/f'{name}.json').write_text(json.dumps(hd,indent=2),encoding='utf-8')
    reports.append(dict(asset=name,bank=bank,poses=native['frameCount'],nativePixelsVerified=True,offset=[ox,oy],sourceHashes={str(N/f'{name}.{e}'):hashlib.sha256((N/f'{name}.{e}').read_bytes()).hexdigest()for e in ['png','json']}))
(P/'ArtExperiments/RemainingResidentsHD/minigame-aliases.json').write_text(json.dumps(reports,indent=2),encoding='utf-8')
print('Minigame aliases verified',len(reports))
