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
            struct v2f { float4 pos : SV_POSITION; float4 tint : COLOR; };
            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                float3 gain = _Gain.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    gain = pow(gain, 2.2);
                #endif
                o.tint = float4(gain * lerp(.5, 1., _Add), 1);
                return o;
            }
            float4 frag(v2f i) : SV_Target { return i.tint; }
            ENDHLSL
        }
    }
}
