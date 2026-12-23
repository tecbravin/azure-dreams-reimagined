// A small drawn leaf for TowerGameController.TownWind.cs: pointed oval, pale midrib and veins. Colour from the particle.
Shader "AzureDreams/TownLeaf"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Attributes { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.pos = UnityObjectToClipPos(input.vertex);
                output.color = input.color;
                output.uv = input.uv * 2.0 - 1.0;
                return output;
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                float2 p = input.uv;
                p.x += (p.y * p.y - 0.3) * 0.16; // slightly curved
                float along = saturate((p.y + 0.78) / 1.72); // 0 at the stem, 1 at the tip
                float halfWidth = 0.86 * pow(along, 0.62) * pow(1.0 - along, 0.85);
                float soft = max(fwidth(p.x), 0.02) * 1.2;
                float blade = saturate((halfWidth - abs(p.x)) / soft + 0.5) * step(0.001, halfWidth);
                float stem = saturate((0.045 - abs(p.x)) / soft + 0.5) * step(p.y, -0.7) * step(-0.98, p.y);
                float side = p.x / max(halfWidth, 0.01);
                float shade = 0.86 + 0.18 * side; // one half catches the light
                float vein = saturate(1.0 - abs(p.x) / 0.05);
                float ribs = saturate(1.0 - abs(frac((p.y - abs(p.x) * 0.9) * 3.2) - 0.5) / 0.09) * 0.35;
                fixed3 rgb = input.color.rgb * shade * (1.0 + 0.32 * max(vein, ribs));
                return fixed4(rgb, max(blade, stem) * input.color.a);
            }
            ENDCG
        }
    }
}
