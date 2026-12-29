Shader "AzureDreams/InteriorObjectSurface"
{
    Properties
    {
        _MainTex ("Painted furniture", 2D) = "white" {}
        _ChairWood ("Carved panel aspect (negative for chair)", Float) = 0
        _Relief ("Carved depth", Range(0,1)) = .55
        _KeySheetBackground ("Key sheet background", Float) = 0
        _PlantAtlas ("HD red plant leaves and petals", 2D) = "white" {}
        _PlantKind ("Plant island: leaves / flower / soil", Float) = 0
        _PlantRect ("Native plant UV island", Vector) = (0,0,1,1)
        _LampMode ("3D volumetric lamp mode", Float) = 0
        _CabinetWood ("Wall cabinet double-door carving", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Assets/AzureDreams/Shaders/AzureURP.hlsl"
            #include "Assets/AzureDreams/Shaders/AzureLightPools.hlsl"
            #include "Assets/AzureDreams/Shaders/KohWallFade.cginc"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_PlantAtlas); SAMPLER(sampler_PlantAtlas);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST, _MainTex_TexelSize;
                float _ChairWood;
                float _Relief;
                float _KeySheetBackground;
                float _PlantKind;
                float4 _PlantRect;
                float _LampMode;
                float _CabinetWood;
            CBUFFER_END
            struct Vertex { float4 position:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; float4 color:COLOR; };
            struct Pixel { float4 position:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; float2 uv:TEXCOORD2; float4 color:COLOR; };
            Pixel vert(Vertex v)
            {
                Pixel o;
                o.position=TransformObjectToHClip(v.position.xyz);
                o.world=TransformObjectToWorld(v.position.xyz);
                o.normal=TransformObjectToWorldNormal(v.normal);
                o.uv=v.uv*_MainTex_ST.xy+_MainTex_ST.zw;
                o.color=v.color;
                return o;
            }
            float Lum(float2 uv)
            {
                return dot(SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv).rgb,float3(.2126,.7152,.0722));
            }
            half4 frag(Pixel i):SV_Target
            {
                if (_LampMode > .5)
                {
                    ClipKohWall(i.world,i.position.xy);
                    float3 ln = normalize(i.normal);
                    float3 lview = normalize(_WorldSpaceCameraPos - i.world);
                    if (i.uv.x >= .5)
                    {
                        float ndotv = saturate(abs(dot(ln, lview)));
                        float up = saturate(ln.y * .5 + .5);
                        float socketShade = lerp(.84, 1.0, smoothstep(0.0, .28, i.uv.y));
                        half3 rimCol = half3(.92, .74, .44);
                        half3 midCol = half3(.99, .92, .72);
                        half3 coreCol = half3(1.00, .99, .90);
                        half3 glass = lerp(rimCol, midCol, smoothstep(0.0, .55, ndotv));
                        glass = lerp(glass, coreCol, pow(ndotv, 1.65));
                        glass *= socketShade * lerp(.95, 1.03, up);
                        return half4(max(glass * .92, AzureApplyLightPools(glass, i.world)), 1);
                    }
                    float3 keyDir = normalize(float3(-.28, .78, .55));
                    float3 fillDir = normalize(float3(.35, -.35, .45));
                    float diff = .44 + .46 * saturate(dot(ln, keyDir)) + .14 * saturate(dot(ln, fillDir));
                    half3 bulbGlow = half3(1.0, .83, .48) * (.32 * pow(saturate(i.uv.y), 1.5));
                    float3 halfVec = normalize(keyDir + lview);
                    float spec = pow(saturate(dot(ln, halfVec)), 26.0) * .26 * i.color.a;
                    half3 metal = (i.color.rgb * diff + bulbGlow * i.color.rgb + spec * half3(1.0, .93, .74)) * i.color.a;
                    return half4(AzureApplyLightPools(metal, i.world), 1);
                }
                if (_CabinetWood > .5)
                {
                    ClipKohWall(i.world,i.position.xy);
                    float3 cn = normalize(i.normal);
                    if (i.uv.y >= 1.5 && i.uv.y < 3.5)
                    {
                        float u = saturate(i.uv.x);
                        float w = saturate(i.uv.y - 2.0);
                        float2 wUv = float2(u * .88 + .06, w * .22 + .64);
                        half3 timber = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, wUv).rgb;
                        float g = Lum(wUv + float2(0, .002)) - Lum(wUv - float2(0, .002));
                        timber *= 1.0 + g * .35;
                        float edge = min(1.0 - w, min(u, 1.0 - u) * 4.0);
                        float aa = max(.004, fwidth(edge));
                        float shade = .82 + .18 * smoothstep(0.0, .028 + aa, edge);
                        shade += .14 * (1.0 - smoothstep(.008, .028 + aa, abs(edge - .048)));
                        shade -= .17 * (1.0 - smoothstep(.004, .016 + aa, abs(edge - .118)));
                        shade *= lerp(.74, 1.0, smoothstep(0.0, .24, w));
                        shade *= cn.y < -.1 ? .62 : 1.02;
                        return half4(AzureApplyLightPools(timber * shade, i.world), 1);
                    }
                    if (i.uv.y >= 3.5)
                    {
                        float u = saturate(i.uv.x);
                        float v = saturate(i.uv.y - 4.0);
                        bool stile = u < .18 || u > .82;
                        bool rail = !stile && (v < .12 || v > .88);
                        float2 wUv = rail
                            ? float2(u * .24 + .35, v * .44 + .18)
                            : (stile ? float2(v * .46 + .10, u * .22 + .14) : float2(v * .46 + .32, u * .22 + .42));
                        half3 timber = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, wUv).rgb;
                        float shade = .88 * lerp(.78, 1.0, smoothstep(0.0, .20, u));
                        if (!stile && !rail)
                        {
                            shade *= .86;
                            shade *= lerp(1.0, .74, smoothstep(.83, .88, v));
                            shade *= lerp(1.08, 1.0, smoothstep(.12, .16, v));
                            shade *= lerp(.80, 1.0, smoothstep(.18, .23, min(u, 1.0 - u)));
                        }
                        else if (rail && (abs(u - .18) < .012 || abs(u - .82) < .012))
                            shade *= .74;
                        return half4(AzureApplyLightPools(timber * shade, i.world), 1);
                    }
                    float u = clamp(i.uv.x, 0.0, 2.0);
                    float v = saturate(i.uv.y);
                    float aa = max(.0025, max(fwidth(u), fwidth(v)) * .75);
                    half3 cabColor;
                    bool topBottomTrim = v > .935 || v < .055;
                    bool outerStile = !topBottomTrim && (u < .035 || u > 1.965);
                    bool doorGap = !topBottomTrim && !outerStile &&
                        (u < .048 || u > 1.952 || v < .068 || v > .922 || abs(u - 1.0) < .009);
                    if (topBottomTrim)
                    {
                        float2 tUv = float2(u * .44 + .06, v * .45 + .50);
                        cabColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, tUv).rgb;
                        float s = 1.0;
                        if (v > .935) s = v > .968 ? 1.14 : (v < .944 ? .64 : .98);
                        else s = v > .038 ? 1.08 : (v < .020 ? .72 : .92);
                        cabColor *= s;
                    }
                    else if (outerStile)
                    {
                        float2 sUv = float2(v * .46 + .08, u * .20 + .12);
                        cabColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, sUv).rgb * .92;
                    }
                    else if (doorGap)
                    {
                        float2 gUv = float2(v * .46 + .20, u * .20 + .30);
                        cabColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, gUv).rgb * .30;
                    }
                    else
                    {
                        float door = u < 1.0 ? 0.0 : 1.0;
                        float du = saturate((door < .5 ? (u - .048) : (u - 1.009)) / .943);
                        float dv = saturate((v - .068) / .854);
                        bool dStile = du < .155 || du > .845;
                        bool dRail = !dStile && (dv < .155 || dv > .845);
                        if (dStile)
                        {
                            float2 sUv = float2(dv * .44 + .14 + door * .23, du * .24 + .18);
                            cabColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, sUv).rgb;
                            float edgeL = min(du, 1.0 - du);
                            cabColor *= .92 + .10 * (1.0 - smoothstep(0.0, .025 + aa, edgeL));
                        }
                        else if (dRail)
                        {
                            float2 rUv = float2(du * .38 + .22 + door * .19, dv * .28 + .54);
                            cabColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, rUv).rgb;
                            float seam = min(abs(du - .155), abs(du - .845));
                            cabColor *= lerp(.68, .98, smoothstep(0.0, .008 + aa, seam));
                            if (dv > .845) cabColor *= lerp(1.06, .94, saturate((.99 - dv) * 6.0));
                        }
                        else
                        {
                            float bm = door < .5 ? du : (1.0 - du);
                            float2 pUv = float2(dv * .44 + .28, bm * .30 + .34);
                            cabColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, pUv).rgb;
                            float ix = min(du - .155, .845 - du);
                            float iy = min(dv - .155, .845 - dv);
                            float inset = min(ix, iy);
                            float shade = 1.0;
                            if (inset < .026)
                            {
                                shade = lerp(.40, .54, inset / .026);
                                if (dv > .815) shade *= .78;
                            }
                            else if (inset < .088)
                            {
                                float bt = (inset - .026) / .062;
                                float bev = iy < ix
                                    ? (dv > .5 ? 1.20 : .64)
                                    : (du < .5 ? 1.06 : .82);
                                shade = lerp(bev * .92, bev, smoothstep(0.0, .25, bt));
                                shade = lerp(shade, 1.04, smoothstep(.82, 1.0, bt));
                            }
                            else
                            {
                                shade = lerp(.95, 1.04, dv);
                                shade += .07 * (1.0 - smoothstep(0.0, .012 + aa, abs(inset - .088)));
                            }
                            cabColor *= shade;
                        }
                        // Outer antique-brass barrel hinges
                        bool hingeSide = door < .5 ? (du < .026) : (du > .974);
                        float hingeY = min(abs(dv - .22), abs(dv - .78));
                        if (hingeSide && hingeY < .044)
                        {
                            float hx = door < .5 ? (du / .026) : ((1.0 - du) / .026);
                            float cyl = sqrt(saturate(1.0 - (hx * 2.0 - 1.0) * (hx * 2.0 - 1.0)));
                            cabColor = half3(.62, .47, .22) * (.55 + .65 * cyl);
                        }
                        // Turned antique-brass meeting-stile door knobs
                        float2 kPos = float2(door < .5 ? .912 : .088, .48);
                        float2 kd = (float2(du, dv) - kPos) * float2(.943, .854);
                        float kShadow = length(kd - float2(.008, -.016));
                        cabColor *= lerp(.48, 1.0, smoothstep(.016, .038, kShadow));
                        float kr = length(kd);
                        if (kr < .034)
                        {
                            half3 plate = half3(.48, .36, .17) * (.80 + .30 * saturate(-kd.x * 14.0 + kd.y * 14.0));
                            cabColor = lerp(cabColor, plate, smoothstep(.034, .034 - aa, kr));
                        }
                        if (kr < .023)
                        {
                            float2 q = kd / .023;
                            float3 kn = normalize(float3(q, sqrt(saturate(1.0 - dot(q, q)))));
                            float3 kl = normalize(float3(-.35, .65, .67));
                            float kdiff = .42 + .68 * saturate(dot(kn, kl));
                            float kspec = pow(saturate(dot(kn, normalize(kl + float3(0, 0, 1)))), 22.0) * .55;
                            half3 brass = half3(.82, .64, .27) * kdiff + half3(1.0, .95, .78) * kspec;
                            cabColor = lerp(cabColor, brass, smoothstep(.023, .023 - aa, kr));
                        }
                    }
                    float g2 = Lum(i.uv * .5 + float2(.0015, .0015)) - Lum(i.uv * .5 - float2(.0015, .0015));
                    cabColor *= 1.0 + g2 * .18;
                    return half4(AzureApplyLightPools(cabColor, i.world), 1);
                }
                float2 uv=i.uv;
                float2 plant=(uv*256-_PlantRect.xy)/max(_PlantRect.zw,float2(.001,.001));
                if (_PlantKind>.5 && all(plant>=-.002) && all(plant<=1.002))
                {
                    if (_PlantKind>3.5)
                    {
                        // This captured foliage/fixture island stores its transparent background
                        // as opaque black. Key only this island, never the shared furniture.
                        half4 leaf=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv);
                        clip(min(leaf.a, max(leaf.r,max(leaf.g,leaf.b)))-.055);
                        return half4(AzureApplyLightPools(leaf.rgb,i.world),1);
                    }
                    if (_PlantKind<2.5)
                    {
                        float2 artUv=float2(saturate(plant.x)*.498+.001+(_PlantKind>1.5?.5:0),saturate(plant.y));
                        half4 art=SAMPLE_TEXTURE2D(_PlantAtlas,sampler_PlantAtlas,artUv);
                        clip(art.a-.04);
                        return half4(AzureApplyLightPools(art.rgb,i.world),1);
                    }
                    // Only the horizontal recess becomes soil; ceramic sides/rim are untouched.
                    if (abs(normalize(i.normal).y)>.9)
                    {
                        float grain=frac(sin(dot(floor(i.world.xz*140),float2(127.1,311.7)))*43758.5453);
                        float depth=smoothstep(0,.14,min(min(plant.x,plant.y),min(1-plant.x,1-plant.y)));
                        half3 soil=lerp(half3(.13,.065,.025),half3(.25,.135,.055),depth)*( .88+.24*grain);
                        return half4(AzureApplyLightPools(soil,i.world),1);
                    }
                }
                half4 texel=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv);
                clip(texel.a-.01);
                if (_KeySheetBackground>.5)
                {
                    half3 keyColor=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,_MainTex_TexelSize.xy*.5).rgb;
                    clip(dot(abs(texel.rgb-keyColor),float3(1,1,1))-.001);
                }
                else ClipKohWall(i.world,i.position.xy);
                half3 original=texel.rgb;
                // Screen-space surface gradients follow the existing UV islands and model faces.
                // Broad shallow relief supplies recess shadows while keeping silhouettes/UVs intact.
                float2 dx=ddx(uv),dy=ddy(uv);
                float centre=Lum(uv);
                float gx=Lum(uv+dx)-Lum(uv-dx),gy=Lum(uv+dy)-Lum(uv-dy);
                float3 n=normalize(i.normal);
                float3 px=ddx(i.world),py=ddy(i.world);
                float3 tangent=normalize(px+float3(.00001,0,0));
                float3 bitangent=normalize(py+float3(0,.00001,0));
                float3 reliefNormal=normalize(n-(tangent*gx+bitangent*gy)*_Relief*2.1);
                float key=saturate(dot(reliefNormal,normalize(float3(-.35,.85,-.4))));
                float cavity=saturate((Lum(uv+dx*2)+Lum(uv-dx*2)+Lum(uv+dy*2)+Lum(uv-dy*2))*.25-centre);
                half3 color=original*(.86+.14*key)*(1-cavity*_Relief*.65);
                if (abs(_ChairWood) > .5)
                {
                    float aspect = abs(_ChairWood);
                    float2 p = (uv-.5)*float2(aspect,1);
                    float2 d = .5*float2(aspect,1)-abs(p);
                    float edge = min(d.x,d.y);
                    float aa = max(.002, .55*max(fwidth(p.x),fwidth(p.y)));
                    // Double routed bead with a chain of almond-shaped gouges.
                    float along = d.x < d.y ? d.y : d.x;
                    float wave = abs(sin(max(0,along-.074)*18.84956));
                    float cut = abs(edge-.074)-.029*wave;
                    float groove = min(abs(edge-.022),abs(edge-.127));
                    float shade = .68+.32*smoothstep(0,.018,edge);
                    shade += .40*(1-smoothstep(.004,.009+aa,abs(groove-.014)));
                    shade -= .64*(1-smoothstep(.002,.009+aa,groove));
                    shade += .32*(1-smoothstep(.001,.008+aa,abs(cut-.007)));
                    shade -= (.39+.26*saturate((edge-.074)*38))*(1-smoothstep(-aa,aa,cut));
                    if (_ChairWood < 0)
                    {
                        shade *= .82+.22*abs(i.normal.y)-.16*abs(i.normal.x);
                        // Carved quatrefoil on the upright panel.
                        if (abs(i.normal.z)>.8 && TransformWorldToObject(i.world).y>.501)
                        {
                            float2 r = abs(p);
                            float leaf = length(float2(max(r.x,r.y)-.125,min(r.x,r.y)*1.65))-.107;
                            float motif = min(abs(leaf),abs(length(p)-.046));
                            shade += .36*(1-smoothstep(.004,.015+aa,abs(motif-.022)));
                            shade -= .62*(1-smoothstep(.006,.016+aa,motif));
                        }
                    }
                    color *= max(.23,shade);
                }
                // Restrained highlights on the raised mouldings and rounded shelf edges.
                float3 view=normalize(_WorldSpaceCameraPos-i.world);
                color+=pow(saturate(dot(reflect(-normalize(float3(-.35,.85,-.4)),reliefNormal),view)),24)*.025*_Relief;
                return half4(AzureApplyLightPools(color,i.world),1);
            }
            ENDHLSL
        }
    }
}
