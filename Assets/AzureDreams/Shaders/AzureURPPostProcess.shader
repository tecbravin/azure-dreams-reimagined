Shader "Hidden/AzureDreams/URP/PostProcess"
{
    // URP version of "Hidden/AzureDreams/BuiltinPostProcess": full-screen passes for a URP Renderer
    // Feature (Blitter, _BlitTexture). OnRenderImage does not run in URP. It lives in its own shader
    // because Graphics.Blit in the Built-in pipeline does not skip a "UniversalPipeline" SubShader
    // placed first: the Game view went black.
    //
    // AzurePostProcessFeature runs these AFTER the supersampled scene has been reduced to the
    // low-resolution grid (240p/480p), so every radius below is in pixels of the final image:
    //   0 Composite      FXAA (only without supersampling), chromatic shift, DOF, AO, bloom,
    //                    grading, highlight shoulder, vignette, grain
    //   1 Bloom prefilter 2:1 downsample + soft-knee threshold
    //   2 Bloom down      dual-filter downsample
    //   3 Bloom up        dual-filter upsample blended with the matching down level
    //   4 AO              10-tap crease occlusion against the local depth plane
    //   5 AO blur         depth-aware 5-tap blur (horizontal or vertical)
    //   6 Depth reduce    scene depth averaged per grid cell (eye depth, fog amount)
    //   7 Area downsample exact box average for any ratio below 4:1 (1440p -> 480 is 3:1)
    //   8 Gather          the first half of 0 (no bloom or grading), on the grid
    //   9 Finish          enlarges 8 with hard pixels and adds the bloom smoothly + the second half of 0
    //  10 Quad down       exact 4:1 box average in one step
    // Per-pass values (_AzureSourceTexelSize, _AzurePassParams, the extra textures) are command
    // buffer globals so passes recorded in the same frame never share the last value.
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off ZTest Always

        HLSLINCLUDE
        #pragma target 3.0
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        TEXTURE2D_X_FLOAT(_AzureSceneDepth); // raw scene depth, or the output of "Depth reduce"
        float _AzureDepthReduced;            // 1: x = eye depth, y = fog amount, on the working grid
        float4 _AzureSourceTexelSize; // 1/w, 1/h, w, h of the source
        float4 _AzurePassParams;      // per pass (AO: radius px, range, blur dir xy)
        float4 _AzureEffectFlags;     // x FXAA allowed, y bloom texture valid, z AO texture valid, w output dither
        float4 _AAAndBloom;           // FXAA, bloom (0 off, 1 classic, 2 HD), intensity, threshold
        float4 _Grade;                // saturation, contrast, vignette, grain
        float4 _Balance;              // temperature, tint, chromatic shift, time
        float4 _Depth;                // AO strength, focal distance, DOF on, AO on
        float4 _AzureFog;             // start, end (eye distance), max amount, on
        float4 _AzureDialogueDof;     // HD strength, eye depth, near and far offsets
        float4 _AzureFogColor;        // rgb colour, a = amount over the far background
        float4 _AzureAreaGrade;       // exposure, saturation, contrast, area transform enabled
        float4 _AzureAreaShadow;      // rgb shadow tint, a = extra vignette
        float4 _AzureAreaHighlight;   // rgb highlight tint
        TEXTURE2D_X(_AzureBloomTex);
        TEXTURE2D_X(_AzureBloomLevel);
        TEXTURE2D_X(_AzureAOTex);

        float Luma(float3 c) { return dot(c, float3(0.299,0.587,0.114)); }
        float4 SampleSource(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0); }
        float3 SampleColor(float2 uv) { return SampleSource(uv).rgb; }
        // URP's scene depth already shares the blit UV orientation, so no manual flip.
        float2 DepthSample(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_AzureSceneDepth, sampler_PointClamp, UnityStereoTransformScreenSpaceTex(uv), 0).rg; }
        float EyeDepth(float2 uv)
        {
            float d=DepthSample(uv).x;
            return _AzureDepthReduced>0.5 ? d : LinearEyeDepth(d, _ZBufferParams);
        }
        // Depth fog (the game's shaders ignore Unity fog). The backdrop writes no depth, so the far
        // plane gets its own amount (_AzureFogColor.a).
        float _AzureSharpPixels;
        float _AzureActorRim; // HD fine lighting budget (zero on phones)
        float FogAmount(float z)
        {
            float t=saturate((z-_AzureFog.x)/(_AzureFog.y-_AzureFog.x));
            // Ease into haze beyond the focus band, before depth downsampling.
            if (_AzureSharpPixels>0.5) t=t*t*(3.0-2.0*t);
            return z>=_ProjectionParams.z*0.98 ? _AzureFogColor.a : t*_AzureFog.z;
        }
        float GradientNoise(float2 p) { return frac(52.9829189 * frac(dot(p, float2(0.06711056, 0.00583715)))); }

            float3 Fxaa(float2 uv, float3 center)
            {
                float2 px = abs(_AzureSourceTexelSize.xy);
                float3 nw = SampleColor(uv + px * float2(-1,-1));
                float3 ne = SampleColor(uv + px * float2(1,-1));
                float3 sw = SampleColor(uv + px * float2(-1,1));
                float3 se = SampleColor(uv + px * float2(1,1));
                float lnw=Luma(nw), lne=Luma(ne), lsw=Luma(sw), lse=Luma(se), lm=Luma(center);
                float low=min(lm,min(min(lnw,lne),min(lsw,lse)));
                float high=max(lm,max(max(lnw,lne),max(lsw,lse)));
                if (high-low < max(0.0312,high*0.125)) return center;
                float2 dir=float2(-((lnw+lne)-(lsw+lse)),(lnw+lsw)-(lne+lse));
                float reduce=max((lnw+lne+lsw+lse)*0.03125,0.0078125);
                dir=clamp(dir/(min(abs(dir.x),abs(dir.y))+reduce),-8,8)*px;
                float3 a=0.5*(SampleColor(uv+dir*(-1.0/6.0))+SampleColor(uv+dir*(1.0/6.0)));
                float3 b=a*0.5+0.25*(SampleColor(uv-dir*0.5)+SampleColor(uv+dir*0.5));
                float lb=Luma(b);
                float3 filtered=(lb<low || lb>high) ? a : b;
                // A thin stroke can be darker or brighter than every diagonal.
                // Preserve some of its centre without sharpening ordinary edges.
                if (_AzureSharpPixels>0.5)
                {
                    float gap=max(min(min(lnw,lne),min(lsw,lse))-lm,
                                  lm-max(max(lnw,lne),max(lsw,lse)));
                    float detail=smoothstep(0.12,0.76,gap/(high-low));
                    filtered=lerp(filtered,center,0.42*detail);
                }
                return filtered;
            }

            // Leaves everything below 0.8 untouched and rolls HDR highlights (bloom, additive FX)
            // smoothly into 1.0 instead of clipping them to flat white.
            float3 GradeSaturation(float3 c, float saturation)
            {
                float y=Luma(c);
                if (_AzureSharpPixels>0.5 && saturation>1.0)
                {
                    // Ease extra chroma toward the first channel that would clip to black.
                    // Scaling all channels around luma keeps the hue of saturated sprites.
                    float room=max(0.0,min(c.r,min(c.g,c.b)));
                    float extra=saturation-1.0;
                    float drop=extra*max(0.0,y-room);
                    saturation=1.0+extra*room/max(room+drop,1e-6);
                }
                return lerp(y.xxx,c,saturation);
            }

            float3 Shoulder(float3 c)
            {
                float m = max(c.r, max(c.g, c.b));
                if (m <= 0.8) return c;
                // A longer highlight roll-off retains separation in HDR spell cores.
                // Unit slope at 0.8, one shared scale to preserve RGB ratios.
                if (_AzureSharpPixels>0.5)
                {
                    float knee=1.0+2.5*(m-0.8);
                    return c*((1.0-0.2/(knee*knee))/m);
                }
                float t = 0.8 + 0.2 * (1.0 - exp2(-(m - 0.8) * 7.2134752));
                return c * (t / m);
            }

            static const float2 DofRing[8] = {
                float2( 1.0000000,  0.0000000), float2( 0.7071068,  0.7071068),
                float2( 0.0000000,  1.0000000), float2(-0.7071068,  0.7071068),
                float2(-1.0000000,  0.0000000), float2(-0.7071068, -0.7071068),
                float2( 0.0000000, -1.0000000), float2( 0.7071068, -0.7071068)
            };
            static const float2 DialogDofRing[8] = {
                float2( 0.9249091,  0.3801884), float2( 0.3852336,  0.9228191),
                float2(-0.3801884,  0.9249091), float2(-0.9228191,  0.3852336),
                float2(-0.9249091, -0.3801884), float2(-0.3852336, -0.9228191),
                float2( 0.3801884, -0.9249091), float2( 0.9228191, -0.3852336)
            };

            // Scene colour with everything that depends on depth or on neighbouring pixels.
            float4 Gather(float2 uv, float2 px)
            {
                // FXAA only when the frame was not supersampled (the box downsample already
                // anti-aliases); the feature clears _AzureEffectFlags.x otherwise.
                float4 source=SampleSource(uv);
                float3 c=(_AAAndBloom.x>0.5 && _AzureEffectFlags.x>0.5) ? Fxaa(uv,source.rgb) : source.rgb;
                if (_Balance.z>0)
                {
                    float2 shift=(uv-0.5)*_Balance.z*0.025;
                    c.r=SampleColor(uv+shift).r;
                    c.b=SampleColor(uv-shift).b;
                }
                if (_Depth.z>0.5 && _AzureDialogueDof.x<=0.01)
                {
                    // Radius in pixels of a 480-line image, scaled to this one.
                    float depth=EyeDepth(uv);
                    float blur=saturate(abs(depth-_Depth.y)/max(_Depth.y,0.1))*4*max(_AzureSourceTexelSize.w/480.0,0.5);
                    [branch] if (blur>0)
                    {
                        float3 b=0;
                        float2 stepPx=px*blur;
                        [unroll] for (int k=0;k<8;k++)
                            b+=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv+stepPx*DofRing[k], 0).rgb;
                        c=lerp(c,b*0.125,saturate(blur));
                    }
                }
                else if (_AzureDialogueDof.x>0.01)
                {
                    // Keep nearby sprites sharp. Foreground softens only during conversations.
                    float dz=EyeDepth(uv)-_AzureDialogueDof.y;
                    float background=smoothstep(0,5.5,dz-_AzureDialogueDof.w);
                    float foreground=smoothstep(0,4,_AzureDialogueDof.z-dz)*smoothstep(.42,.86,_AzureDialogueDof.x);
                    float coc=max(background,foreground)*_AzureDialogueDof.x;
                    [branch] if (coc>.015)
                    {
                        float2 stepPx=px*(coc*3.5*max(_AzureSourceTexelSize.w/480.0,0.5));
                        // Reject taps across the focused actors only during the dialogue fade.
                        float guard=smoothstep(.42,.75,_AzureDialogueDof.x);
                        float3 sum=0;
                        float weight=0;
                        [unroll] for (int k=0;k<8;k++)
                        {
                            float2 tap=uv+stepPx*DialogDofRing[k];
                            float w=1;
                            [branch] if (guard>0)
                            {
                                float offset=EyeDepth(tap)-_AzureDialogueDof.y;
                                float outside=background>0 ? offset-_AzureDialogueDof.w : _AzureDialogueDof.z-offset;
                                w=lerp(1.0,smoothstep(0.0,1.0,outside),guard);
                            }
                            sum+=SampleColor(tap)*w;
                            weight+=w;
                        }
                        // Fall back to the centre for thin silhouettes with few valid taps.
                        float centerWeight=max(0.0,2.0-weight);
                        float3 blurred=(sum+c*centerWeight)/(weight+centerWeight);
                        c=lerp(c,blurred,saturate(coc*1.2));
                    }
                }
                if (_AzureEffectFlags.z>0.5)
                {
                    float ao=SAMPLE_TEXTURE2D_X(_AzureAOTex, sampler_LinearClamp, uv).r;
                    c*=1-saturate(ao*_Depth.x*1.6);
                    // Screen-space diffuse bounce confined to nearby receivers. No history or extra targets.
                    [branch] if (_AzureSharpPixels>.5 && _AzureActorRim>.001 && ao>.012)
                    {
                        float z0=EyeDepth(uv);
                        float2 span=px*clamp(_AzureSourceTexelSize.w*.009,2.,14.);
                        float3 bounce=0;
                        [unroll] for(int j=0;j<4;j++)
                        {
                            float2 offset=j<2 ? float2(span.x,0) : float2(0,span.y);
                            float2 q=saturate(uv+offset*((j==0 || j==2) ? 1. : -1.));
                            float separation=abs(EyeDepth(q)-z0);
                            float proximity=1.-smoothstep(.16,.72,separation);
                            bounce+=saturate(SampleColor(q))*proximity;
                        }
                        // Painted albedo approximates reflectance. Bound emissive leakage and keep blacks.
                        float amount=smoothstep(.012,.24,ao)*saturate(_Depth.x*2.);
                        c+=.25*bounce*amount*min(.095,max(c,0.)*.28);
                    }
                }
                if (_AzureFog.w>0.5)
                {
                    // Reduced: x = depth, y = fog. 2 = nothing else needs the depth, so a one-channel texture holds the fog.
                    float amount=_AzureDepthReduced>1.5 ? DepthSample(uv).x : _AzureDepthReduced>0.5 ? DepthSample(uv).y : FogAmount(EyeDepth(uv));
                    // Let distant scenery lose chroma without dimming its highlights.
                    if (_AzureSharpPixels>0.5)
                        c=lerp(c,dot(c,float3(.2126,.7152,.0722)).xxx,amount*.45);
                    c=lerp(c,_AzureFogColor.rgb,amount);
                }
                return float4(c,source.a);
            }

            // Grading, highlight shoulder, vignette, grain and the output dither.
            float3 Finish(float3 c, float2 uv, float2 px, float2 ditherPixel)
            {
                [branch] if (_AzureAreaGrade.w>0.5)
                {
                    // Area mood: exposure, split toning (shadow tint -> highlight tint by luminance),
                    // saturation and contrast around mid grey, and an optional lamp flicker.
                    float3 areaSource=c;
                    float lum=Luma(c);
                    c*=lerp(_AzureAreaShadow.rgb,_AzureAreaHighlight.rgb,smoothstep(0.04,0.7,lum));
                    c*=_AzureAreaGrade.x;
                    c=GradeSaturation(c,_AzureAreaGrade.y);
                    [branch] if (_AzureAreaGrade.w>1.5)
                    {
                        // Contrast by luminance with fixed black and white points.
                        // Fade back to the source near peak intensity to retain bright detail.
                        float y=saturate(Luma(c));
                        float contrastDelta=_AzureAreaGrade.z-1.0;
                        if (contrastDelta>0.0) contrastDelta*=lerp(0.45,1.0,smoothstep(0.0,0.25,y));
                        c*=1.0+4.0*contrastDelta*(y-0.45)*(1.0-y);
                        float3 gain=max(c-areaSource,0.0);
                        c-=gain*saturate(areaSource*areaSource);
                    }
                    else c=(c-0.45)*_AzureAreaGrade.z+0.45;
                }
                c*=max(float3(0.1,0.1,0.1),float3(1+_Balance.x*0.12+_Balance.y*0.05,
                                                              1-_Balance.y*0.10,
                                                              1-_Balance.x*0.12+_Balance.y*0.05));
                c=GradeSaturation(c,_Grade.x);
                if (_AzureSharpPixels>0.5 && _Grade.y>1.0)
                {
                    // Join linear contrast tangentially above the shadows. The toe
                    // starts at black with a positive slope even at high contrast.
                    float bias=0.5*(_Grade.y-1.0);
                    float join=max(0.18,2.5*bias/_Grade.y);
                    float3 toe=saturate(1.0-c/join);
                    c=c*_Grade.y-bias*(1.0-toe*toe);
                }
                else c=(c-0.5)*_Grade.y+0.5;
                c=Shoulder(max(c,0));
                [branch] if (_Grade.z+_AzureAreaShadow.a>0)
                {
                    float2 edge=uv*(1-uv);
                    float vignette=pow(saturate(edge.x*edge.y*16),0.4);
                    c*=lerp(1,vignette,saturate(_Grade.z+_AzureAreaShadow.a));
                }
                [branch] if (_Grade.w!=0)
                {
                    float noise=GradientNoise(ditherPixel+_Balance.w*float2(17.3,31.7))-0.5;
                    c+=noise*_Grade.w*0.1;
                }
                // HDR -> 8-bit: a triangular +-1/255 dither breaks the bands in dark gradients (tower
                // backdrop, fades). Skipped when the retro pass quantizes with its own Bayer dither.
                if (_AzureEffectFlags.w>0.5)
                {
                    float2 p=ditherPixel;
                    c+=(GradientNoise(p)+GradientNoise(p+float2(37.1,17.7))-1.0)/255.0;
                }
                // The colour quantization pass after this one expects 0..1.
                return saturate(c);
            }
            float3 ApplyBloom(float3 scene, float3 glow)
            {
                glow *= _AAAndBloom.z;
                if (_AAAndBloom.y>1.5)
                {
                    // Retain a halo in shadow without washing out dark sprite outlines.
                    float weight=lerp(0.46,1.0,smoothstep(0.015,0.38,Luma(scene)));
                    glow*=weight;
                }
                return scene+glow;
            }
            float3 BloomUpsample(float2 uv)
            {
                float2 h=abs(_AzureSourceTexelSize.xy);
                float3 up=SampleColor(uv+float2(-2*h.x,0))+SampleColor(uv+float2(2*h.x,0))+
                          SampleColor(uv+float2(0,-2*h.y))+SampleColor(uv+float2(0,2*h.y))+
                          (SampleColor(uv+float2(-h.x,h.y))+SampleColor(uv+float2(h.x,h.y))+
                           SampleColor(uv+float2(h.x,-h.y))+SampleColor(uv+float2(-h.x,-h.y)))*2;
                up*=(1.0/12.0);
                return up;
            }
        ENDHLSL

        Pass
        {
            Name "AzureDreams Post Process"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            float4 frag(Varyings i) : SV_Target
            {
                float2 uv=i.texcoord, px=abs(_AzureSourceTexelSize.xy);
                float3 c=Gather(uv,px).rgb;
                if (_AzureEffectFlags.y>0.5)
                    c=ApplyBloom(c,SAMPLE_TEXTURE2D_X_LOD(_AzureBloomTex, sampler_LinearClamp, uv, 0).rgb);
                return float4(Finish(c,uv,px,floor(uv*_AzureSourceTexelSize.zw)),1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "AzureDreams Bloom Prefilter"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            float4 frag(Varyings i) : SV_Target
            {
                float2 uv=i.texcoord, px=abs(_AzureSourceTexelSize.xy);
                float3 c;
                // Even source: this pixel sits exactly between its four texels, and one bilinear read averages them.
                [branch] if (all(frac(_AzureSourceTexelSize.zw*0.5)<0.25)) c=SampleColor(uv);
                else c=(SampleColor(uv+px*float2(-0.5,-0.5))+SampleColor(uv+px*float2(0.5,-0.5))+
                        SampleColor(uv+px*float2(-0.5,0.5))+SampleColor(uv+px*float2(0.5,0.5)))*0.25;
                c=min(c,16); // no single-pixel fireflies
                float threshold=_AAAndBloom.w, knee=max(threshold*(_AAAndBloom.y>1.5 ? 0.34 : 0.5),1e-4);
                float brightness=max(c.r,max(c.g,c.b));
                float soft=clamp(brightness-threshold+knee,0,2*knee);
                soft=soft*soft/(4*knee);
                c*=max(soft,brightness-threshold)/max(brightness,1e-4);
                return float4(c,1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "AzureDreams Bloom Down"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            float4 frag(Varyings i) : SV_Target
            {
                float2 uv=i.texcoord, px=abs(_AzureSourceTexelSize.xy);
                float3 c=SampleColor(uv)*4+SampleColor(uv-px)+SampleColor(uv+px)+
                         SampleColor(uv+float2(px.x,-px.y))+SampleColor(uv-float2(px.x,-px.y));
                return float4(c*0.125,1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "AzureDreams Bloom Up"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            float4 frag(Varyings i) : SV_Target
            {
                float2 uv=i.texcoord;
                float3 up=BloomUpsample(uv);
                float3 level=SAMPLE_TEXTURE2D_X_LOD(_AzureBloomLevel, sampler_LinearClamp, uv, 0).rgb;
                return float4(lerp(level,up,0.7),1); // scatter: energy-preserving blend
            }
            ENDHLSL
        }

        Pass
        {
            Name "AzureDreams AO"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            float4 frag(Varyings i) : SV_Target
            {
                float2 uv=i.texcoord, px=abs(_AzureSourceTexelSize.xy);
                float z=EyeDepth(uv);
                if (z>=_ProjectionParams.z*0.98) return float4(0,0,0,1);
                // Local depth plane (smaller one-sided difference): a sloped floor seen from the
                // tilted camera has neighbours at different depths, which is not occlusion.
                float zr=EyeDepth(uv+float2(px.x,0)), zl=EyeDepth(uv-float2(px.x,0));
                float zu=EyeDepth(uv+float2(0,px.y)), zd=EyeDepth(uv-float2(0,px.y));
                float gx=abs(zr-z)<abs(z-zl) ? zr-z : z-zl;
                float gy=abs(zu-z)<abs(z-zd) ? zu-z : z-zd;
                float radius=_AzurePassParams.x, range=_AzurePassParams.y;
                float tolerance=0.004*z+0.004;
                static const float2 spiral[10] = {
                    float2( 0.2236068,  0.0000000),
                    float2(-0.2855817,  0.2616163),
                    float2( 0.0437128, -0.4980855),
                    float2( 0.3599573,  0.4695005),
                    float2(-0.6605659, -0.1168447),
                    float2( 0.6257456, -0.3980483),
                    float2(-0.2092995,  0.7785844),
                    float2(-0.3991574, -0.7685528),
                    float2( 0.8660115,  0.3162658),
                    float2(-0.9009405,  0.3718954)
                };
                float angle=GradientNoise(uv*_AzureSourceTexelSize.zw)*6.2831853;
                float sa, ca;
                sincos(angle, sa, ca);
                float occlusion=0;
                // Short-range contact from the residual against the same tilted floor plane.
                // Reject far silhouettes and soften the threshold with camera distance.
                if (_AzureSharpPixels>.5)
                {
                    float4 gap=z+float4(gx,-gx,gy,-gy)-float4(zr,zl,zu,zd);
                    float bias=min(.045, .002*z+.004);
                    float4 touch=smoothstep(bias,bias+.075,gap)*(1-smoothstep(.18,.46,gap));
                    occlusion=1.8*saturate(dot(touch,float4(.55,.55,.55,.55)));
                }
                [unroll] for (int k=0;k<10;k++)
                {
                    float2 v=spiral[k];
                    float2 o=float2(v.x*ca - v.y*sa, v.x*sa + v.y*ca)*radius;
                    float dz=(z+gx*o.x+gy*o.y)-EyeDepth(uv+o*px); // > 0: in front of the local plane
                    // Spiral radii squared are (k + .5) / 10. Bias toward contact at unit mean.
                    float contribution=smoothstep(tolerance,tolerance+range*0.2,dz)*(1-smoothstep(range*0.6,range,dz));
                    if (_AzureSharpPixels>0.5) contribution*=1.45-0.1*k;
                    occlusion+=contribution;
                }
                return float4((occlusion*0.1).xxx,1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "AzureDreams AO Blur"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            float4 frag(Varyings i) : SV_Target
            {
                float2 uv=i.texcoord, px=abs(_AzureSourceTexelSize.xy);
                float2 dir=_AzurePassParams.zw*px;
                float z=EyeDepth(uv);
                float sum=SampleSource(uv).r*0.4, weights=0.4;
                [unroll] for (int k=1;k<=2;k++)
                {
                    float w=k==1 ? 0.24 : 0.06;
                    [unroll] for (int s=-1;s<=1;s+=2)
                    {
                        float2 p=uv+dir*(k*s);
                        float delta=abs(EyeDepth(p)-z);
                        // Limit cross-silhouette blur at distant zooms while allowing shallow slopes.
                        float affinity=_AzureSharpPixels>0.5
                            ? 1.0-smoothstep(0.02,min(0.38,0.025*z+0.04),delta)
                            : saturate(1-delta/(0.05*z+0.02));
                        float wk=w*affinity;
                        sum+=SampleSource(p).r*wk;
                        weights+=wk;
                    }
                }
                return float4((sum/weights).xxx,1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "AzureDreams Depth Reduce"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            // The colour of a grid pixel averages the whole cell; one depth sample made fog, AO and DOF
            // edges jump when the camera moved. x: mean depth of the nearest surface in the cell (a plain
            // mean would invent a surface between an actor and the far background). y: mean fog amount.
            float4 frag(Varyings i) : SV_Target
            {
                int n=(int)clamp(_AzurePassParams.x,1,4);
                bool needsDepth=_AzurePassParams.y>0.5;
                bool needsFog=_AzurePassParams.z>0.5;
                float2 cell=abs(_AzureSourceTexelSize.xy)/n, first=i.texcoord-cell*(n-1)*0.5;
                if (n == 2)
                {
                    float4 z4;
                    z4.x=LinearEyeDepth(DepthSample(first).x, _ZBufferParams);
                    z4.y=LinearEyeDepth(DepthSample(first+float2(cell.x,0)).x, _ZBufferParams);
                    z4.z=LinearEyeDepth(DepthSample(first+float2(0,cell.y)).x, _ZBufferParams);
                    z4.w=LinearEyeDepth(DepthSample(first+cell).x, _ZBufferParams);
                    float fog=needsFog ? (FogAmount(z4.x)+FogAmount(z4.y)+FogAmount(z4.z)+FogAmount(z4.w))*0.25 : 0;
                    if (!needsDepth) return float4(fog,fog,0,1);
                    float nearest=min(min(z4.x,z4.y),min(z4.z,z4.w));
                    float limit=nearest*1.06+0.1;
                    float4 w=float4(z4<=limit);
                    return float4(dot(z4,w)/max(dot(w,1),1),fog,0,1);
                }
                [branch] if (n == 4)
                {
                    // The usual case (1080p and 4K): each of the 16 depths is read once and kept for both steps.
                    float4 row[4];
                    float4 fogRow=0;
                    [unroll] for (int r=0;r<4;r++)
                    {
                        float2 at=first+float2(0,cell.y*r);
                        row[r]=float4(LinearEyeDepth(DepthSample(at).x, _ZBufferParams),
                                      LinearEyeDepth(DepthSample(at+float2(cell.x,0)).x, _ZBufferParams),
                                      LinearEyeDepth(DepthSample(at+float2(cell.x*2,0)).x, _ZBufferParams),
                                      LinearEyeDepth(DepthSample(at+float2(cell.x*3,0)).x, _ZBufferParams));
                        if (needsFog) fogRow+=float4(FogAmount(row[r].x),FogAmount(row[r].y),FogAmount(row[r].z),FogAmount(row[r].w));
                    }
                    float cellFog=dot(fogRow,0.0625);
                    if (!needsDepth) return float4(cellFog,cellFog,0,1);
                    float4 least=min(min(row[0],row[1]),min(row[2],row[3]));
                    float far=min(min(least.x,least.y),min(least.z,least.w))*1.06+0.1, total=0, hits=0;
                    [unroll] for (int q=0;q<4;q++)
                    {
                        float4 w=float4(row[q]<=far);
                        total+=dot(row[q],w); hits+=dot(w,1);
                    }
                    return float4(total/max(hits,1),cellFog,0,1);
                }
                [branch] if (n == 3)
                {
                    float3 row3[3];
                    float3 fog3=0;
                    [unroll] for (int r3=0;r3<3;r3++)
                    {
                        float2 at3=first+float2(0,cell.y*r3);
                        row3[r3]=float3(LinearEyeDepth(DepthSample(at3).x, _ZBufferParams),
                                        LinearEyeDepth(DepthSample(at3+float2(cell.x,0)).x, _ZBufferParams),
                                        LinearEyeDepth(DepthSample(at3+float2(cell.x*2,0)).x, _ZBufferParams));
                        if (needsFog) fog3+=float3(FogAmount(row3[r3].x),FogAmount(row3[r3].y),FogAmount(row3[r3].z));
                    }
                    float mean3=dot(fog3,1.0/9.0);
                    if (!needsDepth) return float4(mean3,mean3,0,1);
                    float3 least3=min(min(row3[0],row3[1]),row3[2]);
                    float far3=min(least3.x,min(least3.y,least3.z))*1.06+0.1, total3=0, hits3=0;
                    [unroll] for (int q3=0;q3<3;q3++)
                    {
                        float3 w3=float3(row3[q3]<=far3);
                        total3+=dot(row3[q3],w3); hits3+=dot(w3,1);
                    }
                    return float4(total3/max(hits3,1),mean3,0,1);
                }
                float nearest=1e9, fog=0;
                [loop] for (int y=0;y<n;y++)
                    [loop] for (int x=0;x<n;x++)
                    {
                        float z=LinearEyeDepth(DepthSample(first+cell*float2(x,y)).x, _ZBufferParams);
                        if (needsDepth) nearest=min(nearest,z);
                        if (needsFog) fog+=FogAmount(z);
                    }
                float meanFog=needsFog ? fog/(n*n) : 0;
                if (!needsDepth) return float4(meanFog,meanFog,0,1);
                float limit=nearest*1.06+0.1, sum=0, count=0;
                [loop] for (int v=0;v<n;v++)
                    [loop] for (int u=0;u<n;u++)
                    {
                        float z=LinearEyeDepth(DepthSample(first+cell*float2(u,v)).x, _ZBufferParams);
                        float w=z<=limit ? 1 : 0;
                        sum+=z*w; count+=w;
                    }
                return float4(sum/max(count,1),meanFog,0,1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "AzureDreams Area Downsample"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            // Every source texel counts for exactly the area it covers (_AzurePassParams.xy: target size).
            float4 frag(Varyings i) : SV_Target
            {
                float2 ratio=_AzureSourceTexelSize.zw/_AzurePassParams.xy;
                float2 a=floor(i.texcoord*_AzurePassParams.xy)*ratio, b=a+ratio;
                int2 first=(int2)floor(a+0.001), last=(int2)ceil(b-0.001)-1, size=(int2)_AzureSourceTexelSize.zw;
                float4 sum=0; float weights=0;
                [loop] for (int y=first.y;y<=min(last.y,first.y+4);y++)
                {
                    float wy=min(b.y,y+1.0)-max(a.y,(float)y);
                    [loop] for (int x=first.x;x<=min(last.x,first.x+4);x++)
                    {
                        float w=max((min(b.x,x+1.0)-max(a.x,(float)x))*wy,0);
                        sum+=LOAD_TEXTURE2D_X(_BlitTexture, clamp(int2(x,y),int2(0,0),size-1))*w;
                        weights+=w;
                    }
                }
                return sum/max(weights,1e-5);
            }
            ENDHLSL
        }

        Pass
        {
            Name "AzureDreams Gather"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            float4 frag(Varyings i) : SV_Target
            {
                return Gather(i.texcoord,abs(_AzureSourceTexelSize.xy));
            }
            ENDHLSL
        }

        Pass
        {
            Name "AzureDreams Finish"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Filtering.hlsl"
            // B-spline upsample in 4 taps: plain bilinear shows diamonds around small lights.
            float3 SmoothBloom(float2 uv)
            {
                float2 size=_AzurePassParams.xy, xy=uv*size+0.5, ic=floor(xy), fc=frac(xy);
                float2 w[2], o[2];
                BicubicFilter(fc,w,o);
                float3 c=0;
                [unroll] for (int y=0;y<2;y++)
                    [unroll] for (int x=0;x<2;x++)
                        c+=w[x].x*w[y].y*SAMPLE_TEXTURE2D_X_LOD(_AzureBloomTex, sampler_LinearClamp,
                            (ic+float2(o[x].x,o[y].y)-0.5)/size, 0).rgb;
                return c;
            }
            float4 frag(Varyings i) : SV_Target
            {
                float2 cell=floor(i.texcoord*_AzureSourceTexelSize.zw), px=abs(_AzureSourceTexelSize.xy);
                float4 source=LOAD_TEXTURE2D_X(_BlitTexture, (int2)cell);
                float3 c=source.rgb;
                if (_AzureEffectFlags.y>0.5) c=ApplyBloom(c,SmoothBloom(i.texcoord));
                return float4(Finish(c,(cell+0.5)*px,px,floor(i.positionCS.xy)),source.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "AzureDreams Quad Down"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            // The target pixel covers 4x4 texels: four taps on texel corners, each the average of 2x2.
            float4 frag(Varyings i) : SV_Target
            {
                float2 uv=i.texcoord, px=abs(_AzureSourceTexelSize.xy), qx=float2(px.x,-px.y);
                return (SampleSource(uv-px)+SampleSource(uv+px)+SampleSource(uv-qx)+SampleSource(uv+qx))*0.25;
            }
            ENDHLSL
        }

        Pass
        {
            Name "AzureDreams Bloom Blend"
            Blend SrcAlpha OneMinusSrcAlpha, One Zero
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            float4 frag(Varyings i) : SV_Target
            {
                return float4(BloomUpsample(i.texcoord),0.7);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
