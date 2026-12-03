using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// WebGL has a 2 GB heap and every Resources.Load'ed HD atlas stays resident until nothing
    /// references it. Area and floor changes already tear the scene down (ClearGenerated), so this
    /// drops the static HD mask/LUT cache there and leaves unloading to Unity's scene-change unload.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private void TrimAssetMemory()
        {
            MonsterTurnSpriteView.ReleaseHdVariantTextures();
            StreamedTextures.BeginGeneration();
            // Only the static mask/LUT cache is dropped; Unity's own unload on scene changes then
            // reclaims them. An explicit Resources.UnloadUnusedAssets here was tried and removed:
            // it ran after the area was rebuilt and unloaded textures held only by
            // MaterialPropertyBlocks (building exteriors, interior objects), which rendered grey.
        }

    }
}
