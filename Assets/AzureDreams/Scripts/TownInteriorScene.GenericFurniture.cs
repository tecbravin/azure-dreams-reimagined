using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TownInteriorScene
    {
        private Vector2[] _genericFurnitureOriginalUv, _genericFurnitureWoodUv;

        private void PrepareGenericFurnitureUv(Geometry data)
        {
            if (data?.uv == null || materials == null) return;
            // These captured table islands are shared by the generic buildings,
            // homes and clinic. Wall cabinets are rebuilt as dedicated HD double-door
            // cabinets in TownInteriorScene.RedPlants.cs, so leave their retail UVs intact.
            bool hasFurniture = false;
            foreach (var material in materials)
                if (material && material.name is "page_22_clut_29321" or "page_22_clut_29322" or "page_22_clut_29324")
                { hasFurniture = true; break; }
            if (!hasFurniture) return;
            _genericFurnitureOriginalUv = data.uv;
            _genericFurnitureWoodUv = (Vector2[])data.uv.Clone();
            for (int surface = 0; surface < data.surfaces.Length; surface++)
            {
                if (materials == null || surface >= materials.Length || !materials[surface]) continue;
                string name = materials[surface].name;
                bool top = name == "page_22_clut_29321";
                bool apron = name == "page_22_clut_29324";
                bool legs = name == "page_22_clut_29322";
                if (!top && !apron && !legs) continue;
                foreach (int index in data.surfaces[surface].triangles)
                {
                    Vector2 uv = data.uv[index] * 256f;
                    Vector2 origin, size;
                    if (top) { origin = new Vector2(192.5f, 224.5f); size = new Vector2(31f,31f); }
                    else if (apron) { origin = new Vector2(192.5f,192.5f); size = new Vector2(31f,31f); }
                    else { origin = new Vector2(224.5f,224.5f); size = new Vector2(8f,10f); }
                    // A CLUT is shared by unrelated UV islands: blacksmith metal
                    // and bar floor also use these materials. Only remap furniture.
                    if (uv.x < origin.x - .01f || uv.x > origin.x + size.x + .01f ||
                        uv.y < origin.y - .01f || uv.y > origin.y + size.y + .01f) continue;
                    Vector2 fraction = new Vector2(Mathf.Clamp01((uv.x-origin.x)/size.x),
                        Mathf.Clamp01((uv.y-origin.y)/size.y));
                    Vector2 min = new Vector2(197f,195f);
                    Vector2 max = new Vector2(220f,209f);
                    _genericFurnitureWoodUv[index] = new Vector2(Mathf.Lerp(min.x,max.x,fraction.x),
                        Mathf.Lerp(min.y,max.y,fraction.y)) / 256f;
                }
            }
        }
    }
}
