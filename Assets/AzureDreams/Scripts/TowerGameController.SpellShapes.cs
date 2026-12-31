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
            cue.Shape.InUse = false;
            if (cue.Shape.View) cue.Shape.View.SetActive(false);
            cue.Shape = null;
        }

        private void ReleaseSpellShapeResources()
        {
            for (int i = 0; i < _spellShapes.Count; i++)
                if (_spellShapes[i].Geometry) Destroy(_spellShapes[i].Geometry);
            _spellShapes.Clear();
            if (_impactBatch?.Geometry) Destroy(_impactBatch.Geometry);
            _impactBatch = null;
            if (_spellShapeMaterial) { Destroy(_spellShapeMaterial); _spellShapeMaterial = null; }
            if (_spellFireMaterial) { Destroy(_spellFireMaterial); _spellFireMaterial = null; }
            if (_spellFieldMaterial) { Destroy(_spellFieldMaterial); _spellFieldMaterial = null; }
            if (_enchantmentMaterial) { Destroy(_enchantmentMaterial); _enchantmentMaterial = null; }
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
            bool enchanted = cue.EnchantmentArt != Enchantment.None;
            if (cue.Mix || cue.FallingDrop || (!enchanted && !cue.FireArt && cue.Family is not (0 or 1 or 2 or 3 or 4 or >= 6 and <= 15 or MegaFlashArt)))
                return false;
            if (cue.Shape == null)
            {
                if (enchanted && !EnsureEnchantmentMaterial())
                {
                    cue.EnchantmentArt = Enchantment.None;
                    cue.TargetArt = false;
                    return false;
                }
                bool field = !enchanted && (cue.Family == MegaFlashArt || (cue.TargetArt && cue.Family is 4 or 10 or 14));
                if (field && !EnsureFieldMaterial())
                {
                    if (cue.Family == MegaFlashArt) return false;
                    cue.TargetArt = field = false;
                }
                if (!enchanted && !field && !cue.FireArt && !EnsureSpellMaterial()) return false;
                foreach (var slot in _spellShapes)
                    if (!slot.InUse) { cue.Shape = slot; break; }
                if (cue.Shape == null) _spellShapes.Add(cue.Shape = new SpellShape());
                cue.Shape.InUse = true;
                var material = enchanted ? _enchantmentMaterial : field ? _spellFieldMaterial : cue.FireArt ? _spellFireMaterial : _spellShapeMaterial;
                if (!cue.Shape.View)
                {
                    var go = cue.Shape.View = new GameObject("Spell light");
                    go.transform.SetParent(transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = cue.Shape.Geometry;
                    var renderer = cue.Shape.Renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = material;
                    ConfigureStaticMeshRenderer(renderer);
                    renderer.sortingOrder = 5;
                    _generated.Add(go);
                }
                else
                {
                    if (cue.Shape.Renderer && cue.Shape.Renderer.sharedMaterial != material)
                        cue.Shape.Renderer.sharedMaterial = material;
                    if (!cue.Shape.View.activeSelf) cue.Shape.View.SetActive(true);
                }
            }

            var rotation = _gameCamera ? _gameCamera.transform.rotation : Quaternion.identity;
            var direction = cue.To - cue.From;
            if (cue.ReflectFrom is Vector3 mirror)
                direction = travel < .5f ? mirror - cue.From : cue.To - mirror;
            Vector2 axis = Quaternion.Inverse(rotation) * direction;
            bool self = !cue.ReflectFrom.HasValue && cue.From == cue.To;
            bool landed = travel >= 1f || (self && charge >= 1f);
            cue.Shape.View.transform.SetPositionAndRotation((self ? cue.To : position) - rotation * Vector3.forward * .13f, rotation);
            float leg = cue.ReflectFrom.HasValue ? (travel < .5f ? travel*2 : travel*2-1) : travel;
            if (enchanted)
            {
                cue.Shape.AlignContact(rotation);
                cue.Shape.DrawEnchantment(cue.EnchantmentArt, leg, phase, charge, landed, self || cue.Direct,
                    ParticlesEnabled, Quaternion.Inverse(rotation) * direction);
                // These shapes supply their own motes and landing bursts.
                if (landed) cue.HitShown = true;
                return true;
            }
            if (cue.Family == MegaFlashArt)
            {
                cue.Shape.DrawBeam(phase);
                return true;
            }
            if (cue.TargetArt && (cue.Family != 3 || cue.FireArt))
            {
                cue.Shape.AlignContact(rotation);
                cue.Shape.DrawTarget(cue.Family, cue.Color, leg, phase, charge, landed,
                    cue.Direct || self, ParticlesEnabled);
            }
            else if (cue.FireArt)
            {
                if (cue.Family == 0 && landed) cue.Shape.AlignContact(rotation);
                cue.Shape.DrawFire(cue.Family, direction, Quaternion.Inverse(rotation), leg, phase, charge, landed, ParticlesEnabled, cue.BreathCaster ? 0f : .19f);
            }
            else cue.Shape.Draw(cue, axis.sqrMagnitude > .001f ? axis.normalized : Vector2.up, travel, phase, charge, landed);
            if (landed && !cue.HitShown)
            {
                cue.HitShown = true;
                if (cue.FireArt && cue.Family == 2) ScorchBridTarget(cue);
                if (AssetMode.IsReimagined && ParticlesEnabled && Application.isPlaying)
                {
                    bool offensive = cue.FireArt || cue.Family is 0 or 1 or 2 or 3 or 14;
                    SpellImpactVfx(cue.To, cue.Family, cue.Element, cue.Color, shake: offensive);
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
            public MeshRenderer Renderer;
            public bool InUse;
            public readonly Mesh Geometry = new() { name = "Spell light geometry" };
            private readonly List<Vector3> vertices = new(512);
            private readonly List<Vector2> uv = new(512);
            private readonly List<Color32> colors = new(512);
            private readonly List<int> indices = new(768);
            private float opacity;
            private Color tint, light;
            private const float Tau = PI * 2;
            private static readonly Vector2 X = Vector2.right, Y = Vector2.up;
            private static readonly Bounds FixedSpellBounds = new(Vector3.zero, Vector3.one * 16f);
            private const UnityEngine.Rendering.MeshUpdateFlags FastMeshUpdate =
                UnityEngine.Rendering.MeshUpdateFlags.DontValidateIndices |
                UnityEngine.Rendering.MeshUpdateFlags.DontNotifyMeshUsers |
                UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds;
            private static Vector2 Polar(float a) => new(Cos(a), Sin(a));

            public SpellShape()
            {
                Geometry.MarkDynamic();
                Geometry.bounds = FixedSpellBounds;
            }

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
                float step = Tau / sides;
                float dc = Cos(step), ds = Sin(step);
                float cx = Cos(angle), sy = Sin(angle);
                Vector2 point = new(p.x + cx * w, p.y + sy * h);
                for (int i = 1; i <= sides; i++)
                {
                    float nx = cx * dc - sy * ds;
                    sy = cx * ds + sy * dc;
                    cx = nx;
                    Vector2 next = new(p.x + cx * w, p.y + sy * h);
                    Line(point, next, width, tint);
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
                Geometry.Clear(keepVertexLayout: true);
                Geometry.SetVertices(vertices, 0, vertices.Count, FastMeshUpdate);
                Geometry.SetColors(colors, 0, colors.Count, FastMeshUpdate);
                Geometry.SetUVs(0, uv, 0, uv.Count, FastMeshUpdate);
                Geometry.SetTriangles(indices, 0, false);
                Geometry.bounds = FixedSpellBounds;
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
                    else if (family == 1)
                    {
                        var wake = -axis*f*Min(t*4.5f,1f) + side*((i%2==0?1f:-1f)*f*.28f);
                        Quad(wake*.75f, axis*(r*1.1f*(1f-f*.45f)), side*.07f, i%2==0 ? tint : light, 1f-f*.75f);
                    }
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
                bool lite = MobileProfile.Active;
                float a = h*Tau;
                float radius = .11f + .53f*Sin(h*PI*.6f);
                Vector2 center = Y*.14f;
                Glow(center,.6f,tint,.35f);
                switch (family)
                {
                    case 0: // Breath: flare out in the incoming direction.
                        int rays = lite ? 10 : 17;
                        float baseAngle = Atan2(axis.y, axis.x);
                        for (int i=0;i<rays;i++)
                        {
                            Vector2 ray = Polar(baseAngle+Sin(i*2.4f)*.83f);
                            var p = ray*radius*(.45f+.55f*Cos(i*1.4f))+Y*h*h*.5f;
                            Quad(p,ray*.37f,new Vector2(-ray.y,ray.x)*.14f,tint,.64f);
                            Glow(p,.09f,light,.8f);
                        }
                        break;
                    case 1: // Sled: low surging crest fanning upward on impact.
                        Loop(-Y*.16f, radius*1.08f, radius*.26f, 0, lite ? 12 : 20, .048f);
                        for (int i = -2; i <= 2; i++)
                        {
                            float crest = (.62f - .10f * Abs(i)) * Sin(h * PI);
                            var p = X * (i * .16f * (0.6f + 0.5f * h)) + Y * (crest * .55f - .14f);
                            Quad(p, Y * crest * .78f + X * (i * .08f), X * .12f, tint, .92f);
                            Star(p + Y * (crest * .55f), .11f);
                        }
                        break;
                    case 2: // Brid: 0x20 sparks with 0x80 angular increment in a 4096-unit turn.
                        int sparks = lite ? 20 : 32;
                        float sparkStep = Tau / sparks;
                        for (int i=0;i<sparks;i++)
                        {
                            var ray = Polar(sparkStep*i);
                            Quad(ray*radius,ray*(i%4==0?.34f:.14f),new Vector2(-ray.y,ray.x)*.045f,tint,1);
                        }
                        Star(default,.42f+.18f*Cos(a*3));
                        break;
                    case 3: // Rise
                        Loop(-Y*.18f,radius,radius*.3f,0,lite ? 14 : 24,.052f);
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
                            int shards = lite ? 36 : 64;
                            float invShards = 1f / shards;
                            for (int i=0;i<shards;i++)
                            {
                                float v = i*invShards;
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
                            Loop(-Y*.17f,radius,radius*.25f,0,lite ? 14 : 24,.04f);
                        }
                        int helixSteps = forth ? (lite ? 14 : 24) : 7;
                        float invHelix = 1f / helixSteps;
                        for(int i=0;i<helixSteps;i++)
                        {
                            float v = i*invHelix*.7f+h*.36f;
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
                        int blindSegs = lite ? 10 : 16;
                        float invBlind = 1f / blindSegs;
                        for(int i=-1;i<=1;i+=2)
                        for(int j=0;j<blindSegs;j++)
                        {
                            float u=j*invBlind, v=(j+1)*invBlind;
                            Line(center+X*(u-.5f)+Y*i*Sin(PI*u)*aperture,
                                 center+X*(v-.5f)+Y*i*Sin(PI*v)*aperture,.058f,tint);
                        }
                        Glow(center,aperture,light);
                        Line(center-(X-Y)*h*.55f,center+(X-Y)*h*.55f,.07f,light);
                        break;
                    case 11: // Bind
                        int bindSides = lite ? 12 : 20;
                        for (int j=-1;j<=1;j++)
                        {
                            var p = center + Y*j*.24f;
                            float r=.56f-.28f*h;
                            Loop(p,r,.11f,0,bindSides,.049f);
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
                        int graveCount = lite ? 28 : 48;
                        float invGrave = 1f / graveCount;
                        for(int i=0;i<graveCount;i++)
                        {
                            float f=i*invGrave;
                            var ray = Polar(a+f*Tau*2.7f);
                            var p = ray*(.06f+f*(.85f-.55f*h));
                            Quad(p,new Vector2(-ray.y,ray.x)*.21f,ray*.073f,tint,.91f);
                        }
                        Star(default,.4f+.15f*Cos(3*a));
                        break;
                    case 15: // Guard / Dark Wave: expanding double octagonal barrier with radial glints.
                        float gr = .28f + .44f * Sin(h * PI * .65f);
                        Loop(center, gr, gr * .92f, PI / 8f, 8, .052f);
                        Loop(center, gr * .76f, gr * .70f, PI / 8f + h * .5f, 8, .026f);
                        for (int i = 0; i < 8; i++)
                        {
                            var dir = Polar(PI / 8f + Tau * i / 8f);
                            Star(center + dir * gr, .11f * (1f - h * .45f));
                        }
                        break;
                }
            }
        }
    }
}
