// Retail tower floor rendering (TowerGameController.RetailFloorMesh.cs): texture modulated by the vertex
// colour, colour 0 transparent as on the PS1. Kept under Resources so it is always included in builds.
Shader "AzureDreams/RetailTowerTile"
{
    Properties
    {
        _TowerBiome ("HD biome", Float) = 0
        _MainTex ("Texture", 2D) = "white" {}
        [HideInInspector] _SmoothSheet ("Sheet is bilinear", Float) = 0
    }
    // URP (HLSL). The Built-in SubShader below stays as the fallback.
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Cull Back
        ZWrite On
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Assets/AzureDreams/Shaders/AzureURP.hlsl"
            #include "Assets/AzureDreams/Shaders/KohWallFade.cginc"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            float4 _MainTex_TexelSize;
            float _TowerBiome;
            float _SmoothSheet; // the sheet uses the bilinear filter (HD): one read does the work of four
            CBUFFER_END
            #define AZURE_SMOOTH_SHEET _SmoothSheet
            #include "Assets/AzureDreams/Shaders/TowerTileRelief.hlsl"
            #include "Assets/AzureDreams/Shaders/AzureSharpSample.hlsl"
            #include "Assets/AzureDreams/Shaders/AzureLightPools.hlsl"
            // World projection keeps the pattern continuous across atlas rectangles and mesh chunks.
            float3 TowerBiomeSurface(float3 c, float3 w)
            {
                float3 dx = ddx(w), dy = ddy(w);
                float3 n = abs(cross(dx, dy));
                float3 haze = _TowerBiome < 1.5 ? float3(.06,.15,.105) :
                              _TowerBiome < 2.5 ? float3(.28,.066,.026) : float3(.07,.17,.29);
                if (n.y > max(n.x,n.z))
                {
                    // Broad changes in wear, leaving the tile boundaries and hazards readable.
                    float wear = AzureCloudNoise(w.xz * .61) - .5;
                    c = c * (1 + wear * .19) + haze * max(0,wear) * .16;
                }
                else
                {
                    float aa = clamp(max(length(dx), length(dy)), .004, .1);
                    float2 p = float2(n.x > n.z ? w.z : w.x, w.y);
                    float broad = 0, grain = 0;
                    [branch] if (_TowerBiome < 2.5) // crystal uses neither
                    {
                        broad = AzureCloudNoise(p * 1.65);
                        grain = AzureCloudNoise(p * 7.3);
                    }
                    if (_TowerBiome < 1.5)
                    {
                        float moss = smoothstep(.56,.84,broad * .78 + grain * .34);
                        c = lerp(c, c * float3(.53,.87,.4) + float3(.04,.105,.012), moss);
                        float stem = frac(p.x * .77 + broad * .32 + grain * .045) - .5;
                        float branch = frac(p.y * .75 + .4);
                        float fork = abs(stem - .32 * (branch - .5)) + .09 * abs(2 * branch - 1);
                        float d = min(abs(stem),fork + .022);
                        float radius = .056 * smoothstep(.08,.68,broad);
                        float root = 1 - smoothstep(radius, radius + aa, d);
                        float ridge = saturate(1 - abs(stem + .012) * 27);
                        c = lerp(c, c * .3 + float3(.22,.11,.038) * (.35 + ridge + grain * .4),
                                 root * smoothstep(.12,.42,broad));
                    }
                    else if (_TowerBiome < 2.5)
                    {
                        float2 seams = float2(p.x + .36*p.y, .9*p.y - .62*p.x) + broad*.54 + grain*.13;
                        float2 gap = abs(frac(seams) - .5);
                        float d = min(gap.x, gap.y + .012);
                        float glow = smoothstep(.43,.74,broad) * (.84 + .16*sin(_Time.y*1.8 + p.y*2));
                        float core = 1 - smoothstep(.009,.023 + aa,d);
                        c += glow * (float3(.36,.046,.003) * (1 - smoothstep(0,.12,d))
                                   + float3(1,.39,.045) * core * saturate(.038/aa));
                    }
                    else
                    {
                        float seed = AzureCloudHash(floor(p));
                        if (seed > .52)
                        {
                            float2 q = frac(p) - .5 - (frac(seed * float2(17,37)) - .5)*float2(.42,.28);
                            q.x += q.y * (seed - .5) * .7;
                            float facet = abs(q.x)*2.3 + abs(q.y);
                            float extent = .145 + .15 * frac(seed*13);
                            float crystal = 1 - smoothstep(extent, extent + aa*1.4, facet);
                            float light = saturate(.4 - q.x*4 + q.y + .32 * step(q.x,0));
                            float s = saturate(sin(_Time.y*1.45 + seed*43));
                            float s2 = s * s; float s4 = s2 * s2;
                            float sheen = s4 * s4 * s4;
                            float3 ice = c*.48 + float3(.29,.63,.92)*(.24 + light*.65)
                                       + (.17 + .42*sheen) * (1 - smoothstep(0,.036+aa,abs(q.x)));
                            c = lerp(c,ice,crystal * smoothstep(.52,.8,seed));
                        }
                    }
                    c = lerp(c,haze,.66*smoothstep(1.5,5,_KohWallFadeTarget.y - w.y));
                }
                return c;
            }

            // TEXCOORD1: the face's texel rectangle in the atlas; TEXCOORD2: face-local u, v and edge mask.
            struct AzVertex { float4 vertex : POSITION; float2 uv : TEXCOORD0; float4 rect : TEXCOORD1; float4 local : TEXCOORD2; half4 color : COLOR; };
            struct AzPixel { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float w : TEXCOORD1; float3 world : TEXCOORD2;
                float4 rect : TEXCOORD3; float4 local : TEXCOORD4; };
            AzPixel vert(AzVertex v)
            {
                AzPixel o;
                float4 clipPos = AzurePsxSnap(TransformObjectToHClip(v.vertex.xyz), _PSXVertexSnapResolution);
                o.pos = clipPos;
                o.w = clipPos.w;
                o.world = TransformObjectToWorld(v.vertex.xyz);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex) * AzureAffineFactor(clipPos.w, _PSXAffineWarpStrength);
                o.color = v.color;
                o.rect = v.rect;
                o.local = v.local;
                return o;
            }
            half4 frag(AzPixel i) : SV_Target
            {
                ClipKohWall(i.world, i.pos.xy);
                float2 uv = i.uv / AzureAffineFactor(i.w, _PSXAffineWarpStrength);
                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                clip(color.a - 0.5);
                color.rgb = AzureSharpColor(TEXTURE2D_ARGS(_MainTex, sampler_MainTex), uv, _MainTex_TexelSize, i.rect, color.rgb);
                color.rgb = AzureTileRelief(TEXTURE2D_ARGS(_MainTex, sampler_MainTex), _MainTex_TexelSize, uv, i.rect, i.local, color.rgb);
                color.rgb *= i.color.rgb;
                if (_TowerBiome > .5) color.rgb = TowerBiomeSurface(color.rgb, i.world);
                color.rgb = AzureApplyLightPools(color.rgb, i.world);
                color.a = 1;
                return color;
            }
            ENDHLSL
        }
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "IgnoreProjector"="True" }
        Cull Back
        ZWrite On
        Lighting Off

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "../../Shaders/KohWallFade.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            // Optional PS1 look, toggled from the graphics menu (see PostProcessingController),
            // applied via global shader properties so every retail tower surface reacts to a
            // single toggle at once. 0 = disabled (default, unaffected look).
            float _PSXVertexSnapResolution;
            float _PSXAffineWarpStrength;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
                float w : TEXCOORD1;
                float3 world : TEXCOORD2;
            };

            v2f vert(appdata v)
            {
                v2f o;
                float4 clipPos = UnityObjectToClipPos(v.vertex);
                if (_PSXVertexSnapResolution > 0)
                {
                    float2 snapRes = float2(_PSXVertexSnapResolution,
                        _PSXVertexSnapResolution * _ScreenParams.y / _ScreenParams.x);
                    clipPos.xy = round(clipPos.xy / clipPos.w * snapRes) / snapRes * clipPos.w;
                }
                o.pos = clipPos;
                o.w = clipPos.w;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                // Pre-multiply by w; frag() divides back out by the recovered w_pixel, cancelling
                // the hardware's perspective-correct interpolation down to screen-space-linear UVs.
                o.uv = TRANSFORM_TEX(v.uv, _MainTex) * lerp(1.0, clipPos.w, saturate(_PSXAffineWarpStrength));
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv / lerp(1.0, i.w, saturate(_PSXAffineWarpStrength));
                fixed4 color = tex2D(_MainTex, uv);
                clip(color.a - 0.5);
                color.rgb *= i.color.rgb;
                color.a = 1;
                ClipKohWall(i.world, i.pos.xy);
                return color;
            }
            ENDCG
        }
    }
}
