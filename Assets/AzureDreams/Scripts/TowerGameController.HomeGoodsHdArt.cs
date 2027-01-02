using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const string HomeGoodsArtPrefix = "Town/Home/Goods/";
        private const string HomeWallpaperArtPrefix = "Town/Home/Wallpaper/";

        /// <summary>Rebuilds active furnishings' art in place while preserving KohHomeGoodsView's clip and tick.</summary>
        private void RefreshHomeGoodsArt()
        {
            RefreshHomeGoodsMaterials();
            foreach (var furnishing in _homeFurnishings)
            {
                if (furnishing?.view == null) continue;
                if (furnishing.view.Decoration!=0)
                {
                    RefreshFurniture(furnishing.view,furnishing.view.Decoration);
                    continue;
                }
                if(furnishing.goods==null) continue;
                RefreshFurniture(furnishing.view,furnishing.goods.type);
                if(furnishing.goods.sprite==null) continue;
                if (furnishing.goods.type == 17) RefreshVenus(furnishing.view);
                var frames = HomeGoodsFrames(furnishing.goods.sprite);
                if (frames != null) furnishing.view.RefreshSpriteFrames(frames);
                if(furnishing.goods.type==18) furnishing.view.ShowCreature(AssetMode.IsReimagined);
            }
            _generalStoreIcons.Clear();
        }

        private static void ReleaseHomeGoodsSpriteCache()
        {
            foreach (var frames in HomeGoodsSprites.Values)
                if (frames != null)
                    foreach (var sprite in frames)
                        if (sprite)
                        {
                            if (Application.isPlaying) Destroy(sprite);
                            else DestroyImmediate(sprite);
                        }
            HomeGoodsSprites.Clear();
        }

        private void OnHomeGoodsStreamedTextureReady(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            if (path.StartsWith(HomeGoodsArtPrefix, StringComparison.Ordinal))
            {
                string textureName = path.Substring(HomeGoodsArtPrefix.Length);
                InvalidateHomeGoodsFrames(textureName);
                RefreshHomeGoodsArt();
            }
            else if (path.StartsWith(HomeWallpaperArtPrefix, StringComparison.Ordinal))
            {
                _interior?.RefreshActiveHomeWallpaper();
            }
            else if (path == "Tower/MusicBox")
            {
                ReleaseMusicBoxInventorySprite();
                _generalStoreIcons.Clear();
            }
            else if (path == "Tower/Dumplings")
                ReleaseDumplingsInventorySprite();
            else if (path.StartsWith("Town/GeneralStore/", StringComparison.Ordinal))
                _generalStoreIcons.Clear();
        }

        private void InvalidateHomeGoodsFrames(string textureName)
        {
            if (string.IsNullOrEmpty(textureName)) return;
            string prefix = "Town/Home/Goods/" + textureName + "|";
            var remove = new List<string>();
            foreach (var entry in HomeGoodsSprites)
            {
                if (!entry.Key.StartsWith(prefix, StringComparison.Ordinal)) continue;
                if (entry.Value != null)
                    foreach (var sprite in entry.Value)
                        if (sprite)
                        {
                            if (Application.isPlaying) Destroy(sprite);
                            else DestroyImmediate(sprite);
                        }
                remove.Add(entry.Key);
            }
            foreach (string key in remove) HomeGoodsSprites.Remove(key);
        }

        private static int HomeGoodsScale(KohGoodsSprite art, Texture2D selected)
        {
            if (!selected || art == null || string.IsNullOrEmpty(art.texture)) return 1;
            var native = AssetMode.LoadLocal<Texture2D>(HomeGoodsArtPrefix + art.texture);
            if (!native || native == selected) return 1;
            int sx = selected.width / native.width, sy = selected.height / native.height;
            if (sx < 1 || sy != sx || selected.width != native.width * sx || selected.height != native.height * sy)
                throw new InvalidOperationException($"Home good atlas {art.texture} has nonuniform scale {native.width}x{native.height} → {selected.width}x{selected.height}.");
            return sx;
        }

        private void RefreshHomeGoodsMaterials()
        {
            foreach (var entry in HomeGoodsMaterials)
            {
                if (!entry.Value) continue;
                string resourceName = entry.Key;
                int styleSeparator = resourceName.LastIndexOf('|');
                if (styleSeparator >= 0) resourceName = resourceName.Substring(0, styleSeparator);
                var texture = AssetMode.Load<Texture2D>(HomeGoodsArtPrefix + resourceName);
                if (!texture)
                {
                    int wallpaperSuffix = resourceName.LastIndexOf("_wp", StringComparison.Ordinal);
                    if (wallpaperSuffix >= 0)
                        texture = AssetMode.Load<Texture2D>(HomeGoodsArtPrefix + resourceName.Substring(0, wallpaperSuffix));
                }
                if (texture) entry.Value.mainTexture = texture;
            }
        }
    }
}
