Shader "Hidden/AzureDreams/BellTint"
{
    Properties {
        _Src ("Source", Float) = 2
        _Dst ("Destination", Float) = 3
        _Add ("Additive", Float) = 0
        _Gain ("RGB gain", Vector) = (1,1,1,1) }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        ColorMask RGB
        // Both blend terms contribute half so gains above one survive an LDR target.
        Blend [_Src] [_Dst]
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Gain;
            float _Add;
            float4 vert(float4 vertex : POSITION) : SV_POSITION { return UnityObjectToClipPos(vertex); }
            float4 frag() : SV_Target
            {
                float3 gain = _Gain.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    gain = pow(gain, 2.2);
                #endif
                return float4(gain * lerp(.5, 1., _Add), 1);
            }
            ENDHLSL
        }
    }
}
