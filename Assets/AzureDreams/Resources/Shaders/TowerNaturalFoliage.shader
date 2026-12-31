Shader "AzureDreams/TowerNaturalFoliage"
{
    Properties { _GroundFinish ("Ground finish", Float) = 0
        _PropMaterials ("Tower prop surfaces", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/AzureDreams/Shaders/TowerNaturalFoliage.cginc"
            struct Vertex {float4 vertex:POSITION;float3 normal:NORMAL;float4 color:COLOR;float2 uv:TEXCOORD0;};
            struct Pixel {float4 position:SV_POSITION;float3 normal:TEXCOORD0;float4 color:COLOR;float2 uv:TEXCOORD1;float3 world:TEXCOORD2;float3 specLight:TEXCOORD3;};
            Pixel vert(Vertex v) {Pixel o;o.world=PropWind(TransformObjectToWorld(v.vertex.xyz),v.uv,v.color.a);o.position=TransformWorldToHClip(o.world);o.normal=TransformObjectToWorldNormal(v.normal);o.color=v.color;o.uv=v.uv;o.specLight=normalize(float3(.6*sin(_Time.y*.77),.74,.66));return o;}
            half4 frag(Pixel i):SV_Target {return ShadeTowerPropLit(i.color,i.uv,i.normal,i.world,i.position.xy,i.specLight);}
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
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Assets/AzureDreams/Shaders/TowerNaturalFoliage.cginc"
            struct Vertex {float4 vertex:POSITION;float3 normal:NORMAL;float4 color:COLOR;float2 uv:TEXCOORD0;};
            struct Pixel {float4 position:SV_POSITION;float3 normal:TEXCOORD0;float4 color:COLOR;float2 uv:TEXCOORD1;float3 world:TEXCOORD2;float3 specLight:TEXCOORD3;};
            Pixel vert(Vertex v) {Pixel o;o.world=PropWind(mul(unity_ObjectToWorld,v.vertex).xyz,v.uv,v.color.a);o.position=UnityWorldToClipPos(o.world);o.normal=UnityObjectToWorldNormal(v.normal);o.color=v.color;o.uv=v.uv;o.specLight=normalize(float3(.6*sin(_Time.y*.77),.74,.66));return o;}
            fixed4 frag(Pixel i):SV_Target {return ShadeTowerPropLit(i.color,i.uv,i.normal,i.world,i.position.xy,i.specLight);}
            ENDCG
        }
    }
}
