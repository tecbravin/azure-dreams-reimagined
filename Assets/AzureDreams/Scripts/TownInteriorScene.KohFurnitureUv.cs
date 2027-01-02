using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TownInteriorScene
    {
        // Dedicated generated HD timber, not an extracted retail texture.
        // Restrict replacement to verified table/chair surfaces, never plant pots.
        private const string KohFurnitureWoodPath =
            "Town/Home/KohFurnitureWood";
        private Vector2[] _kohFurnitureOriginalUv, _kohFurnitureWoodUv;
        private bool[] _kohFurnitureSurfaces;

        // GPU previews distinguish chairs from similarly sized plant cards.
        // House1 has no captured dining set; its CLUT29131/29065 are plants/pots.
        // House2 surfaces26..28/32..33; house3 surfaces44..46/49..50 only.
        private bool IsKohFurnitureMaterial(string name) => interiorId switch
        {
            "Interior_02_koh_house_2" => name is "page_22_clut_29507" or "page_22_clut_29256" or
                "page_22_clut_29508" or "page_22_clut_29257" or "page_22_clut_29260",
            "Interior_03_koh_house_3" => name is "page_21_clut_29128" or "page_22_clut_29515" or
                "page_22_clut_29516" or "page_21_clut_29127" or "page_21_clut_29185",
            _ => false
        };

        private void PrepareKohFurnitureUv(Geometry data)
        {
            _kohFurnitureOriginalUv = _kohFurnitureWoodUv = null;
            _kohFurnitureSurfaces = null;
            if (data?.uv == null || materials == null ||
                interiorId is not ("Interior_02_koh_house_2" or "Interior_03_koh_house_3")) return;
            _kohFurnitureOriginalUv = data.uv;
            _kohFurnitureWoodUv = (Vector2[])data.uv.Clone();
            _kohFurnitureSurfaces = new bool[data.surfaces.Length];
            Vector2 min = Vector2.zero;
            Vector2 size = Vector2.one;
            for (int surface = 0; surface < data.surfaces.Length && surface < materials.Length; surface++)
            {
                if (!materials[surface] || !IsKohFurnitureMaterial(materials[surface].name)) continue;
                _kohFurnitureSurfaces[surface] = true;
                var indices = data.surfaces[surface].triangles;
                var bounds = new Bounds(data.vertices[indices[0]], Vector3.zero);
                for (int j = 1; j < indices.Length; j++) bounds.Encapsulate(data.vertices[indices[j]]);
                // Captured faces are independent quads (six triangle indices).
                // Preserve each face's orientation instead of compressing all
                // unrelated UV islands of the material into one common range.
                for (int face = 0; face + 5 < indices.Length; face += 6)
                {
                    Vector3 normal = Vector3.Cross(data.vertices[indices[face + 1]] - data.vertices[indices[face]],
                        data.vertices[indices[face + 2]] - data.vertices[indices[face]]).normalized;
                    bool horizontal = Mathf.Abs(normal.y) > .9f;
                    Vector2 lo = Vector2.positiveInfinity, hi = Vector2.negativeInfinity;
                    for (int j = 0; j < 6; j++)
                    {
                        Vector2 uv = data.uv[indices[face + j]];
                        lo = Vector2.Min(lo, uv); hi = Vector2.Max(hi, uv);
                    }
                    for (int j = 0; j < 6; j++)
                    {
                        int index = indices[face + j];
                        Vector2 uv = data.uv[index];
                        Vector2 fraction = new(hi.x > lo.x ? (uv.x - lo.x) / (hi.x - lo.x) : .5f,
                            hi.y > lo.y ? (uv.y - lo.y) / (hi.y - lo.y) : .5f);
                        if (horizontal)
                        {
                            Vector3 p = data.vertices[index];
                            fraction = new Vector2(bounds.size.x > .001f ? (p.x - bounds.min.x) / bounds.size.x : .5f,
                                bounds.size.z > .001f ? (p.z - bounds.min.z) / bounds.size.z : .5f);
                        }
                        _kohFurnitureWoodUv[index] = min + Vector2.Scale(size, fraction);
                    }
                }
            }
        }

        private bool _kohWoodShown;

        // A page arrived. The rounded copy of the room is only made again when the wood just took its place:
        // dozens of pages arrive one after the other.
        private void RefreshKohFurnitureWood()
        {
            bool shown = _kohWoodShown;
            ApplyKohFurnitureWood();
            if (_kohWoodShown != shown) SoftenRoom();
        }

        private void ApplyKohFurnitureWood()
        {
            if (!_mesh || _kohFurnitureOriginalUv == null) return;
            _mesh.uv = _kohFurnitureOriginalUv;
            _kohWoodShown = false;
            if (!AssetMode.IsReimagined || _runtimeMaterials == null) return;
            var texture = AssetMode.LoadForOwner<Texture2D>(KohFurnitureWoodPath, this);
            if (!texture) return; // Keep original UVs until the local atlas is ready.
            if (!_interiorObjectHdShader) _interiorObjectHdShader = AssetMode.Load<Shader>("Shaders/InteriorObjectSurface");
            if (!_interiorObjectHdShader || !_interiorObjectHdShader.isSupported) return;
            _mesh.uv = _kohFurnitureWoodUv;
            _kohWoodShown = true;
            for (int i = 0; i < _runtimeMaterials.Length && i < _kohFurnitureSurfaces.Length; i++)
            {
                if (!_kohFurnitureSurfaces[i] || !_runtimeMaterials[i]) continue;
                var material = _runtimeMaterials[i];
                material.shader = _interiorObjectHdShader;
                // Only the two continuous tabletops use the carved perimeter.
                material.SetFloat("_ChairWood", interiorId == "Interior_02_koh_house_2" && i == 32 ? 2.5f :
                    interiorId == "Interior_03_koh_house_3" && i == 49 ? 1.5f : 0f);
                if (material.HasProperty("_MainTex"))
                {
                    material.SetTexture("_MainTex", texture);
                    material.SetTextureScale("_MainTex", Vector2.one);
                    material.SetTextureOffset("_MainTex", Vector2.zero);
                    material.SetVector(HdPageCrops.Id, HdPageCrops.Whole); // its own texture, not a page
                }
                if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
                if (_interiorObjectBaseTextures[i])
                    _pendingInteriorSurfaces.Remove($"Town/InteriorObjects/{interiorId}/{_interiorObjectBaseTextures[i].name}");
            }
        }
    }
}
