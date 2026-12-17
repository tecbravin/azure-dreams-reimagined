// Retail tower floor rendering (TowerGameController.RetailFloorMesh.cs): texture modulated by the vertex
// colour, colour 0 transparent as on the PS1. Kept under Resources so it is always included in builds.
Shader "AzureDreams/RetailTowerBackdrop"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        [HideInInspector] _FractalFlow ("Fractal flow", Vector) = (0,0,0,0)
        [HideInInspector] _FractalShape ("Fractal shape", Vector) = (0,0,-0.8,0.156)
        [HideInInspector] _FractalDeep ("Fractal deep", Color) = (0.02,0.01,0.06,1)
        [HideInInspector] _FractalMiddle ("Fractal middle", Color) = (0.3,0.15,0.55,1)
        [HideInInspector] _FractalHigh ("Fractal highlight", Color) = (0.9,1,0.85,1)
        [HideInInspector] _FractalAccent ("Fractal accent", Color) = (0.9,0.4,1,1)
        [HideInInspector] _FractalPattern ("Fractal pattern", Vector) = (2.3,0,0,0)
        [HideInInspector] _FractalStill ("Still fractal, turned here (phones): on, scale x, scale y", Vector) = (0,0,0,0)
        [HideInInspector] _FractalScreenTex ("Baked fractal (screen space)", 2D) = "black" {}
        [HideInInspector] _FractalInterior ("Fractal interior", Color) = (0.02,0.03,0.05,1)
    }
    // URP (HLSL). The Built-in SubShader below stays as the fallback.
    SubShader
    {
        Tags { "RenderType"="Background" "Queue"="Background" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "Assets/AzureDreams/Shaders/AzureURP.hlsl"
            #include "Assets/AzureDreams/Shaders/FractalBackdropFlow.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_FractalScreenTex); SAMPLER(sampler_FractalScreenTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            float4 _FractalFlow;
            float4 _FractalStill;
            float4 _FractalShape;
            float4 _FractalDeep, _FractalMiddle, _FractalHigh, _FractalInterior, _FractalAccent, _FractalPattern;
            CBUFFER_END
            struct AzVertex { float4 vertex : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct AzPixel { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            AzPixel vert(AzVertex v)
            {
                AzPixel o;
                // Fractal mode (Reimagined): the mesh is a full-screen triangle given directly in clip
                // space, so the pattern covers the whole background instead of the retail cylinder.
                o.pos = _FractalFlow.x > 0.5 ? float4(v.vertex.xy, 0, 1) : TransformObjectToHClip(v.vertex.xyz);
                // Far plane, as retail's background ordering table (see Built-in SubShader).
                #if defined(UNITY_REVERSED_Z)
                    o.pos.z = o.pos.w * 0.000001;
                #else
                    o.pos.z = o.pos.w * 0.999999;
                #endif
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                return o;
            }
            // Phones: the image is baked once per floor and turned here, with the rotation of AzureFractalLive.
            float2 FractalUv(float2 uv)
            {
                if (_FractalStill.x < 0.5) return uv;
                float2 p = (uv - 0.5) * _FractalStill.yz;
                return float2(_FractalFlow.z * p.x - _FractalFlow.w * p.y, _FractalFlow.w * p.x + _FractalFlow.z * p.y) + 0.5;
            }
            half4 frag(AzPixel i) : SV_Target
            {
                if (_FractalFlow.x > 0.5)
                    // Baked each frame at ~2x the final pixel grid (FractalBake.shader), then enlarged:
                    // computing the set per supersampled pixel cost up to 6 M pixels x 110 iterations.
                    // GetNormalizedScreenSpaceUV accounts for URP's render scale (supersampling): dividing by
                    // _ScreenParams ran past 1 and smeared the last column into a flat line of colour.
                    return half4(SAMPLE_TEXTURE2D(_FractalScreenTex, sampler_FractalScreenTex, FractalUv(GetNormalizedScreenSpaceUV(i.pos))).rgb, 1);
                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                color.rgb *= i.color.rgb;
                color.a = 1;
                return color;
            }
            ENDHLSL
        }
    }
    SubShader
    {
        Tags { "RenderType"="Background" "Queue"="Background" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Lighting Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Assets/AzureDreams/Shaders/FractalBackdropFlow.hlsl"

            sampler2D _MainTex;
            sampler2D _FractalScreenTex;
            float4 _MainTex_ST;
            float4 _FractalFlow;
            float4 _FractalStill;
            float4 _FractalShape;
            float4 _FractalDeep, _FractalMiddle, _FractalHigh, _FractalInterior, _FractalAccent, _FractalPattern;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = _FractalFlow.x > 0.5 ? float4(v.vertex.xy, 0, 1) : UnityObjectToClipPos(v.vertex);
                // Retail draws this into the background ordering table. Preserve
                // its perspective without clipping the distant tower to the map camera.
                #if defined(UNITY_REVERSED_Z)
                    o.pos.z = o.pos.w * 0.000001;
                #else
                    o.pos.z = o.pos.w * 0.999999;
                #endif
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                return o;
            }

            // Phones: the image is baked once per floor and turned here, with the rotation of AzureFractalLive.
            float2 FractalUv(float2 uv)
            {
                if (_FractalStill.x < 0.5) return uv;
                float2 p = (uv - 0.5) * _FractalStill.yz;
                return float2(_FractalFlow.z * p.x - _FractalFlow.w * p.y, _FractalFlow.w * p.x + _FractalFlow.z * p.y) + 0.5;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                if (_FractalFlow.x > 0.5)
                    return fixed4(tex2D(_FractalScreenTex, FractalUv(i.pos.xy / _ScreenParams.xy)).rgb, 1);
                fixed4 color = tex2D(_MainTex, i.uv);
                
                color.rgb *= i.color.rgb;
                color.a = 1;
                return color;
            }
            ENDCG
        }
    }
}
