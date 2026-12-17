$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$P = Split-Path -Parent $PSScriptRoot
$R = Join-Path $P 'Assets/AzureDreams/Resources'
$C = Join-Path $R 'Tower/Retail/Obstacles'
$H = Join-Path $R 'Reimagined/Tower/Retail/Obstacles'
$M = Join-Path $R 'Reimagined/Tower/Obstacles'
$A = Join-Path $P 'ArtExperiments/VolcanoTowerArt'
$B = Join-Path $A 'Before'
New-Item -ItemType Directory -Force -Path $H,$A,$B | Out-Null

Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
public static class VolcanoArtBuilder {
    static double N(double x,double y,double p){return .5+.2*Math.Sin(2*Math.PI*x/p+1.7*Math.Sin(2*Math.PI*y/p))+.16*Math.Sin(6*Math.PI*y/p+2.2*Math.Sin(4*Math.PI*x/p))+.09*Math.Sin(14*Math.PI*(x+y)/p);}
    static int C(double x){return (int)Math.Max(0,Math.Min(255,Math.Round(x)));}
    // Periodic value noise. All domain warps repeat in both axes.
    static double Hash(int x,int y,int n){
        uint h=unchecked((uint)(((x%n+n)%n)*374761393+((y%n+n)%n)*668265263));
        h=unchecked((h^(h>>13))*1274126177u);
        return (h^(h>>16))/4294967295.0-.5;
    }
    static double Noise(double u,double v,int n){
        double x=u*n,y=v*n;
        int i=(int)Math.Floor(x),j=(int)Math.Floor(y);
        x-=i;y-=j;x*=x*(3-2*x);y*=y*(3-2*y);
        return (1-y)*((1-x)*Hash(i,j,n)+x*Hash(i+1,j,n))
               +y*((1-x)*Hash(i,j+1,n)+x*Hash(i+1,j+1,n));
    }
    static double Flow(double u,double v,int n){
        return Noise(u,v,n)+.48*Noise(u,v,2*n)+.22*Noise(u,v,4*n)+.10*Noise(u,v,8*n);
    }
    static readonly int[] Heat={0x201523,0x391522,0x77131a,0xc4210c,0xf84407,0xff800b,0xffb625,0xffe36a,0xfffac0};
    static Color Tile(double u,double v,bool hd){
        double a=u+.20*Flow(u,v,3),b=v+.19*Flow(v+.31,u,3);
        double p=a+.16*Flow(a,b,4),q=b+.14*Flow(b,a,4);
        double stream=p-q+.06*Flow(p,q,6);
        double folds=Flow(stream*3,q,5);
        double t=4.25+4.1*Flow(stream,q,7)+3.3*folds+2.2*Flow(u,v,9);
        t+=.42*Math.Sin(44*Math.PI*stream+6*folds)+.38*Noise(u,v,96);
        t=Math.Max(0,Math.Min(8,hd?t:Math.Round(t*2)/2));
        int i=Math.Min(7,(int)t);
        int x=Heat[i],y=Heat[i+1];
        return Color.FromArgb(C((x>>16)*(i+1-t)+(y>>16)*(t-i)),
            C(((x>>8)&255)*(i+1-t)+((y>>8)&255)*(t-i)),C((x&255)*(i+1-t)+(y&255)*(t-i)));
    }
    public static Bitmap MakeTile(bool hd){
        int s=hd?256:32;
        var b=new Bitmap(s,s,PixelFormat.Format32bppArgb);
        for(int y=0;y<s;y++)for(int x=0;x<s;x++)
            b.SetPixel(x,y,Tile(x/(s-1.0),y/(s-1.0),hd));
        return b;
    }
    static double A(Bitmap b,double x,double y){x=Math.Max(0,Math.Min(b.Width-1,x));y=Math.Max(0,Math.Min(b.Height-1,y));int x0=(int)x,y0=(int)y,x1=Math.Min(b.Width-1,x0+1),y1=Math.Min(b.Height-1,y0+1);double fx=x-x0,fy=y-y0;return (b.GetPixel(x0,y0).A*(1-fx)+b.GetPixel(x1,y0).A*fx)*(1-fy)+(b.GetPixel(x0,y1).A*(1-fx)+b.GetPixel(x1,y1).A*fx)*fy;}
    public static Bitmap MakeTornado(string path){using(var s=new Bitmap(path)){if(s.Width!=512||s.Height!=64)throw new Exception("Expected Classic Tornado sheet 512x64");var o=new Bitmap(2048,256,PixelFormat.Format32bppArgb);for(int f=0;f<16;f++)for(int y=0;y<256;y++)for(int x=0;x<128;x++){double a=A(s,f*32+x/4.0,y/4.0);if(a<1)continue;double u=x/127.0,v=y/255.0,p=f*Math.PI/8,center=.5+.075*Math.Sin(v*8*Math.PI+p),angle=Math.Atan2(u-center,v-.52),curl=Math.Sin(v*5.2*Math.PI+angle*1.4+p),n=N(x+f*17,y+f*31,128),q=Math.Max(0,Math.Min(1,.54+.25*curl+.12*(n-.5))),edge=Math.Max(0,1-Math.Abs(u-center)*2.0),ribbon=Math.Sin(v*5.2*Math.PI+angle*1.4+p);double r=14+14*q+edge*10,g=80+128*q+15*(1-v)+edge*19,b=111+112*q+12*v+edge*21;if(ribbon>.93){r=155;g=247;b=241;}else if(curl<-.87){r=8;g=54;b=72;}o.SetPixel(f*128+x,y,Color.FromArgb(C(a),C(r),C(g),C(b)));}return o;}}
    public static Bitmap MakeRock(string srcPath,string tilePath){using(var s=new Bitmap(srcPath)){var o=new Bitmap(512,512,PixelFormat.Format32bppArgb);for(int y=0;y<512;y++)for(int x=0;x<512;x++){Color a=s.GetPixel((int)((x+.5)*s.Width/512),(int)((y+.5)*s.Height/512));double lum=(a.R+a.G+a.B)/(3.0*255),n=(N(x,y,512)-.5)*8,hot=Math.Max(0,Math.Min(.48,(.34-lum)*1.65));o.SetPixel(x,y,Color.FromArgb(255,C((17+lum*62)*(1-hot)+(225+n)*hot+n),C((13+lum*40)*(1-hot)+(72+n*.3)*hot+n*.7),C((18+lum*43)*(1-hot)+(15+n*.2)*hot+n*.55)));}for(int i=0;i<512;i++){o.SetPixel(i,511,o.GetPixel(i,0));o.SetPixel(511,i,o.GetPixel(0,i));}return o;}}
}
'@

function Hash([string]$f){$s=[Security.Cryptography.SHA256]::Create();try{return ([BitConverter]::ToString($s.ComputeHash([IO.File]::ReadAllBytes($f)))).Replace('-','').ToLowerInvariant()}finally{$s.Dispose()}}
function GuidFor([string]$key){$s=[Security.Cryptography.MD5]::Create();try{return ([BitConverter]::ToString($s.ComputeHash([Text.Encoding]::UTF8.GetBytes('azure-dreams-reimagined/'+$key)))).Replace('-','').ToLowerInvariant()}finally{$s.Dispose()}}
function PngMeta([string]$file,[string]$guid,[bool]$mip,[int]$filter,[int]$max){
$txt=@"
fileFormatVersion: 2
guid: $guid
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: $([int]$mip)
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  isReadable: 0
  streamingMipmaps: 0
  textureFormat: 1
  maxTextureSize: $max
  textureSettings:
    serializedVersion: 2
    filterMode: $filter
    aniso: 1
    mipBias: 0
    wrapU: 0
    wrapV: 0
    wrapW: 0
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  textureType: 0
  textureShape: 1
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: $max
    textureCompression: 0
    overridden: 0
  - serializedVersion: 4
    buildTarget: WebGL
    maxTextureSize: $max
    textureCompression: 1
    overridden: 1
  userData:
  assetBundleName:
  assetBundleVariant:
"@
[IO.File]::WriteAllText($file+'.meta',$txt.TrimStart(),[Text.UTF8Encoding]::new($false))
}
function PngMetaFromTemplate([string]$file,[string]$template,[string]$guid,[int]$filter){
    $txt=Get-Content $template -Raw
    $txt=[regex]::Replace($txt,'(?m)^guid:.*$',"guid: $guid",1)
    $txt=[regex]::Replace($txt,'(?m)^    filterMode: \d+$',"    filterMode: $filter",1)
    $txt=[regex]::Replace($txt,'(?m)^    wrapU: \d+$','    wrapU: 0')
    $txt=[regex]::Replace($txt,'(?m)^    wrapV: \d+$','    wrapV: 0')
    $txt=[regex]::Replace($txt,'(?m)^    wrapW: \d+$','    wrapW: 0')
    [IO.File]::WriteAllText($file+'.meta',$txt,[Text.UTF8Encoding]::new($false))
}
$rock=Join-Path $M 'Rock.png';$rockBase=Join-Path $B 'Rock.png'
if(!(Test-Path $rockBase)){Copy-Item $rock $rockBase;Copy-Item ($rock+'.meta') (Join-Path $B 'Rock.png.meta')}
$ct=Join-Path $C 'VolcanoLavaTile.png';$ht=Join-Path $H 'VolcanoLavaTile.png';$tt=Join-Path $H 'Tornado.png';$cat=Join-Path $H 'obstacles.json'
$b=[VolcanoArtBuilder]::MakeTile($false);$b.Save($ct,[Drawing.Imaging.ImageFormat]::Png);$b.Dispose()
$b=[VolcanoArtBuilder]::MakeTile($true);$b.Save($ht,[Drawing.Imaging.ImageFormat]::Png);$b.Dispose()
foreach($path in @($ct,$ht)){
    $tile=[Drawing.Bitmap]::new($path)
    $n=$tile.Width
    $grid=[Drawing.Bitmap]::new(3*$n,3*$n)
    $brush=[Drawing.TextureBrush]::new($tile)
    $canvas=[Drawing.Graphics]::FromImage($grid)
    $canvas.FillRectangle($brush,0,0,$grid.Width,$grid.Height)
    $grid.Save((Join-Path $A "Lava-$n-grid.png"),[Drawing.Imaging.ImageFormat]::Png)
    $canvas.Dispose();$brush.Dispose();$grid.Dispose()
    for($i=0;$i -lt $n;$i++){
        if($tile.GetPixel(0,$i).ToArgb() -ne $tile.GetPixel(($n-1),$i).ToArgb() -or $tile.GetPixel($i,0).ToArgb() -ne $tile.GetPixel($i,($n-1)).ToArgb()){throw "Seam $path $i"}
    }
    $tile.Dispose()
}
$b=[VolcanoArtBuilder]::MakeTornado((Join-Path $C 'Tornado.png'));$b.Save($tt,[Drawing.Imaging.ImageFormat]::Png);$b.Dispose()
$b=[VolcanoArtBuilder]::MakeRock($rockBase,$ht);$b.Save($rock,[Drawing.Imaging.ImageFormat]::Png);$b.Dispose()
$json=Get-Content (Join-Path $C 'obstacles.json') -Raw|ConvertFrom-Json;$t=$json.obstacles|Where-Object name -eq 'Tornado'
$t.x*=4;$t.y*=4;$t.width*=4;$t.height*=4;$t.scaleX/=4;$t.scaleY/=4;$t.sha256=Hash $tt
[IO.File]::WriteAllText($cat,(ConvertTo-Json -InputObject $json -Depth 10)+[Environment]::NewLine,[Text.UTF8Encoding]::new($false))
PngMetaFromTemplate $ct (Join-Path $C 'Tornado.png.meta') (GuidFor 'Tower/Retail/Obstacles/VolcanoLavaTile') 0
PngMetaFromTemplate $ht (Join-Path $M 'Rock.png.meta') (GuidFor 'Reimagined/Tower/Retail/Obstacles/VolcanoLavaTile') 1
PngMetaFromTemplate $tt (Join-Path $C 'Tornado.png.meta') (GuidFor 'Reimagined/Tower/Retail/Obstacles/Tornado') 1
$cg=GuidFor 'Reimagined/Tower/Retail/Obstacles/obstacles'
[IO.File]::WriteAllText($cat+'.meta',"fileFormatVersion: 2"+[Environment]::NewLine+"guid: $cg"+[Environment]::NewLine+"TextScriptImporter:"+[Environment]::NewLine+"  externalObjects: {}"+[Environment]::NewLine,[Text.UTF8Encoding]::new($false))
# Backup is retained above; this report and preview are outside Resources.
$report=[ordered]@{classicTornadoSha256=(Hash (Join-Path $C 'Tornado.png'));classicVolcanoRockSha256=(Hash (Join-Path $C 'VolcanoRock.png'));tornadoCells='16 x 128x256 HD';tornadoWorldScalePreserved=$true;tornadoNativeTicksPreserved=$true;tileClassic='32x32';tileHd='256x256';rockHd='512x512';hdCatalogHasAllRetailObstacles=($json.obstacles.Count-eq 4);assetGenerator='Tools/build_volcano_tower_art.py';artMethod='Local procedural reconstruction guided by extracted Classic alpha masks; external ImageGen unavailable.';outputs=[ordered]@{}}
foreach($f in @($ct,$ht,$tt,$cat,$rock)){$relative=$f.Substring($P.Length+1).Replace('\','/');$report.outputs[$relative]=[ordered]@{sha256=(Hash $f);bytes=(Get-Item $f).Length}}
[IO.File]::WriteAllText((Join-Path $A 'source-and-output.json'),(ConvertTo-Json $report -Depth 5),[Text.UTF8Encoding]::new($false))
[IO.File]::WriteAllText((Join-Path $A 'README.md'),"HD tornado: 16 frames guided by the extracted Classic alpha mask, 4x cel resolution with scale compensation, native ticks/pivot/additive material preserved. Redesigned Volcano uses a new lava-cracked rock material; Classic VolcanoRock sprite is untouched. Standalone lava tile resource: Tower/Retail/Obstacles/VolcanoLavaTile (32x32 Classic, 256x256 Redesigned). It is not assigned to a floor theme. Art is a local procedural interpretation, not an original-disc extraction.",[Text.UTF8Encoding]::new($false))
$preview=New-Object Drawing.Bitmap(1024,680);$g=[Drawing.Graphics]::FromImage($preview);$g.Clear([Drawing.Color]::FromArgb(24,29,34));$font=New-Object Drawing.Font('Segoe UI',12,[Drawing.FontStyle]::Regular)
$g.DrawString('CLASSIC LAVA TILE - 32 px',$font,[Drawing.Brushes]::White,24,16);$g.DrawString('HD LAVA TILE - 256 px',$font,[Drawing.Brushes]::White,286,16);$g.DrawString('HD VOLCANO ROCK',$font,[Drawing.Brushes]::White,548,16)
$ci=[Drawing.Image]::FromFile($ct);$hi=[Drawing.Image]::FromFile($ht);$ri=[Drawing.Image]::FromFile($rock);$ti=[Drawing.Image]::FromFile($tt)
$g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::NearestNeighbor;$g.DrawImage($ci,24,48,256,256);$g.DrawImage($hi,286,48,256,256)
$g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic;$g.DrawImage($ri,548,48,450,450);$g.DrawString('HD TORNADO - RETAIL 16-FRAME LAYOUT',$font,[Drawing.Brushes]::White,24,460);$g.DrawImage($ti,24,486,960,120)
$preview.Save((Join-Path $A 'Volcano-Tornado-Lava-Preview.png'),[Drawing.Imaging.ImageFormat]::Png)
foreach($img in @($ci,$hi,$ri,$ti)){$img.Dispose()};$font.Dispose();$g.Dispose();$preview.Dispose()
$classicCheck=New-Object Drawing.Bitmap($ct);$hdCheck=New-Object Drawing.Bitmap($ht);$torCheck=New-Object Drawing.Bitmap($tt);$rockCheck=New-Object Drawing.Bitmap($rock)
if($classicCheck.Width-ne 32-or $classicCheck.Height-ne 32-or $hdCheck.Width-ne 256-or $hdCheck.Height-ne 256-or $torCheck.Width-ne 2048-or $torCheck.Height-ne 256-or $rockCheck.Width-ne 512-or $rockCheck.Height-ne 512){throw 'Unexpected generated dimensions.'}
for($i=0;$i-lt 256;$i++){if($hdCheck.GetPixel($i,0).ToArgb()-ne $hdCheck.GetPixel($i,255).ToArgb()-or $hdCheck.GetPixel(0,$i).ToArgb()-ne $hdCheck.GetPixel(255,$i).ToArgb()){throw 'HD tile is not seamless.'}}
$transparent=0;for($f=0;$f-lt 16;$f++){for($y=0;$y-lt 256;$y+=8){for($x=0;$x-lt 128;$x+=8){if($torCheck.GetPixel($f*128+$x,$y).A-eq 0){$transparent++}}}}
if($transparent-eq 0-or $json.obstacles.Count-ne 4){throw 'Tornado alpha/catalog validation failed.'}
foreach($img in @($classicCheck,$hdCheck,$torCheck,$rockCheck)){$img.Dispose()}
Write-Output 'PASS: HD tornado overlay, lava rock, seamless paired lava tiles, full import metadata and preview generated.'

