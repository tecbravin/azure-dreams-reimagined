"""Install Cherrl shawl, Chappy and recovery HD banks, preserving native source metadata."""
from install_remaining_residents_hd import install
CONFIG=[('CherrlShawl','cheril_window',4,'exec-bef74512-bd3f-4766-8890-084195e4983e.png'),('CherrlChappy','cheril_bed',4,'exec-92da7f40-6871-475c-a841-f84a2051caa9.png'),('CherrlRecovery','cheril_recovery',5,'exec-abb590b1-c613-4056-9921-c8d9d4dba2f4.png')]
if __name__=='__main__':
 for c in CONFIG:install(*c)
