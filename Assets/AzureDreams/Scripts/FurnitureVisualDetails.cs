using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    // Coordinates measured from the captured rooms (Validation/Art67). Only the display copy is changed.
    internal static class FurnitureVisualDetails
    {
        // Captured quad pairs in Art67: first edge vertical, second horizontal.
        // Keep the atlas and the boundary vertices fixed on the display mesh.
        internal static void PanelRelief(string room, int[][] surfaces, List<Vector3> points,
            List<Vector3> normals, List<Vector2> uv, bool outward, bool aligned)
        {
            switch (room)
            {
                case "Interior_03_koh_house_3": Sculpt(32, 3); break;
                case "Interior_12_temple_2":
                    for (int s = 20; s <= 22; s++) TempleFrame(s);
                    break;
                case "Interior_01_koh_house_1": Sculpt(16, 1); break;
                case "Interior_15_blacksmith": Sculpt(14, 1); break;
                case "Interior_24_dr_hal_house": Sculpt(24, 1); Sculpt(25, 1); break;
                case "Interior_2b_casino_1": Sculpt(21, 9); break;
            }

            // The temple mosaic surrounds an irregular cutout. Keep the captured
            // triangles and interpolate UVs inside each, including the narrow wedges.
            void TempleFrame(int slot)
            {
                if (slot >= surfaces.Length || surfaces[slot] == null || surfaces[slot].Length == 0) return;
                var source = surfaces[slot];
                const int steps = 8;
                var result = new int[source.Length * steps * steps];
                int t = 0;
                for (int k = 0; k < source.Length; k += 3)
                {
                    int a = source[k], b = source[k+1], c = source[k+2];
                    // Capture pads triangular faces with a collapsed second triangle.
                    if (Vector3.Cross(points[b]-points[a],points[c]-points[a]).sqrMagnitude < 1e-9f) continue;
                    for (int row = 0; row <= steps; row++)
                    {
                        int width = steps-row+1;
                        for (int col = 0; col < width; col++)
                        {
                            float u = (float)col/steps, v = (float)row/steps;
                            Vector3 p = points[a]+(points[b]-points[a])*u+(points[c]-points[a])*v;
                            float edge = Mathf.Min(2-Mathf.Abs(p.x-23), 1.5f-Mathf.Abs(p.y-2.5f));
                            float bead = Mathf.Clamp01(1-Mathf.Abs(edge-.125f)*8);
                            float inner = Mathf.Clamp01(1-Mathf.Abs(edge-.375f)*8);
                            p.z += .105f*bead + .052f*inner;
                            int i = points.Count;
                            points.Add(p);
                            normals.Add(Vector3.zero);
                            uv.Add(uv[a]+(uv[b]-uv[a])*u+(uv[c]-uv[a])*v);
                            if (col+1 >= width) continue;
                            Add(i,i+1,i+width);
                            if (col+2 < width) Add(i+1,i+width+1,i+width);
                        }
                    }
                }
                if (t == 0) return;
                if (t < result.Length) System.Array.Resize(ref result, t);
                for (int i=0; i<t; i+=3)
                {
                    int a=result[i], b=result[i+1], c=result[i+2];
                    var n=Vector3.Cross(points[b]-points[a],points[c]-points[a]);
                    normals[a]+=n; normals[b]+=n; normals[c]+=n;
                }
                for (int i=result[0]; i<points.Count; i++)
                    normals[i]=normals[i].normalized*(aligned ? 1 : -1);
                surfaces[slot]=result;
                void Add(int a,int b,int c)
                {
                    result[t++]=a; result[t++]=b; result[t++]=c;
                }
            }

            void Sculpt(int slot, int count)
            {
                if (slot >= surfaces.Length || surfaces[slot]?.Length != count * 6) return;
                var src = surfaces[slot];
                int side = count == 9 ? 12 : 24;
                var result = new int[count * side * side * 6];
                int t = 0;
                for (int q = 0; q < src.Length; q += 6)
                {
                    int a = src[q], b = src[q+1], c = src[q+2];
                    var vertical = points[b] - points[a];
                    var horizontal = points[c] - points[a];
                    var front = Vector3.Cross(vertical, horizontal).normalized * (outward ? 1 : -1);
                    int start = points.Count;
                    for (int y = 0; y <= side; y++)
                    for (int x = 0; x <= side; x++)
                    {
                        float u = (float)x / side, v = (float)y / side;
                        float depth = Relief(slot, u, v);
                        points.Add(points[a] + vertical*v + horizontal*u + front*depth);
                        uv.Add(uv[a] + (uv[b]-uv[a])*v + (uv[c]-uv[a])*u);
                        normals.Add(Vector3.zero);
                        if (x == 0 || y == 0) continue;
                        int i = points.Count - 1;
                        Triangle(i-side-2, i-1, i-side-1);
                        Triangle(i-side-1, i-1, i);
                    }
                    for (int i = start; i < points.Count; i++)
                        normals[i] = normals[i].normalized * (aligned ? 1 : -1);
                }
                surfaces[slot] = result;

                void Triangle(int i, int j, int k)
                {
                    result[t++] = i;
                    result[t++] = j;
                    result[t++] = k;
                    var n = Vector3.Cross(points[j]-points[i], points[k]-points[i]);
                    normals[i] += n;
                    normals[j] += n;
                    normals[k] += n;
                }
            }
        }

        private static float Relief(int slot, float u, float v)
        {
            float x = Mathf.Abs(u-.5f), y = Mathf.Abs(v-.5f);
            float edge = .5f - Mathf.Max(x,y);
            if (edge <= 0) return 0;
            float radius = Mathf.Sqrt(x*x+y*y);
            float rim = Mathf.Clamp01(1-Mathf.Abs(edge-.08333f)*18);
            float bevel = Mathf.Clamp01(edge*16);
            switch (slot)
            {
                case 32: // Stacked panels with rounded horizontal bands and brass side trim.
                    float band = Mathf.Max(0, 1 - Mathf.Pow((y-.25f)*6, 2));
                    return bevel*(.026f + .041f*rim + .048f*band);
                case 16: // Koh: round rim, four spokes and central boss
                    float ring = Mathf.Clamp01(1-Mathf.Abs(radius-.434f)*19);
                    float spokes = Mathf.Clamp01(1-Mathf.Abs(x-y)*17);
                    return bevel*(.064f*ring + (radius < .43f ? .028f*spokes : 0)
                        + .085f*Mathf.Clamp01(1-radius*7));
                case 14: return bevel*(.049f+.046f*rim);
                case 21: // Three drums, each broken into three sloping panels.
                    float drum = Mathf.Clamp01(1-6*y*y)*Mathf.Clamp01((.45f-x)*12);
                    return bevel*(.034f+.061f*rim+.066f*drum);
                case 24:
                    return bevel*(.03f+.045f*rim+.053f*Mathf.Clamp01((.34f-radius)*12));
                default:
                    float bob = Mathf.Sqrt(x*x+(v-.72f)*(v-.72f));
                    return bevel*(.023f+.04f*rim+.032f*Mathf.Clamp01(1-x*21)
                        +.07f*Mathf.Clamp01(1-bob*5));
            }
        }

        internal static bool HasChairs(string room, int[][] surfaces) =>
            room == "Interior_0e_restaurant" && surfaces.Length > 36 && surfaces[33]?.Length == 108 &&
            surfaces[34]?.Length == 36 && surfaces[35]?.Length == 72 && surfaces[36]?.Length == 216;

        internal static void Apply(string room, int[][] surfaces, List<Vector3> points, List<Vector3> normals,
            List<Vector2> uv, bool outward, bool aligned)
        {
            bool home2 = room == "Interior_02_koh_house_2";
            bool home3 = room == "Interior_03_koh_house_3";
            if (!home2 && !home3 && room != "Interior_0e_restaurant" && room != "Interior_0b_theater" && room != "Interior_0d_pool_quest_done") return;
            var indices = new List<int>();
            Vector2 lo = default, hi = default;
            void Sample(int[] src, int t)
            {
                lo = hi = uv[src[t]];
                for (int j = 1; j < 3; j++)
                {
                    lo = Vector2.Min(lo, uv[src[t+j]]);
                    hi = Vector2.Max(hi, uv[src[t+j]]);
                }
            }
            void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                var n = Vector3.Cross(b-a, c-a).normalized;
                int i = points.Count;
                points.Add(a); points.Add(b); points.Add(c); points.Add(d);
                for (int k = 0; k < 4; k++) normals.Add(outward == aligned ? n : -n);
                uv.Add(lo); uv.Add(new Vector2(hi.x,lo.y)); uv.Add(hi); uv.Add(new Vector2(lo.x,hi.y));
                indices.Add(i); indices.Add(i+(outward?1:3)); indices.Add(i+2);
                indices.Add(i); indices.Add(i+2); indices.Add(i+(outward?3:1));
            }
            void Board(float x, float y, float z, float w, float h, float depth)
            {
                var a = new Vector3(x,y,z);
                var b = a + Vector3.right*w;
                var c = b + Vector3.forward*depth;
                var d = a + Vector3.forward*depth;
                var u = Vector3.up*h;
                Face(a,b,c,d); Face(a+u,d+u,c+u,b+u);
                Face(a,a+u,b+u,b); Face(b,b+u,c+u,c);
                Face(c,c+u,d+u,d); Face(d,d+u,a+u,a);
            }

            if (home2 || home3)
            {
                // Fit turned rails only to seats still present after furniture changes.
                foreach (int surface in home2 ? new[]{26} : new[]{38,45})
                {
                    if (surface >= surfaces.Length || surfaces[surface] == null) continue;
                    var seats = surfaces[surface];
                    indices.Clear();
                    indices.AddRange(seats);
                    var used = new HashSet<int>();
                    for (int j=0;j<seats.Length;j+=3)
                    {
                        Vector3 center = (points[seats[j]]+points[seats[j+1]]+points[seats[j+2]])/3f;
                        int x = Mathf.FloorToInt(center.x), z = Mathf.FloorToInt(center.z);
                        if (Mathf.Abs(center.y-.5f)>.01f || !used.Add(x)) continue;
                        Sample(seats,j);
                        Board(x-.025f,.405f,z+.96f,1.05f,.09f,.075f);
                        Board(x-.025f,1.19f,z-.025f,1.05f,.09f,.30f);
                        for (int side=0;side<2;side++)
                        {
                            float post = x-.025f+side*.94f;
                            Board(post,.02f,z-.03f,.11f,1.27f,.105f);
                            Board(post-.012f,1.24f,z-.042f,.134f,.085f,.13f);
                            Board(post,.015f,z+.91f,.11f,.42f,.11f);
                        }
                    }
                    surfaces[surface] = indices.ToArray();
                }
                return;
            }

            if (room == "Interior_0e_restaurant" && surfaces.Length > 36 && surfaces[33]?.Length == 0 && surfaces[34]?.Length == 36)
            {
                foreach (int x in new[]{11,13,15,19,21,23})
                {
                    Sample(surfaces[34],0);
                    Board(x,.39f,12,1,.11f,1);
                    for (int side = 0; side < 2; side++)
                    {
                        float post = x+.04f+side*.8f;
                        Board(post,0,12.05f,.12f,1.24f,.15f);
                        Board(post,0,12.82f,.12f,.39f,.13f);
                        Board(post+.03f,.14f,12.2f,.06f,.065f,.62f);
                    }
                    Board(x,1.06f,12.016f,1,.19f,.21f);
                    for (int j=0;j<3;j++) Board(x+.25f+j*.2f,.5f,12.09f,.09f,.56f,.07f);
                }
                surfaces[33] = surfaces[35] = surfaces[36] = System.Array.Empty<int>();
                surfaces[34] = indices.ToArray();
                return;
            }

            if (room == "Interior_0e_restaurant") return;
            bool pool = room == "Interior_0d_pool_quest_done";
            foreach (int s in pool ? new[]{16} : new[]{14,62,64,66})
            {
                if (s >= surfaces.Length || surfaces[s] == null) continue;
                var src = surfaces[s];
                indices.Clear();
                indices.AddRange(src);
                var seen = new HashSet<Vector3>();
                for (int t=0;t<src.Length;t+=3)
                {
                    var bounds = new Bounds(points[src[t]], Vector3.zero);
                    bounds.Encapsulate(points[src[t+1]]);
                    bounds.Encapsulate(points[src[t+2]]);
                    var p = bounds.min;
                    if (bounds.size.x != 1 || bounds.size.z != 1 || !seen.Add(p)) continue;
                    Sample(src,t);
                    if (pool)
                    {
                        if (p.z < 18 || p.z > 19 || p.y != 1.5f) continue;
                        for (int side=0;side<2;side++)
                        {
                            Vector3 end = p + Vector3.right*(.035f+.93f*side);
                            Vector3 start = end + Vector3.up*bounds.size.y;
                            end += Vector3.forward;
                            Vector3 Ring(float k) => .055f*(Vector3.right*Mathf.Cos(k*Mathf.PI/8)+Vector3.up*Mathf.Sin(k*Mathf.PI/8));
                            for (int k=0;k<12;k++)
                            {
                                Vector3 r0=Ring(k*2f/3f), r1=Ring((k+1)*2f/3f);
                                Face(start+r0,start+r1,end+r1,end+r0);
                            }
                            for (int j=0;j<5;j++)
                            {
                                var a=Vector3.Lerp(start,end,j*.2f+.075f);
                                var b=Vector3.Lerp(start,end,j*.2f+.125f);
                                float dx=side==0?.04f:-.50f;
                                Face(a+new Vector3(dx,.014f,0),b+new Vector3(dx,.014f,0),
                                    b+new Vector3(dx+.46f,.014f,0),a+new Vector3(dx+.46f,.014f,0));
                            }
                        }
                    }
                    else if (p.x >= 20 && p.x <= 32 && p.z >= 23 && p.z <= 26 &&
                        bounds.size.y == 0 && p.y == (p.z-22)*.5f && p.x != 22 && p.x != 26 && p.x != 30)
                    {
                        Board(p.x+.035f,p.y,p.z+.12f,.93f,.065f,.74f);
                        Board(p.x+.055f,p.y+.06f,p.z+.76f,.89f,.21f,.1f);
                        Board(p.x+.04f,p.y+.26f,p.z+.74f,.92f,.06f,.14f);
                        for (int j=0;j<2;j++)
                        {
                            float x=p.x+.04f+j*.84f;
                            Board(x,p.y+.05f,p.z+.28f,.08f,.12f,.09f);
                            Board(x,p.y+.16f,p.z+.25f,.08f,.055f,.51f);
                        }
                    }
                }
                if (indices.Count > src.Length) surfaces[s] = indices.ToArray();
            }
        }
    }
}
