"""Pack Jorda/Fon imagegen poses into their native resident animation banks."""
import argparse
from install_remaining_residents_hd import install

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--jorda')
    parser.add_argument('--fon')
    args=parser.parse_args()
    # Jorda's crozier occupies the top of each cel; it must not be mistaken for
    # his head by the resident head-width normalizer. Use shared per-view scale.
    if args.jorda:
        install('Jorda','yoda',6,args.jorda,6,height_scale=1.015,normalize_heads=False,anchor_y_offset=2)
        from install_jorda_brow_idle import R,install as install_brow
        if (R/'Jorda-brow-idle.json').exists():install_brow()
    if args.fon:install('Fon','fon',6,args.fon,6)
