Shader "AzureDreams/TowerNaturalFoliage"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/AzureDreams/Shaders/TowerNaturalFoliage.cginc"
            struct Vertex {float4 vertex:POSITION;float3 normal:NORMAL;float4 color:COLOR;float2 uv:TEXCOORD0;};
            struct Pixel {float4 position:SV_POSITION;float3 normal:TEXCOORD0;float4 color:COLOR;float2 uv:TEXCOORD1;};
            Pixel vert(Vertex v) {Pixel o;o.position=TransformObjectToHClip(v.vertex.xyz);o.normal=TransformObjectToWorldNormal(v.normal);o.color=v.color;o.uv=v.uv;return o;}
            half4 frag(Pixel i):SV_Target {return TowerLeafColor(i.color,i.uv,i.normal);}
            ENDHLSL
        }
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Assets/AzureDreams/Shaders/TowerNaturalFoliage.cginc"
            struct Vertex {float4 vertex:POSITION;float3 normal:NORMAL;float4 color:COLOR;float2 uv:TEXCOORD0;};
            struct Pixel {float4 position:SV_POSITION;float3 normal:TEXCOORD0;float4 color:COLOR;float2 uv:TEXCOORD1;};
            Pixel vert(Vertex v) {Pixel o;o.position=UnityObjectToClipPos(v.vertex);o.normal=UnityObjectToWorldNormal(v.normal);o.color=v.color;o.uv=v.uv;return o;}
            fixed4 frag(Pixel i):SV_Target {return TowerLeafColor(i.color,i.uv,i.normal);}
            ENDCG
        }
    }
}
