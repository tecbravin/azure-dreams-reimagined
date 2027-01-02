using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>Broad, folded leaves and slender stems for the tower's upright foliage.</summary>
    internal static class TowerNaturalFoliageMesh
    {
        internal static bool Supports(string set) => set is "tiles_t2" or "tiles_v00" or "tiles_v01" or
            "tiles_v02" or "tiles_v03" or "tiles_v04" or "tiles_v05" or
            "tiles_v06" or "tiles_v07" or "tiles_v08" or "tiles_v09" or "tiles_v10" or "tiles_v11" or
            "tiles_v12" or "tiles_v13" or "tiles_v14" or "tiles_v15" or "tiles_v16" or "tiles_v17" or
            "tiles_v18" or "tiles_v19" or "tiles_v20" or "tiles_v21" or
            "tiles_v22" or "tiles_v23" or "tiles_deep_forest" or "tiles_volcanic" or "tiles_crystal";

        internal enum Surface { Foliage, Wood, Rock, Crystal, Metal }
        internal static Surface Finish(string set) => set switch
        {
            "tiles_v03" or "tiles_v04" or "tiles_v05" or "tiles_v23" => Surface.Wood,
            "tiles_v02" or "tiles_v07" or "tiles_v10" or "tiles_v19" or "tiles_volcanic" => Surface.Rock,
            "tiles_v08" or "tiles_v09" or "tiles_v20" or "tiles_crystal" => Surface.Crystal,
            "tiles_v12" or "tiles_v13" or "tiles_v16" or "tiles_v17" or "tiles_v18" => Surface.Metal,
            _ => Surface.Foliage
        };

        // One material and one batch. Each cuttable cell in a given set has a fixed index count.
        private sealed class Props
        {
            internal readonly List<Vector3> V = new();
            internal readonly List<Color> C = new();
            internal readonly List<Vector2> UV = new();
            internal readonly List<int> T = new();
            private static readonly Color Brass = new(.83f,.54f,.21f);
            private static readonly Color Iron = new(.26f,.22f,.21f);
            private static readonly Color Oak = new(.62f,.34f,.16f);

            // UV.x encodes the finish in two-unit bands (wood, end grain, bronze, mineral, embers).
            private void Panel(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tint, int finish,
                float u = 0, float u1 = 1, float v = 0, float v1 = 1)
            {
                int i = V.Count;
                V.Add(a); V.Add(b); V.Add(c); V.Add(d);
                for (int j=0;j<4;j++) C.Add(tint);
                UV.Add(new(2*finish+u,v)); UV.Add(new(2*finish+u,v1));
                UV.Add(new(2*finish+u1,v1)); UV.Add(new(2*finish+u1,v));
                Quad(T,i,i+1,i+2,i+3);
            }

            private static Vector3 Radial(float turn) =>
                new(Mathf.Cos(turn*2*Mathf.PI),0,Mathf.Sin(turn*2*Mathf.PI));

            private void Band(Vector3 p,int sides,float y,float r,float top,float radius,Color color,int finish=3)
            {
                for(int i=0;i<sides;i++)
                {
                    float u=(float)i/sides, u1=(float)(i+1)/sides;
                    Vector3 a=Radial(u), b=Radial(u1);
                    Vector3 low=p+Vector3.up*y, high=p+Vector3.up*top;
                    Panel(low+a*r,high+a*radius,high+b*radius,low+b*r,
                        color*(.94f+.06f*Mathf.Cos(i*7.3f)),finish,u,u1,y/1.5f,top/1.5f);
                }
            }

            // The contact patch belongs to this cell's removable indices, not the permanent floor.
            internal void Contact(Vector3 p)
            {
                int start=V.Count;
                for(int i=0;i<4;i++)
                {
                    float x=i<2?-.49f:.49f, z=i==0 || i==3?-.49f:.49f;
                    V.Add(p+new Vector3(x,.007f,z));
                    C.Add(Color.white);
                    UV.Add(new Vector2(x-5.5f,z+.5f));
                }
                Quad(T,start,start+1,start+2,start+3);
            }

            internal void Bowl(Vector3 p)
            {
                Band(p,16,0,.38f,.09f,.43f,Brass);
                Band(p,16,.09f,.43f,.18f,.24f,Iron);
                Band(p,16,.18f,.24f,.65f,.18f,Iron);
                Band(p,16,.21f,.25f,.27f,.25f,Brass);
                Band(p,16,.6f,.21f,.68f,.29f,Brass);
                Band(p,16,.68f,.29f,1.11f,.49f,Iron);
                Band(p,16,.94f,.425f,1,.455f,Brass);
                Band(p,16,1.1f,.49f,1.18f,.51f,Brass);
                Band(p,16,1.18f,.51f,1.21f,.43f,new Color(1,.74f,.32f));
                Band(p,16,1.21f,.43f,1.13f,.001f,new Color(1,.36f,.055f),5);
                for(int i=0;i<8;i++)
                {
                    Vector3 fin=p+Radial(i/8f)*.455f;
                    Band(fin,5,1.12f,.057f,1.34f,.002f,Brass);
                }
            }

            private void Beam(Vector3 p,float yaw,float width,float depth,float y,float height,Color color,int finish)
            {
                Vector3 a=Radial(yaw)*width,b=Radial(yaw+.25f)*depth;
                Vector3 o=p+Vector3.up*y,h=Vector3.up*height;
                for(int i=0;i<4;i++)
                {
                    Panel(o+a-b,o+a-b+h,o+a+b+h,o+a+b,color,finish);
                    (a,b)=(b,-a);
                }
                Panel(o+a-b+h,o-a-b+h,o-a+b+h,o+a+b+h,color*1.18f,finish);
            }

            // A folded, tapered point with a raised spine, used for the star and gear motifs.
            private void Point(Vector3 center,float turn,float radius,float width,Color tint,int finish)
            {
                Vector3 axis=Radial(turn), side=Radial(turn+.25f)*width;
                Vector3 a=center+axis*.07f, b=center+axis*radius, ridge=Vector3.up*.115f;
                Panel(a,a-side,b,a+ridge,tint,finish);
                Panel(a,a+ridge,b,a+side,tint*1.2f,finish);
            }

            private void Bloom(Vector3 p,string set)
            {
                Color leaf=new(.34f,.54f,.16f);
                Color petal=set switch {
                    "tiles_v11"=>new(.87f,1,.95f), "tiles_v14"=>new(1,.2f,.57f),
                    "tiles_v15"=>new(.78f,.89f,.52f), _=>leaf };
                int petals=set=="tiles_v11"?10:set=="tiles_v14"?8:4;
                AddStem(V,C,UV,T,p,p+Vector3.up*1.26f);
                for(int i=0;i<12;i++)
                    AddLeaf(V,C,UV,T,p+Vector3.up*(.19f+i*.071f),Radial(i*.38f),.44f,.145f,leaf*(.61f+.03f*i));
                for(int i=0;i<petals;i++)
                    AddLeaf(V,C,UV,T,p+Vector3.up*1.25f,Radial((float)i/petals),.46f,petals==4?.22f:.14f,petal);
                Color heart=set=="tiles_v06"?new(.36f,.17f,.06f):new(1,.7f,.12f);
                Band(p,10,1.25f,.17f,1.39f,.125f,heart);
                Band(p,10,1.39f,.125f,1.435f,.002f,heart);
            }

            // Embedded fragments share the parent sector, including its removal when the cell is cleared.
            private void Footing(Vector3 p, Color tint, bool crystal)
            {
                int phase = Mathf.RoundToInt(p.x * 17 + p.z * 31) & 15;
                for (int i = 0; i < 3; i++)
                {
                    var center = p + Radial(phase / 16f + i * .37f) * (crystal ? .376f : .428f);
                    float h = (crystal ? .21f : .065f) * (1f - .22f * i);
                    Band(center, 5, .002f, .072f - .009f * i, h, crystal ? .002f : .028f,
                        tint * (.8f + i * .12f), crystal ? 4 : 6);
                    if (!crystal) Band(center, 5, h, .028f, h+.012f, .001f, tint, 6);
                }
            }

            internal bool Add(Vector3 p,string set)
            {
                switch(set)
                {
                    case "tiles_v06": case "tiles_v11": case "tiles_v14": case "tiles_v15":
                        Bloom(p,set);
                        return true;
                    case "tiles_v07": case "tiles_v19":
                        bool brick=set=="tiles_v19";
                        for(int row=0;row<5;row++)
                        for(int j=0;j<2;j++)
                        {
                            float turn=row*.25f;
                            Vector3 at=p+Radial(turn)*(j==0?-.204f:.204f);
                            Color clay=brick?new(.97f,.48f,.28f):new(.63f,.67f,.71f);
                            Beam(at,turn,.196f,.398f,row*.29f,.274f,clay*(.76f+.21f*((row+j)%2)),6);
                            Beam(at,turn,.204f,.404f,row*.29f,.024f,clay*.46f,6);
                        }
                        return true;
                    case "tiles_v08": case "tiles_v09":
                        bool dark=set=="tiles_v09";
                        Color gem=dark?new(.18f,.075f,.34f):new(.28f,.78f,.89f);
                        Footing(p, gem, true);
                        Band(p,8,0,.34f,1.24f,.18f,gem,4);
                        Band(p,8,1.24f,.18f,1.54f,.001f,gem*1.5f,4);
                        for(int row=0;row<4;row++)
                        for(int j=0;j<(dark?4:8);j++)
                            Point(p+Vector3.up*(.28f+.31f*row),dark?j*.25f:j*.125f+.0625f*row,
                                .48f,.175f,gem,4);
                        return true;
                    case "tiles_v10":
                        Color moss=new(.51f,.52f,.24f);
                        Footing(p, moss, false);
                        Band(p,8,0,.47f,.15f,.38f,moss,6);
                        Band(p,8,.15f,.38f,1.23f,.33f,moss,6);
                        Band(p,8,1.23f,.33f,1.41f,.46f,moss,6);
                        Band(p,8,1.41f,.46f,1.44f,.26f,moss*1.3f,6);
                        Band(p,8,1.44f,.26f,.98f,.22f,moss*.55f,6);
                        Band(p,8,.98f,.22f,.97f,.001f,moss*.23f,6);
                        return true;
                    case "tiles_v17":
                        Beam(p,0,.235f,.235f,0,1.36f,new Color(.16f,.31f,.28f),6);
                        for(int i=0;i<4;i++)
                        {
                            float turn=i*.25f;
                            var pillar=p+Radial(turn)*.335f;
                            Beam(pillar,turn,.105f,.095f,0,1.35f,Brass,3);
                            for(int row=0;row<3;row++)
                                Beam(pillar,turn,.128f,.13f,.1f+row*.55f,.14f,new Color(1,.78f,.15f),3);
                        }
                        Band(p,8,1.36f,.25f,1.47f,.003f,new Color(.16f,.63f,.41f),4);
                        return true;
                    case "tiles_v12": case "tiles_v13": case "tiles_v16": case "tiles_v18":
                        Color metal=set switch {
                            "tiles_v12"=>new(.27f,.43f,.77f), "tiles_v16"=>new(.82f,.82f,.8f),
                            "tiles_v18"=>new(1,.78f,.19f), _=>Brass };
                        int spokes=set switch {"tiles_v12"=>12, "tiles_v18"=>6, "tiles_v16"=>8, _=>4};
                        Band(p,12,0,.38f,.18f,.23f,metal);
                        Band(p,12,.18f,.23f,1.34f,.17f,Iron);
                        for(int row=0;row<3;row++)
                        {
                            float y=.23f+row*.49f;
                            for(int j=0;j<spokes;j++)
                            {
                                float turn=(float)j/spokes+row*.125f;
                                if(set=="tiles_v16") Point(p+Vector3.up*y,turn,j%2==0?.49f:.36f,.13f,metal,3);
                                else Beam(p+Radial(turn)*.29f,turn,.16f,.056f,y,.125f,metal,3);
                            }
                            if(set=="tiles_v16") continue;
                            float r=set=="tiles_v13" && row==1?.49f:.45f;
                            Band(p,16,y,r,y+.13f,r,metal);
                            Band(p,16,y+.13f,r,y+.14f,r-.065f,metal*1.16f);
                            Band(p,16,y+.14f,r-.065f,y,r-.065f,metal*.72f);
                        }
                        Band(p,12,1.34f,.17f,1.44f,.12f,metal);
                        Band(p,12,1.44f,.12f,1.46f,.001f,metal);
                        return true;
                    case "tiles_v03": case "tiles_v04": case "tiles_v23":
                        bool square=set=="tiles_v03";
                        for(int i=0;i<4;i++){
                            var center=p+Radial(i*.25f+.125f)*(square?.445f:.392f);
                            Beam(center,0,.085f,.085f,0,1.48f,Oak,1);
                            Beam(center,0,.096f,.096f,1.39f,.105f,Iron,3);
                        }
                        for(int i=0;i<3;i++){
                            float y=.06f+i*.62f;
                            if(square)
                                for(int j=0;j<4;j++)
                                    Beam(p+Radial(j*.25f)*.33f,j*.25f,.065f,.30f,y,.15f,Oak,1);
                            else for(int j=0;j<2;j++)
                                Beam(p,.125f+j*.25f,.073f,.41f,y+j*.008f,.15f,Oak,1);
                            if(square) continue;
                            Band(p,8,y+.14f,.093f,y+.185f,.08f,Brass);
                            Band(p,8,y+.185f,.08f,y+.19f,.001f,Brass);
                        }
                        return true;
                    case "tiles_v05":
                        Band(p,14,0,.47f,.15f,.4f,Oak,1);
                        Band(p,14,.15f,.4f,1.43f,.38f,Oak,1);
                        Band(p,14,1.43f,.38f,1.48f,.35f,Oak,1);
                        Band(p,14,1.48f,.35f,1.49f,.001f,new Color(.94f,.68f,.39f),2);
                        Band(p,14,.18f,.41f,.26f,.41f,Iron);
                        Band(p,14,1.21f,.4f,1.29f,.4f,Iron);
                        return true;
                    case "tiles_crystal": case "tiles_v20": case "tiles_v02": case "tiles_volcanic":
                        bool ice=set is "tiles_crystal" or "tiles_v20";
                        Color rock=set switch {
                            "tiles_crystal"=>new Color(.65f,.55f,1), "tiles_v20"=>new Color(.32f,.69f,.97f),
                            "tiles_v02"=>new Color(.74f,.61f,.42f), _=>new Color(.4f,.24f,.19f)};
                        for(int i=0;i<5;i++){
                            Vector3 o=p+Radial(.08f+i*.25f)*(i==0?0:.32f);
                            float h=i==0?1.48f:.5f+((i*3)%5)*.14f,r=i==0?.28f:.16f;
                            if (!ice)
                            {
                                int stone = set=="tiles_v02" ? 6 : 7;
                                bool volcanic = set == "tiles_volcanic";
                                if (volcanic && i == 0)
                                {
                                    // Glowing magma fissure ring at the base of volcanic stalagmites (finish 5 = pulsing embers).
                                    Band(o,7,0,r*1.04f,h*.14f,r*1.12f,new Color(1f,.42f,.08f),5);
                                    Band(o,7,h*.14f,r*1.12f,h*.41f,r*1.17f,rock,stone);
                                }
                                else
                                {
                                    Band(o,7,0,r,h*.41f,r*1.17f,rock,stone);
                                }
                                Band(o,7,h*.41f,r*1.17f,h*.83f,r*.93f,rock,stone);
                                Band(o,7,h*.83f,r*.93f,h,r*.56f,rock*1.1f,stone);
                                Band(o,7,h,r*.56f,h+.013f,.001f,volcanic && i==0 ? new Color(1f,.52f,.14f) : rock*1.2f, volcanic && i==0 ? 5 : stone);
                                continue;
                            }
                            Band(o,6,0,r,h*.75f,r*1.05f,rock,4);
                            Band(o,6,h*.75f,r*1.05f,h,.002f,rock*1.28f,4);
                        }
                        return true;
                    default: return false;
                }
            }
        }

        internal static Mesh Build(IReadOnlyList<Vector3> origins, string set, IReadOnlyList<Vector3> bowls, out int stride)
        {
            var props = new Props();
            var vertices = props.V;
            var colors = props.C;
            var uv = props.UV;
            var triangles = props.T;
            Color canopy = set switch {
                "tiles_deep_forest" => new Color(.27f,.61f,.35f),
                "tiles_v22" => new Color(.54f,.73f,.18f),
                "tiles_v21" => new Color(.29f,.67f,.21f),
                "tiles_v01" => new Color(.49f,.64f,.3f),
                _ => new Color(.42f,.59f,.18f)
            };
            foreach (var origin in origins)
            {
                props.Contact(origin);
                int first=vertices.Count;
                if (props.Add(origin,set))
                {
                    int seed=Mathf.RoundToInt(origin.x)*173+Mathf.RoundToInt(origin.z)*997;
                    var rotation=Quaternion.Euler(0, (seed%9)-4, 0);
                    float height=.96f+.01f*(seed%9);
                    float tint=.94f+.015f*(seed%8);
                    for(int i=first;i<vertices.Count;i++)
                    {
                        Vector3 local=rotation*(vertices[i]-origin);
                        local.y*=height;
                        vertices[i]=origin+local;
                        Color c=colors[i];
                        colors[i]=new Color(c.r*tint,c.g*tint,c.b*tint,c.a);
                    }
                    continue;
                }
                var random = new System.Random(Mathf.RoundToInt(origin.x) * 173 + Mathf.RoundToInt(origin.z) * 997);
                for (int stem = 0; stem < 6; stem++)
                {
                    float angle = stem * Mathf.PI / 3f + (float)random.NextDouble() * .25f;
                    Vector3 radial = new(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    float height = stem % 2 == 0 ? 1.26f : .96f;
                    height += (float)random.NextDouble() * .12f;
                    Vector3 start = origin + radial * .07f;
                    Vector3 end = origin + radial * .14f + Vector3.up * height;
                    AddStem(vertices, colors, uv, triangles, start, end);
                    for (int leaf = 0; leaf < 5; leaf++)
                    {
                        float t = .14f + leaf * .20f;
                        Vector3 leafBase = Vector3.Lerp(start, end, t);
                        float yaw = angle + (leaf % 2 == 0 ? -.85f : .85f) + (float)random.NextDouble() * .30f;
                        Vector3 direction = new(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                        float length = .34f + (float)random.NextDouble() * .10f - leaf * .008f;
                        float width = length * (.34f + (float)random.NextDouble() * .08f);
                        Color green = Color.Lerp(new Color(.105f,.21f,.055f), canopy,
                            .18f + leaf * .12f + (float)random.NextDouble() * .23f);
                        AddLeaf(vertices, colors, uv, triangles, leafBase, direction, length, width, green);
                    }
                    // Deep Forest: small luminous emerald-gold blossom buds on the 3 tall stems (constant topology per plant).
                    if (set == "tiles_deep_forest" && stem % 2 == 0)
                    {
                        Color bud = (stem == 0 && (random.Next(3) == 0))
                            ? new Color(0.95f, 0.96f, 0.56f, 1f)
                            : new Color(0.56f, 0.95f, 0.48f, 1f);
                        AddLeaf(vertices, colors, uv, triangles, end - Vector3.up * 0.04f, radial, 0.22f, 0.11f, bud);
                    }
                }
            }
            stride = origins.Count == 0 ? 0 : triangles.Count / origins.Count;
            foreach (var bowl in bowls) props.Bowl(bowl);
            var mesh = new Mesh { name = "Redesigned tower broadleaf foliage",
                indexFormat = vertices.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddStem(List<Vector3> vertices, List<Color> colors, List<Vector2> uv,
            List<int> triangles, Vector3 start, Vector3 end)
        {
            Vector3 axis = (end - start).normalized;
            Vector3 side = Vector3.Cross(axis, Vector3.forward).normalized;
            Vector3 across = Vector3.Cross(axis, side).normalized;
            int offset = vertices.Count;
            for (int ring = 0; ring < 2; ring++)
            for (int corner = 0; corner < 4; corner++)
            {
                float angle = corner * Mathf.PI * .5f;
                Vector3 radial = side * Mathf.Cos(angle) + across * Mathf.Sin(angle);
                vertices.Add((ring == 0 ? start : end) + radial * (ring == 0 ? .015f : .007f));
                colors.Add(new Color(.22f,.27f,.095f,0f)); uv.Add(Vector2.zero);
            }
            for (int corner = 0; corner < 4; corner++)
                Quad(triangles, offset+corner, offset+(corner+1)%4, offset+4+(corner+1)%4, offset+4+corner);
        }

        private static void AddLeaf(List<Vector3> vertices, List<Color> colors, List<Vector2> uv,
            List<int> triangles, Vector3 start, Vector3 direction, float length, float width, Color green)
        {
            Vector3 side = Vector3.Cross(Vector3.up, direction);
            int offset = vertices.Count;
            for (int row = 0; row <= 5; row++)
            {
                float t = row / 5f;
                float profile = Mathf.Pow(Mathf.Max(.015f, Mathf.Sin(t * Mathf.PI)), .8f);
                Vector3 center = start + direction * (length * t) + Vector3.up * length * (1.13f*t-1.31f*t*t) + side * (.035f*t*t);
                for (int column = 0; column < 3; column++)
                {
                    float across = column - 1f;
                    Vector3 fold = Vector3.up * (column == 1 ? .045f * profile : 0f);
                    vertices.Add(center + side * (width * profile * across) + fold);
                    Color color = green * (column == 1 ? 1.16f : .92f) * (.62f+.48f*t); color.a = 1f;
                    colors.Add(color); uv.Add(new Vector2(column * .5f, t));
                }
            }
            for (int row = 0; row < 5; row++)
            for (int column = 0; column < 2; column++)
            {
                int a = offset + row * 3 + column;
                Quad(triangles, a, a+1, a+4, a+3);
            }
        }

        private static void Quad(List<int> triangles, int a, int b, int c, int d)
        {
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
            triangles.Add(a); triangles.Add(c); triangles.Add(d);
        }
    }
}
