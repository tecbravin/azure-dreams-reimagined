using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TownInteriorScene
    {
        private const string ClinicOneInteriorId = "Interior_0f_hospital";
        private const string ClinicPlantLeafSheet = "page_22_clut_29067";
        private const int ClinicPlantLeafSurface = 26;
        private static readonly Vector4 ClinicPlantLeafUv = new(.5f, 128.5f, 31f, 31f);

        /// <summary>
        /// Replaces only the captured clinic's foliage cards with the transparent HD green leaves.
        /// Surface 26 maps the opaque-black leaf tile; pots and their shadows are separate submeshes.
        /// </summary>
        private void ApplyClinicPlantSurface(int index, Material material, string sheet)
        {
            if (!material || interiorId != ClinicOneInteriorId ||
                index != ClinicPlantLeafSurface || sheet != ClinicPlantLeafSheet) return;

            if (!_interiorObjectHdShader)
                _interiorObjectHdShader = AssetMode.Load<Shader>("Shaders/InteriorObjectSurface");
            if (!_interiorObjectHdShader || !_interiorObjectHdShader.isSupported) return;

            material.shader = _interiorObjectHdShader;
            if (material.HasProperty("_PlantRect")) material.SetVector("_PlantRect", ClinicPlantLeafUv);

            if (AssetMode.IsReimagined)
            {
                if (!_redPlantAtlas)
                    _redPlantAtlas = AssetMode.Load<Texture2D>("Town/Plants/RedFlowerAtlas");
                if (_redPlantAtlas)
                {
                    if (material.HasProperty("_PlantAtlas")) material.SetTexture("_PlantAtlas", _redPlantAtlas);
                    if (material.HasProperty("_PlantKind")) material.SetFloat("_PlantKind", 1f);
                    return;
                }
            }

            // Classic, and a missing HD overlay, keep the captured foliage colours but discard
            // the opaque black backing. The shader keys this one UV tile only.
            if (material.HasProperty("_PlantKind")) material.SetFloat("_PlantKind", 4f);
        }
    }
}

