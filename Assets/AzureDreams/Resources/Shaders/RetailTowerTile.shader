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
            #include "Assets/AzureDreams/Shaders/AzureFloorMirror.hlsl"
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
                    else if (_TowerBiome < 4.5)
                    {
                        // Weathered stone: sparse branching fissures, softly blended so the
                        // native masonry remains legible. Projection is continuous across tiles.
                        float2 vein = float2(p.x + .37*p.y, .82*p.y - .24*p.x);
                        vein += (broad - .5) * float2(.38,.27) + (grain - .5) * .055;
                        float2 gap = abs(frac(vein * .82) - .5);
                        float bend = .045 * abs(sin(vein.x * 2.7 + vein.y * 1.9));
                        float distanceToCrack = min(gap.x, gap.y + bend);
                        float crack = (1 - smoothstep(.012, .012 + aa * 1.25, distanceToCrack))
                                    * smoothstep(.59,.78,broad);
                        float rim = (1 - smoothstep(.025, .025 + aa * 1.6, distanceToCrack)) * crack;
                        c = lerp(c, c * float3(.42,.39,.36), crack * .40);
                        c += rim * float3(.035,.027,.019);
                        // Damp grime settles in the lower wall joints and stays faint on floors.
                        float lower = 1 - smoothstep(.10, .75, frac(w.y * .38));
                        float grime = smoothstep(.48,.76,broad) * lower * .11;
                        c = lerp(c, c * float3(.67,.72,.53), grime);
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
                float3 worldX = ddx(i.world), worldY = ddy(i.world);
                float3 face = abs(cross(worldX, worldY));
                ClipKohWall(i.world, i.pos.xy);
                float2 uv = i.uv / AzureAffineFactor(i.w, _PSXAffineWarpStrength);
                bool varied = i.local.w > .5 && _SmoothSheet > .5;
                float2 other = uv;
                if (varied)
                {
                    float2 p = i.world.xz;
                    float2 a = abs(frac(float2(.39*p.x+.17*p.y, .39*p.y-.17*p.x))*2-1);
                    float2 b = abs(frac(float2(.25*p.x-.49*p.y, .25*p.y+.49*p.x)+.37)*2-1);
                    uv = lerp(i.rect.xy, i.rect.zw, .065+.87*a);
                    other = lerp(i.rect.xy, i.rect.zw, .065+.87*b);
                }
                float4 tilt = float4(ddx(uv), ddy(uv)); // u and v per pixel to the right (xy) and up or down (zw)
                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                if (varied) color.rgb = lerp(color.rgb, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, other).rgb, .42);
                clip(color.a - 0.5);
                color.rgb = AzureSharpColor(TEXTURE2D_ARGS(_MainTex, sampler_MainTex), uv, _MainTex_TexelSize, i.rect, color.rgb);
                color.rgb = AzureTileRelief(TEXTURE2D_ARGS(_MainTex, sampler_MainTex), _MainTex_TexelSize, uv, i.rect, i.local, color.rgb, i.world);
                color.rgb *= i.color.rgb;
                // Vertical HD faces only. Project wear across chunks without tiling the atlas.
                [branch] if (_SmoothSheet > .5 && _AzureTileRelief > 0 && face.y < .37 * max(face.x,face.z))
                {
                    float2 wall = float2(face.x > face.z ? i.world.z : i.world.x, i.world.y);
                    float2 wear = AzureNoiseTap(wall * float2(1.7,.68));
                    float4 dist = float4(i.local.y, 1-i.local.y, i.local.x, 1-i.local.x);
                    uint mask = (uint)(i.local.z + .5);
                    float4 exposed = float4(AzureTileBit(mask,0u), AzureTileBit(mask,1u),
                                            AzureTileBit(mask,2u), AzureTileBit(mask,3u));
                    float4 foot = float4(AzureTileBit(mask,4u), AzureTileBit(mask,5u),
                                         AzureTileBit(mask,6u), AzureTileBit(mask,7u));
                    float rim = saturate(dot(exposed,1-smoothstep(.005,.035+.045*wear.g,dist)));
                    float shadow = saturate(dot(foot,1-smoothstep(0,.48,dist)));
                    float patina = (wear.r-.5)*.29 + (wear.g-.5)*.12;
                    float3 tint = lerp(float3(.96,1,1.06),float3(1.06,1,.95),wear.r);
                    float3 stone = color.rgb * tint * (1+patina) * (1-shadow*float3(.32,.27,.20));
                    stone += rim * (stone*.24 + float3(.022,.019,.014));
                    color.rgb = lerp(color.rgb,stone,saturate(_AzureTileRelief));
                }
                if (_TowerBiome > .5) color.rgb = TowerBiomeSurface(color.rgb, i.world);
                float3 relief = 0;
                [branch] if (_AzureReliefLight > 0 && dot(azTileSlope, azTileSlope) > 0)
                {
                    // World directions of the sheet's u and v here (mirrored and turned floors included).
                    float turn = tilt.x * tilt.w - tilt.y * tilt.z < 0 ? -1 : 1;
                    float3 along = (worldX * tilt.w - worldY * tilt.y) * turn;
                    float3 across = (worldY * tilt.x - worldX * tilt.z) * turn;
                    relief = along * (azTileSlope.x * rsqrt(max(dot(along, along), 1e-20)))
                           + across * (azTileSlope.y * rsqrt(max(dot(across, across), 1e-20)));
                    relief *= -_AzureReliefLight;
                    relief *= min(1, 1.3 * rsqrt(max(dot(relief, relief), 1e-6)));
                }
                color.rgb = AzureApplyLightPoolsOnRelief(color.rgb, i.world, relief);
                [branch] if (_AzureFloorGloss > .01 && face.y > 12 * max(face.x, face.z)) // level ground only
                    color.rgb = AzureFloorShine(color.rgb, i.world, _AzureFloorGloss);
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
