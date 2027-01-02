using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Redesigned rooms: furniture and inner walls stop the light of the wall lamps (TowerGameController.RoomLight.cs).
    /// Worked out once per room together with the lamps, on the same small map: no cost while walking.
    /// </summary>
    public sealed partial class TowerGameController
    {
        /// <summary>What stands on each quarter of a square: from Low to High nothing passes.</summary>
        private sealed class RoomBlocks
        {
            internal int Width, Height;
            internal float[] Low, High;
            internal float[] Seen, Blur; // share of one lamp that arrives

            internal bool At(float x, float y, float z)
            {
                int cx = (int)(x * RoomLightTexels), cz = (int)(z * RoomLightTexels);
                if (cx < 0 || cz < 0 || cx >= Width || cz >= Height) return false;
                int i = cz * Width + cx;
                return y > Low[i] && y < High[i];
            }
        }

        private const float HangingTop = 2.9f, HangingLow = 2.2f; // wall cabinets: the capture has no underside for them

        private static RoomBlocks BlocksOf(TownInteriorScene room, int width, int height)
        {
            var mesh = room.CapturedMesh;
            if (!mesh || room.interiorId is "Interior_2b_casino_1" or "Interior_17_fortune_house") return null; // lit from the middle
            var blocks = new RoomBlocks { Width = width, Height = height, Low = new float[width * height], High = new float[width * height],
                Seen = new float[width * height], Blur = new float[width * height] };
            var under = new float[width * height]; // the highest underside: that of a lamp or a board on the wall
            var points = TownMeshScratch.Vertices(mesh);
            var all = new List<int[]>(mesh.subMeshCount);
            float side = 0f;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var triangles = mesh.GetTriangles(s);
                all.Add(triangles);
                for (int t = 0; t + 2 < triangles.Length; t += 3)
                {
                    Vector3 a = points[triangles[t]], b = points[triangles[t + 1]], c = points[triangles[t + 2]];
                    if (Mathf.Abs(a.y) + Mathf.Abs(b.y) + Mathf.Abs(c.y) < .01f) side += Vector3.Cross(b - a, c - a).y; // the floor looks up
                }
            }
            side = side < 0f ? -1f : 1f;
            foreach (var triangles in all)
                for (int t = 0; t + 2 < triangles.Length; t += 3)
                {
                    Vector3 a = points[triangles[t]], b = points[triangles[t + 1]], c = points[triangles[t + 2]];
                    if (Mathf.Abs(a.y - b.y) > .02f || Mathf.Abs(a.y - c.y) > .02f || a.y < .2f) continue;
                    float area = (b.x - a.x) * (c.z - a.z) - (c.x - a.x) * (b.z - a.z);
                    if (Mathf.Abs(area) < 1e-4f) continue;
                    bool top = Vector3.Cross(b - a, c - a).y * side > 0f;
                    int x0 = Mathf.Max(0, (int)(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) * RoomLightTexels)), x1 = Mathf.Min(width - 1, (int)(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) * RoomLightTexels));
                    int z0 = Mathf.Max(0, (int)(Mathf.Min(a.z, Mathf.Min(b.z, c.z)) * RoomLightTexels)), z1 = Mathf.Min(height - 1, (int)(Mathf.Max(a.z, Mathf.Max(b.z, c.z)) * RoomLightTexels));
                    for (int z = z0; z <= z1; z++)
                        for (int x = x0; x <= x1; x++)
                        {
                            float px = (x + .5f) / RoomLightTexels, pz = (z + .5f) / RoomLightTexels;
                            float v = ((px - a.x) * (c.z - a.z) - (c.x - a.x) * (pz - a.z)) / area, w = ((b.x - a.x) * (pz - a.z) - (px - a.x) * (b.z - a.z)) / area;
                            if (v < -1e-3f || w < -1e-3f || v + w > 1.001f) continue;
                            int i = z * width + x;
                            if (top) blocks.High[i] = Mathf.Max(blocks.High[i], a.y);
                            else under[i] = Mathf.Max(under[i], a.y);
                        }
                }
            for (int i = 0; i < under.Length; i++)
            {
                float high = blocks.High[i];
                if (under[i] > 0f && under[i] < high) blocks.Low[i] = under[i];
                else if (high > HangingTop && high < 3.6f) blocks.Low[i] = HangingLow;
            }
            return blocks;
        }

        /// <summary>Fills blocks.Seen for the texels a lamp reaches; false when nothing stands in its way.</summary>
        private static bool SeeLamp(RoomBlocks blocks, Vector2 from, float lampHeight, int x0, int x1, int z0, int z1)
        {
            float start = lampHeight - .3f; // below its own shade
            if (blocks.At(from.x, start, from.y)) return false;
            bool any = false;
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    int i = z * blocks.Width + x;
                    float px = (x + .5f) / RoomLightTexels, pz = (z + .5f) / RoomLightTexels;
                    // On furniture the light falls on its top.
                    float end = blocks.Low[i] == 0f && blocks.High[i] < RoomLightTop ? blocks.High[i] + .06f : .06f;
                    float dx = px - from.x, dz = pz - from.y;
                    int steps = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) * RoomLightTexels);
                    float seen = 1f;
                    for (int k = 1; k < steps; k++)
                    {
                        float part = k / (float)steps;
                        if (!blocks.At(from.x + dx * part, start + (end - start) * part, from.y + dz * part)) continue;
                        seen = 0f;
                        any = true;
                        break;
                    }
                    blocks.Seen[i] = seen;
                }
            if (!any) return false;
            // A lamp is not a point: soft edges.
            for (int pass = 0; pass < 2; pass++)
            {
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float sum = 0f;
                        int count = 0;
                        for (int qz = Mathf.Max(z0, z - 1); qz <= Mathf.Min(z1, z + 1); qz++)
                            for (int qx = Mathf.Max(x0, x - 1); qx <= Mathf.Min(x1, x + 1); qx++) { sum += blocks.Seen[qz * blocks.Width + qx]; count++; }
                        blocks.Blur[z * blocks.Width + x] = sum / count;
                    }
                (blocks.Seen, blocks.Blur) = (blocks.Blur, blocks.Seen);
            }
            return true;
        }
    }
}
