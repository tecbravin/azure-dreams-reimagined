using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>Builds a low-poly trunk and clustered foliage crown for a town tree.</summary>
    internal static class TownNaturalTreeMesh
    {
        private const int RadialSegments = 8;

        internal static Mesh Build(float height, float radius, int seed)
        {
            height = Mathf.Max(.25f, height);
            radius = Mathf.Max(.1f, radius);

            var vertices = new List<Vector3>(640);
            var normals = new List<Vector3>(640);
            var colors = new List<Color>(640);
            var uv = new List<Vector2>(640);
            var bark = new List<int>(1200);
            var foliage = new List<int>(6000);
            var random = new System.Random(seed);
            float trunkTop = height * .65f;
            float trunkRadius = Mathf.Min(Mathf.Clamp(radius * .19f, .13f, .42f), height * .08f);

            AddTrunk(vertices, normals, colors, uv, bark, height, trunkTop, trunkRadius, random);
            AddRoots(vertices, normals, colors, uv, bark, height, trunkRadius, random);
            int branchCount = 3 + random.Next(2);
            for (int i = 0; i < branchCount; i++)
                AddBranch(vertices, normals, colors, uv, bark, height, trunkTop, trunkRadius, i, branchCount, random);

            int lobeCount = 5 + random.Next(3);
            for (int i = 0; i < lobeCount; i++)
                AddCanopyLobe(vertices, normals, colors, uv, foliage, height, radius, i, lobeCount, random, .59f, .04f, 1.6f);
            // Smaller upper lobes preserve the native tree's tapered, full crown.
            for (int i = 0; i < 3; i++)
                AddCanopyLobe(vertices, normals, colors, uv, foliage, height, radius * .65f, i, 3, random, .81f, .02f);

            return CreateMesh($"Town natural tree ({seed})", vertices, normals, colors, uv, bark, foliage);
        }

        internal static Mesh BuildShrub(float height, float radius, int seed, bool tiered)
        {
            height = Mathf.Clamp(height, .12f, tiered ? 1.25f : .75f);
            radius = Mathf.Max(.1f, radius);

            var vertices = new List<Vector3>(320);
            var normals = new List<Vector3>(320);
            var colors = new List<Color>(320);
            var uv = new List<Vector2>(320);
            var bark = new List<int>();
            var foliage = new List<int>(1600);
            var random = new System.Random(seed);

            if (tiered)
                AddTieredShrub(vertices, normals, colors, uv, foliage, height, radius, random);
            else
            {
                int lobeCount = 4 + random.Next(3);
                for (int i = 0; i < lobeCount; i++)
                    AddCanopyLobe(vertices, normals, colors, uv, foliage, height, radius, i, lobeCount, random, .45f, .05f);
                AddShrubGroundDisk(vertices, normals, colors, uv, foliage, radius, random);
            }

            return CreateMesh($"Town shrub ({seed})", vertices, normals, colors, uv, bark, foliage);
        }

        private static Mesh CreateMesh(string name, List<Vector3> vertices, List<Vector3> normals,
            List<Color> colors, List<Vector2> uv, List<int> bark, List<int> foliage)
        {
            var mesh = new Mesh
            {
                name = name,
                indexFormat = vertices.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16,
                subMeshCount = 2
            };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(bark, 0, true);
            mesh.SetTriangles(foliage, 1, true);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddTrunk(List<Vector3> vertices, List<Vector3> normals, List<Color> colors,
            List<Vector2> uv, List<int> triangles, float height, float top, float baseRadius, System.Random random)
        {
            const int rings = 5;
            float[] y = { 0f, height * .06f, top * .43f, top * .77f, top };
            float[] r = { baseRadius * 1.36f, baseRadius, baseRadius * .81f, baseRadius * .63f, baseRadius * .48f };
            var offsets = new float[rings];
            for (int ring = 0; ring < rings; ring++) offsets[ring] = (float)random.NextDouble() * .22f;

            int start = vertices.Count;
            Color baseColor = new(.34f, .25f, .16f, 1f);
            for (int ring = 0; ring < rings; ring++)
            for (int segment = 0; segment < RadialSegments; segment++)
            {
                float angle = Mathf.PI * 2f * segment / RadialSegments + offsets[ring];
                Vector3 radial = new(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 normal = new(radial.x, .035f, radial.z);
                normal.Normalize();
                vertices.Add(new Vector3(radial.x * r[ring], y[ring], radial.z * r[ring]));
                normals.Add(normal);
                float shade = .84f + (float)random.NextDouble() * .28f;
                colors.Add(baseColor * shade);
                uv.Add(new Vector2(segment / (float)RadialSegments, y[ring] / height));
            }

            for (int ring = 0; ring < rings - 1; ring++)
            for (int segment = 0; segment < RadialSegments; segment++)
            {
                int a = start + ring * RadialSegments + segment;
                int b = start + ring * RadialSegments + (segment + 1) % RadialSegments;
                int c = b + RadialSegments;
                int d = a + RadialSegments;
                AddQuadReversed(triangles, a, b, c, d);
            }
            AddCap(vertices, normals, colors, uv, triangles, start, RadialSegments, Vector3.down, false);
            AddCap(vertices, normals, colors, uv, triangles, start + (rings - 1) * RadialSegments,
                RadialSegments, Vector3.up, true);
        }

        private static void AddRoots(List<Vector3> vertices, List<Vector3> normals, List<Color> colors,
            List<Vector2> uv, List<int> triangles, float height, float trunkRadius, System.Random random)
        {
            int count = 4 + random.Next(2);
            for (int i = 0; i < count; i++)
            {
                float angle = Mathf.PI * 2f * i / count + (float)random.NextDouble() * .25f;
                Vector3 direction = new(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 start = direction * trunkRadius * .68f;
                Vector3 end = direction * trunkRadius * (2.5f + (float)random.NextDouble() * 1.4f);
                end.y = height * (.025f + (float)random.NextDouble() * .035f);
                AddTaperedBranch(vertices, normals, colors, uv, triangles, start, end,
                    trunkRadius * .53f, trunkRadius * .075f, new Color(.31f, .23f, .15f, 1f), random);
            }
        }

        private static void AddBranch(List<Vector3> vertices, List<Vector3> normals, List<Color> colors,
            List<Vector2> uv, List<int> triangles, float height, float trunkTop, float trunkRadius,
            int index, int count, System.Random random)
        {
            float angle = Mathf.PI * 2f * index / count + (float)random.NextDouble() * .4f;
            float radial = trunkRadius * (.52f + (float)random.NextDouble() * .12f);
            Vector3 start = new(Mathf.Cos(angle) * radial, trunkTop * (.65f + (float)random.NextDouble() * .27f),
                Mathf.Sin(angle) * radial);
            float length = trunkRadius * (2.2f + (float)random.NextDouble() * 1.5f);
            Vector3 end = start + new Vector3(Mathf.Cos(angle) * length,
                height * (.035f + (float)random.NextDouble() * .08f), Mathf.Sin(angle) * length);
            AddTaperedBranch(vertices, normals, colors, uv, triangles, start, end,
                trunkRadius * .40f, trunkRadius * .12f, new Color(.36f, .26f, .16f, 1f), random);
        }

        private static void AddTaperedBranch(List<Vector3> vertices, List<Vector3> normals, List<Color> colors,
            List<Vector2> uv, List<int> triangles, Vector3 start, Vector3 end, float startRadius, float endRadius,
            Color color, System.Random random)
        {
            Vector3 axis = end - start;
            Vector3 forward = axis.normalized;
            Vector3 right = Vector3.Cross(forward, Vector3.up);
            if (right.sqrMagnitude < .001f) right = Vector3.right;
            right.Normalize();
            Vector3 up = Vector3.Cross(right, forward).normalized;
            int offset = vertices.Count;
            for (int ring = 0; ring < 2; ring++)
            {
                Vector3 center = ring == 0 ? start : end;
                float radius = ring == 0 ? startRadius : endRadius;
                for (int side = 0; side < RadialSegments; side++)
                {
                    float angle = 2f * Mathf.PI * side / RadialSegments;
                    Vector3 radial = right * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                    Vector3 normal = (radial + forward * ((startRadius - endRadius) / Mathf.Max(.001f, axis.magnitude))).normalized;
                    vertices.Add(center + radial * radius);
                    normals.Add(normal);
                    colors.Add(color * (.87f + (float)random.NextDouble() * .26f));
                    uv.Add(new Vector2(side / (float)RadialSegments, ring));
                }
            }
            for (int side = 0; side < RadialSegments; side++)
            {
                int a = offset + side;
                int b = offset + (side + 1) % RadialSegments;
                AddQuadReversed(triangles, a, b, b + RadialSegments, a + RadialSegments);
            }
        }

        private static void AddCanopyLobe(List<Vector3> vertices, List<Vector3> normals, List<Color> colors,
            List<Vector2> uv, List<int> triangles, float height, float radius, int index, int count,
            System.Random random, float centerHeight = .64f, float centerJitter = .15f, float verticalScale = 1f)
        {
            const int longitudeSegments = 10;
            const int latitudeRings = 6;
            float angle = Mathf.PI * 2f * index / count + (float)random.NextDouble() * .28f;
            float ringRadius = radius * (.22f + (float)random.NextDouble() * .20f);
            Vector3 center = new(Mathf.Cos(angle) * ringRadius, height * (centerHeight + (float)random.NextDouble() * centerJitter),
                Mathf.Sin(angle) * ringRadius);
            float rx = radius * (.48f + (float)random.NextDouble() * .10f);
            float rz = radius * (.46f + (float)random.NextDouble() * .12f);
            float ry = height * (centerHeight < .5f ? .33f + (float)random.NextDouble() * .05f : .15f + (float)random.NextDouble() * .03f) * verticalScale;
            float phase = (float)random.NextDouble() * Mathf.PI * 2f;
            float irregularity = .035f + (float)random.NextDouble() * .035f;
            float palette = .88f + (float)random.NextDouble() * .24f;
            Color green = Color.Lerp(new Color(.24f, .34f, .12f), new Color(.43f, .49f, .21f), (float)random.NextDouble());
            int offset = vertices.Count;

            Vector3 top = center + Vector3.up * ry;
            vertices.Add(top);
            normals.Add(Vector3.up);
            colors.Add(green * palette);
            uv.Add(new Vector2(.5f, .5f));

            for (int ring = 1; ring < latitudeRings; ring++)
            {
                float latitude = Mathf.PI * ring / latitudeRings;
                float sinLatitude = Mathf.Sin(latitude);
                float cosLatitude = Mathf.Cos(latitude);
                for (int segment = 0; segment < longitudeSegments; segment++)
                {
                    float longitude = Mathf.PI * 2f * segment / longitudeSegments;
                    float wobble = 1f + irregularity * Mathf.Sin(longitude * 3f + phase + ring * .7f) * sinLatitude;
                    Vector3 normal = new(sinLatitude * Mathf.Cos(longitude), cosLatitude, sinLatitude * Mathf.Sin(longitude));
                    Vector3 point = center + new Vector3(normal.x * rx, normal.y * ry, normal.z * rz) * wobble;
                    Vector3 surfaceNormal = new(normal.x / rx, normal.y / ry, normal.z / rz);
                    surfaceNormal.Normalize();
                    vertices.Add(point);
                    normals.Add(surfaceNormal);
                    float variation = .92f + .08f * Mathf.Sin(longitude * 2f + phase) * Mathf.Sin(latitude + phase);
                    colors.Add(green * (palette * variation));
                    uv.Add(new Vector2(.5f + normal.x * .5f, .5f + normal.z * .5f));
                }
            }

            int bottomIndex = vertices.Count;
            vertices.Add(center + Vector3.down * ry);
            normals.Add(Vector3.down);
            colors.Add(green * palette);
            uv.Add(new Vector2(.5f, .5f));

            int firstRing = offset + 1;
            for (int segment = 0; segment < longitudeSegments; segment++)
                AddTriangle(triangles, offset, firstRing + (segment + 1) % longitudeSegments, firstRing + segment);
            for (int ring = 0; ring < latitudeRings - 2; ring++)
            for (int segment = 0; segment < longitudeSegments; segment++)
            {
                int a = firstRing + ring * longitudeSegments + segment;
                int b = firstRing + ring * longitudeSegments + (segment + 1) % longitudeSegments;
                int c = b + longitudeSegments;
                int d = a + longitudeSegments;
                AddQuad(triangles, a, b, c, d);
            }
            int lastRing = firstRing + (latitudeRings - 2) * longitudeSegments;
            for (int segment = 0; segment < longitudeSegments; segment++)
                AddTriangle(triangles, lastRing + segment, lastRing + (segment + 1) % longitudeSegments, bottomIndex);
        }

        private static void AddTieredShrub(List<Vector3> vertices, List<Vector3> normals, List<Color> colors,
            List<Vector2> uv, List<int> triangles, float height, float radius, System.Random random)
        {
            const int segments = 12;
            const int tiers = 3;
            float phase = (float)random.NextDouble() * Mathf.PI * 2f;
            Color green = Color.Lerp(new Color(.23f, .32f, .11f), new Color(.42f, .47f, .19f), (float)random.NextDouble());
            for (int tier = 0; tier < tiers; tier++)
            {
                float tierBottom = height * tier / tiers;
                float tierTop = height * (tier + 1) / tiers;
                float tierHeight = tierTop - tierBottom;
                float tierRadius = radius * (1f - tier * .22f);
                float[] levels = { 0f, .22f, .76f, 1f };
                float[] widths = { .36f, 1f, .76f, .045f };
                int start = vertices.Count;

                for (int ring = 0; ring < levels.Length; ring++)
                for (int segment = 0; segment < segments; segment++)
                {
                    float angle = 2f * Mathf.PI * segment / segments + phase;
                    float scallop = 1f + .045f * Mathf.Sin(angle * 3f + tier * .8f);
                    float r = tierRadius * widths[ring] * scallop;
                    int previous = Mathf.Max(0, ring - 1);
                    int next = Mathf.Min(levels.Length - 1, ring + 1);
                    float widthSlope = (widths[next] - widths[previous]) / (levels[next] - levels[previous]);
                    Vector3 normal = new(Mathf.Cos(angle), -widthSlope * tierRadius / height, Mathf.Sin(angle));
                    normal.Normalize();
                    vertices.Add(new Vector3(Mathf.Cos(angle) * r, tierBottom + levels[ring] * tierHeight,
                        Mathf.Sin(angle) * r));
                    normals.Add(normal);
                    float tint = .88f + (float)random.NextDouble() * .24f;
                    colors.Add(green * tint);
                    uv.Add(new Vector2(.5f + Mathf.Cos(angle) * widths[ring] * .5f,
                        .5f + Mathf.Sin(angle) * widths[ring] * .5f));
                }

                for (int ring = 0; ring < levels.Length - 1; ring++)
                for (int segment = 0; segment < segments; segment++)
                {
                    int a = start + ring * segments + segment;
                    int b = start + ring * segments + (segment + 1) % segments;
                    int c = b + segments;
                    int d = a + segments;
                    AddQuadReversed(triangles, a, b, c, d);
                }
            }
        }

        private static void AddShrubGroundDisk(List<Vector3> vertices, List<Vector3> normals, List<Color> colors,
            List<Vector2> uv, List<int> triangles, float radius, System.Random random)
        {
            const int segments = 12;
            int center = vertices.Count;
            Color green = Color.Lerp(new Color(.23f, .32f, .11f), new Color(.42f, .47f, .19f), (float)random.NextDouble());
            vertices.Add(Vector3.zero);
            normals.Add(Vector3.down);
            colors.Add(green);
            uv.Add(new Vector2(.5f, .5f));
            for (int i = 0; i < segments; i++)
            {
                float angle = Mathf.PI * 2f * i / segments;
                float x = Mathf.Cos(angle) * radius * .38f;
                float z = Mathf.Sin(angle) * radius * .38f;
                vertices.Add(new Vector3(x, 0f, z));
                normals.Add(Vector3.down);
                colors.Add(green * (.9f + (float)random.NextDouble() * .2f));
                uv.Add(new Vector2(.5f + x / (2f * radius), .5f + z / (2f * radius)));
            }
            for (int i = 0; i < segments; i++)
                AddTriangle(triangles, center, center + 1 + (i + 1) % segments, center + 1 + i);
        }

        private static void AddCap(List<Vector3> vertices, List<Vector3> normals, List<Color> colors,
            List<Vector2> uv, List<int> triangles, int ringStart, int segments, Vector3 normal, bool reverse)
        {
            Vector3 center = Vector3.zero;
            for (int i = 0; i < segments; i++) center += vertices[ringStart + i];
            center /= segments;
            int centerIndex = vertices.Count;
            vertices.Add(center);
            normals.Add(normal);
            colors.Add(new Color(.34f, .25f, .16f, 1f));
            uv.Add(new Vector2(.5f, .5f));
            for (int i = 0; i < segments; i++)
            {
                int a = ringStart + i;
                int b = ringStart + (i + 1) % segments;
                if (reverse) AddTriangle(triangles, centerIndex, b, a);
                else AddTriangle(triangles, centerIndex, a, b);
            }
        }

        private static void AddQuad(List<int> triangles, int a, int b, int c, int d)
        {
            AddTriangle(triangles, a, b, c);
            AddTriangle(triangles, a, c, d);
        }

        private static void AddQuadReversed(List<int> triangles, int a, int b, int c, int d)
        {
            AddTriangle(triangles, a, d, c);
            AddTriangle(triangles, a, c, b);
        }

        private static void AddTriangle(List<int> triangles, int a, int b, int c)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }
    }
}
