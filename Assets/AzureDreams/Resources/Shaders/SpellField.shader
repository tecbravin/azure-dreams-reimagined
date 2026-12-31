Shader "AzureDreams/SpellField"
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
            #include "Assets/AzureDreams/Shaders/AzureNoise.hlsl"
            struct Vertex { float4 pos : POSITION; float2 uv : TEXCOORD0; half4 data : COLOR; };
            struct Pixel { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 data : COLOR; };
            Pixel vert(Vertex v)
            {
                Pixel o;
                o.pos = TransformObjectToHClip(v.pos.xyz);
                o.uv = v.uv;
                o.data = v.data;
                return o;
            }

            float mist(float2 p) { return AzureNoiseTap(p).g; }

            half4 frag(Pixel i) : SV_Target
            {
                if (i.data.a <= 0) discard;
                float2 p=i.uv*2-1;
                float t=i.data.g, kind=i.data.r, seed=i.data.b;
                float a;
                float3 rgb;
                if (kind < .1) // Rolling green clouds
                {
                    float r2=dot(p,p);
                    if (r2 >= 1) discard;
                    float r=sqrt(r2);
                    float2 q=p*2.4+float2(29*seed,-t*3.4);
                    float n=mist(q)*.7+mist(q*2.5+2)*.3;
                    float density=.81-r+(n-.5)*.5;
                    a=smoothstep(0,.32,density)*(1-smoothstep(.8,1,r));
                    float billow=smoothstep(.02,.17,density)*(1-smoothstep(.13,.36,density));
                    rgb=lerp(float3(.013,.045,.043),float3(.56,.93,.05),
                        saturate(n*.76+.32*p.y+.14-.56*density+.25*billow));
                }
                else if (kind < .16) // Green vapour briefly condenses into a skull
                {
                    float n=mist(p*5-float2(0,t*5));
                    float2 q=float2(abs(p.x),p.y);
                    q.x+=.055*(n-.5);
                    float crown=length((q-float2(0,.16))*float2(1,1.05))-.64;
                    float jaw=max(q.x-.33,abs(q.y+.41)-.24);
                    float outline=min(crown,jaw);
                    float eye=length((q-float2(.285,.055+q.x*.39))*float2(.84,1.18))-.172;
                    float nose=max(q.x-.058+.32*(q.y+.19),abs(q.y+.16)-.094);
                    float teeth=max(.019-abs(frac(q.x*6)/6-.083),q.y+.42);
                    float gap=min(min(eye,nose),teeth);
                    float solid=1-smoothstep(-.04,.04,outline);
                    float dissolve=smoothstep(.66,.96,t);
                    a=(1-smoothstep(.03,.19,outline))*smoothstep(-.32,.04,n-dissolve);
                    rgb=lerp(float3(.02,.14,.027),float3(.83,1,.32),
                        solid*smoothstep(-.03,.035,gap)*(.58+.32*n+.23*q.y));
                }
                else if (kind < .26) // Bubbles
                {
                    float r2=dot(p,p);
                    if (r2 >= 0.7921) return half4(0,0,0,0);
                    float r=sqrt(r2);
                    a=(1-smoothstep(.64,.89,r))*(.22+.78*smoothstep(.42,.68,r));
                    rgb=float3(.56,.98,.14)+.52*(1-smoothstep(.05,.22,length(p+float2(.33,-.36))));
                }
                else if (kind < .35) // Broken rings of gas/dust sweeping outwards
                {
                    float r2=dot(p,p);
                    if (r2 >= 1.0) return half4(0,0,0,0);
                    float r=sqrt(r2);
                    float2 d=p/max(.01,r);
                    float n=mist(d*4+r*4-t*2);
                    float ridge=abs(r-.74+.10*(n-.5));
                    float wave=1-smoothstep(.01,.062,ridge);
                    a=(1-smoothstep(.83,1,r))*(.3*n+.67*wave+.24*(1-smoothstep(0,.21,ridge)));
                    rgb=lerp(float3(.48,.94,.06),float3(.43,.92,1),step(.5,seed))*(.35+n);
                }
                else if (kind < .46) // Black sphere, violet corona and crescent
                {
                    float r=length(p);
                    float2 q=p/max(r,.02);
                    float sn, cs;
                    sincos(t*6+r*4, sn, cs);
                    float2 spin=float2(dot(q,float2(cs,sn)),dot(q,float2(-sn,cs)));
                    float n=mist(spin*4+r*6);
                    float rim=.73+(n-.5)*.023;
                    float edge=1-smoothstep(.0,.034,abs(r-rim));
                    float halo=1-smoothstep(.0,.22,abs(r-rim));
                    float c1=saturate(dot(q,float2(-.65,.76)));
                    float c2=c1*c1;
                    float crescent=c2*c2;
                    float veins=smoothstep(.48,.94,n)*smoothstep(.46,.72,r)*(1-smoothstep(.8,1,r));
                    a=max(1-smoothstep(.71,.75,r),halo*.82+veins*.17);
                    rgb=float3(.004,.002,.012)+float3(.47,.12,.91)*
                        (edge*(.65+crescent)+halo*halo*n+.48*crescent*smoothstep(.35,.71,r)+veins)
                        +float3(.25,.31,.23)*edge;
                }
                else if (kind < .55 || (kind > .65 && kind < .72)) // Orbital ribbons
                {
                    float r2=dot(p,p);
                    if (r2 <= 0.3364 || r2 >= 1.0) return half4(0,0,0,0);
                    float r=sqrt(r2);
                    bool wind=kind>.65;
                    float angle=wind?t*11+seed*17:t*6;
                    float2 d=p/max(.02,r);
                    float sn, cs;
                    sincos(angle, sn, cs);
                    float glint=dot(d,float2(cs,sn));
                    float edge=abs(r-.81);
                    float thread=1-smoothstep(.014,.077,edge);
                    float wisp=1-smoothstep(0,.036,abs(r-.66-.041*glint));
                    float halo=1-smoothstep(0,.19,edge);
                    a=saturate(.48*halo+.78*thread+.53*wisp);
                    if (wind) a*=smoothstep(-.4,.94,glint);
                    else a*=(seed<.3?step(0,p.y):1-step(0,p.y))*(.68+.32*glint);
                    rgb=lerp(wind?float3(.04,.42,.54):float3(.37,.035,.86),
                             wind?float3(.78,1,1):float3(.95,.63,1),thread*(.7+.3*glint));
                }
                else if (kind < .65) // Tapered cyclone with rolling turbulence
                {
                    float y=i.uv.y;
                    float x=p.x-.078*sin(y*6+t*7)*y;
                    float w=.09+.68*y*y+.10*y;
                    float u=x/w;
                    float z=sqrt(saturate(1-u*u));
                    float h=y+.09*w*z+.045*u;
                    float roll=mist(float2(u*1.23+t*4,h*6-t*2));
                    float n=mist(float2(u*2+t*8,h*18-t*5+roll*2));
                    float swirl=frac(h*4.4-t*1.7+.43*roll+.09*n);
                    float streak=smoothstep(.35,.83,swirl)*(1-smoothstep(.83,1,swirl));
                    float gust=smoothstep(.28,.92,sin(3*u+19*h+14*t));
                    float body=1-smoothstep(.79,1.08,abs(u)+.11*(n-.5));
                    a=body*smoothstep(0,.055,y)*(1-smoothstep(.84,1,y))*(.57+.33*streak+.25*n);
                    rgb=lerp(float3(.015,.09,.19),float3(.61,.99,1),saturate(.42*n+.39*streak+.22*u+.3*gust+.18*roll));
                }
                else if (kind < .77)
                {
                    float r2=dot(p,p);
                    if (r2 >= 0.9801) return half4(0,0,0,0);
                    a=1-smoothstep(.02,.99,sqrt(r2));
                    rgb=float3(.84,.56,1);
                }
                else if (kind < .9)
                {
                    float r2=dot(p,p);
                    if (r2 >= 0.9025) return half4(0,0,0,0);
                    a=1-smoothstep(.54,.95,sqrt(r2));
                    rgb=lerp(float3(.13,.085,.045),float3(.60,.49,.25),seed);
                }
                else // Mega Flash: single bounded shaft, no additive or HDR component
                {
                    float y=i.uv.y;
                    float x=abs(p.x)/(.31+.57*y);
                    float shaft=1-smoothstep(.027,.16,x);
                    float rays=mist(float2(p.x*27/(y+.35),y*3-t*5));
                    float beam=.54*(1-smoothstep(.01,1,x))*(.58+rays)+.63*shaft;
                    float2 q=abs(float2(p.x,(y-.15)*2.72));
                    float source=1-smoothstep(0,.49,length(q));
                    float star=1-smoothstep(.006,.039,q.x*q.y+.045*dot(q,q));
                    float crossRay=1-smoothstep(0,.037,abs(q.x-q.y)+dot(q,q)*.14);
                    float arc=abs(p.x-.54*y*sin(y*12-t*9));
                    float ribbon=(1-smoothstep(.006,.069,arc))*smoothstep(.18,.55,y)*(1-shaft);
                    float edge=smoothstep(.01,.115,y)*(1-smoothstep(.64,1,y));
                    a=max(max(beam*smoothstep(.1,.21,y),ribbon*.58),
                          max(source*.94,max(star,crossRay*.73)))*.87*edge;
                    rgb=lerp(float3(.89,.53,.14),float3(.98,.94,.74),saturate(shaft+source+star+crossRay));
                    rgb=lerp(rgb,float3(.61,.86,.98),saturate(ribbon+.75*rays*(1-shaft)*(1-star)));
                }
                a=saturate(a)*i.data.a;
                return half4(rgb*a,a);
            }
            ENDHLSL
        }
    }
}
