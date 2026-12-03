using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private static int RoulettePadAtLanding(int wheelAngle, Vector3 position)
        {
            // Retail mesh 0x2D / RouletteWheel.json: local angular sectors use
            // CLUT28743 blue(x6),28744 yellow(x3),28745 red(x2).
            // World landing angle must subtract the wheel rotation, not add it.
            var offset = position - WheelCenter;
            int angle = (Mathf.RoundToInt(Mathf.Atan2(offset.x, offset.z) * (4096f / (2f * Mathf.PI))) - wheelAngle) & 0x7FF;
            return angle >= 0x6AB ? 0 : angle >= 0x554 ? 2 : angle >= 0x3FF ? 1 :
                angle >= 0x2AA ? 2 : angle >= 0x155 ? 1 : 2;
        }

        private float RouletteWalkSurface(Vector3 position)
        {
            if (!AtCasinoRoulette || !_wheel || !_wheel.activeInHierarchy) return float.NegativeInfinity;
            var offset = position - _wheel.transform.position;
            float radius = new Vector2(offset.x, offset.z).magnitude;
            if (radius > WheelRadius) return float.NegativeInfinity;
            // Native wheel has y=1 rim from radii2..3, rising to y=2 at centre.
            // Continuous radial support reconstructs the same profile without wedge seams.
            return _wheel.transform.position.y + (radius <= 2f ? 2f - radius * .5f : 1f);
        }

        private void BuildRouletteWalkCollider()
        {
            const int segments = 64;
            var vertices = new Vector3[1 + segments * 2];
            var triangles = new int[segments * 9];
            vertices[0] = Vector3.up * 2f;
            for (int i = 0; i < segments; i++)
            {
                float angle = i * (Mathf.PI * 2f / segments);
                var radial = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                vertices[1 + i] = radial * 2f + Vector3.up;
                vertices[1 + segments + i] = radial * WheelRadius + Vector3.up;
                int next = (i + 1) % segments, t = i * 9;
                triangles[t] = 0; triangles[t + 1] = 1 + i; triangles[t + 2] = 1 + next;
                triangles[t + 3] = 1 + i; triangles[t + 4] = 1 + segments + i; triangles[t + 5] = 1 + next;
                triangles[t + 6] = 1 + next; triangles[t + 7] = 1 + segments + i; triangles[t + 8] = 1 + segments + next;
            }
            var mesh = new Mesh { name = "Roulette continuous walk surface" };
            mesh.vertices = vertices; mesh.triangles = triangles;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            _constructionGeometry.Add(mesh);
            var body = new GameObject("Roulette walk support");
            body.transform.SetParent(_wheel.transform, false);
            body.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
    }
}
