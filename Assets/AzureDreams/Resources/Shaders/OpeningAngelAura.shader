Shader "Hidden/AzureDreams/OpeningAngelAura"
{
    Properties { _MainTex ("Angel frames", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            fixed4 frag(v2f_img i) : SV_Target
            {
                fixed4 color = tex2D(_MainTex, i.uv);
                if (color.a <= 0.001 || color.a >= 0.95) return color;
                float2 cell = float2(frac(i.uv.x * 10.0), i.uv.y);
                float2 edge = min(cell, 1.0 - cell);
                float feather = smoothstep(0.0, 0.12, edge.x) * smoothstep(0.0, 0.12, edge.y);
                // Fade the translucent light, keeping opaque halo, feathers and body intact.
                float opaqueArtwork = smoothstep(0.65, 0.95, color.a);
                color.a *= lerp(feather, 1.0, opaqueArtwork);
                return color;
            }
            ENDCG
        }
    }
}
