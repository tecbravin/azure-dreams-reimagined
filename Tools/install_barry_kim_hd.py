"""Pack Barry/Kim HD art while preserving their original resident clips."""
import argparse
import json,shutil
from pathlib import Path

def gym_alias(name,bank):
    p=Path(__file__).resolve().parents[1];n=p/"Assets/AzureDreams/Resources/Town/Residents";o=p/"Assets/AzureDreams/Resources/Reimagined/Town/Residents"
    # Native gym Kim is the same21 cels with32px X/58px Y padding vs retail.
    for ext in ["png","json"]:shutil.copyfile(n/f"Kim.{ext}",n/f"{name}.{ext}")
    shutil.copyfile(o/f"Retail/{bank}.png",o/f"{name}.png")
    d=json.loads((n/"Kim.json").read_text());d.update(cellSize=432,columns=8,pivotX=.5,pivotY=1-276/432,pixelsPerUnitScale=6)
    (o/f"{name}.json").write_text(json.dumps(d,indent=2),encoding="utf-8")

from install_remaining_residents_hd import install

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--barry')
    parser.add_argument('--big')
    parser.add_argument('--little')
    args=parser.parse_args()
    if args.barry:install('Barry','bary',4,args.barry,6)
    if args.big:
        install('KimBig','kimani',4,args.big,6)
        gym_alias('KimBig','kimani')
    if args.little:
        install('KimLittle','kimotouto',4,args.little,6)
        gym_alias('KimLittle','kimotouto')
