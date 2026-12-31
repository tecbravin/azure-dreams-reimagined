using UnityEngine;
using AzureDreams.Core;
using AzureDreamsReimagined.Rendering;
using static UnityEngine.Mathf;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private Material _spellFireMaterial;

        // Pillar Ball shares the Rise family. Mix attacks, rain and alternate elements
        // retain their own visual language.
        private static bool FireSequence(SpellCue cue) =>
            !cue.Mix && !cue.FallingDrop && cue.Element == Element.Fire &&
            cue.Variant == 0 && cue.Family is 0 or 1 or 2 or 3;

        private bool EnsureFireMaterial()
        {
            if (_spellFireMaterial) return true;
            var shader = AssetMode.Load<Shader>("Shaders/SpellFire");
            if (!shader || !shader.isSupported) return false;
            _spellFireMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
            return true;
        }

        private void ScorchBridTarget(SpellCue cue)
        {
            var cell = new Vector2Int(RoundToInt(cue.To.x), RoundToInt(cue.To.z));
            if (cue.From == cue.To && !cue.ReflectFrom.HasValue) return;
            if (TryActorAt(cell, null, out var actor) && !IsSubmerged(actor))
                ActorSpriteDepth.Scorch(TowerActorView(actor));
        }

        private sealed partial class SpellShape
        {
            // Camera-facing patches with anchors in world space. All flames, smoke and
            // embers use a single mesh, including the successive vents along Pillar's path.
            private void FirePatch(Vector3 center, Vector2 halfWidth, Vector2 halfHeight,
                float kind, float clock, float seed, float alpha)
            {
                if (alpha <= .001f) return;
                int first = vertices.Count;
                Quad(default,halfWidth,halfHeight,new Color(kind,clock,Repeat(seed,1)),alpha);
                for (int i=first;i<first+4;i++) vertices[i]+=center;
            }

            private void Jet(Vector3 root, float width, float height, float lean, float clock, float seed, float alpha)
            {
                Vector2 rise = new(lean*.5f,height*.5f);
                FirePatch(root+(Vector3)rise,X*width,rise,.4f,clock,seed,alpha);
            }

            public void DrawFire(int family, Vector3 inbound, Quaternion inverse, float travel,
                float phase, float charge, bool landed, bool sparks, float nozzleLift = .19f)
            {
                vertices.Clear(); uv.Clear(); colors.Clear(); indices.Clear();
                opacity = landed ? 1-SmoothStep(0,1,(phase-.52f)/.48f) : 1;
                float clock = .12f*charge + .54f*travel + .33f*phase;
                Vector2 axis = inverse*inbound;
                axis = axis.sqrMagnitude > .001f ? axis.normalized : X;
                Vector3 floor = inverse*(Vector3.down*.28f) + Vector3.forward*.11f;
                if (family == 0)
                    BreathStream(inverse * inbound, travel, phase, charge, landed, sparks, nozzleLift);
                else if (landed)
                {
                    float spread = phase*(2-phase);
                    if (family == 2)
                    {
                        // Brid splashes into the target, then gives way to a dark, smoking silhouette.
                        float flash = 1-SmoothStep(0,1,phase*2.7f);
                        FirePatch(default,X*.47f,Y*.44f,0,clock,.3f,flash);
                        for (int i=-1;i<=1;i++)
                        {
                            var smoke = new Vector3(.13f*i+.07f*Sin(phase*7+i),.14f+phase*.68f+i*.12f,0);
                            float r = .12f+.24f*phase;
                            FirePatch(smoke,X*r,Y*r,.75f,clock,.28f*i,.61f*spread);
                            Jet(floor+Vector3.right*i*.17f,.22f,(.82f-.22f*Abs(i))*(1-phase),.12f*i,clock,.38f*i,1-phase);
                        }
                    }
                    else if (family == 3)
                    {
                        float blast = (.43f+.57f*SmoothStep(0,1,phase*4))*(1-.65f*phase*phase);
                        for (int i=-2;i<=2;i++)
                            Jet(floor+Vector3.right*i*.12f,.44f,(2.78f-.66f*Abs(i))*blast,
                                i*.24f*spread,clock,.26f*i,1);
                        FirePatch(floor+Vector3.up*.19f,X*.74f,Y*.32f,0,clock,.56f,.9f);
                    }
                    else
                    {
                        // Sled breaks radially into a ring of rolling fire.
                        int balls = MobileProfile.Active ? 6 : 9;
                        float ballStep = Tau / balls;
                        float r = .24f+.31f*Sin(phase*PI+.22f);
                        for (int j=0;j<balls;j++)
                        {
                            Vector2 ray = Polar(ballStep*j);
                            var p = ray*(.14f+spread*(.57f+.12f*Sin(j*3))) + Y*phase*.31f;
                            FirePatch(p,X*r,Y*r,0,clock,j*.17f,1-.6f*phase);
                        }
                        FirePatch(default,X*.77f,Y*.68f,0,clock,0,1-spread);
                    }
                    if (sparks)
                    {
                        int sparkCount = MobileProfile.Active ? 10 : 18;
                        for(int j=0;j<sparkCount;j++)
                        {
                            Vector2 ray=Polar(j*2.4f);
                            float r=(family==2?.58f:1.15f)*(.55f+.45f*Sin(j*1.7f));
                            var p=ray*r*spread+Y*(phase*(family==3?1.7f:.55f)-.32f*phase*phase);
                            FirePatch(p,ray*.061f,new Vector2(-ray.y,ray.x)*.016f,1,0,0,1-phase);
                        }
                    }
                }
                else if (family == 2)
                {
                    Vector2 side = new(-axis.y,axis.x);
                    float r=.065f+.258f*charge;
                    for(int i=-1;i<=1;i++)
                    {
                        float length = Min(travel*6,1)*(.88f-.27f*Abs(i));
                        var tail = -axis*length + side*(.12f*i+.045f*Sin(clock*33+i));
                        FirePatch(tail*.46f,side*r*.88f,tail*.56f,.4f,clock,i*.31f,.92f);
                    }
                    FirePatch(default,X*r,Y*r,0,clock,.57f,1);
                }
                else if (family == 3)
                {
                    float distance = inbound.magnitude*travel;
                    Vector3 stepDir = inverse * inbound.normalized;
                    for (int j=3;j>=0;j--)
                    {
                        float lag=j*.34f;
                        if (distance<lag) continue;
                        var root=floor-stepDir*lag;
                        float h=(.15f+.44f*charge+.82f*travel)*(1-j*.2f);
                        Jet(root,.42f,h,.08f*Sin(clock*17+j),clock,.29f*j,1-j*.22f);
                    }
                }
                else
                {
                    Vector3 forward = Vector3.ProjectOnPlane(inbound,Vector3.up).normalized;
                    Vector3 cross = Vector3.Cross(Vector3.up,forward);
                    float crest = .12f+.68f*charge+.26f*travel;
                    for (int j=-5;j<=5;j++)
                    {
                        float f=j*.2f;
                        var p=floor+inverse*(cross*f*crest-forward*(f*f*.36f*charge));
                        float h=(1.13f-.53f*f*f+.19f*Sin(j*4+clock*31))*crest;
                        Jet(p,.26f*crest,h,-axis.x*h*.45f,clock,j*.13f,1);
                        FirePatch(p+Vector3.up*.11f*crest,X*.25f*crest,Y*.17f*crest,0,clock,j*.17f,.83f);
                    }
                }
                Upload();
            }
        }
    }
}
