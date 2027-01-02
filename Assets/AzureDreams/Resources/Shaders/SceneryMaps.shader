// Draws the two maps of AzureSun.hlsl: 0 = what the sun meets first (depth only), 1 = height, 2 = blur of the height.
Shader "AzureDreams/SceneryMaps"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _PageCrop ("Page crop", Vector) = (1,1,0,0)
        _HeightCap ("Highest", Float) = 100
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off
        HLSLINCLUDE
        #include "Assets/AzureDreams/Shaders/AzureURP.hlsl"
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        TEXTURE2D(_AzureBlurSource); SAMPLER(sampler_AzureBlurSource);
        float4 _PageCrop, _BlurStep;
        float _HeightCap;
        struct Vertex { float4 position : POSITION; float2 uv : TEXCOORD0; };
        struct Pixel { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float height : TEXCOORD1; };
        Pixel vert(Vertex v)
        {
            Pixel o;
            float3 world = TransformObjectToWorld(v.position.xyz);
            o.position = mul(UNITY_MATRIX_VP, float4(world, 1.0));
            o.uv = v.uv;
            o.height = world.y;
            return o;
        }
        void Cut(float2 uv)
        {
            float alpha = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv * _PageCrop.xy + _PageCrop.zw).a;
            if (uv.x > -0.5) clip(alpha - 0.3); // u -1 marks the sand of TownCaptured.shader: solid
        }
        ENDHLSL
        Pass
        {
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(Pixel i) : SV_Target { Cut(i.uv); return 0; }
            ENDHLSL
        }
        Pass
        {
            ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag(Pixel i) : SV_Target { Cut(i.uv); return min(i.height, _HeightCap); }
            ENDHLSL
        }
        Pass
        {
            ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex full
            #pragma fragment blur
            struct Screen { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Screen full(uint id : SV_VertexID)
            {
                Screen o;
                o.position = GetFullScreenTriangleVertexPosition(id);
                o.uv = GetFullScreenTriangleTexCoord(id);
                return o;
            }
            float2 Tap(float2 uv)
            {
                float2 h = SAMPLE_TEXTURE2D_LOD(_AzureBlurSource, sampler_AzureBlurSource, uv, 0).rg;
                return _BlurStep.z > .5 || _BlurStep.w > .5 ? h.rr : h;
            }
            float4 blur(Screen i) : SV_Target
            {
                float2 s = _BlurStep.xy;
                float2 center = Tap(i.uv);
                float2 nearPair = Tap(i.uv + s) + Tap(i.uv - s);
                float broad = center.r * .2 + nearPair.r * .17
                    + (Tap(i.uv + s*2).r + Tap(i.uv - s*2).r) * .115
                    + (Tap(i.uv + s*3).r + Tap(i.uv - s*3).r) * .075
                    + (Tap(i.uv + s*4).r + Tap(i.uv - s*4).r) * .04;
                float tight = center.g * .56 + nearPair.g * .22;
                // Single-channel targets bake a little contact into both blur axes.
                return float4(lerp(broad,tight,.18*_BlurStep.w), tight, 0, 1);
            }
            ENDHLSL
        }
    }
}
