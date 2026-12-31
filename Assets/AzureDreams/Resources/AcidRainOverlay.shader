Shader "AzureDreams/AcidRainOverlay"
{
    SubShader
    {
        Tags { "Queue"="Overlay" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Output { float4 position : SV_POSITION; half4 color : COLOR; };
            Output vert(float4 vertex : POSITION, half4 color : COLOR)
            {
                Output o;
                o.position = UnityObjectToClipPos(vertex);
                o.color = color;
                return o;
            }
            half4 frag(Output i) : SV_Target { return i.color; }
            ENDCG
        }
    }
}
