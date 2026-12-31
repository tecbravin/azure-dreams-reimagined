Shader "AzureDreams/ReturnMagic"
{
    // Unlit texture x vertex colour with selectable blending, used by the return magic of the Wind
    // Crystal (TowerGameController.ReturnMagic.cs). _UseStreaks cuts Koh's sprite with the random
    // vertical lines of update_return_magic_ascent: _Streaks is a 64x64 mask over the sprite cell.
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Streaks ("Streak mask", 2D) = "white" {}
        _Cell ("Sprite cell in UV (x, y, width, height)", Vector) = (0, 0, 1, 1)
        _UseStreaks ("Cut with streaks", Float) = 0
        [HideInInspector] _SrcBlend ("Source blend", Float) = 5
        [HideInInspector] _DstBlend ("Destination blend", Float) = 1
        [HideInInspector] _Cull ("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Cull [_Cull] ZWrite Off Blend [_SrcBlend] [_DstBlend]
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_Streaks); SAMPLER(sampler_Streaks);
            CBUFFER_START(UnityPerMaterial)
            float4 _Cell;
            float _UseStreaks;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 cell : TEXCOORD1; half4 color : COLOR; };
            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.cell = (input.uv - _Cell.xy) / max(_Cell.zw, float2(0.0001, 0.0001));
                output.color = input.color;
                return output;
            }
            half4 frag(Varyings input) : SV_Target
            {
                if (_UseStreaks > 0.5)
                    clip(SAMPLE_TEXTURE2D(_Streaks, sampler_Streaks, input.cell).r - 0.5);
                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * input.color;
                clip(color.a - 0.01);
                return color;
            }
            ENDHLSL
        }
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull [_Cull] ZWrite Off Blend [_SrcBlend] [_DstBlend]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _Streaks;
            float4 _Cell;
            float _UseStreaks;
            struct A { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 cell : TEXCOORD1; fixed4 color : COLOR; };
            V vert(A i) { V o; o.pos = UnityObjectToClipPos(i.vertex); o.uv = i.uv; o.cell = (i.uv - _Cell.xy) / max(_Cell.zw, float2(0.0001, 0.0001)); o.color = i.color; return o; }
            fixed4 frag(V i) : SV_Target
            {
                if (_UseStreaks > 0.5) clip(tex2D(_Streaks, i.cell).r - 0.5);
                fixed4 color = tex2D(_MainTex, i.uv) * i.color;
                clip(color.a - 0.01);
                return color;
            }
            ENDCG
        }
    }
}
