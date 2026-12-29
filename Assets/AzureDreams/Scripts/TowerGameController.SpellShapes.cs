using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private Material _spellShapeMaterial;
        private readonly List<SpellShape> _spellShapes = new();

        private void ReleaseSpellShape(SpellCue cue)
        {
            if (cue.Shape == null) return;
            if (cue.Shape.View) RemoveGenerated(cue.Shape.View);
            cue.Shape.View = null;
            cue.Shape = null;
        }

        private bool EnsureSpellMaterial()
        {
            if (!_spellShapeMaterial)
            {
                var shader = AssetMode.Load<Shader>("Shaders/DustMote");
                if (!shader || !shader.isSupported) return false;
                _spellShapeMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
                _spellShapeMaterial.SetFloat("_Boost", 1.65f);
            }
            return true;
        }

        private bool PresentSpellShape(SpellCue cue, Vector3 position, float travel, float phase, float charge)
        {
            if (cue.Mix || cue.FallingDrop || cue.Family is not (0 or 2 or 3 or 4 or >= 6 and <= 14))
                return false;
            if (cue.Shape == null)
            {
                if (!EnsureSpellMaterial()) return false;
                foreach (var slot in _spellShapes)
                    if (!slot.View) { cue.Shape = slot; break; }
                if (cue.Shape == null) _spellShapes.Add(cue.Shape = new SpellShape());
                var go = cue.Shape.View = new GameObject("Spell light");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = cue.Shape.Geometry;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _spellShapeMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.sortingOrder = 5;
                _generated.Add(go);
            }

            var rotation = _gameCamera ? _gameCamera.transform.rotation : Quaternion.identity;
            var direction = cue.To - cue.From;
            if (cue.ReflectFrom is Vector3 mirror)
                direction = travel < .5f ? mirror - cue.From : cue.To - mirror;
            Vector2 axis = Quaternion.Inverse(rotation) * direction;
            bool self = !cue.ReflectFrom.HasValue && cue.From == cue.To;
            bool landed = travel >= 1f || (self && charge >= 1f);
            cue.Shape.View.transform.SetPositionAndRotation((self ? cue.To : position) - rotation * Vector3.forward * .13f, rotation);
            cue.Shape.Draw(cue, axis.sqrMagnitude > .001f ? axis.normalized : Vector2.up, travel, phase, charge, landed);
            if (landed && !cue.HitShown)
            {
                cue.HitShown = true;
                if (AssetMode.IsReimagined && ParticlesEnabled && Application.isPlaying)
                {
                    if (cue.Family is 0 or 2 or 3 or 14) ShakeCamera(.06f, .22f);
                }
            }
            return true;
        }

        // One additive batch per concurrent cast. Reuse geometry across turns.
        // Motion references: dungeon/effect spawn_ring_sparks.c, update_expanding_spiral_motion.c
        // and update_triple_flash_effect.c. Shapes and family assignments are adaptations.
        private sealed partial class SpellShape
        {
            public GameObject View;
            public readonly Mesh Geometry = new() { name = "Spell light geometry" };
            private readonly List<Vector3> vertices = new(512);
            private readonly List<Vector2> uv = new(512);
            private readonly List<Color32> colors = new(512);
            private readonly List<int> indices = new(768);
            private float opacity;
            private Color tint, light;
            private const float Tau = PI * 2;
            private static readonly Vector2 X = Vector2.right, Y = Vector2.up;
            private static Vector2 Polar(float a) => new(Cos(a), Sin(a));

            public SpellShape() => Geometry.MarkDynamic();

            private void Quad(Vector2 p, Vector2 u, Vector2 v, Color color, float strength, float span = .5f)
            {
                int n = vertices.Count;
                vertices.Add(p-u-v); vertices.Add(p+u-v); vertices.Add(p+u+v); vertices.Add(p-u+v);
                uv.Add(new(.5f-span,0)); uv.Add(new(.5f+span,0)); uv.Add(new(.5f+span,1)); uv.Add(new(.5f-span,1));
                color.a = Clamp01(strength * opacity);
                Color32 c = color;
                for (int i=0; i<4; i++) colors.Add(c);
                indices.Add(n); indices.Add(n+1); indices.Add(n+2);
                indices.Add(n); indices.Add(n+2); indices.Add(n+3);
            }

            private void Line(Vector2 a, Vector2 b, float width, Color c, float power = .85f)
            {
                Vector2 d = (b-a).normalized;
                Quad((a+b)*.5f, (b-a)*.5f+d*width*.1f, new Vector2(-d.y,d.x)*width, c, power, .03f);
            }

            private void Glow(Vector2 p, float r, Color c, float power = 1) => Quad(p,X*r,Y*r,c,power);

            private void Star(Vector2 p, float r)
            {
                Glow(p,r,tint,.6f);
                Quad(p,X*r,Y*r*.17f,light,1);
                Quad(p,X*r*.17f,Y*r*1.25f,light,1);
            }

            private void Loop(Vector2 p, float w, float h, float angle, int sides, float width)
            {
                Vector2 point = p + Polar(angle) * new Vector2(w,h);
                for (int i=1; i<=sides; i++)
                {
                    var next = p + Polar(angle + Tau*i/sides) * new Vector2(w,h);
                    Line(point,next,width,tint);
                    point = next;
                }
            }

            public void Draw(SpellCue cue, Vector2 axis, float t, float h, float charge, bool landed)
            {
                vertices.Clear(); uv.Clear(); colors.Clear(); indices.Clear();
                tint = cue.Color;
                light = Color.Lerp(tint,Color.white,.69f);
                opacity = landed ? SmoothStep(0,1,(1-h)*3) : .3f+.7f*charge;
                if (!landed) Missile(cue.Family, axis, t, charge);
                else Impact(cue.Family, cue.Variant, axis, h);
                Upload();
            }

            private void Upload()
            {
                Geometry.Clear();
                Geometry.SetVertices(vertices);
                Geometry.SetColors(colors);
                Geometry.SetUVs(0,uv);
                Geometry.SetTriangles(indices,0);
            }

            private void Missile(int family, Vector2 axis, float t, float charge)
            {
                float r = .07f + .18f*charge;
                Vector2 side = new(-axis.y,axis.x);
                Glow(default,r,tint);
                Star(default,r*.56f);
                for (int i=0; i<10; i++)
                {
                    float f = i*.1f;
                    float wave = Sin(i*2.4f+t*18);
                    Vector2 p = -axis*f*Min(t*5,1) + side*wave*f*.18f;
                    if (family == 0) Glow(p*.8f,r*(1-f*.65f),tint,.7f);
                    else if (family == 2 || family == 3 || family == 14)
                        Quad(p*.58f,axis*r,side*.055f,tint,1-f);
                    else
                    {
                        var orbit = Polar(Tau*(t+charge+i*.1f))*r*.73f;
                        Glow(orbit - axis*f*t*.2f,.07f,i%3==0 ? light : tint);
                    }
                }
            }

            private void Impact(int family, int variant, Vector2 axis, float h)
            {
                float a = h*Tau;
                float radius = .11f + .53f*Sin(h*PI*.6f);
                Vector2 center = Y*.14f;
                Glow(center,.6f,tint,.35f);
                switch (family)
                {
                    case 0: // Breath: flare out in the incoming direction.
                        for (int i=0;i<17;i++)
                        {
                            Vector2 ray = Polar(Atan2(axis.y,axis.x)+Sin(i*2.4f)*.83f);
                            var p = ray*radius*(.45f+.55f*Cos(i*1.4f))+Y*h*h*.5f;
                            Quad(p,ray*.37f,new Vector2(-ray.y,ray.x)*.14f,tint,.64f);
                            Glow(p,.09f,light,.8f);
                        }
                        break;
                    case 2: // Brid: 0x20 sparks with 0x80 angular increment in a 4096-unit turn.
                        for (int i=0;i<32;i++)
                        {
                            var ray = Polar(Tau*i/32);
                            Quad(ray*radius,ray*(i%4==0?.34f:.14f),new Vector2(-ray.y,ray.x)*.045f,tint,1);
                        }
                        Star(default,.42f+.18f*Cos(a*3));
                        break;
                    case 3: // Rise
                        Loop(-Y*.18f,radius,radius*.3f,0,24,.052f);
                        for (int i=-4;i<=4;i++)
                        {
                            float height = (.71f-.11f*Abs(i)+.075f*Sin(i*5+a))*Sin(h*PI);
                            var p = X*i*.091f + Y*(height-.18f);
                            Quad(p,Y*height,X*.125f,tint,.9f);
                            Star(p+Y*height,.105f);
                        }
                        break;
                    case 4: // Poison
                        for (int i=0;i<9;i++)
                        {
                            var p = X*Sin(i*4+h)*.43f + Y*(h*.86f-.26f+.27f*Cos(i*3));
                            float r = .085f+.045f*Sin(i*5+a);
                            Glow(p,r*2,tint,.6f);
                            Loop(p,r,r,0,10,.027f);
                            Glow(p+(Y-X)*r*.42f,.042f,light);
                        }
                        break;
                    case 6: // Mirror: faceted rim, diagonal glint.
                        float w = .48f*(.3f+.7f*Sin(PI*h));
                        Loop(center,w,.62f,PI/8,8,.06f);
                        Loop(center,w*.85f,.53f,PI/8,8,.025f);
                        float sweep = (h-.5f)*.8f;
                        Quad(center+X*sweep,(Y+X*.4f)*.6f,X*.15f,light,1);
                        Star(center+X*sweep+Y*.27f,.2f);
                        break;
                    case 7: // Rock: rising shards before the persistent obstacle.
                        if (variant == 2)
                        {
                            for (int i=0;i<64;i++)
                            {
                                float v = i/64f;
                                var p = X*(.12f+v*.38f)*Cos(v*Tau*3+a*2)+Y*(v*1.21f-.22f);
                                Quad(p,X*.16f,Y*.058f,tint,.9f);
                            }
                            break;
                        }
                        for(int i=-2;i<=2;i++)
                        {
                            var foot = X*i*.16f-Y*.24f;
                            float height = (1.32f-.32f*Abs(i))*Sin(PI*h*.65f);
                            if (variant == 0)
                            {
                                Quad(foot+Y*height*.45f,Y*height*.72f+X*.08f*Sin(a*2+i),X*.21f,tint,1);
                                Glow(foot+Y*height*.37f,.18f,light);
                                continue;
                            }
                            var peak = foot+new Vector2(i*.08f,height);
                            var edge = Vector2.Lerp(foot,peak,.66f);
                            Line(foot,peak,.15f,tint,.58f);
                            for(int j=-1;j<=1;j+=2)
                            {
                                Line(foot,edge+X*j*.09f,.035f,tint);
                                Line(edge+X*j*.09f,peak,.035f,light);
                            }
                        }
                        break;
                    case 8: // Heal
                    case 9: // Forth: double helix around a rising column.
                        bool forth = family == 9;
                        if (forth)
                        {
                            Quad(center,Y*.96f,X*.32f,tint,.65f);
                            Loop(-Y*.17f,radius,radius*.25f,0,24,.04f);
                        }
                        for(int i=0;i<(forth ? 24 : 7);i++)
                        {
                            float v = i/(forth ? 24f : 7f)*.7f+h*.36f;
                            float angle = a+v*Tau*1.5f;
                            var p = Y*(v*1.32f-.29f)+X*Cos(angle)*.42f;
                            if (forth)
                            {
                                Glow(p,.093f,tint);
                                Glow(new Vector2(-p.x,p.y),.093f,light);
                                if(i%6==0) Star(p,.17f);
                            }
                            else
                            {
                                Glow(p,.19f,tint,.65f);
                                Line(p-X*.075f,p+X*.075f,.044f,light);
                                Line(p-Y*.097f,p+Y*.097f,.044f,light);
                            }
                        }
                        break;
                    case 10: // Blind
                        float aperture = .28f*(1-SmoothStep(0,1,h*1.46f));
                        for(int i=-1;i<=1;i+=2)
                        for(int j=0;j<16;j++)
                        {
                            float u=j/16f, v=(j+1)/16f;
                            Line(center+X*(u-.5f)+Y*i*Sin(PI*u)*aperture,
                                 center+X*(v-.5f)+Y*i*Sin(PI*v)*aperture,.058f,tint);
                        }
                        Glow(center,aperture,light);
                        Line(center-(X-Y)*h*.55f,center+(X-Y)*h*.55f,.07f,light);
                        break;
                    case 11: // Bind
                        for (int j=-1;j<=1;j++)
                        {
                            var p = center + Y*j*.24f;
                            float r=.56f-.28f*h;
                            Loop(p,r,.11f,0,20,.049f);
                            Star(p+Polar(a+j*2)*new Vector2(r,.11f),.15f);
                        }
                        break;
                    case 12: // Sleep
                        for (int i=0;i<3;i++)
                        {
                            var p = center + X*(Sin(h*4+i)*.12f+i*.19f-.15f)+Y*(h*.53f+i*.23f);
                            float r = .066f+i*.026f;
                            Line(p+(Y-X)*r,p+(Y+X)*r,.042f,tint);
                            Line(p+(Y+X)*r,p-(Y+X)*r,.05f,light);
                            Line(p-(Y+X)*r,p+(X-Y)*r,.042f,tint);
                            Star(p-X*.28f,.09f);
                        }
                        break;
                    case 13: // Down
                        for(int i=0;i<3;i++)
                        {
                            var p = Y*(.65f-h*.98f+.25f*i);
                            Line(p,p+(Y*.19f-X*.32f),.087f,tint);
                            Line(p,p+(Y*.19f+X*.32f),.087f,tint);
                            Glow(p,.12f,light);
                        }
                        break;
                    case 14: // Grave: converging spiral, triple pulse.
                        for(int i=0;i<48;i++)
                        {
                            float f=i/48f;
                            var ray = Polar(a+f*Tau*2.7f);
                            var p = ray*(.06f+f*(.85f-.55f*h));
                            Quad(p,new Vector2(-ray.y,ray.x)*.21f,ray*.073f,tint,.91f);
                        }
                        Star(default,.4f+.15f*Cos(3*a));
                        break;
                }
            }
        }
    }
}
