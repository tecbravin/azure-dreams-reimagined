// Bakes the Reimagined tower fractal (FractalBackdropFlow.hlsl) into a screen-space texture at ~2x the
// final pixel grid (TowerGameController.RetailFloorMesh.cs, in bands, 30 images per second). The backdrop
// shader then just samples it: computing the set per supersampled pixel cost up to ~6 M pixels x 110
// iterations per frame, for a background that is averaged down to 240p/480p anyway.
Shader "Hidden/AzureDreams/FractalBake"
{
    Properties { _MainTex ("Unused", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Assets/AzureDreams/Shaders/FractalBackdropFlow.hlsl"
            float4 _FractalFlow, _FractalShape, _FractalPattern;
            float4 _FractalDeep, _FractalMiddle, _FractalAccent, _FractalHigh, _FractalInterior;
            float4 _FractalBakeSize; // xy: texture size in pixels
            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 pixel = i.uv * _FractalBakeSize.xy;
                return fixed4(AzureFractalLive(pixel, _FractalBakeSize.xy, _FractalFlow, _FractalShape, _FractalPattern,
                    _FractalDeep.rgb, _FractalMiddle.rgb, _FractalAccent.rgb, _FractalHigh.rgb, _FractalInterior.rgb), 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
