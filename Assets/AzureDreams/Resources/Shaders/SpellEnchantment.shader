Shader "AzureDreams/SpellEnchantment"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Vertex { float4 pos : POSITION; float2 uv : TEXCOORD0; half4 data : COLOR; };
            struct Pixel { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 data : COLOR; float jump : TEXCOORD1; };
            Pixel vert(Vertex v)
            {
                Pixel o;
                o.pos=TransformObjectToHClip(v.pos.xyz);
                o.uv=v.uv;
                o.data=v.data;
                o.jump=sin(v.data.g*3.14159);
                return o;
            }

            float ink(float d, float blur) { return 1-smoothstep(-blur,blur,d); }
            float2 turn(float a) { return float2(cos(a),sin(a)); }

            half4 frag(Pixel i) : SV_Target
            {
                float2 p=i.uv*2-1, q=abs(p);
                float r=length(p), t=i.data.g, seed=i.data.b;
                int kind=(int)floor(i.data.r*16+.5);
                float aa=clamp(fwidth(r)*.55,.009,.14);
                float a;
                float3 rgb;
                float3 cream=float3(1,.97,.74), gold=float3(1,.64,.08);
                float3 pink=float3(1,.16,.57), blue=float3(.21,.56,1);
                float3 aqua=float3(.18,1,.87), mint=float3(.72,1,.17);
                if (kind==0) // Clouds lit from within
                {
                    float h=p.y+.09*sin(7*p.x+4*t)+.04*cos(15*p.x-6*t);
                    float waves=cos(13*h-5*t);
                    float crest=ink(abs(h+.32+.18*cos(p.x*3))-.034,.075);
                    float mist=1-smoothstep(.4,1,r+.06*waves);
                    a=mist*(.44+.25*waves+.23*r+.31*crest);
                    rgb=lerp(float3(.074,.05,.47),float3(.47,.78,1),saturate(.37*waves+.25-.39*h+.61*crest));
                }
                else if (kind==1) // Embossed crescent with soft outer light
                {
                    float outer=r-.76, inner=.68-length(p-float2(.33,.28));
                    float edge=max(outer,inner);
                    float glow=ink(edge-.09,.16);
                    float disk=ink(edge,aa);
                    a=max(disk,.65*glow);
                    rgb=lerp(float3(.36,.22,.83),gold,disk);
                    rgb=lerp(rgb,cream,saturate(.42+.5*p.y-.78*edge)*disk);
                    rgb+=float3(.21,.31,.27)*ink(abs(edge+.055)-.018,aa);
                }
                else if (kind==2) // Four-point shooting stars
                {
                    float flare=ink(q.x*q.y+.085*r*r-.058,aa*.44);
                    a=max(flare,.51*ink(r-.5,.45));
                    rgb=lerp(seed<.3?gold:seed<.6?blue:pink,cream,flare*(1-.53*r));
                }
                else if (kind==3) // Z with a dark keyline
                {
                    float edge=max(q.x-.68,min(abs(q.y-.62),abs(p.x-p.y)*.73)-.13);
                    a=ink(edge-.13,aa);
                    rgb=lerp(float3(.12,.08,.49),float3(.79,.98,1),ink(edge,aa));
                }
                else if (kind==4) // Trails around the subject
                {
                    float edge=abs(r-.866);
                    if (edge > .14) return half4(0,0,0,0);
                    float2 d=p/max(.001,r);
                    float angle=seed<.2?5*t:seed<.5?6.283*t:-6.283*t;
                    float phase=dot(d,turn(angle));
                    float stroke=ink(edge-.022,aa);
                    float trail=ink(edge-.067,.069);
                    a=(.56+.44*phase)*max(stroke,.56*trail);
                    rgb=lerp(seed<.2?blue:seed<.5?pink:gold,cream,stroke*.74);
                }
                else if (kind==5) // Turning double spiral
                {
                    if (r >= .99) return half4(0,0,0,0);
                    float2 d=p/max(.001,r);
                    float spin=dot(d,turn(16*r-8*t));
                    float band=ink(abs(spin)-.52,aa*14);
                    float core=ink(abs(spin)-.19,aa*12);
                    a=ink(r-.81,.18)*(.47+.53*band);
                    rgb=lerp(float3(.24,.025,.39),lerp(pink,float3(1,.6,.21),smoothstep(.22,.81,r)),band);
                    rgb=lerp(rgb,float3(1,.87,.83),core*.86);
                }
                else if (kind==6) // Curved question mark and dot
                {
                    float2 hook=p-float2(0,.33);
                    float arc=max(abs(length(hook)-.385)-.136,min(-hook.y,-hook.x));
                    float tail=length(float2(p.x,p.y-clamp(p.y,-.28,-.055)))-.132;
                    float mark=min(min(arc,tail),length(p+float2(0,.64))-.157);
                    a=ink(mark-.108,aa);
                    rgb=lerp(float3(.38,.015,.29),lerp(float3(1,.61,.12),cream,saturate(.62+p.y)),ink(mark,aa));
                }
                else if (kind==7) // Water spirit, with a shifting throat and folded legs
                {
                    float2 v=float2(q.x,p.y);
                    float jump=i.jump;
                    float2 e=v-float2(.335,.34);
                    float head=length((v-float2(0,.11))*float2(.76,1.13))-.48;
                    float belly=length((v+float2(0,.24))*float2(.89,1))-.35;
                    float2 leg=v-float2(.41,-.31-.096*jump);
                    float foot=length(float2(leg.x+.54*leg.y,leg.y*(.92-.21*jump)))-.20;
                    float toe=length((v-float2(.57,-.5-.16*jump))*float2(.83,1.4))-.14;
                    float silhouette=min(min(head,belly),min(length(e)-.265,min(foot,toe)));
                    float glow=ink(silhouette-.07,.21);
                    float body=ink(silhouette,aa);
                    a=max(body,.67*glow*(1-smoothstep(.84,1,max(q.x,q.y))));
                    rgb=lerp(float3(.05,.88,.76),float3(.04,.22,.17),body);
                    if (silhouette <= .05)
                    {
                        float shade=saturate(.57+.68*p.y-.24*p.x-.5*silhouette);
                        rgb=lerp(rgb,lerp(float3(.05,.56,.19),mint,shade),ink(silhouette+.046,aa));
                        rgb=lerp(rgb,cream,ink(belly+.052,aa)*ink(p.y+.18,aa));
                        float2 arm=v-float2(.27,-.33+.055*jump);
                        float hand=length(arm-float2(.024,-.114))-.083;
                        float paw=min(hand,length(arm*float2(1.36,.72))-.102);
                        rgb=lerp(rgb,float3(.02,.25,.17),ink(paw-.025,aa));
                        rgb=lerp(rgb,mint,ink(paw,aa));
                        rgb=lerp(rgb,cream,ink(length(e)-.185,aa));
                        rgb=lerp(rgb,float3(.02,.09,.15),ink(length(e+float2(.014,.015))-.117,aa));
                        rgb=lerp(rgb,cream,ink(length(e-float2(.023,.032))-.041,aa));
                        float smile=max(abs(p.y+.086-.74*p.x*p.x)-.029,q.x-.34);
                        rgb=lerp(rgb,float3(.026,.21,.115),ink(smile,aa));
                        rgb=lerp(rgb,float3(1,.58,.26),ink(length((v-float2(.44,.06))*float2(1,2))-.077,aa));
                    }
                }
                else if (kind==8) // Soap bubbles and flying droplets
                {
                    if (r >= .88) return half4(0,0,0,0);
                    float rim=ink(abs(r-.69)-.067,aa);
                    float shine=ink(length(p+float2(.32,-.36))-.17,aa);
                    a=max(rim,ink(r-.69,aa)*(.46+.27*p.y))+shine;
                    rgb=lerp(lerp(aqua,mint,seed),cream,saturate(.52*rim+shine));
                }
                else if (kind==9) // Curled crown of water splashing out from the impact
                {
                    float h=.24+.21*sin(11*p.x-3*t)+.14*cos(p.x*21+6*t)+.25*q.x;
                    float edge=max(p.y-h,q.x-.67-.26*p.y);
                    float foam=ink(abs(edge)-.058,aa);
                    a=ink(edge,aa)*smoothstep(-.49,.16,p.y)*(.71+.29*foam);
                    rgb=lerp(float3(.01,.4,.64),aqua,saturate(.37+p.y));
                    rgb=lerp(rgb,cream,foam*.88);
                }
                else if (kind==10) // Twin ripples
                {
                    if (r >= .99) return half4(0,0,0,0);
                    float edge=min(abs(r-.82),abs(r-.55-.04*sin(t*7)));
                    float stroke=ink(edge-.028,aa);
                    a=ink(r-.82,.16)*.22+.8*stroke;
                    rgb=lerp(float3(.03,.36,.41),aqua,stroke);
                }
                else // Notched lily pad
                {
                    float2 d=p/max(.001,r);
                    float gap=p.x-.08-3*q.y;
                    a=ink(max(r-.86,gap),aa);
                    float vein=ink(abs(dot(d,turn(seed*7)))-.068,aa);
                    rgb=lerp(float3(.02,.39,.21),mint,saturate(.35+.33*p.y+.4*vein+.53*smoothstep(.69,.85,r)));
                    rgb=lerp(rgb,gold,ink(length(p)-.15,aa));
                }
                a=saturate(a)*i.data.a*ink(max(q.x,q.y)-.98,.025);
                return half4(rgb*a,a);
            }
            ENDHLSL
        }
    }
}
