#ifndef AZURE_TOWER_NATURAL_FOLIAGE
#define AZURE_TOWER_NATURAL_FOLIAGE
float SoilHash(float2 p) {return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
half4 TowerPlantSoil(float2 uv)
{
    float2 p=float2(uv.x+3,uv.y);
    float grain=SoilHash(floor(p*110));
    float lumps=SoilHash(floor(p*19));
    float edge=min(min(p.x,1-p.x),min(p.y,1-p.y));
    float depth=smoothstep(0,.13,edge);
    float3 earth=lerp(float3(.055,.027,.012),float3(.24,.135,.065),depth);
    earth*=.75+.3*lumps+.22*grain;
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
    return half4(earth,1);
}
half4 TowerLeafColor(float4 color, float2 uv, float3 normal)
{
    half4 result;
    if (uv.x < -1)
    {
        result = TowerPlantSoil(uv);
    }
    else
    {
        float side = abs(uv.x-.5)*2;
        float vein = 1-smoothstep(.012,.045,abs(uv.x-.5));
        float branch = abs(frac(uv.y*6-side*.95)-.5);
        float veins = (1-smoothstep(.018,.065,branch))*(1-smoothstep(.75,1,side));
        float edge = smoothstep(.72,1,side);
        float flecks = sin(uv.x*87+sin(uv.y*43))*sin(uv.y*112)*.025;
        float3 leaf = color.rgb*(1-edge*.19+flecks);
        leaf += color.rgb*float3(.35,.38,.16)*(vein*.7+veins*.30);
        float3 surface = lerp(color.rgb,leaf,color.a);
        float light = .71+.33*abs(dot(normalize(normal),normalize(float3(-.4,1,-.3))));
        result = half4(surface*light,1);
    }
    return result;
}
#endif
