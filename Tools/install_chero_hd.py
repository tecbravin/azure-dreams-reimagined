import argparse
from install_remaining_residents_hd import install
p=argparse.ArgumentParser();p.add_argument("source");a=p.parse_args()
install("Chero","serohiki",5,a.source,6,normalize_heads=False)
