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
            MonsterTurnSpriteView.TrimSharedHdPresentations();
            LoadKohActionBanksInTransition(4); // area changes happen behind a fade: no visible hitch
            ReleaseKewneStatusSheet();
            StreamedTextures.InTower = _area == Area.Tower;
            StreamedTextures.BeginGeneration();
            CollectGarbageBehindFade();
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
        // Title art (2880x4320 streamed JPG, ~50 MB on the GPU, plus the scene's fallback copy)
        // stayed resident for the whole session after the title closed.
        private void ReleaseTitleBackground()
        {
            StartKohActionPreload(); // the game is starting: warm Koh's HD action banks in the background
            if (_streamedTitleBackground)
            {
                if (Application.isPlaying) Destroy(_streamedTitleBackground);
                else DestroyImmediate(_streamedTitleBackground);
                _streamedTitleBackground = null;
            }
            ReleaseSerializedTitleBackground();
        }

        private void ReleaseSerializedTitleBackground()
        {
            if (!_titleBackground) return;
            Resources.UnloadAsset(_titleBackground);
            _titleBackground = null;
        }

        // Ghosh uses the retail resident bank "gosh" in both styles; his authored action sheet is
        // only a fallback, so it is loaded by path when that bank is missing instead of being
        // serialized on the prefab (which kept it resident through the scene).
        private const string GhoshFallbackSheetPath = "Monsters/Authored/GhoshActions";

        private static void UseGhoshFallbackSheet(GameObject actor)
        {
            if (!actor) return;
            var view = actor.GetComponentInChildren<MonsterTurnSpriteView>(true);
            var sheet = view ? AssetMode.LoadLocal<Texture2D>(GhoshFallbackSheetPath) : null;
            if (sheet) view.UseAuthoredAtlas(sheet);
        }

        // Kewne's status-sheet portrait is drawn only on his familiar status page.
        // The title and the films are opaque pictures over the whole window. The first frames still render normally, so
        // the effect shaders compile there and not when the town first appears. The gallery and the manual opened in
        // the town have a real scene behind them.
        private void UpdateSceneHidden() => Rendering.PsxLowResRender.SceneHidden = Time.frameCount > 180 &&
            (_titlePage != TitlePage.Closed && !_townCollectionOpen || IsAngelPhase(_prologue) ||
             _prologue is Prologue.BirthFilm or Prologue.StormFilm or Prologue.TowerFilm or Prologue.TimeSkipFilm);

        private const string KewneStatusSheetPath = "Tower/KewneStatusSheet";
        private Texture2D _kewneStatusSheetLoaded;

        private Texture2D KewneStatusSheet()
        {
            if (_kewneStatusSheet) return _kewneStatusSheet; // older scenes still serialize it
            if (!_kewneStatusSheetLoaded) _kewneStatusSheetLoaded = AssetMode.LoadLocal<Texture2D>(KewneStatusSheetPath);
            return _kewneStatusSheetLoaded;
        }

        private void ReleaseKewneStatusSheet()
        {
            if (!_kewneStatusSheetLoaded) return;
            Resources.UnloadAsset(_kewneStatusSheetLoaded);
            _kewneStatusSheetLoaded = null;
        }

        private void ReleaseSerializedElevatorSheet()
        {
            if (!_elevatorSheet || _elevatorFrames != null) return;
            Resources.UnloadAsset(_elevatorSheet);
            _elevatorSheet = null;
        }
    }
}
