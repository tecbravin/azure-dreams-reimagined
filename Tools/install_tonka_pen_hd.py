"""Pack Tonka/Pen HD art while preserving their original resident clips."""
import argparse
from install_remaining_residents_hd import install

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--tonka')
    parser.add_argument('--pen')
    args=parser.parse_args()
    if args.tonka:install('Tonka','tonka',4,args.tonka,6)
    if args.pen:install('Pen','pen',4,args.pen,6)
