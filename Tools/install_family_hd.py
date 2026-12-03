"""Pack Guy, Wreath and Weedy imagegen art into their unchanged native clip layouts."""
from install_remaining_residents_hd import install
CONFIG=[('Guy','gy',10,'exec-ba8c3f6c-644a-4981-bb31-90d1c23a7ab2.png',4),('Wreath','rees',4,'exec-1247da44-c54e-4209-8f72-b4685d40fb64.png',6),('Weedy','wedy',8,'exec-6406bfa4-6f75-4c3d-8dbc-24eec2db3ecd.png',6)]
if __name__=='__main__':
 for c in CONFIG:install(*c,width_scale=1.04 if c[1]=="gy" else 1,height_scale=1.015 if c[1]=="gy" else 1)
