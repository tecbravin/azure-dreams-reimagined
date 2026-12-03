Shader "AzureDreams/InteriorObjectSurface"
{
    Properties
    {
        _MainTex ("Painted furniture", 2D) = "white" {}
        _Relief ("Carved depth", Range(0,1)) = .55
        _KeySheetBackground ("Key sheet background", Float) = 0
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
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST, _MainTex_TexelSize;
                float _Relief;
                float _KeySheetBackground;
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
