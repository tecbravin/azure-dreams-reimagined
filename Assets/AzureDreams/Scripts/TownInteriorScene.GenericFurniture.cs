using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TownInteriorScene
    {
        private Vector2[] _genericFurnitureOriginalUv, _genericFurnitureWoodUv;

        private void PrepareGenericFurnitureUv(Geometry data)
        {
            if (data?.uv == null || materials == null) return;
            // These captured furniture islands are shared by the generic buildings,
            // homes and clinic. Restrict by their dedicated materials, not one room ID.
            bool hasFurniture = false;
            foreach (var material in materials)
                if (material && material.name is "page_22_clut_29321" or "page_22_clut_29322" or
                    "page_22_clut_29324" or "page_22_clut_29325" or "page_22_clut_29326" ||
                    material && interiorId == "Interior_16_general_store" && material.name == "page_21_clut_29062")
                { hasFurniture = true; break; }
            if (!hasFurniture) return;
            _genericFurnitureOriginalUv = data.uv;
            _genericFurnitureWoodUv = (Vector2[])data.uv.Clone();
            for (int surface = 0; surface < data.surfaces.Length; surface++)
            {
                if (materials == null || surface >= materials.Length || !materials[surface]) continue;
                string name = materials[surface].name;
                // General Store cabinets sampled the ornamental bronze panel.
                // The same HD atlas has the correct wooden double doors 96 pixels left.
                if (interiorId == "Interior_16_general_store" && name == "page_21_clut_29062")
                {
                    foreach (int index in data.surfaces[surface].triangles)
                    {
                        Vector2 uv = data.uv[index] * 256f;
                        if (uv.x >= 96f && uv.x <= 128f && uv.y >= 96f && uv.y <= 128f)
                            _genericFurnitureWoodUv[index] = new Vector2(uv.x - 96f, uv.y) / 256f;
                    }
                    continue;
                }
                bool top = name == "page_22_clut_29321";
                bool apron = name == "page_22_clut_29324";
                bool legs = name == "page_22_clut_29322";
                bool cabinet = name == "page_22_clut_29325";
                bool cabinetEdges = name == "page_22_clut_29326";
                if (!top && !apron && !legs && !cabinet && !cabinetEdges) continue;
                foreach (int index in data.surfaces[surface].triangles)
                {
                    Vector2 uv = data.uv[index] * 256f;
                    Vector2 origin, size;
                    if (top) { origin = new Vector2(192.5f, 224.5f); size = new Vector2(31f,31f); }
                    else if (apron) { origin = new Vector2(192.5f,192.5f); size = new Vector2(31f,31f); }
                    else if (legs) { origin = new Vector2(224.5f,224.5f); size = new Vector2(8f,10f); }
                    else if (cabinet) { origin = new Vector2(224.5f,128.5f); size = new Vector2(31f,31f); }
                    else if (uv.y < 200f) { origin = new Vector2(224.5f,160.5f); size = new Vector2(31f,15f); }
                    else { origin = new Vector2(224.5f,224.5f); size = new Vector2(31f,31f); }
                    // A CLUT is shared by unrelated UV islands: blacksmith metal
                    // and bar floor also use these materials. Only remap furniture.
                    if (uv.x < origin.x - .01f || uv.x > origin.x + size.x + .01f ||
                        uv.y < origin.y - .01f || uv.y > origin.y + size.y + .01f) continue;
                    Vector2 fraction = new Vector2(Mathf.Clamp01((uv.x-origin.x)/size.x),
                        Mathf.Clamp01((uv.y-origin.y)/size.y));
                    // HD page22: plain timber below the picture-frame strip; cabinet's
                    // inset wooden panel below its oversized metal ornaments.
                    Vector2 min = cabinet ? new Vector2(227f,132f) : new Vector2(197f,195f);
                    Vector2 max = cabinet ? new Vector2(251f,146f) : new Vector2(220f,209f);
                    _genericFurnitureWoodUv[index] = new Vector2(Mathf.Lerp(min.x,max.x,fraction.x),
                        Mathf.Lerp(min.y,max.y,fraction.y)) / 256f;
                }
            }
        }
    }
}
