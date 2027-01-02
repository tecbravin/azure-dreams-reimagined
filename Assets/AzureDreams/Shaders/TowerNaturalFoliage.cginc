#ifndef AZURE_TOWER_NATURAL_FOLIAGE
#define AZURE_TOWER_NATURAL_FOLIAGE
#include "Assets/AzureDreams/Shaders/AzureLightPools.hlsl"
float4 _TowerPropFocus;
float4 _AzureShockwave;
#ifdef UNIVERSAL_PIPELINE_CORE_INCLUDED
CBUFFER_START(UnityPerMaterial)
float _GroundFinish;
CBUFFER_END
#else
float _GroundFinish;
#endif
sampler2D _PropMaterials;

float3 PropWind(float3 world,float2 uv,float leaf)
{
    if (uv.x>=0 && uv.x<=1 && leaf>.5)
    {
        float phase=dot(world.xz,float2(1.13,.67))+_Time.y*1.83;
        world.xz+=float2(.028,.014)*uv.y*uv.y*(sin(phase)+.35*sin(phase*2.13));
        if (_AzureShockwave.w > 0.001)
        {
            float2 toLeaf = world.xz - _AzureShockwave.xz;
            float dist2 = dot(toLeaf, toLeaf);
            if (dist2 > 0.0001 && dist2 < 12.25)
            {
                float falloff = saturate(1.0 - sqrt(dist2) * (1.0 / 3.5));
                world.xz += normalize(toLeaf) * (0.14 * falloff * falloff * _AzureShockwave.w * uv.y * uv.y);
            }
        }
    }
    return world;
}
half3 TowerSurface(float2 cell, float2 p)
{
    return tex2D(_PropMaterials,(float2(cell.x,3-cell.y)+.04+.92*saturate(p))*.25).rgb;
}
float SoilHash(float2 cell) { return AZURE_NOISE_TAP((cell + .5) / 256.0).g; } // whole numbers only
half4 TowerPlantSoil(float2 uv)
{
    float2 p=float2(uv.x+3,uv.y);
    float grain=SoilHash(floor(p*110));
    float edge=min(min(p.x,1-p.x),min(p.y,1-p.y));
    float depth=smoothstep(0,.13,edge);
    half4 ground=half4(0,0,0,1);
    if (_GroundFinish>.5)
    {
        float3 tile=TowerSurface(float2(3,3),p);
        float3 tint=_GroundFinish<1.5 ? float3(.61,.35,.17) :
                    _GroundFinish<2.5 ? float3(.48,.43,.38) :
                    _GroundFinish<3.5 ? float3(.27,.49,.68) : float3(.44,.39,.29);
        float2 chip=frac(p*12)-.5;
        float scatter=step(.73,SoilHash(floor(p*12)))*(1-smoothstep(.17,.27,length(chip*float2(1,1.7))));
        ground=half4(tint*(.46+.51*depth)*(.28+tile+.16*grain+scatter*.58),1);
    }
    else
    {
        float lumps=SoilHash(floor(p*19));
        float3 earth=lerp(float3(.055,.027,.012),float3(.24,.135,.065),depth);
        earth*=.58+.22*lumps+.14*grain+TowerSurface(float2(1,2),p)*.77;
        float root=0,shadow=0;
        for(int i=0;i<4;i++)
        {
            float lane=.16+i*.22+sin(p.y*7+i*2)*.055+sin(p.y*19+i)*.012;
            float width=.008+(1-p.y)*.010;
            root=max(root,1-smoothstep(width,width+.006,abs(p.x-lane)));
            shadow=max(shadow,1-smoothstep(width+.007,width+.025,abs(p.x-lane-.018)));
            float twig=abs(p.y-(.22+i*.16)-(p.x-lane)*.65);
            root=max(root,(1-smoothstep(.004,.010,twig))*(1-smoothstep(.06,.19,abs(p.x-lane))));
        }
        earth*=1-shadow*.48;
        earth=lerp(earth,float3(.37,.235,.11)*(.75+.25*grain),root*.85);
        ground=half4(earth,1);
    }
    return ground;
}
half4 TowerLeafColor(float4 color, float2 uv, float3 normal)
{
    half4 result=half4(color.rgb,1);
    if (uv.x >= 2)
    {
        float3 n = normalize(normal);
        float shade = .64 + .45 * abs(dot(n, float3(-0.3881845, 0.8626322, -0.3278002)));
        float2 p = float2(uv.x-2*floor(uv.x*.5),uv.y);
        float3 base = color.rgb;
        if (uv.x < 4)
        {
            float2 grain = abs(n.y)>.6 ? p : p.yx;
            base *= .24+1.22*TowerSurface(float2(2,3),grain);
        }
        else if (uv.x < 6)
        {
            float ring=frac(p.y*610+.13*sin(p.x*25));
            base *= .76+.18*smoothstep(.04,.3,ring)+.19*TowerSurface(float2(2,3),p);
        }
        else if (uv.x < 8)
        {
            float d = abs(dot(n, float3(0.3813850, 0.5244044, 0.7627701)));
            float d2 = d * d;
            float d4 = d2 * d2;
            float glint = d4 * d4;
            base *= .54+TowerSurface(float2(0,3),p)*.92;
            base += float3(1,.74,.35)*(.26*glint+.08*saturate(p.y));
        }
        else if (uv.x < 10)
        {
            float2 cell = base.r>.5 ? float2(3,1) : float2(2,2);
            float3 crystal=TowerSurface(cell,p);
            base=base*(.46+.68*crystal)+.24*crystal*saturate(p.y);
        }
        else if (uv.x < 12)
        {
            float sn, cs;
            sincos(p.x*6.283185, sn, cs);
            float2 disc = .5 + float2(cs, sn)*saturate((p.y*1.5-1.13)*(1.0/.08))*.48;
            float coal = saturate(TowerSurface(float2(3,0),disc).r*1.75+.32-length(disc-.5)*.53);
            coal*=.91+.08*sin(_Time.y*4.8+disc.x*16)+.05*sin(_Time.y*6.2+disc.y*21);
            base=lerp(float3(.27,.045,.012),float3(1,.69,.12),coal*coal);
            shade=1;
        }
        else
        {
            float3 stone=TowerSurface(uv.x<14 ? float2(3,3) : float2(3,0),p);
            base*=.36+1.23*stone;
        }
        result=half4(base*shade,1);
    }
    else if (uv.x < -1)
    {
        result = TowerPlantSoil(uv);
    }
    else
    {
        float3 surface = color.rgb;
        if (color.a > 0.001)
        {
            float side = abs(uv.x-.5)*2;
            float vein = 1-smoothstep(.012,.045,abs(uv.x-.5));
            float branch = abs(frac(uv.y*6-side*.74+side*side*.33)-.5);
            float veins = (1-smoothstep(.018,.065,branch))*(1-smoothstep(.75,1,side));
            float edge = smoothstep(.72,1,side);
            float flecks = sin(uv.x*87+sin(uv.y*43))*sin(uv.y*112)*.025;
            float3 leaf = color.rgb*(1-edge*.19+flecks);
            leaf += color.rgb*float3(.35,.38,.16)*(vein*.95+veins*.48);
            surface = lerp(color.rgb,leaf,color.a);
        }
        static const float3 leafLight = float3(-0.3577709, 0.8944272, -0.2683282); // normalize((-0.4, 1, -0.3))
        float light = .71+.33*abs(dot(normalize(normal),leafLight));
        // Subtle backlit translucency toward thin leaf tips when catching overhead light.
        float backlit = saturate(uv.y) * saturate(1.0 - abs(uv.x - .5) * 1.15) * color.a;
        result = half4(surface * light + surface * float3(.20, .24, .07) * backlit, 1);
    }
    return result;
}

half4 ShadeTowerPropLit(float4 color,float2 uv,float3 normal,float3 world,float2 pixel,float3 specLight)
{
    if (uv.x>=0 && _TowerPropFocus.w>.5)
    {
        // Project onto the viewing plane so only foreground fragments covering Koh fade.
        float3 delta=world-_TowerPropFocus.xyz-float3(0,.56,0);
        float3 view=mul((float3x3)UNITY_MATRIX_V,delta);
        if (view.z>.08 && delta.y>-.47)
        {
            float2 vxy=view.xy*float2(1.75,1);
            float r2=dot(vxy,vxy);
            if (r2<.6241)
            {
                float coverage=.16+.84*smoothstep(.52,.79,sqrt(r2));
                clip(coverage-frac(dot(floor(pixel),float2(.75487766,.56984029))));
            }
        }
    }
    bool contact=uv.x< -4;
    if(contact) uv.x+=3;
    half3 rgb=TowerLeafColor(color,uv,normal).rgb;
    if (uv.x< -1 && contact)
    {
        float d=length(uv+float2(2.5,-.5));
        rgb*=.39+.61*smoothstep(.14,.49,d);
    }
    if (uv.x>=6 && uv.x<10)
    {
        float3 n=normalize(normal);
        float3 eye=normalize(_WorldSpaceCameraPos-world);
        float sh=saturate(abs(dot(n,normalize(eye+specLight))));
        float sh2=sh*sh;
        float sh4=sh2*sh2;
        float sh8=sh4*sh4;
        float shine=sh8*sh8*sh4;
        if (uv.x<8)
            rgb+=shine*float3(.29,.24,.16);
        else
        {
            // Crystal formations: camera-driven cold rim-light + gentle faceted twinkle.
            float rim=pow(1.0-saturate(abs(dot(n,eye))),2.4);
            float twinkle=0.72+0.28*sin(_Time.y*2.4+dot(world.xz,float2(2.1,1.7))+world.y*3.2);
            rgb+=shine*float3(.42,.58,.72)*twinkle+rim*float3(.22,.36,.52)*twinkle;
        }
    }
    return half4(AzureApplyLightPools(rgb,world),1);
}

half4 ShadeTowerProp(float4 color,float2 uv,float3 normal,float3 world,float2 pixel)
{
    return ShadeTowerPropLit(color,uv,normal,world,pixel,normalize(float3(.6*sin(_Time.y*.77),.74,.66)));
}
#endif
