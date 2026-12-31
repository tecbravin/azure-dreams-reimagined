Shader "Hidden/AzureDreams/ScreenDissolve"
{
    // Reimagined screen transition (TowerGameController.ScreenTransition.cs): the black closes in through a
    // noise pattern instead of a flat fade. _Progress 0 = clear, 1 = black. _Mode 1 = tower: the edge of
    // the dissolve glows in _RimColor.
    Properties { _Progress ("Progress", Float) = 0 _Mode ("Mode", Float) = 0 _RimColor ("Rim", Color) = (0.6,0.3,1,1) _Aspect ("Aspect", Float) = 1.333 }
    SubShader
    {
        Tags { "Queue"="Overlay" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Assets/AzureDreams/Shaders/AzureNoise.hlsl"
            float _Progress, _Mode, _Aspect; float4 _RimColor;
            struct A { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 p : TEXCOORD0; float th : TEXCOORD1; };
            V vert(A i)
            {
                V o;
                o.pos = UnityObjectToClipPos(i.vertex);
                o.p = (i.uv - 0.5) * float2(_Aspect, 1);
                o.th = _Progress * 1.12 - 0.06;
                return o;
            }
            float Noise(float2 p) { return AzureNoiseTap(p).r; }
            fixed4 frag(V i) : SV_Target
            {
                if (_Progress <= 0.001) return fixed4(0, 0, 0, 0);
                if (_Progress >= 0.999) return fixed4(0, 0, 0, 1);
                float2 p = i.p;
                float th = i.th;
                float basePat = saturate(1.0 - length(p) * 1.05) * 0.55;
                float n = Noise(p * 5 + 3.1) * 0.5 + Noise(p * 11 + 7.7) * 0.3;
                float approx = basePat + (n + 0.1) * 0.45;
                if (abs(th - approx) < 0.16) n += Noise(p * 23) * 0.2;
                else n += 0.1;
                // Closes from the edges towards the centre, broken up by the noise.
                float pattern = basePat + n * 0.45;
                float a = smoothstep(pattern - 0.035, pattern + 0.035, th);
                float rim = _Mode > 0.5 ? saturate(1.0 - abs(th - pattern) / 0.045) * step(0.01, _Progress) * step(_Progress, 0.99) : 0;
                return fixed4(_RimColor.rgb * rim, max(a, rim * 0.85));
            }
            ENDCG
        }
    }
}
