import os,json,shutil,time
t0=time.time();root="Assets/AzureDreams/Textures"
D="../Old Files/Reimagined unused AzureDreams-Textures 2026-12-03"
cand=json.load(open("Validation/ResourcesAudit/textures_move.json"));n=0;left=0
for p in cand:
    if not os.path.exists(p):continue
    if time.time()-t0>150:left+=1;continue
    dst=os.path.join(D,os.path.relpath(p,root));os.makedirs(os.path.dirname(dst),exist_ok=True)
    shutil.move(p,dst)
    if os.path.exists(p+".meta"):shutil.move(p+".meta",dst+".meta")
    n+=1
print("moved",n,"remaining",left,"secs",round(time.time()-t0))
