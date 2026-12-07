using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TownInteriorScene
    {
        private Vector2[] _ghoshTableOriginalUv, _ghoshTableStoneUv;

        private void PrepareGhoshTableStoneUv(Geometry data)
        {
            if (interiorId != "Interior_21_rhodes_house" || data?.uv == null) return;
            _ghoshTableOriginalUv = data.uv;
            _ghoshTableStoneUv = (Vector2[])data.uv.Clone();
            for (int surface = 0; surface < data.surfaces.Length; surface++)
            {
                if (materials == null || surface >= materials.Length || !materials[surface] ||
                    materials[surface].name != "page_22_clut_29386") continue;
                // Captured Rhodes dining tabletop only: x14..21,z13..15,y.75.
                // Its32px island includes a lamp at the bottom. The upper stone rows
                // (native UV114.5..126.5) retain the room's stone palette without fixtures.
                foreach (int index in data.surfaces[surface].triangles)
                {
                    var p = data.vertices[index];
                    var uv = data.uv[index] * 256f;
                    if (Mathf.Abs(p.y - .75f) > .001f || p.x < 14 || p.x > 21 || p.z < 13 || p.z > 15 ||
                        uv.x < 64 || uv.x > 96 || uv.y < 96 || uv.y > 128) continue;
                    _ghoshTableStoneUv[index] = new Vector2(data.uv[index].x,
                        Mathf.Lerp(114.5f, 126.5f, Mathf.Clamp01((uv.y - 96.5f) / 31f)) / 256f);
                }
            }
        }
    }
}
