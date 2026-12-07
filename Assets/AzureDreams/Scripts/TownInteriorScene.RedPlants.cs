using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TownInteriorScene
    {
        private Texture2D _redPlantAtlas;

        private void ApplyRedPlantSurface(Material material, string sheet)
        {
            if (material.HasProperty("_PlantKind")) material.SetFloat("_PlantKind", 0f);
            if (!AssetMode.IsReimagined) return;
            int kind; Vector4 rect;
            // Verified captured UV islands: red flowers and their three foliage cards,
            // plus the recessed planter cap. Other regions of these atlases stay intact.
            switch (sheet)
            {
                case "page_22_clut_29131": kind = 1; rect = new Vector4(.5f,128.5f,31f,31f); break;
                case "page_22_clut_29132": kind = 2; rect = new Vector4(32.5f,240.5f,15f,15f); break;
                case "page_22_clut_29005": kind = 3; rect = new Vector4(64.5f,224.5f,31f,31f); break;
                case "page_149_clut_28736" when interiorId == "Interior_17_fortune_house":
                    kind = 4; rect = new Vector4(64.5f,64.5f,31f,31f); break;
                default: return;
            }
            if (!_redPlantAtlas) _redPlantAtlas = AssetMode.Load<Texture2D>("Town/Plants/RedFlowerAtlas");
            if (!_redPlantAtlas && kind < 3) return;
            if (!_interiorObjectHdShader) _interiorObjectHdShader = AssetMode.Load<Shader>("Shaders/InteriorObjectSurface");
            if (!_interiorObjectHdShader) return;
            material.shader = _interiorObjectHdShader;
            material.SetTexture("_PlantAtlas", _redPlantAtlas);
            material.SetFloat("_PlantKind", kind);
            material.SetVector("_PlantRect", rect);
        }
    }
}
