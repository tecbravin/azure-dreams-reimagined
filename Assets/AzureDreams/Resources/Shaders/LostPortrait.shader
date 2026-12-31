Shader "Hidden/AzureDreams/LostPortrait"
{
    Properties { _MainTex ("Portrait", 2D) = "white" {} }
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
            float _Indexed;
            float4 frag(v2f_img i) : SV_Target
            {
                float4 c = tex2D(_MainTex, i.uv);
                if (_Indexed > .5) c = float4(c.r, 0, 0, step(.5 / 255., c.r));
                float y = floor(dot(floor(saturate(c.rgb) * 255. + .5), float3(77,150,29)) / 256.) / 255.;
                #ifndef UNITY_COLORSPACE_GAMMA
                y = GammaToLinearSpaceExact(y);
                #endif
                return float4(y,y,y,c.a);
            }
            ENDCG
        }
    }
}
