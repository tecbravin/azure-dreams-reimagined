"""Pack Master/Coppe HD art while preserving their original resident clips."""
import argparse
from install_remaining_residents_hd import install

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--master')
    parser.add_argument('--coppe')
    args=parser.parse_args()
    if args.master:install('Master','mamonoya',4,args.master,6)
    if args.coppe:install('Coppe','koppe',4,args.coppe,6)
