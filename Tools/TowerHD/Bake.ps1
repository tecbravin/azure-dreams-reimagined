param([string]$Source,[string]$Destination,[string]$Pattern='tiles_*')
$ErrorActionPreference='Stop'
Add-Type -ReferencedAssemblies System.Drawing.Common,System.Drawing.Primitives,System.Private.Windows.Core,System.Private.Windows.GdiPlus,System.Threading.Tasks.Parallel -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
public static class TowerMaterials {
    static byte[] Pixels(Bitmap b,byte[] data=null){
        var d=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
        try{
            if(data==null){
                data=new byte[d.Stride*b.Height];
                Marshal.Copy(d.Scan0,data,0,data.Length);
            }else Marshal.Copy(data,0,d.Scan0,data.Length);
            return data;
        }finally{b.UnlockBits(d);}
    }
    static float[,] detail=new float[16,128*128];
    public static void Init(string path){
        using var b=new Bitmap(path);
        var pixels=Pixels(b);
        for(int k=0;k<16;k++){
            double sum=0,sq=0;
            for(int y=0;y<128;y++) for(int x=0;x<128;x++){
                int i=4*((k/4*b.Height/4+26+y*2)*b.Width+k%4*b.Width/4+26+x*2);
                float v=0;
                foreach(int j in new[]{i,i+4,i+b.Width*4,i+b.Width*4+4})
                    v+=(pixels[j]+2*pixels[j+1]+pixels[j+2])/16f;
                detail[k,y*128+x]=v;sum+=v;sq+=v*v;
            }
            sum/=16384;
            double sd=Math.Sqrt(sq/16384-sum*sum);
            for(int i=0;i<16384;i++)detail[k,i]=(float)Math.Clamp((detail[k,i]-sum)/sd,-3,3);
        }
    }
    // Keep the painted motif, with material chosen by biome and local palette.
    static int Material(string name,float r,float g,float b){
        if(name=="tiles_crystal")return b>r?10:7;
        if(name=="tiles_volcanic")return 3;
        if(name=="tiles_deep_forest")return g>r?8:9;
        if(r>1.4*b && g>1.32*b && r>130)return 12;
        if(r>b*1.24 && r>g*1.1)return g<65?9:2;
        if(g>r*1.12 && g>b*1.1)return 8;
        if(g>r*1.06)return 4;
        if(b>g*1.14)return r>g*1.1?7:b>145?6:1;
        return g>150?5:g<65?15:0;
    }
    // Mirrored addressing keeps the material continuous across swatch boundaries.
    static int Fold(int x) { x &= 255; return Math.Min(x,255-x); }
    static float Grain(int m,int x,int y)=>detail[m,Fold(y)*128+Fold(x)];
    public static void Build(string line,string src,string dst){
        var fields=line.Split(' ');
        int w,h;
        byte[] s;
        using(var input=new Bitmap(src)){
            w=input.Width;
            h=input.Height;
            s=Pixels(input);
        }
        if(w!=512||h!=2*int.Parse(fields[2]))throw new Exception(src+" requires packed 2x source");
        if(h%128==0)throw new Exception("Packed atlas ambiguous with Classic grid: "+src);
        int phase=0;
        foreach(char ch in fields[0])phase=(phase*31+ch)&65535;
        var output=new byte[w*h*16];
        Parallel.For(3,fields.Length,index=>{
            var p=Array.ConvertAll(fields[index].Split(','),int.Parse);
            int left=p[4]*2,top=p[5]*2,nx=2*(p[2]-p[0]+1),ny=2*(p[3]-p[1]+1);
            int offset(int x,int y)=>4*((top+Math.Clamp(y,-4,ny+3))*w+left+Math.Clamp(x,-4,nx+3));
            float lum(int i)=>(s[i]+2*s[i+1]+s[i+2])*.25f;
            float[] smooth=new float[(nx+8)*(ny+8)*4];
            int at(int x,int y)=>4*((y+4)*(nx+8)+x+4);
            // Denoise inside each island without pulling colour through silhouettes.
            for(int y=-4;y<ny+4;y++)for(int x=-4;x<nx+4;x++){
                int i=offset(x,y),d=at(x,y);
                float total=0;
                for(int dy=-2;dy<=2;dy++)for(int dx=-2;dx<=2;dx++){
                    int j=offset(x+dx,y+dy);
                    if(s[j+3]!=s[i+3])continue;
                    float diff=lum(i)-lum(j);
                    float weight=1f/((1+.45f*(dx*dx+dy*dy))*(1+diff*diff/850));
                    for(int c=0;c<3;c++)smooth[d+c]+=weight*s[j+c];
                    total+=weight;
                }
                for(int c=0;c<3;c++)smooth[d+c]/=total;
                smooth[d+3]=(smooth[d]+smooth[d+1]*2+smooth[d+2])*.25f;
            }
            for(int y=-8;y<ny*2+8;y++)for(int x=-8;x<nx*2+8;x++){
                int u=(x+8)/2-4,v=(y+8)/2-4,i=offset(u,v);
                int d=4*((top*2+y)*w*2+left*2+x);
                output[d+3]=s[i+3];
                int a=at(u,v),du=(x&1)==0?-1:1,dv=(y&1)==0?-1:1;
                int right=at(Math.Clamp(u+du,-4,nx+3),v),down=at(u,Math.Clamp(v+dv,-4,ny+3));
                int diag=right+down-a;
                if(s[offset(u+du,v)+3]!=s[i+3])right=a;
                if(s[offset(u,v+dv)+3]!=s[i+3])down=a;
                if(s[offset(u+du,v+dv)+3]!=s[i+3])diag=a;
                float l=smooth[a+3];
                float edge=Math.Min(1f,Math.Min(Math.Min(x,2*nx-1-x),Math.Min(y,2*ny-1-y))/10f);
                int material=Material(fields[0],smooth[a+2],smooth[a+1],smooth[a]);
                int X=x+4*p[0]+(phase&255), Y=y+4*p[1]+(phase>>8);
                // Broad mineral veins and a finer, cross-oriented layer of surface wear.
                int sx=2*X+Y, sy=2*Y-X;
                int bx=sx>>2, by=sy>>2;
                float fx=(sx&3)*.25f, fy=(sy&3)*.25f;
                float vein=(1-fy)*((1-fx)*Grain(material,bx,by)+fx*Grain(material,bx+1,by))
                          +fy*((1-fx)*Grain(material,bx,by+1)+fx*Grain(material,bx+1,by+1));
                float glint=Grain(material,X-1,Y-1)-Grain(material,X+1,Y+1);
                float grain=vein*6.5f+Grain(material,X,Y)*8f+glint*(material==10||material==12?4f:2f);
                float relief=(smooth[right+3]-l)*du+(smooth[down+3]-l)*dv;
                float sample(int xx,int yy)=>s[offset(xx,yy)+3]==s[i+3]?smooth[at(xx,yy)+3]:l;
                float sharp=edge<=0?0:l-(sample(u-2,v)+sample(u+2,v)+sample(u,v-2)+sample(u,v+2))*.25f;
                // Warm raised edges, cooler recessed cuts, masked away from atlas borders.
                float bevel=edge<=0?0:Math.Clamp((sample(u+3,v+3)-sample(u-3,v-3))*.13f,-10,10);
                float light=(Math.Clamp(sharp*.68f,-17,17)+grain+bevel+Math.Clamp(relief*.28f,-10,10))*Math.Max(0,edge)*Math.Min(1,l/76);
                for(int c=0;c<3;c++){
                    float baseColor=(9*smooth[a+c]+3*smooth[right+c]+3*smooth[down+c]+smooth[diag+c])/16;
                    output[d+c]=(byte)Math.Clamp(baseColor+light*(1+(c-1)*.10f)*(.5f+.5f*baseColor/(l+1))+.5f,0,255);
                }
            }
        });
        using var result=new Bitmap(2*w,2*h);
        Pixels(result,output);
        result.Save(dst,ImageFormat.Png);
        using var saved=new Bitmap(dst);
        var check=Pixels(saved);
        for(int y=0;y<h*2;y++)for(int x=0;x<w*2;x++)
            if(check[4*(y*w*2+x)+3]!=s[4*((y/2)*w+x/2)+3])
                throw new Exception("Silhouette mismatch: "+dst);
    }
}
'@
[TowerMaterials]::Init("$PSScriptRoot/materials.png")
foreach($line in Get-Content "$PSScriptRoot/../../Assets/AzureDreams/Resources/Tower/Retail/tile_pack.txt"){
    $name=$line.Split(' ')[0]
    if($name -like $Pattern){
        [TowerMaterials]::Build($line,"$Source/$name.png","$Destination/$name.png")
    }
}
