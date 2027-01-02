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
                float ax = abs(p.x);
                if (ax > 0.55) return fixed4(0, 0, 0, 0);
                float along = saturate((p.y + 0.78) * (1.0 / 1.72)); // 0 at the stem, 1 at the tip
                float halfWidth = 0.86 * pow(along, 0.62) * pow(1.0 - along, 0.85);
                float soft = max(fwidth(p.x), 0.02) * 1.2;
                float blade = saturate((halfWidth - ax) / soft + 0.5) * step(0.001, halfWidth);
                float stem = saturate((0.045 - ax) / soft + 0.5) * step(p.y, -0.7) * step(-0.98, p.y);
                float alpha = max(blade, stem);
                if (alpha <= 0.001) return fixed4(0, 0, 0, 0);
                float side = p.x / max(halfWidth, 0.01);
                float shade = 0.86 + 0.18 * side; // one half catches the light
                float vein = saturate(1.0 - ax * 20.0);
                float ribs = saturate(1.0 - abs(frac((p.y - ax * 0.9) * 3.2) - 0.5) * (1.0 / 0.09)) * 0.35;
                // Subtle backlit sun translucency: thin edges and blade tips glow warmly in sunlight.
                float thinEdge = saturate(1.0 - abs(side) * 0.75) * (0.45 + 0.55 * along);
                fixed3 translucency = input.color.rgb * fixed3(0.26, 0.30, 0.08) * thinEdge;
                fixed3 rgb = input.color.rgb * shade * (1.0 + 0.32 * max(vein, ribs)) + translucency;
                return fixed4(rgb, alpha * input.color.a);
            }
            ENDCG
        }
    }
}
