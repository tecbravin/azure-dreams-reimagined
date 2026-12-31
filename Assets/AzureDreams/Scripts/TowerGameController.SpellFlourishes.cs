using UnityEngine;
using static UnityEngine.Mathf;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private enum Flourish { None, Seal, Flame, Tide, Gale, Grace, Curse, Ward }

        // Use the same clock and mesh as contact sparks. Never delay turn resolution.
        private void BeginSpellSeal(SpellCue cue)
        {
            cue.SealShown = true;
            if (cue.FallingDrop || !AssetMode.IsReimagined || !ParticlesEnabled ||
                cue.CycloneSmoke || cue.Family is 17 or MegaFlashArt || !_gameCamera) return;

            Vector3 center = cue.From;
            center.y -= cue.MixSource.HasValue ? .52f : cue.Mix ? .36f : .3f;
            foreach (var fx in _impactDetails)
                if (fx.Art == Flourish.Seal && fx.Center == center && Time.time - fx.Start < fx.Duration)
                    return;
            AddDetail(center, Detail.Residue, cue.Color, cue.MixSource.HasValue ? .46f : .38f, Flourish.Seal);
        }

        private static Flourish ImpactArt(SpellCue cue)
        {
            if (cue.FireArt || cue.TargetArt || !ParticlesEnabled || cue.CycloneSmoke || cue.Family == 17) return Flourish.None;
            if (!cue.Mix)
            {
                if (cue.Family is 8 or 9) return Flourish.Grace;
                if (cue.Family is 5 or 6) return Flourish.Ward;
                if (cue.Family is 4 or >= 10 and <= 14) return Flourish.Curse;
            }
            return SpellVfxKind(cue.Family, cue.Element, cue.Color) switch
            {
                VfxKind.Water => Flourish.Tide,
                VfxKind.Wind => Flourish.Gale,
                _ => Flourish.Flame
            };
        }

        private sealed partial class SpellShape
        {
            // Three vertices across a ribbon give it a bright core and soft sides with DustMote.
            // The parent batch is camera-aligned and offset towards the lens. Undo its bias
            // for the ground seal so it stays pinned to the floor as the camera turns.
            private void RibbonPoint(Vector3 p, Vector3 across, Color color, float power, bool first)
            {
                int n = vertices.Count;
                color.a = Clamp01(opacity * power);
                Color32 c = color;
                vertices.Add(p - across); vertices.Add(p); vertices.Add(p + across);
                uv.Add(new(.5f,0)); uv.Add(new(.5f,.5f)); uv.Add(new(.5f,1));
                colors.Add(c); colors.Add(c); colors.Add(c);
                if (first) return;
                for (int i=n; i<n+2; i++)
                {
                    indices.Add(i-3); indices.Add(i-2); indices.Add(i);
                    indices.Add(i); indices.Add(i-2); indices.Add(i+1);
                }
            }

            private static Vector3 Radial(float a) => new(Cos(a), 0, Sin(a));

            private void DrawSeal(float t, Quaternion inverse, bool lite)
            {
                Vector3 up = inverse * Vector3.up;
                Vector3 right = inverse * Vector3.right;
                Vector3 fwd = inverse * Vector3.forward;
                Vector3 floor = up * .045f + Vector3.forward * .24f;
                float omt = 1f - t;
                float omt2 = omt * omt;
                float r = .23f + .39f * (1f - omt2 * omt2);
                opacity = SmoothStep(0,1,t*6) * SmoothStep(1,0,(t-.52f)*2.1f);
                int sides = lite ? 24 : 40;
                for (int i=0; i<=sides; i++)
                {
                    float a = Tau*i/sides;
                    Vector3 ray = right * Cos(a) + fwd * Sin(a);
                    RibbonPoint(floor + ray*r,ray*.041f,tint,.83f,i==0);
                }
                // Two interlocking triangles with six light points drawn up towards the hand.
                for (int i=0; i<6; i++)
                {
                    float a = i*Tau/6 + t*1.25f;
                    Vector3 ray = right * Cos(a) + fwd * Sin(a);
                    float aEnd = a + Tau/3;
                    float aW = a + PI/3;
                    Vector3 start = floor + ray*(r*.86f);
                    Vector3 end = floor + (right * Cos(aEnd) + fwd * Sin(aEnd))*(r*.86f);
                    Vector3 width = (right * Cos(aW) + fwd * Sin(aW))*.017f;
                    RibbonPoint(start,width,light,.56f,true);
                    RibbonPoint(end,width,light,.56f,false);
                    float u = Clamp01((t-.08f)*1.55f);
                    Vector3 mote = floor + ray*r*(1-u) + up*(u*.7f);
                    int n = vertices.Count;
                    Star(default,.083f + .046f*u);
                    for (int k=n; k<vertices.Count; k++) vertices[k] += mote;
                }
            }

            private void DrawFlourish(Flourish art, float t, Quaternion inverse, bool lite)
            {
                if (art == Flourish.Seal) { DrawSeal(t,inverse,lite); return; }
                float u = Min(1,t * (art == Flourish.Grace ? 1.15f : 1.55f));
                if (u >= 1) return;
                float spread = u*(2-u);
                opacity = SmoothStep(1,0,u);
                Vector3 up = inverse * Vector3.up;
                Vector3 right = inverse * Vector3.right;
                Vector3 fwd = inverse * Vector3.forward;
                Vector3 foot = Vector3.forward*.21f - up*.24f;
                // A rippling footprint survives the initial burst of the jets.
                Color edge = tint*tint;
                if (art == Flourish.Tide || art == Flourish.Flame)
                {
                    int sides = lite ? 20 : 36;
                    for (int j=0; j<=sides; j++)
                    {
                        float a = Tau*j/sides;
                        Vector3 ray = right * Cos(a) + fwd * Sin(a);
                        float r = .24f + spread*.78f + .035f*Sin(a*6+u*9);
                        RibbonPoint(foot+ray*r,ray*(.11f-.07f*spread),edge,.72f,j==0);
                    }
                }
                int count = art switch
                {
                    Flourish.Flame => lite ? 5 : 9,
                    Flourish.Tide => lite ? 4 : 7,
                    Flourish.Ward => 3,
                    Flourish.Grace => 2,
                    _ => lite ? 2 : 3
                };
                int steps = lite ? 10 : 18;
                for (int i=0; i<count; i++)
                {
                    float a = Tau*i/count;
                    float variation = .83f + .17f*Cos(i*4.8f);
                    Vector3 p = default, normal = Vector3.right;
                    for (int j=0; j<=steps; j++)
                    {
                        float f = (float)j/steps;
                        float angle = a, radius, height, width;
                        switch (art)
                        {
                            case Flourish.Flame: // tongues fan out, curl and lift away
                                angle += .37f*Sin(f*5-u*6+i);
                                radius = (.29f + .55f*spread) * (1-.28f*f) * variation;
                                height = (f*1.34f*variation + u*.36f)*Sin(PI*(.12f+.85f*u));
                                width = .165f*(1-f*f);
                                break;
                            case Flourish.Tide: // ballistic splash, each jet peaking at a different height
                                float flight = (f*.52f + u*.83f)*.92f;
                                radius = .15f + flight*variation;
                                height = Max(0,3.2f*flight*(1-flight))*variation;
                                width = .082f;
                                break;
                            case Flourish.Gale: // sweeping blades of air
                                angle += 6*u + 3.6f*f;
                                radius = .4f + .49f*spread;
                                height = .08f + .52f*f + .34f*u + .17f*Sin(angle*2);
                                width = .085f;
                                break;
                            case Flourish.Grace: // double helix
                                angle += Tau*(f+u);
                                radius = .44f - .14f*f;
                                height = f*(.43f + .91f*spread) + .42f*u;
                                width = .045f;
                                break;
                            case Flourish.Ward: // interlocking meridians
                                angle += u*1.3f;
                                radius = Cos(f*Tau)*(.38f+.27f*spread);
                                height = .57f + .56f*Sin(f*Tau);
                                width = .043f;
                                break;
                            default: // curse tightens around the target
                                angle -= 4*u + 3.2f*f;
                                radius = .86f - .58f*spread;
                                height = (1-u)*(.97f-.75f*f);
                                width = .063f;
                                break;
                        }
                        Vector3 outward = right * Cos(angle) + fwd * Sin(angle);
                        Vector3 next = foot + outward*radius + up*height;
                        // Keep the strip facing the lens even at grazing angles. Keep the same
                        // winding through tight turns to avoid folding adjacent triangles.
                        if (j > 0)
                        {
                            Vector3 tangent = next - p;
                            Vector3 side = new(-tangent.y, tangent.x, 0);
                            if (side.sqrMagnitude > .000001f)
                            {
                                side.Normalize();
                                normal = Vector3.Dot(side,normal) < 0 ? -side : side;
                            }
                        }
                        p = next;
                        float taper = Sin(f*PI);
                        float profile = art == Flourish.Ward ? .65f : .12f+.88f*taper;
                        RibbonPoint(p,normal*(width*profile),Color.Lerp(edge,light,f*f*f*.73f),
                            .85f*(.32f+.68f*taper),j==0);
                    }
                    if (art == Flourish.Ward) continue;
                    int n = vertices.Count;
                    if (art == Flourish.Flame || art == Flourish.Tide)
                    {
                        Glow(default,.18f,edge,.55f);
                        Glow(default,.073f,light);
                    }
                    else Star(default,.13f);
                    for (int k=n; k<vertices.Count; k++) vertices[k] += p;
                }
            }
        }
    }
}
