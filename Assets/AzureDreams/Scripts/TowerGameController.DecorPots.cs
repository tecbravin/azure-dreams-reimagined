using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using AzureDreamsReimagined.Rendering;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Decorative pots (user request, not original placements). Graphics are the original town object
    /// sprite chains (RAM 0x800F4000 bank), exported to Resources/Town/Props/Pots with the chain origin as
    /// the pivot (the object's ground point):
    ///  - the six small coloured pots f9aa4-f9b1c (koh house palette) stand on the bar tables;
    ///  - the large vases f8bcc-f8d70 (town palette) stand along the right-hand wall of the general store
    ///    (building x 41-47, z 77-80; door facing +z at 44, 80). They are real town pots (TownPotView):
    ///    solid, can be lifted and thrown, and a throw into a wall plays the original breaking sequence
    ///    f95ac-f99e4 and leaves the last frame (the shards) on the ground, without collision.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private static readonly Dictionary<string, Sprite> DecorPotSprites = new();

        private static readonly (string Name, int OriginX, int OriginY)[] SmallPots =
        {
            ("small_0_f9aa4", 11, 12), ("small_1_f9abc", 11, 12), ("small_2_f9ad4", 11, 12),
            ("small_3_f9aec", 11, 12), ("small_4_f9b04", 11, 12), ("small_5_f9b1c", 11, 12),
        };

        private static readonly (string Name, int OriginX, int OriginY)[] LargePots =
        {
            ("large_0_f8bcc", 16, 28), ("large_3_f8c80", 16, 28), ("large_6_f8d10", 16, 28), ("large_5_f8cec", 16, 28),
        };

        // Breaking sequence of the town pot (f95ac-f99e4): burst, shards flying, shards on the ground.
        private static readonly (string Name, int OriginX, int OriginY)[] PotShardFrames =
        {
            ("shards_00_f95ac", 13, 27), ("shards_01_f95b8", 16, 27), ("shards_02_f95d0", 16, 28), ("shards_03_f9624", 16, 24),
            ("shards_04_f9684", 16, 18), ("shards_05_f96e4", 16, 11), ("shards_06_f9744", 16, 9), ("shards_07_f97a4", 21, 11),
            ("shards_08_f9804", 25, 11), ("shards_09_f9864", 28, 12), ("shards_10_f98c4", 30, 11), ("shards_11_f9924", 30, 9),
            ("shards_12_f9984", 30, 9), ("shards_13_f99e4", 30, 9),
        };

        // Tabletops of the bar mesh (Interior_20_bar): the two long tables at y 0.75 (the round 1.12 tops at 15.5/19.5, 18.5 are rose planters).
        private static readonly Vector3[] BarTablePotPoints =
        {
            new(11.8f, 0.75f, 14.7f), new(13.2f, 0.75f, 15.4f), new(21.8f, 0.75f, 15.4f), new(23.2f, 0.75f, 14.7f),
        };

        private static readonly Vector3[] GeneralStorePotPoints =
        {
            new(48.2f, 0f, 77.3f), new(48.2f, 0f, 78.3f), new(48.2f, 0f, 79.3f), new(48.2f, 0f, 80.2f),
        };

        // The coloured blobs that stood on the bar tables are now the same glass the restaurant hunters use.
        private void PlaceBarTablePots(string interiorId)
        {
            if (interiorId != BarRoom) return;
            for (int i = 0; i < BarTablePotPoints.Length; i++)
            {
                var root = new GameObject("Bar table cup");
                root.transform.SetParent(transform, false);
                root.transform.position = BarTablePotPoints[i];
                root.AddComponent<SpriteRenderer>();
                root.AddComponent<TownObjectSpriteView>().Configure("Town/InteriorProps/Glass", 128f, 48f, new Vector2(.5f, .375f));
                root.AddComponent<CameraFacingSprite>();
                _generated.Add(root);
            }
        }

        private void PlaceGeneralStorePots()
        {
            var shards = new (Sprite, float)[PotShardFrames.Length];
            for (int i = 0; i < shards.Length; i++) shards[i] = (DecorPotSprite(PotShardFrames[i]), 1f / 15f);
            for (int i = 0; i < GeneralStorePotPoints.Length; i++)
            {
                var sprite = DecorPotSprite(LargePots[i % LargePots.Length]);
                if (!sprite) continue;
                var root = new GameObject("General store vase — " + sprite.name);
                root.transform.SetParent(transform, false);
                root.transform.position = UsingRetailTown ? RetailTownActorPosition(GeneralStorePotPoints[i], 0f) : GeneralStorePotPoints[i];
                var view = root.AddComponent<TownPotView>();
                // 26 x 28 px of solid body at the town sprite scale.
                view.UseSprite(sprite, shards, 26f / RetailTownResidentSpriteView.TownPixelsPerUnit,
                    28f / RetailTownResidentSpriteView.TownPixelsPerUnit);
                var renderer = root.GetComponentInChildren<SpriteRenderer>();
                renderer.gameObject.AddComponent<NativeSizedSpriteBinding>().Configure(renderer, "Town/Props/Pots/" + sprite.name);
                _townPots.Add(view);
                _generated.Add(root);
            }
        }

        /// <summary>Plays the breaking frames at the pot's landing point and leaves the shards there (no collider).</summary>
        private IEnumerator PlayPotShards((Sprite Sprite, float Seconds)[] frames, Vector3 position)
        {
            var root = new GameObject("Broken pot shards");
            root.transform.SetParent(transform, false);
            root.transform.position = position;
            var renderer = root.AddComponent<SpriteRenderer>();
            root.AddComponent<CameraFacingSprite>();
            _generated.Add(root);
            foreach (var (sprite, seconds) in frames)
            {
                if (!root) yield break;
                if (sprite) renderer.sprite = sprite;
                yield return new WaitForSeconds(seconds);
            }
        }

        // Native chain canvas heights, including each distinct breaking frame.
        private static readonly int[] PotShardNativeHeights = {32,32,34,31,25,18,16,18,18,19,18,16,18,17};

        private void RefreshDecorPotShards()
        {
            if (_townPots.Count == 0) return;
            var frames = new (Sprite, float)[PotShardFrames.Length];
            for (int i = 0; i < frames.Length; i++) frames[i] = (DecorPotSprite(PotShardFrames[i]), 1f / 15f);
            foreach (var pot in _townPots)
                if (pot && pot.ShardFrames != null) pot.RefreshShardFrames(frames);
        }

        private static Sprite DecorPotSprite((string Name, int OriginX, int OriginY) pot)
        {
            string cacheKey = AssetMode.Current + ":" + pot.Name;
            if (DecorPotSprites.TryGetValue(cacheKey, out var cached) && cached) return cached;
            var texture = AssetMode.Load<Texture2D>("Town/Props/Pots/" + pot.Name);
            if (!texture) return null;
            int nativeHeight = pot.Name.StartsWith("small_") ? 16 : pot.Name.StartsWith("large_") ? 32 : PotShardNativeHeights[int.Parse(pot.Name.Substring(7, 2))];
            nativeHeight = Mathf.ClosestPowerOfTwo(nativeHeight); // Legacy native importer: ToNearest NPOT.
            float scale = texture.height / (float)nativeHeight;
            texture.filterMode = scale > 1f ? FilterMode.Bilinear : FilterMode.Point;
            // Standing large vases reach the canvas bottom. The native chain origin (y=28)
            // leaves four native pixels below the terrain when used as a tilted world billboard.
            // Anchor the base to the ground; small pots and airborne shard origins stay authored.
            float pivotY = pot.Name.StartsWith("large_") ? 0f : 1f - pot.OriginY * scale / texture.height;
            var pivot = new Vector2(pot.OriginX * scale / texture.width, pivotY);
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), pivot,
                RetailTownResidentSpriteView.TownPixelsPerUnit * scale, 0, SpriteMeshType.FullRect);
            sprite.name = pot.Name;
            DecorPotSprites[cacheKey] = sprite;
            return sprite;
        }
    }
}
