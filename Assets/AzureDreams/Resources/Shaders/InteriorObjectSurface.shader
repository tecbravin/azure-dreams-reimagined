Shader "AzureDreams/InteriorObjectSurface"
{
    Properties
    {
        _MainTex ("Painted furniture", 2D) = "white" {}
        _Relief ("Carved depth", Range(0,1)) = .55
        _KeySheetBackground ("Key sheet background", Float) = 0
        _PlantAtlas ("HD red plant leaves and petals", 2D) = "white" {}
        _PlantKind ("Plant island: leaves / flower / soil", Float) = 0
        _PlantRect ("Native plant UV island", Vector) = (0,0,1,1)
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
                float _Relief;
                float _KeySheetBackground;
                float _PlantKind;
                float4 _PlantRect;
            CBUFFER_END
            struct Vertex { float4 position:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; };
            struct Pixel { float4 position:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; float2 uv:TEXCOORD2; };
            Pixel vert(Vertex v)
            {
                Pixel o;
                o.position=TransformObjectToHClip(v.position.xyz);
                o.world=TransformObjectToWorld(v.position.xyz);
                o.normal=TransformObjectToWorldNormal(v.normal);
                o.uv=v.uv*_MainTex_ST.xy+_MainTex_ST.zw;
                return o;
            }
            float Lum(float2 uv)
            {
                return dot(SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv).rgb,float3(.2126,.7152,.0722));
            }
            half4 frag(Pixel i):SV_Target
            {
                float2 uv=i.uv;
                float2 plant=(uv*256-_PlantRect.xy)/max(_PlantRect.zw,float2(.001,.001));
                if (_PlantKind>.5 && all(plant>=-.002) && all(plant<=1.002))
                {
                    if (_PlantKind>3.5)
                    {
                        // This captured foliage island stores its transparent background
                        // as opaque black. Key only this island, never the shared furniture.
                        half4 leaf=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv);
                        clip(min(leaf.a, max(leaf.r,max(leaf.g,leaf.b)))-.065);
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
                // Restrained highlights on the raised mouldings and rounded shelf edges.
                float3 view=normalize(_WorldSpaceCameraPos-i.world);
                color+=pow(saturate(dot(reflect(-normalize(float3(-.35,.85,-.4)),reliefNormal),view)),24)*.025*_Relief;
                return half4(AzureApplyLightPools(color,i.world),1);
            }
            ENDHLSL
        }
    }
}
