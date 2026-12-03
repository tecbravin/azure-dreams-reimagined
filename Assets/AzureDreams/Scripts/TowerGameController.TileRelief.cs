using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// "Tower tile relief" graphics option: drives the global _AzureTileRelief read by the retail tower
    /// tile shader (Shaders/TowerTileRelief.hlsl): texture bump, soft bevel on exposed edges, contact
    /// shadow where floors meet walls. Saved in PlayerPrefs, on by default, independent of the art style
    /// and of post-processing (it is a material effect, like the PS1 vertex options).
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const string TileReliefPreference = "ad_tile_relief";
        private static readonly int TileReliefId = Shader.PropertyToID("_AzureTileRelief");
        private bool _tileRelief = true;

        private void LoadTileRelief()
        {
            _tileRelief = PlayerPrefs.GetInt(TileReliefPreference, 1) != 0;
            Shader.SetGlobalFloat(TileReliefId, _tileRelief ? 1f : 0f);
        }

        private void DrawTileReliefSetting()
        {
            bool value = GraphicsToggle(T("Tower tile relief and soft edges", "Relevo e bordas suaves nos tiles da torre"), _tileRelief);
            if (value == _tileRelief) return;
            _tileRelief = value;
            PlayerPrefs.SetInt(TileReliefPreference, value ? 1 : 0);
            PlayerPrefs.Save();
            Shader.SetGlobalFloat(TileReliefId, value ? 1f : 0f);
        }
    }
}
