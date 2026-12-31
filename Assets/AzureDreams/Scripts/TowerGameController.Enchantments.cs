using AzureDreams.Core;
using UnityEngine;
using static UnityEngine.Mathf;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private enum Enchantment { None, Sleep, Tumna, Confuse }
        private Material _enchantmentMaterial;

        private static Enchantment EnchantmentFor(int spell, bool confuse) =>
            confuse ? Enchantment.Confuse : DirectSpellStatus(spell) switch
            {
                StatusId.SLEEP => Enchantment.Sleep,
                StatusId.CONFUSION => Enchantment.Confuse,
                _ => Enchantment.None
            };

        private bool EnsureEnchantmentMaterial()
        {
            if (_enchantmentMaterial) return true;
            var shader = AssetMode.Load<Shader>("Shaders/SpellEnchantment");
            if (!shader || !shader.isSupported) return false;
            _enchantmentMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
            return true;
        }

        private static float TumnaArc(float t) => 2.8f*t*(1-t);

        private sealed partial class SpellShape
        {
            // Matches SpellEnchantment.shader. One material and a single mesh per cast.
            private enum Glyph { Mist, Moon, Star, SleepZ, Orbit, Spiral, Question, Frog, Bubble, Crown, Ripple, Leaf }

            private void Stamp(Glyph glyph, Vector2 p, float w, float h, float angle, float t, float seed, float alpha)
            {
                if (alpha <= .001f || w < .001f || h < .001f) return;
                var axis = Polar(angle);
                FieldPatch(p,axis*w,new Vector2(-axis.y,axis.x)*h,(int)glyph/16f,t,seed,alpha);
            }

            public void DrawEnchantment(Enchantment art, float travel, float phase, float charge,
                bool landed, bool direct, bool particles, Vector3 path)
            {
                vertices.Clear(); uv.Clear(); colors.Clear(); indices.Clear();
                if (art == Enchantment.Tumna)
                    LilyLeap(path,travel,phase,charge,landed,particles);
                else
                {
                    float t = direct ? phase : landed ? .62f+.38f*phase : .62f*travel;
                    opacity = SmoothStep(0,1,t*5)*SmoothStep(0,1,(1-t)*3.8f);
                    if (art == Enchantment.Sleep) MoonlitSleep(t,particles);
                    else DizzySpiral(t,particles);
                }
                Upload();
            }

            private void MoonlitSleep(float t, bool particles)
            {
                float spread = SmoothStep(0,1,t*2.45f);
                float drift = SmoothStep(0,1,(t-.55f)*2.22f);
                float w = .35f+.95f*spread;
                var moon = new Vector2(-.16f+.08f*Sin(t*5),1.74f-.68f*spread+.38f*drift);
                Stamp(Glyph.Mist,Y*.58f,w,w*.91f,0,t,0,.83f);
                Stamp(Glyph.Orbit,Y*(.24f+.18f*t),w,w*.25f,.16f,t,0,.85f);
                float r = .22f+.40f*spread-.18f*drift;
                Stamp(Glyph.Moon,moon,r,r,.3f*Cos(t*5),t,0,1);
                for(int j=0;j<3;j++)
                {
                    float f = Clamp01((t-.165f*j)*1.27f);
                    float z = .115f+.086f*f;
                    Stamp(Glyph.SleepZ,new Vector2(.34f+.51f*f+.064f*Sin(9*f),.31f+1.67f*f),
                        z,z,-.13f+.28f*Sin(f*7),t,0,Sin(PI*f));
                }
                if (!particles) return;
                int stars = MobileProfile.Active ? 12 : 21;
                for (int j=0;j<stars;j++)
                {
                    float f = Repeat(.74f*t+.382f*j,1);
                    float x = (j%2==0?-1:1)*(.68f+.51f*Repeat(.73f*j,1))+.12f*Sin(f*6+j);
                    float size = (.06f+.085f*Repeat(j*.26f,1))*Sin(f*PI);
                    Stamp(Glyph.Star,new Vector2(x,1.97f-1.96f*f),size,size*1.25f,f+j,t,j%3==0?.1f:.4f,1);
                }
            }

            private void DizzySpiral(float t, bool particles)
            {
                float bloom = SmoothStep(0,1,t*2.35f);
                float release = SmoothStep(0,1,(t-.62f)*2.64f);
                Vector2 center = new(.09f*Sin(9*t),.76f+.19f*Sin(t*PI)+.18f*release);
                float r = .16f+.66f*bloom-.54f*release;
                Stamp(Glyph.Spiral,center,r,r,0,t,0,1);
                for(int j=0;j<2;j++)
                {
                    float w = (.35f+.81f*bloom+.16f*release)*(1-.13f*j);
                    float slope = .41f*Sin(t*8+j*PI);
                    Vector2 slopeAxis = Polar(slope);
                    Vector2 slopePerp = new(-slopeAxis.y, slopeAxis.x);
                    Stamp(Glyph.Orbit,center,w,w*.36f,slope,t,.36f+j*.24f,1);
                    for(int k=0;k<3;k++)
                    {
                        float a = Tau*(k/3f+(j==0?t:-t)+j*.13f);
                        float depth = .72f-.28f*Sin(a);
                        var p = center + slopeAxis*(.87f*w*Cos(a)) + slopePerp*(.31f*w*Sin(a));
                        if (j==0)
                            Stamp(Glyph.Question,p,.25f*depth,.32f*depth,.32f*Cos(a),t,0,depth);
                        else
                            Stamp(Glyph.Star,p,.21f*depth,.21f*depth,a,t,.1f,depth);
                    }
                }
                if (!particles) return;
                int stars = MobileProfile.Active ? 8 : 14;
                for(int j=0;j<stars;j++)
                {
                    float f=Repeat(.85f*t+j*.37f,1);
                    float a=j*2.4f+f*3;
                    var p=center+Polar(a)*(.46f+.88f*f);
                    Stamp(Glyph.Star,p,.048f,.103f,a,t,.78f,Sin(PI*f));
                }
            }

            private void LilyLeap(Vector3 path, float travel, float h, float charge, bool landed, bool particles)
            {
                bool lite = MobileProfile.Active;
                opacity = SmoothStep(0,1,charge)*SmoothStep(0,1,(1-h)*3);
                float pop = SmoothStep(0,1,h*4);
                if (!landed && particles)
                {
                    // Reconstruct the previous arc in camera space so bubbles follow slope and depth.
                    int trailBubbles = lite ? 7 : 12;
                    for (int j=1;j<=trailBubbles;j++)
                    {
                        float lag=j*.022f;
                        if (lag>travel) break;
                        float f = travel-lag;
                        var p = -path*lag + Vector3.up*(TumnaArc(f)-TumnaArc(travel));
                        float size=.116f*(1-j/14f);
                        FirePatch(p + Vector3.right*(.068f*Sin(j*4)),X*size,Y*size,(int)Glyph.Bubble/16f,f,.1f,1-j/14f);
                    }
                }
                float r = (.16f+.34f*charge+.11f*Sin(PI*travel))*(1-pop);
                Stamp(Glyph.Frog,default,r,r*(.89f+.18f*Sin(travel*PI)),.14f*Sin(travel*Tau),travel,0,1);
                if (!landed) return;

                // Tumna's hit is .50 above the tile instead of the standard .30.
                float sizeOut = .24f+1.14f*h*(2-h);
                GroundPatch(sizeOut,(int)Glyph.Ripple/16f,h,0,1,.2f);
                Stamp(Glyph.Crown,Y*(-.22f+.13f*h),sizeOut,.21f+.73f*pop*(1-h*h),0,h,0,1-h*h);
                for (int j=0;j<6;j++)
                {
                    float a=j*Tau/6+.28f*h;
                    var p = new Vector2(.78f*Cos(a),.28f*Sin(a))*sizeOut - Y*.24f;
                    Stamp(Glyph.Leaf,p,.21f*pop,.13f*pop,.21f*Sin(a*2),h,j*.3f,1-h*h);
                }
                if (!particles) return;
                int burstBubbles = lite ? 10 : 18;
                for(int j=0;j<burstBubbles;j++)
                {
                    float f=Clamp01(h*(1+.28f*Cos(j*4)));
                    float env=Sin(f*PI);
                    var p=new Vector2(Sin(j*7)*f*1.36f, (.92f+.44f*Sin(j*3))*4*f*(1-f)-.2f*f);
                    float size=.052f+.072f*Repeat(j*.31f,1);
                    Stamp(Glyph.Bubble,p,size,size*(1.19f-.3f*f),0,h,.65f,env);
                    if (j%3==1)
                        Stamp(Glyph.Star,p+X*size,size,size*1.32f,.6f*f,h,.4f,env);
                }
            }
        }
    }
}
