using UnityEngine;
using AzureDreams.Core;
using static UnityEngine.Mathf;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const int MegaFlashArt = -2; // Presentation only, not a spell ID.
        private Material _spellFieldMaterial;

        private static bool UsesTargetArt(int spell, int element, bool pillarBall) =>
            spell is >= 13 and <= 15 or >= 31 and <= 36 or >= 43 and <= 45 ||
            (spell == 10 && element == Element.Fire && !pillarBall);

        private bool EnsureFieldMaterial()
        {
            if (_spellFieldMaterial) return true;
            var shader = AssetMode.Load<Shader>("Shaders/SpellField");
            if (!shader || !shader.isSupported) return false;
            _spellFieldMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
            return true;
        }

        private sealed partial class SpellShape
        {
            // Cue centres sit .30 above the tile and the billboard is biased .13
            // toward the camera. Undo that bias for the ground layer only.
            private Vector3 contact = Vector3.down*.24f;
            private Vector3 groundAxis = new(0,.34f,.94f);

            public void AlignContact(Quaternion rotation)
            {
                Vector3 up = Quaternion.Inverse(rotation)*Vector3.up;
                contact = Vector3.forward*.13f - up*.265f;
                groundAxis = new Vector3(0,-up.z,up.y);
            }

            private void GroundPatch(float radius, float kind, float time, float seed, float alpha, float extraHeight = 0)
            {
                int first = vertices.Count;
                Quad(default,X*radius,Y*radius,new Color(kind,time,seed),alpha);
                Vector3 center = contact + (contact-Vector3.forward*.13f)*(extraHeight/.265f);
                for (int i=first;i<first+4;i++)
                {
                    var p=vertices[i];
                    vertices[i]=center+Vector3.right*p.x+groundAxis*p.y;
                }
            }

            // The mesh origin travels with the head of the jet. Keep its base at the
            // caster until the stream shuts off, then let the last flames catch up.
            private void BreathStream(Vector3 path, float travel, float h, float charge, bool landed, bool sparks, float nozzleLift)
            {
                float clock = .12f*charge + .54f*travel + .33f*h;
                float start = landed ? SmoothStep(0, 1, h*1.45f) : 0;
                Vector3 nozzle = path*(start-travel) + Vector3.up*(nozzleLift*(1-start)+.32f*h);
                Vector3 tip = Vector3.up*(nozzleLift*(1-travel)+.32f*h);
                Vector3 span = tip-nozzle;
                Vector2 axis = span;
                float length = axis.magnitude;
                axis = length > .001f ? axis/length : X;
                Vector2 side = new(-axis.y, axis.x);
                if (start < .98f)
                {
                    float r = .04f+.12f*charge;
                    FirePatch(nozzle, X*r, Y*r, 0, clock, .12f, charge*(1-start));
                }
                bool lite = MobileProfile.Active;
                if (length > .005f)
                {
                    // A single tapered plume. Carry the camera-space depth through to the
                    // far edge so the flame stays attached when firing away from the camera.
                    float radius = .17f + .59f*travel;
                    // Successive flame fronts roll out of the jet and curl up into smoke.
                    int eddies = lite ? 4 : 7;
                    float invEddies = 1f / eddies;
                    for(int j=0;j<eddies;j++)
                    {
                        float f = Repeat(j*invEddies + clock*1.48f,1);
                        float size = radius*(.18f+.47f*f);
                        float env = Sin(PI*f);
                        var eddy = nozzle + span*f + (Vector3)side*(.41f*f*radius*Sin(j*4+clock*6));
                        FirePatch(eddy+Vector3.up*(size*.56f),X*size,Y*size,.75f,clock,.17f*j,.56f*env);
                        FirePatch(eddy,axis*size,side*(size*.86f),0,clock,j*.17f,.94f*env);
                    }
                    int first = vertices.Count;
                    Quad(default, side*radius, axis*(length*.5f), new Color(.86f,clock,Clamp01(length/24)),1);
                    for(int i=0;i<4;i++)
                        vertices[first+i] += (nozzle+tip)*.5f + Vector3.forward*(span.z*(i<2?-.5f:.5f));
                    if (sparks)
                    {
                        int sparkCount = lite ? 10 : 18;
                        for(int j=0;j<sparkCount;j++)
                        {
                            float f = Repeat(j*.38f + clock*2,1);
                            var p = nozzle + span*f + (Vector3)side*(radius*f*Sin(j*4+clock*7));
                            FirePatch(p,axis*.072f,side*.018f,1,0,0,Sin(PI*f));
                        }
                    }
                }
                float front = .13f+.24f*travel;
                FirePatch(tip,X*front,Y*front,0,clock,.31f,charge*(1-h));
                if (landed)
                {
                    float blast = SmoothStep(0,1,h*2.8f);
                    GroundPatch(.28f+.83f*blast,.64f,clock,.29f,1-h);
                    int balls = lite ? 4 : 6;
                    float size = .23f+.31f*Sin(PI*blast);
                    for(int j=0;j<balls;j++)
                    {
                        var ray = Polar(.18f+j*.55f);
                        var center = ray*(.16f+(.4f+.32f*Sin(j*4))*blast)+Y*(.52f*h);
                        FirePatch(center,X*size,Y*size,0,clock,j*.16f,1-h);
                    }
                    for (int i=-1; i<=1; i++)
                        Jet(new Vector3(i*.16f,-.21f,0), .39f, (1.68f-.35f*Abs(i))*(1-h),
                            .34f*i, clock, .36f*i, 1-h);
                }
            }

            public void DrawTarget(int family, Color color, float leg, float h, float charge,
                bool landed, bool direct, bool particles)
            {
                vertices.Clear(); uv.Clear(); colors.Clear(); indices.Clear();
                tint = color;
                light = Color.Lerp(tint, Color.white, .76f);
                float t = direct ? h : (landed ? .62f + h*.38f : leg*.62f);
                opacity = SmoothStep(0, 1, t*5) * SmoothStep(0, 1, (1-t)*3.6f);
                switch (family)
                {
                    case 3: RiseColumn(t, particles); break;
                    case 4: PoisonCloud(t, particles); break;
                    case 10: Eclipse(t, particles); break;
                    case 11: BindBolt(t, direct, particles); break;
                    case 14: GraveFunnel(t, particles); break;
                }
                Upload();
            }

            private void RiseColumn(float t, bool sparks)
            {
                float lift = SmoothStep(0,1,(t-.12f)*1.95f);
                float height = (.2f + 2.86f*lift)*(1-.4f*SmoothStep(0,1,(t-.76f)*4));
                var floor = Vector3.down*.25f;
                float radius = .22f + 1.17f*SmoothStep(0,1,t*2.9f);
                GroundPatch(radius,.64f,t,0,1);
                for (int j=-1;j<=1;j+=2)
                    Jet(floor+Vector3.right*(.49f*j),.33f,height*.53f,.5f*j,t,.28f*j,.84f);
                for (int j=-2; j<=2; j++)
                {
                    float sway = Sin(12*t+j*2);
                    Jet(floor + Vector3.right*(.14f*j), .38f, height*(1-.13f*Abs(j)+.08f*sway),
                        .10f*sway-.07f*j, t, j*.29f, 1);
                }
                FirePatch(floor+Vector3.up*.09f,X*.78f,Y*.26f,0,t,.24f,1);
                // A helix of white-hot edges breaks loose as the column rises.
                for (int j=0;j<4;j++)
                {
                    float f = Repeat(.92f*t+.25f*j,1);
                    float w = (.94f-.38f*f)*lift;
                    FirePatch(floor+Vector3.up*(height*f*.74f),X*w+Y*(.22f*w),Y*(.26f*w),
                        .56f,t,.25f*j,Sin(PI*f));
                }
                if (!sparks) return;
                int sparkCount = MobileProfile.Active ? 10 : 18;
                for(int j=0;j<sparkCount;j++)
                {
                    float f = Repeat(j*.38f + t*1.4f,1);
                    var p = floor + new Vector3((.92f-.23f*f)*Sin(j*5+f),height*f,0);
                    FirePatch(p,X*.026f,Y*.11f,1,0,0,1-f);
                }
            }

            // SpellField uses vertex RGB as a compact shape, time and seed tuple.
            private void FieldPatch(Vector2 center, Vector2 u, Vector2 v, float shape, float t,
                float seed, float strength) => Quad(center,u,v,new Color(shape,t,Repeat(seed,1)),strength);

            private void PoisonCloud(float t, bool particles)
            {
                bool lite = MobileProfile.Active;
                float spread = .14f + .48f*SmoothStep(0,1,t*1.9f);
                GroundPatch(spread*2,.3f,t,0,.83f);
                int clouds = lite ? 4 : 7;
                for (int j=0;j<clouds;j++)
                {
                    float a = j*2.4f+t*1.6f;
                    float r = (.44f+.10f*Cos(j*4.1f+t*3))*(.65f+spread);
                    var p = new Vector2(Cos(a)*spread*.86f, .07f+Sin(a)*spread*.46f+t*(.39f+.24f*Sin(j*3)));
                    FieldPatch(p,X*r,Y*r,0,t,j*.27f,.86f);
                }
                float reveal = SmoothStep(0,1,(t-.19f)*3.6f);
                float mask = .24f+.46f*reveal;
                FieldPatch(Y*(.14f+.84f*t),X*mask,Y*mask,.12f,t,0,reveal);
                if (!particles) return;
                int motes = lite ? 6 : 10;
                for(int j=0;j<motes;j++)
                {
                    float f = Repeat(t*(1+.24f*Sin(j))+j*.37f,1);
                    float env = Sin(f*PI);
                    float r = (.075f+.043f*Cos(j*7))*env;
                    FieldPatch(new Vector2((j%2==0?1:-1)*(.74f+.29f*Sin(4*j+f*4)),f*1.78f-.18f),X*r,Y*r,.2f,t,0,env);
                }
            }

            private void Eclipse(float t, bool particles)
            {
                float r = .14f + .86f*SmoothStep(0,1,t*1.9f) - .94f*SmoothStep(0,1,(t-.72f)*3.6f);
                Vector2 center = Y*(.18f+.22f*t);
                var u = Polar(.61f-.62f*t);
                var v = new Vector2(-u.y,u.x);
                // Far half behind the sphere, near half eclipses the core.
                FieldPatch(center,u*(r*1.45f),v*(r*.46f),.5f,t,0,1);
                FieldPatch(center,X*r,Y*r,.4f,t,0,1);
                FieldPatch(center,u*(r*1.45f),v*(r*.46f),.5f,t,.6f,1);
                if (!particles) return;
                int streaks = MobileProfile.Active ? 10 : 16;
                for (int j=0;j<streaks;j++)
                {
                    float f=Repeat(t*1.6f+j*.38f,1);
                    var d=Polar(j*2.4f+3*f);
                    var tangent = new Vector2(-d.y,d.x);
                    var p=center+d*(r*.73f+.7f*(1-f));
                    FieldPatch(p,tangent*.11f-d*.036f,d*.021f,.74f,t,0,Sin(PI*f));
                }
            }

            private void BindBolt(float t, bool direct, bool branches)
            {
                bool lite = MobileProfile.Active;
                float strike = direct ? .42f : .62f;
                float descent = SmoothStep(0,1,(t-strike+.29f)/.29f);
                Vector2 top = Y*2.72f+X*.18f;
                Color corona = new(.23f,.35f,1f);
                Glow(top,.66f,corona,.62f);
                Quad(top,X*.85f,Y*.086f,light,.7f);
                var prev = top;
                int segs = lite ? 10 : 16;
                float invSegs = 1f / segs;
                for (int j=1;j<=segs;j++)
                {
                    float f = j*invSegs;
                    float step = Clamp01((descent-f)*segs+1);
                    if (step <= 0) break;
                    Vector2 p = top*(1-f)+X*((.16f*Sin(j*4)+.07f*Sin(12*t+j*7))*Sin(f*PI));
                    p = Vector2.Lerp(prev,p,step);
                    Line(prev,p,.24f,corona,.46f);
                    Line(prev,p,.089f,tint,.64f);
                    Line(prev,p,.039f,light,.95f);
                    if (branches && j%4==2)
                    {
                        float sign = j%8==2 ? -1 : 1;
                        var fork = p + X*(sign*.35f)-Y*.09f;
                        var bend = fork-Y*.2f+X*(sign*.06f);
                        Line(p,fork,.06f,corona,.88f*step);
                        Line(p,fork,.022f,light,.92f*step);
                        Line(fork,bend,.035f,light,.8f*step);
                        Line(bend,bend+X*(sign*.28f)-Y*(.19f+.1f*Sin(j+12*t)),.023f,corona,.9f*step);
                    }
                    prev=p;
                }
                Glow(prev,.21f,light,.8f);
                if (t >= strike)
                {
                    float spread = (t-strike)/(1-strike);
                    float r = .22f+.94f*SmoothStep(0,1,spread*1.65f);
                    Loop(-Y*.2f,r,r*.31f,0,lite ? 12 : 20,.044f);
                    int arcs = lite ? 5 : 8;
                    float arcStep = Tau / arcs;
                    for (int j=0;j<arcs;j++)
                    {
                        var d = Polar(j*arcStep);
                        var p = -Y*.2f + new Vector2(d.x,d.y*.31f)*r;
                        var knot = p*.75f + Y*(.13f+.11f*Sin(j+14*t));
                        Line(default,knot,.065f,corona,.72f);
                        Line(knot,p,.028f,light);
                        var end = p+(Y*(.46f+.32f*Sin(j*5))+X*(d.x*.24f))*(1-spread);
                        var bend = Vector2.Lerp(p,end,.47f)-X*(.13f*Cos(j*5+t*9));
                        Line(p,bend,.054f,corona,.94f);
                        Line(bend,end,.031f,light,.74f);
                    }
                    Star(default,.47f*(1-spread));
                }
            }

            private void GraveFunnel(float t, bool debris)
            {
                bool lite = MobileProfile.Active;
                float grow = .25f+.75f*SmoothStep(0,1,t*2);
                float height = 2.36f*grow;
                var basePoint = -Y*.27f;
                GroundPatch(grow,.3f,t,.6f,.83f);
                FieldPatch(basePoint+Y*height*.5f, X*(grow*1.15f), Y*height*.5f,.6f,t,0,1);
                int rings = lite ? 4 : 6;
                float invRings = 1f / rings;
                for(int j=0;j<rings;j++)
                {
                    float f=Repeat(.83f*t+j*invRings,1);
                    float width=(.35f+.94f*f)*grow;
                    var center=basePoint+new Vector2(.15f*Sin(7*f+7*t)*f,height*f);
                    FieldPatch(center,X*width-Y*(width*(.13f+.09f*Sin(j*3+t*4))),Y*(.29f*width),.68f,t,j*.16f,Sin(f*PI));
                }
                if (!debris) return;
                int count = lite ? 10 : 18;
                for(int j=0;j<count;j++)
                {
                    float f=Repeat(t*1.32f+j*.31f,1);
                    float a=Tau*(2*t+j*.38f);
                    float radius=(.42f+.78f*f)*grow;
                    var p=basePoint+new Vector2(radius*Cos(a),f*height+radius*.14f*Sin(a));
                    var d=Polar(a*2);
                    FieldPatch(p,d*.084f,new Vector2(-d.y,d.x)*.044f,.8f,t,j*.31f,Sin(f*PI));
                }
            }

            public void DrawBeam(float t)
            {
                vertices.Clear(); uv.Clear(); colors.Clear(); indices.Clear();
                opacity = SmoothStep(0,1,t*2.2f)*SmoothStep(0,1,(1-t)*2);
                float reach = 2.94f*SmoothStep(0,1,t*2.1f);
                FieldPatch(Y*(reach*.5f-.18f), X*1.25f, Y*(reach*.5f+.32f),1,t,0,1);
                Upload();
            }
        }
    }
}
