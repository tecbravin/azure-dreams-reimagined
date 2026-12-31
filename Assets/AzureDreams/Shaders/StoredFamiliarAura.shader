Shader "AzureDreams/StoredFamiliarAura"
{
    Properties
    {
        _HD ("Redesigned", Float) = 0
        _Opacity ("Opacity", Range(0,1)) = .16
        _Speed ("Upward speed", Float) = .22
        _PreviewTime ("Preview time (-1 uses game time)", Float) = -1
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination blend", Float) = 10
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _HD, _Opacity, _Speed, _PreviewTime;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; };
            struct Varyings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float3 classicColor:COLOR0; };
            Varyings vert(Attributes v)
            {
                Varyings o; o.positionCS=TransformObjectToHClip(v.positionOS.xyz); o.uv=v.uv;
                // PS1 G4 strips use a neutral base, a colored middle and black top.
                // The source's three phase offsets and the Hut linkage are inferred.
                float time = _PreviewTime >= 0 ? _PreviewTime : _Time.y;
                float phase = v.uv.x * 12.5663706 + floor(time * 30) / 30 * _Speed * 6.2831853;
                float3 mid = (sin(phase + float3(0, 2.0943951, 4.1887902)) + 1) * (32.0 / 255.0);
                o.classicColor = v.uv.y < .25 ? float3(56,56,56) / 255.0 : (v.uv.y < .75 ? mid : float3(0,0,0));
                return o;
            }
            float3 spectrum(float h)
            {
                return saturate(abs(frac(h+float3(0,2.0/3.0,1.0/3.0))*6-3)-1);
            }
            half4 frag(Varyings i):SV_Target
            {
                // Visual reconstruction from supplied screenshot and upward/chromatic motion description.
                // The native effect data/timing have not been extracted; these are inferred values.
                float time=_PreviewTime>=0 ? _PreviewTime : _Time.y;
                float2 uv=i.uv;
                if (_HD<.5)
                {
                    // PS1 framebuffer channels are five bits. G4 colors interpolate
                    // across each triangle before this quantization.
                    return half4(floor(saturate(i.classicColor)*31+.5)/31, 1);
                }
                float phase=uv.y-time*_Speed;
                float hue=phase*.8+sin(uv.x*6.283185)*.16;
                float3 color=lerp(float3(.75,.78,1),spectrum(hue),.58);
                float band=.5+.5*sin(phase*18.84956);
                float alpha=_Opacity*(.6+.4*band);
                // Clear cylinder walls and restrained base rim; the monster remains visible through it.
                float top=1-smoothstep(.76,1,uv.y);
                float base=uv.y>.12 ? 0 : exp(-uv.y*95);
                alpha=(alpha+base*.15)*top;
                float f=saturate(sin(uv.x*125.6637+sin(phase*8)*.3));
                float f2=f*f; float f4=f2*f2; float f8=f4*f4; float f9=f8*f;
                float filaments=f9*f9;
                float r=saturate(sin(phase*31.4159+uv.x*12.5664));
                float r2=r*r; float r4=r2*r2;
                float ribbons=r4*r4*r;
                color+=float3(.12,.2,.25)*(filaments+ribbons)*.4;
                alpha+=filaments*.035*top+ribbons*.045*top;
                return half4(saturate(color*1.3),saturate(alpha*2.7));
            }
            ENDHLSL
        }
    }
}
