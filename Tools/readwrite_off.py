import os,re,shutil,sys,time
t0=time.time();base=sys.argv[1];n=0;left=0;done=True
for r,d,fs in os.walk(base):
    for f in fs:
        if not f.lower().endswith((".png.meta",".jpg.meta")):continue
        p=os.path.join(r,f).replace("\\","/")
        if time.time()-t0>140:done=False;break
        t=open(p,"rb").read().decode("latin1")
        if "isReadable: 1" not in t:continue
        bp=os.path.join("Validation/ReadWriteOff/Before",p);os.makedirs(os.path.dirname(bp),exist_ok=True)
        if not os.path.exists(bp):shutil.copyfile(p,bp)
        open(p,"wb").write(t.replace("isReadable: 1","isReadable: 0").encode("latin1"));n+=1
    if not done:break
print(base.split("/")[-1],"changed",n,"complete" if done else "PARTIAL - rerun","secs",round(time.time()-t0))
