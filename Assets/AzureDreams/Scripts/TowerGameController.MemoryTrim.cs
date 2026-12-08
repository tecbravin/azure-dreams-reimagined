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
            MonsterPalettes.TrimUnreferenced();
            StreamedTextures.BeginGeneration();
            // Only the static mask/LUT cache is dropped; Unity's own unload on scene changes then
            // reclaims them. An explicit Resources.UnloadUnusedAssets here was tried and removed:
            // it ran after the area was rebuilt and unloaded textures held only by
            // MaterialPropertyBlocks (building exteriors, interior objects), which rendered grey.
        }

        /// <summary>
        /// The scene serializes the 1254x1254 Redesigned elevator sheet (~16 MB uncompressed with mips), so it
        /// was resident from the title screen on. Nothing else holds it: the tower prefers the StreamingAssets
        /// copy and EnsureElevatorSprites reloads this one by path when it is actually needed.
        /// </summary>
        private void ReleaseSerializedElevatorSheet()
        {
            if (!_elevatorSheet || _elevatorFrames != null) return;
            Resources.UnloadAsset(_elevatorSheet);
            _elevatorSheet = null;
        }
    }
}
