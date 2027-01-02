using System;
using System.Collections.Generic;
using UnityEngine;
using AzureDreamsReimagined.Rendering;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Purchased general-store goods shown like the original (town_map_mod_yorozu_item, field function
    /// 180, called by the house scene modules): every catalog item has a category (first field of its
    /// TOWN.BIN goods record, 0x573E4); the k-th owned item of a category takes the k-th cell of the house
    /// layout table [category 0-9][house rank 0-2] (TOWN.BIN 0x3E802C in the module loaded from 0x3DF000).
    /// In the captured-room frame an object cell is (cell + 8); HomeLayoutPoint then applies the remake's
    /// frame (house 1 is mirrored).
    /// - Sprites (D_800D21B4 chains, animations from D_800D216C / town_item_layout_coordinates /
    ///   D_80089684) stand in the middle of the cell.
    /// - Beds and Carpet 3 replace cells of the room mesh; Carpets 1-2 and the tiger fur lie on top of the
    ///   floor; paintings, scrolls and the poster hang 8 original units in front of their wall.
    /// - Examining a furnishing shows its goods description (box D_800D2238 / D_800D225C) and plays its
    ///   reaction (KohHomeGoodsView). Wallpapers: TownInteriorScene.ApplyHomeWallpaper.
    /// Adaptation: floor overlays are lifted 0.012 cells instead of 8/64 so they do not hide Koh's feet.
    /// Data: Resources/Town/Home/Goods/goods_layout.json (cells) and koh_goods.json
    /// (Tools/extract_koh_home_goods.py).
    /// </summary>
    public sealed partial class TowerGameController
    {
        [Serializable] private sealed class HomeGoodsData { public HomeGoodsItem[] items; public HomeGoodsCell[] cells; }
        [Serializable] private sealed class HomeGoodsItem { public int type, category; public string name; }
        [Serializable] private sealed class HomeGoodsCell { public int category, rank, order, x, y, direction; }

        [Serializable] private sealed class KohGoodsData { public KohGoods[] items; public KohGoodsMesh[] meshes; public KohGoodsCells[] cells; }
        [Serializable] private sealed class KohGoods { public int type; public string name, en, pt; public float[] box; public KohGoodsSprite sprite; }
        [Serializable] private sealed class KohGoodsSprite
        {
            public string texture;
            public int width, height, originX, originY;
            public KohGoodsFrame[] frames;
            public KohHomeGoodsView.Clip[] clips;
        }
        [Serializable] private sealed class KohGoodsFrame { public int x, y; }
        [Serializable] private sealed class KohGoodsMesh { public int rank; public string key; public float[] vertices, uv; }
        [Serializable] private sealed class KohGoodsCells { public int rank, category, order; public int[] vertices; }

        private sealed class HomeFurnishing
        {
            public KohGoods goods;
            public KohHomeGoodsView view;
            public Rect examine; // ground rectangle in the captured-room frame
            public bool hasSolid;
            public Rect solid;   // collider in the remake frame (already mirrored), kept to remove on rebuild
        }

        private const float HomeFloorOverlayLift = 0.012f;
        private const float HomeExamineReach = 0.9f;
        // Free-standing goods that block Koh: table, bonsai, plant, sculpture (Venus), something, fridge, telephone, trophy.
        private static readonly HashSet<int> HomeSolidGoodsTypes = new() { 3, 4, 5, 17, 18, 20, 30, 31 };
        // dir_step_x / dir_step_y: the way a wall piece is offset from its wall, per cell direction.
        private static readonly int[] HomeWallStepX = { 1, 0, -1, 0 };
        private static readonly int[] HomeWallStepY = { 0, 1, 0, -1 };

        private static HomeGoodsData _homeGoods;
        private static KohGoodsData _kohGoods;
        private static readonly Dictionary<string, Sprite[]> HomeGoodsSprites = new();
        private static readonly Dictionary<string, Material> HomeGoodsMaterials = new();
        private readonly List<HomeFurnishing> _homeFurnishings = new();
        private int _homeGoodsRank;

        // GeneralStock id -> original catalog index (TOWN.BIN goods record order).
        private static readonly string[] HomeGoodsCatalogIds =
        {
            "bed", "canopy", "table", "bonsai", "plant", "carpet_1", "carpet_2", "carpet_3", "tiger_fur", "stuffed_deer",
            "wallpaper_1", "wallpaper_2", "wallpaper_3", "painting", "scrolls", "poster", "sculpture", "something", "tv",
            "fridge", "washer", "range", "light", "vest", "jacket", "trousers", "shoes", "aura_bike", "booster",
            "telephone", "trophy",
        };

        private static HomeGoodsData HomeGoods()
        {
            if (_homeGoods != null) return _homeGoods;
            var asset = AssetMode.Load<TextAsset>("Town/Home/Goods/goods_layout");
            _homeGoods = asset ? JsonUtility.FromJson<HomeGoodsData>(asset.text) : new HomeGoodsData();
            return _homeGoods;
        }

        private static KohGoodsData KohGoodsCatalog()
        {
            if (_kohGoods != null) return _kohGoods;
            var asset = AssetMode.Load<TextAsset>("Town/Home/Goods/koh_goods");
            _kohGoods = asset ? JsonUtility.FromJson<KohGoodsData>(asset.text) : new KohGoodsData();
            return _kohGoods;
        }

        /// <summary>Places the owned goods at their original cells. Returns false when the data is missing.</summary>
        private bool ApplyOriginalHomeGoods(int house)
        {
            var layout = HomeGoods();
            var catalog = KohGoodsCatalog();
            if (layout?.items == null || layout.cells == null || catalog?.items == null || catalog.meshes == null) return false;
            int rank = Mathf.Clamp(house, 0, 2);
            ClearHomeFurnishings();
            _homeGoodsRank = rank;
            var replaced = new List<int[]>();
            var used = new Dictionary<int, int>();
            for (int index = 0; index < HomeGoodsCatalogIds.Length && index < layout.items.Length; index++)
            {
                string id = HomeGoodsCatalogIds[index];
                var item = layout.items[index];
                if (item.category < 0 || item.category > 9) continue; // wallpapers, clothes, bike: not placed
                int copies = HomeDecorationCopies(id, GeneralStoreOwned(id));
                for (int copy = 0; copy < copies; copy++)
                {
                    used.TryGetValue(item.category, out int order);
                    var cell = Array.Find(layout.cells, c => c.category == item.category && c.rank == rank && c.order == order);
                    if (cell == null) break; // this house has no more room for the category
                    used[item.category] = order + 1;
                    var goods = Array.Find(catalog.items, g => g.type == item.type);
                    if (goods == null || !PlaceHomeGoods(rank, goods, cell)) continue;
                    // The plain bed only changes the first house, so only placed meshes hide room cells.
                    var cells = catalog.cells == null ? null : Array.Find(catalog.cells,
                        c => c.rank == rank && c.category == item.category && c.order == order);
                    if (cells != null && goods.type is 1 or 2 or 8) replaced.Add(cells.vertices);
                }
            }
            if (_interior) _interior.HideCapturedVertices(replaced);
            return true;
        }

        private bool PlaceHomeGoods(int rank, KohGoods goods, HomeGoodsCell cell)
        {
            var corner = new Vector3(cell.x + 8f, 0f, cell.y + 8f);
            float overlay = HomeFloorOverlayLift + cell.order * 0.002f;
            switch (goods.type)
            {
                case 1: return CreateHomeGoodsMesh(rank, goods, corner, 0, -1f, "bed");
                case 2: return CreateHomeGoodsMesh(rank, goods, corner, 0, -1f, "canopy");
                case 6: return CreateHomeGoodsMesh(rank, goods, corner, 0, overlay, "carpet_1");
                case 7: return CreateHomeGoodsMesh(rank, goods, corner, 0, overlay, "carpet_2");
                case 8: return CreateHomeGoodsMesh(rank, goods, corner, 0, -1f, "carpet_3");
                case 9:
                    // Fur (mesh) and head (sprite, 256 / 352 original units into the rug); the head is examined.
                    return CreateHomeGoodsMesh(rank, null, corner, 0, overlay, "tiger_fur") &&
                        CreateHomeGoodsSprite(rank, goods, corner + new Vector3(4f, 0f, 5.5f));
                case 14:
                case 15:
                case 16:
                    int direction = cell.direction & 3;
                    var wall = corner + new Vector3(direction < 2 ? 1f : 0f, 0f, direction == 1 ? 1f : 0f);
                    wall.x -= HomeWallStepY[direction] / 8f;
                    wall.z += HomeWallStepX[direction] / 8f;
                    return goods.type == 14
                        ? CreateHomeGoodsMesh(rank, goods, wall, direction, -1f, "painting", "painting_alt")
                        : CreateHomeGoodsMesh(rank, goods, wall, direction, -1f, goods.type == 15 ? "scrolls" : "poster");
                default:
                    return CreateHomeGoodsSprite(rank, goods, corner + new Vector3(0.5f, 0f, 0.5f));
            }
        }

        private bool CreateHomeGoodsSprite(int rank, KohGoods goods, Vector3 anchor)
        {
            var art = goods.sprite;
            var frames = HomeGoodsFrames(art);
            if (frames == null) return false;
            var point = HomeLayoutPoint(rank, anchor);
            float floor = RetailTownHeight(new Vector3(Mathf.Floor(point.x), 0f, Mathf.Floor(point.z)));
            point.y = floor > 0f && floor < 2f ? floor : 0f;
            var root = CreateHomeGoodsRoot(goods.name, point);
            var spriteRenderer = root.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = frames[0];
            root.AddComponent<CameraFacingSprite>();
            root.AddComponent<ActorSpriteDepth>();
            if (root.TryGetComponent<ActorGroundShadow>(out var shadow))
            {
                shadow.ContactOverride = true; // the original draws no shadow under furniture
                Destroy(shadow);
            }
            var view = root.AddComponent<KohHomeGoodsView>();
            float below = Mathf.Max(0, art.height - art.originY) / RetailTownResidentSpriteView.TownPixelsPerUnit;
            view.ShowSprite(spriteRenderer, frames, art.clips, below);
            RefreshFurniture(view,goods.type);
            if (goods.type == 17) RefreshVenus(view);
            AddHomeFurnishing(goods, view, anchor);
            return true;
        }

        /// <param name="goods">Item examined at this mesh; null for a part that cannot be examined.</param>
        /// <param name="lift">Replaces the original height of a floor overlay; negative keeps it.</param>
        private bool CreateHomeGoodsMesh(int rank, KohGoods goods, Vector3 anchor, int quarterTurns, float lift,
            params string[] keys)
        {
            var wallpaper = TownSaveVariables.GetString(HomeWallpaperKey);
            var material = HomeGoodsMaterial(rank, wallpaper);
            if (!material) return false;
            var meshes = new List<Mesh>();
            var origin = HomeLayoutPoint(rank, anchor);
            var turn = Quaternion.Euler(0f, -90f * quarterTurns, 0f); // original: x' = x cos - y sin
            foreach (var key in keys)
            {
                var data = Array.Find(KohGoodsCatalog().meshes, m => m.rank == rank && m.key == key);
                if (data?.vertices == null || data.uv == null) continue;
                var vertices = new Vector3[data.vertices.Length / 3];
                var uv = new Vector2[vertices.Length];
                var triangles = new int[vertices.Length / 4 * 6];
                for (int i = 0; i < vertices.Length; i++)
                {
                    var local = new Vector3(data.vertices[i * 3], data.vertices[i * 3 + 1], data.vertices[i * 3 + 2]);
                    if (lift >= 0f) local.y = lift;
                    vertices[i] = HomeLayoutPoint(rank, anchor + turn * local) - origin;
                    uv[i] = new Vector2(data.uv[i * 2], data.uv[i * 2 + 1]);
                }
                for (int quad = 0; quad < vertices.Length / 4; quad++)
                {
                    int v = quad * 4, t = quad * 6;
                    triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2;
                    triangles[t + 3] = v + 2; triangles[t + 4] = v + 1; triangles[t + 5] = v + 3;
                }
                var mesh = new Mesh { name = "Koh home " + key, vertices = vertices, uv = uv, triangles = triangles };
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                meshes.Add(mesh);
            }
            if (meshes.Count == 0) return false;
            var root = CreateHomeGoodsRoot(goods != null ? goods.name : keys[0], origin);
            var filter = root.AddComponent<MeshFilter>();
            root.AddComponent<MeshRenderer>().sharedMaterial = material;
            var view = root.AddComponent<KohHomeGoodsView>();
            view.ShowMeshes(filter, meshes.ToArray());
            view.Decoration=goods?.type ?? (keys[0]=="tiger_fur" ? 9 : 0);
            view.WallNormal=new Vector3((rank==0 ? 1 : -1)*HomeWallStepY[quarterTurns],0,HomeWallStepX[quarterTurns]);
            RefreshFurniture(view,view.Decoration);
            AddHomeFurnishing(goods, view, anchor);
            return true;
        }

        private GameObject CreateHomeGoodsRoot(string displayName, Vector3 position)
        {
            var root = new GameObject("Koh home purchase — " + displayName);
            root.transform.SetParent(transform, false);
            root.transform.position = position;
            _generated.Add(root);
            return root;
        }

        private void AddHomeFurnishing(KohGoods goods, KohHomeGoodsView view, Vector3 anchor)
        {
            // Every created object is remembered so it can be rebuilt; only goods with a box answer.
            var box = goods?.box;
            var furnishing = new HomeFurnishing
            {
                view = view,
                goods = box != null && box.Length == 6 ? goods : null,
                examine = box != null && box.Length == 6 ? new Rect(anchor.x + box[0], anchor.z + box[1], box[3], box[4]) : default,
            };
            if (goods != null && view && view.GetComponent<SpriteRenderer>() && box != null && box.Length == 6
                && HomeSolidGoodsTypes.Contains(goods.type))
            {
                // Same footprint as the examine box, mirrored like the sprite (house 1 is mirrored by HomeLayoutPoint).
                var a = HomeLayoutPoint(_homeGoodsRank, new Vector3(furnishing.examine.xMin, 0f, furnishing.examine.yMin));
                var b = HomeLayoutPoint(_homeGoodsRank, new Vector3(furnishing.examine.xMax, 0f, furnishing.examine.yMax));
                furnishing.solid = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z));
                furnishing.hasSolid = true;
                AddTownBuilding(furnishing.solid);
            }
            _homeFurnishings.Add(furnishing);
        }

        private void ClearHomeFurnishings()
        {
            foreach (var furnishing in _homeFurnishings)
            {
                if (furnishing.hasSolid) RemoveTownBuilding(furnishing.solid);
                if (!furnishing.view) continue;
                _generated.Remove(furnishing.view.gameObject);
                Destroy(furnishing.view.gameObject);
            }
            _homeFurnishings.Clear();
        }

        /// <summary>Examines the furnishing Koh is facing: original description plus the object's reaction.</summary>
        private bool TryExamineHomeGoods()
        {
            int house = HouseIndex;
            if (house < 0 || _townJumpHeight > TownGroundTolerance) return false;
            var point = HomeLayoutPoint(house, _player.transform.position); // the mirroring is its own inverse
            var position = new Vector2(point.x, point.z);
            var facing = new Vector2(house == 0 ? -_townFacing.x : _townFacing.x, _townFacing.y).normalized;
            HomeFurnishing nearest = null;
            float best = HomeExamineReach * HomeExamineReach;
            foreach (var furnishing in _homeFurnishings)
            {
                if (furnishing.goods == null || !furnishing.view) continue;
                var area = furnishing.examine;
                var edge = new Vector2(Mathf.Clamp(position.x, area.xMin, area.xMax), Mathf.Clamp(position.y, area.yMin, area.yMax));
                float distance = (edge - position).sqrMagnitude;
                if (distance > best) continue;
                var toward = distance > 0.01f ? edge - position : area.center - position;
                if (Vector2.Dot(toward.normalized, facing) < 0.35f) continue;
                best = distance;
                nearest = furnishing;
            }
            if (nearest == null) return false;
            nearest.view.Examine(nearest.goods.type);
            _townObjectDialogueOpen = true;
            ShowTownDialogue("Koh", T(nearest.goods.en, nearest.goods.pt).Replace('\n', ' '), null);
            _rowanOfferPending = false;
            if (_townFlow) _townFlow.State.TrySet(TownGameState.State.TownDialogue);
            return true;
        }

        private static Sprite[] HomeGoodsFrames(KohGoodsSprite art)
        {
            if (art == null || string.IsNullOrEmpty(art.texture) || art.frames == null || art.frames.Length == 0) return null;
            string path = "Town/Home/Goods/" + art.texture;
            string cacheKey = path + "|" + AssetMode.Current;
            if (HomeGoodsSprites.TryGetValue(cacheKey, out var cached) && cached != null && cached.Length > 0 && cached[0]) return cached;
            var texture = AssetMode.Load<Texture2D>(path);
            if (!texture) return null;
            // goods_18 is packed (Tools/pack_sheets.py): the cell field holds the scale.
            var pack = ResidentAtlasPack.Load(path, texture);
            if (pack != null && pack.Frames.Length != art.frames.Length) pack = null;
            int scale = pack != null ? pack.Cell : HomeGoodsScale(art, texture);
            var pivot = new Vector2(art.originX / (float)art.width, 1f - art.originY / (float)art.height);
            var frames = new Sprite[art.frames.Length];
            for (int i = 0; i < frames.Length; i++)
            {
                var area = new Rect(art.frames[i].x * scale, texture.height - (art.frames[i].y + art.height) * scale,
                    art.width * scale, art.height * scale);
                frames[i] = ResidentAtlasPack.Cut(texture, pack, i, area, pivot, RetailTownResidentSpriteView.TownPixelsPerUnit * scale);
                frames[i].name = art.texture + " " + i;
            }
            HomeGoodsSprites[cacheKey] = frames;
            return frames;
        }

        /// <summary>Texture atlas of the house's mesh goods; beds include wall pieces, so it follows the wallpaper.</summary>
        private static Material HomeGoodsMaterial(int rank, string wallpaper)
        {
            string atlas = $"home_meshes_h{rank + 1}";
            // Koh's second house has one native wall set; wallpaper variants only exist for houses 1 and 3.
            int paper = rank == 1 ? 0 : wallpaper switch { "wallpaper_1" => 1, "wallpaper_2" => 2, "wallpaper_3" => 3, _ => 0 };
            string name = paper > 0 ? $"{atlas}_wp{paper}" : atlas;
            string cacheKey = name + "|" + AssetMode.Current;
            if (HomeGoodsMaterials.TryGetValue(cacheKey, out var cached) && cached) return cached;
            var texture = AssetMode.Load<Texture2D>("Town/Home/Goods/" + name);
            if (!texture) texture = AssetMode.Load<Texture2D>("Town/Home/Goods/" + atlas); // house 2 keeps its walls
            var shader = Shader.Find("AzureDreams/TownCaptured"); // alpha cut-out, used by the captured rooms
            if (!texture || !shader) return null;
            var material = new Material(shader) { name = name, mainTexture = texture };
            HomeGoodsMaterials[cacheKey] = material;
            return material;
        }
    }
}
