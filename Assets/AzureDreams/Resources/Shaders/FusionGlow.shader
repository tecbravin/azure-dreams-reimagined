// Additive light used by the tower fusion presentation (TowerGameController.FusionPresentation.cs).
// Kept under Resources so it is always included in builds.
Shader "AzureDreams/FusionGlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        [PerRendererData] _MonsterIndexed ("Classic indexed monster sheet", Float) = 0
        [PerRendererData] _MonsterPaletteRow ("Genus palette row", Float) = 0
        [PerRendererData] _MonsterPaletteLut ("Monster palette LUT 64x4", 2D) = "white" {}
    }
    // URP (HLSL). The Built-in SubShader below stays as the fallback.
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha One
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Assets/AzureDreams/Shaders/AzureURP.hlsl"
            #include "Assets/AzureDreams/Shaders/AzureMonsterPalette.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            float _MonsterIndexed, _MonsterPaletteRow;   // monster defeat fade on a Classic indexed sheet
            CBUFFER_END
            struct AzVertex { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct AzPixel { float4 pos : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            AzPixel vert(AzVertex v)
            {
                AzPixel o;
                o.pos = TransformObjectToHClip(v.vertex.xyz);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }
            half4 frag(AzPixel i) : SV_Target
            {
                if (i.color.a <= 0.001h) return half4(0, 0, 0, 0);
                // Indexed sheets: top mip only, so palette indices are never averaged.
                half4 texel;
                if (_MonsterIndexed > 0.5)
                    texel = AzMonsterPaletteTexel(SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, i.uv, 0), _MonsterPaletteRow);
                else
                    texel = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                return texel * i.color;
            }
            ENDHLSL
        }
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" }
        Cull Off
        ZWrite Off
        Lighting Off
        Blend SrcAlpha One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _MonsterPaletteLut;
            float _MonsterIndexed, _MonsterPaletteRow;

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 texel = tex2D(_MainTex, i.uv);
                if (_MonsterIndexed > 0.5 && texel.a > 0)
                {
                    float index = floor(texel.r * 255.0 + 0.5);
                    if (index < 0.5) texel = fixed4(0, 0, 0, 0);
                    fixed4 colour = index < 64 ? tex2Dlod(_MonsterPaletteLut, float4((index + 0.5) / 64.0, (_MonsterPaletteRow + 0.5) / 4.0, 0, 0)) : fixed4(0, 0, 0, 0);
                    if (colour.a > 0.5) texel.rgb = colour.rgb;
                }
                return texel * i.color;
            }
            ENDCG
        }
    }
}
