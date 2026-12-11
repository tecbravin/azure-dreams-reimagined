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
        TEXTURE2D_X_FLOAT(_AzureSceneDepth);
        float4 _AzureSourceTexelSize; // 1/w, 1/h, w, h of the source
        float4 _AzurePassParams;      // per pass (AO: radius px, range, blur dir xy)
        float4 _AzureEffectFlags;     // x FXAA allowed, y bloom texture valid, z AO texture valid, w output dither
        float4 _AAAndBloom;           // FXAA, bloom on, intensity, threshold
        float4 _Grade;                // saturation, contrast, vignette, grain
        float4 _Balance;              // temperature, tint, chromatic shift, time
        float4 _Depth;                // AO strength, focal distance, DOF on, AO on
        float4 _AzureFog;             // start, end (eye distance), max amount, on
        float4 _AzureDialogueDof;     // story dialogue depth of field: amount, focus eye distance (Reimagined)
        float4 _AzureFogColor;        // rgb colour, a = amount over the far background
        float4 _AzureAreaGrade;       // exposure, saturation, contrast, lamp flicker
        float4 _AzureAreaShadow;      // rgb shadow tint, a = extra vignette
        float4 _AzureAreaHighlight;   // rgb highlight tint
        TEXTURE2D_X(_AzureBloomTex);
        TEXTURE2D_X(_AzureBloomLevel);
        TEXTURE2D_X(_AzureAOTex);

        float Luma(float3 c) { return dot(c, float3(0.299,0.587,0.114)); }
        float4 SampleSource(float2 uv) { return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv); }
        float3 SampleColor(float2 uv) { return SampleSource(uv).rgb; }
        // URP's scene depth already shares the blit UV orientation, so no manual flip.
        float EyeDepth(float2 uv) { return LinearEyeDepth(SAMPLE_TEXTURE2D_X(_AzureSceneDepth, sampler_PointClamp, UnityStereoTransformScreenSpaceTex(uv)).r, _ZBufferParams); }
        float GradientNoise(float2 p) { return frac(52.9829189 * frac(dot(p, float2(0.06711056, 0.00583715)))); }
        ENDHLSL

        Pass
        {
            Name "AzureDreams Post Process"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            float3 Fxaa(float2 uv)
            {
                float2 px = abs(_AzureSourceTexelSize.xy);
                float3 center = SampleColor(uv);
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
                return lb<low || lb>high ? a : b;
            }

            // Leaves everything below 0.8 untouched and rolls HDR highlights (bloom, additive FX)
            // smoothly into 1.0 instead of clipping them to flat white.
            float3 Shoulder(float3 c)
            {
                float m = max(c.r, max(c.g, c.b));
                if (m <= 0.8) return c;
                float t = 0.8 + 0.2 * (1.0 - exp(-(m - 0.8) / 0.2));
                return c * (t / m);
            }

            float4 frag(Varyings i) : SV_Target
            {
                float2 uv=i.texcoord;
                float2 px=abs(_AzureSourceTexelSize.xy);
                // FXAA only when the frame was not supersampled (the box downsample already
                // anti-aliases); the feature clears _AzureEffectFlags.x otherwise.
                float3 c=(_AAAndBloom.x>0.5 && _AzureEffectFlags.x>0.5) ? Fxaa(uv) : SampleColor(uv);
                if (_Balance.z>0)
                {
                    float2 shift=(uv-0.5)*_Balance.z*0.025;
                    c.r=SampleColor(uv+shift).r;
                    c.b=SampleColor(uv-shift).b;
                }
                if (_Depth.z>0.5)
                {
                    // Radius in pixels of a 480-line image, scaled to this one.
                    float depth=EyeDepth(uv);
                    float blur=saturate(abs(depth-_Depth.y)/max(_Depth.y,0.1))*4*max(_AzureSourceTexelSize.w/480.0,0.5);
                    float3 b=0;
                    [unroll] for (int k=0;k<8;k++)
                    {
                        float a=k*0.785398;
                        b+=SampleColor(uv+px*float2(cos(a),sin(a))*blur);
                    }
                    c=lerp(c,b*0.125,saturate(blur));
                }
                else if (_AzureDialogueDof.x>0.01)
                {
                    // Story dialogue: the speakers (around the focus distance) stay sharp, the room behind
                    // and the foreground soften. Radius in pixels of a 480-line image, scaled to this one.
                    float depth=EyeDepth(uv);
                    float focus=max(_AzureDialogueDof.y,0.1);
                    float coc=saturate((abs(depth-focus)-1.6)/(focus*0.8))*_AzureDialogueDof.x;
                    float radius=coc*3.5*max(_AzureSourceTexelSize.w/480.0,0.5);
                    float3 b=0;
                    [unroll] for (int k=0;k<8;k++)
                    {
                        float a=k*0.785398+0.39;
                        b+=SampleColor(uv+px*float2(cos(a),sin(a))*radius);
                    }
                    c=lerp(c,b*0.125,saturate(coc*1.2));
                }
                if (_AzureEffectFlags.z>0.5)
                {
                    float ao=SAMPLE_TEXTURE2D_X(_AzureAOTex, sampler_LinearClamp, uv).r;
                    c*=1-saturate(ao*_Depth.x*1.6);
                }
                if (_AzureFog.w>0.5)
                {
                    // Depth fog (the game's shaders ignore Unity fog). The backdrop writes no depth, so
                    // the far plane gets its own amount (_AzureFogColor.a).
                    float z=EyeDepth(uv);
                    float amount=z>=_ProjectionParams.z*0.98 ? _AzureFogColor.a
                        : saturate((z-_AzureFog.x)/(_AzureFog.y-_AzureFog.x))*_AzureFog.z;
                    c=lerp(c,_AzureFogColor.rgb,amount);
                }
                if (_AzureEffectFlags.y>0.5)
                    c+=SAMPLE_TEXTURE2D_X(_AzureBloomTex, sampler_LinearClamp, uv).rgb*_AAAndBloom.z;
                if (_AzureAreaGrade.x>0)
                {
                    // Area mood: exposure, split toning (shadow tint -> highlight tint by luminance),
                    // saturation and contrast around mid grey, and an optional lamp flicker.
                    float lum=Luma(c);
                    c*=lerp(_AzureAreaShadow.rgb,_AzureAreaHighlight.rgb,smoothstep(0.04,0.7,lum));
                    float t=_Balance.w;
                    float flicker=sin(t*7.3)*0.5+sin(t*13.1+1.3)*0.3+sin(t*23.7+0.4)*0.2;
                    c*=_AzureAreaGrade.x*(1+_AzureAreaGrade.w*flicker);
                    c=lerp(Luma(c).xxx,c,_AzureAreaGrade.y);
                    c=(c-0.45)*_AzureAreaGrade.z+0.45;
                }
                c*=max(float3(0.1,0.1,0.1),float3(1+_Balance.x*0.12+_Balance.y*0.05,
                                                              1-_Balance.y*0.10,
                                                              1-_Balance.x*0.12+_Balance.y*0.05));
                c=lerp(Luma(c).xxx,c,_Grade.x);
                c=(c-0.5)*_Grade.y+0.5;
                c=Shoulder(max(c,0));
                float2 edge=uv*(1-uv);
                float vignette=pow(saturate(edge.x*edge.y*16),0.4);
                c*=lerp(1,vignette,saturate(_Grade.z+_AzureAreaShadow.a));
                float noise=frac(sin(dot(floor(uv/px),float2(12.9898,78.233))+_Balance.w)*43758.5453)-0.5;
                c+=noise*_Grade.w*0.1;
                // HDR -> 8-bit: a triangular +-1/255 dither breaks the bands in dark gradients (tower
                // backdrop, fades). Skipped when the retro pass quantizes with its own Bayer dither.
                if (_AzureEffectFlags.w>0.5)
                {
                    float2 p=floor(uv*_AzureSourceTexelSize.zw);
                    c+=(GradientNoise(p)+GradientNoise(p+float2(37.1,17.7))-1.0)/255.0;
                }
                // The colour quantization pass after this one expects 0..1.
                return float4(saturate(c),SampleSource(uv).a);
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
                float3 c=(SampleColor(uv+px*float2(-0.5,-0.5))+SampleColor(uv+px*float2(0.5,-0.5))+
                          SampleColor(uv+px*float2(-0.5,0.5))+SampleColor(uv+px*float2(0.5,0.5)))*0.25;
                c=min(c,16); // no single-pixel fireflies
                float threshold=_AAAndBloom.w, knee=max(threshold*0.5,1e-4);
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
                float2 uv=i.texcoord, h=abs(_AzureSourceTexelSize.xy);
                float3 up=SampleColor(uv+float2(-2*h.x,0))+SampleColor(uv+float2(2*h.x,0))+
                          SampleColor(uv+float2(0,-2*h.y))+SampleColor(uv+float2(0,2*h.y))+
                          (SampleColor(uv+float2(-h.x,h.y))+SampleColor(uv+float2(h.x,h.y))+
                           SampleColor(uv+float2(h.x,-h.y))+SampleColor(uv+float2(-h.x,-h.y)))*2;
                up/=12;
                float3 level=SAMPLE_TEXTURE2D_X(_AzureBloomLevel, sampler_LinearClamp, uv).rgb;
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
                float angle=GradientNoise(uv*_AzureSourceTexelSize.zw)*6.2831853;
                float occlusion=0;
                [unroll] for (int k=0;k<10;k++)
                {
                    float a=angle+k*2.3999632;
                    float2 o=float2(cos(a),sin(a))*(sqrt((k+0.5)/10.0)*radius);
                    float dz=(z+gx*o.x+gy*o.y)-EyeDepth(uv+o*px); // > 0: in front of the local plane
                    occlusion+=smoothstep(tolerance,tolerance+range*0.2,dz)*(1-smoothstep(range*0.6,range,dz));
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
                        float wk=w*saturate(1-abs(EyeDepth(p)-z)/(0.05*z+0.02));
                        sum+=SampleSource(p).r*wk;
                        weights+=wk;
                    }
                }
                return float4((sum/weights).xxx,1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
