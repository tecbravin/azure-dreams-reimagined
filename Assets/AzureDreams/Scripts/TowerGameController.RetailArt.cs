using System.Collections.Generic;
using UnityEngine;
using AzureDreamsReimagined.Rendering;
using CoreItem = AzureDreams.Core.DungeonItemEntry;
using Items = AzureDreams.Core.ItemSystem;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        [SerializeField] private Sprite[] _groundItemSprites;
        private const float WorldItemScale = 1.8f;
        private const float WorldItemHeight = 0.18f * WorldItemScale;
        private Dictionary<string, Sprite> _itemSpritesByName;
        private const int GroundIconColumns = 16;
        private const int GroundIconRows = 3; // slots 0-47; the sheet had five empty rows below (Tools/extract_tower_item_sprites.py)
        private const int RedCollarIconSlot = 16;
        private const int BlueCollarIconSlot = 17;
        private static byte[] _groundIconSlots;
        private static Texture2D _groundIconAtlas;
        private Sprite _musicBoxInventorySprite;
        private Sprite _dumplingsInventorySprite;
        private static Texture2D _retailHudFrames;
        private GUIStyle _hpStyle;
        private static readonly Sprite[] GroundIcons = new Sprite[GroundIconColumns * GroundIconRows];
        // Slots in GroundItemMap, ordered by the NTSC icon descriptors.
        private static readonly string[] GroundIconNames =
        {
            null, "herb", "red_fruit", "seed", "ball", "scroll", "crystal", "bell",
            "sand", "gold_coin", "silver_coin", "glasses", "loupe", "sword", "wand", "shield",
            "red_collar", "blue_collar", "pot", "water_medal", "chest", "dumplings", "troll_sword", "troll_hammer",
            "troll_bow_gun", "gift_box", "koh_head", "bronze_coin", "roses", "blue_cape", "meat", "blue_fruit", "duck"
        };

        private Sprite ItemDisplaySprite(CoreItem item) => ItemDisplaySprite(item.Kind, item.Subtype);

        private Sprite ItemDisplaySprite(int kind, int subtype) => ResolveItemDisplaySprite(kind, subtype, true);

        private Sprite ResolveItemDisplaySprite(int kind, int subtype, bool allowRedesigned)
        {
            if (kind == Items.Kind.Wand && subtype == ArchmageWandSubtype && ArchmageWandIcon() is { } archmage && archmage)
                return archmage;
            if (kind == QuestItemKind && subtype == OctopusDumplingId)
            {
                var redesigned = allowRedesigned ? ReimaginedItemSprite("dumplings") : null;
                if (redesigned) return redesigned;
                if (!_dumplingsInventorySprite && AssetMode.Load<Texture2D>("Tower/Dumplings") is { } dumplings)
                    _dumplingsInventorySprite = CreateInventoryIconSprite(dumplings, "Tower/Dumplings");
                if (_dumplingsInventorySprite) return _dumplingsInventorySprite;
            }
            if (kind == 13 && subtype == 4)
            {
                if (!_musicBoxInventorySprite && AssetMode.Load<Texture2D>("Tower/MusicBox") is { } box)
                    _musicBoxInventorySprite = CreateInventoryIconSprite(box, "Tower/MusicBox");
                if (_musicBoxInventorySprite) return _musicBoxInventorySprite;
            }
            if (kind == Items.Kind.Herb && subtype is ShopMedicinalHerbSubtype or BundledHerbsSubtype or TowerBundledHerbsSubtype) subtype = 1;
            int slot = GroundIconSlot(kind, subtype);
            string name = ItemIconName(kind, subtype, slot);
            var supplied = name == null ? null : allowRedesigned ? SuppliedItemSprite(name) : OriginalSuppliedItemSprite(name);
            return supplied ? supplied : RetailGroundItemSprite(slot);
        }

        private static Sprite CreateInventoryIconSprite(Texture2D texture, string resourcePath)
        {
            if (!texture) return null;
            var native = AssetMode.LoadLocal<Texture2D>(resourcePath);
            float scale = native ? texture.width / (float)native.width : 1f;
            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f),
                16f * scale, 0, SpriteMeshType.FullRect);
        }

        private void ReleaseMusicBoxInventorySprite() => ReleaseInventorySprite(ref _musicBoxInventorySprite);
        private void ReleaseDumplingsInventorySprite() => ReleaseInventorySprite(ref _dumplingsInventorySprite);
        private static void ReleaseInventorySprite(ref Sprite sprite)
        {
            if (!sprite) return;
            if (Application.isPlaying) Destroy(sprite);
            else DestroyImmediate(sprite);
            sprite = null;
        }

        private static string ItemIconName(int kind, int subtype, int slot)
        {
            string name = kind switch
            {
                Items.Kind.Egg => "egg",
                Items.Kind.Trap => "trap",
                _ => InventoryText.IconName(kind, subtype)
            };
            // The colour of the newer orbs would tell what an unidentified one is.
            if (kind == Items.Kind.Ball && SecondTowerItems.IsUnknown(kind, subtype)) return "ball";
            // No Archmage Wand art exists yet: it uses the common wand picture (floor, bag and shops).
            if (name == "archmage_wand") return "wand";
            return string.IsNullOrEmpty(name) && slot < GroundIconNames.Length ? GroundIconNames[slot] : name;
        }

        private Sprite SuppliedItemSprite(string name)
        {
            var redesigned = ReimaginedItemSprite(name);
            return redesigned ? redesigned : OriginalSuppliedItemSprite(name);
        }

        private Sprite OriginalSuppliedItemSprite(string name)
        {
            if (_itemSpritesByName == null)
            {
                _itemSpritesByName = new Dictionary<string, Sprite>();
                if (_groundItemSprites != null)
                    foreach (var sprite in _groundItemSprites)
                    {
                        if (!sprite) continue;
                        _itemSpritesByName.TryAdd(sprite.name, sprite);
                        if (sprite.texture) _itemSpritesByName.TryAdd(sprite.texture.name, sprite);
                    }
            }
            return _itemSpritesByName.TryGetValue(name, out var itemSprite) ? itemSprite : null;
        }

        private static int GroundIconSlot(int kind, int subtype)
        {
            if (_groundIconSlots == null || _groundIconSlots.Length == 0)
            {
                var map = AssetMode.Load<TextAsset>("Tower/GroundItemMap");
                if (map) _groundIconSlots = map.bytes;
            }
            if (_groundIconSlots == null) return 0;
            if (kind == Items.Kind.Wand && subtype == ArchmageWandSubtype) subtype = Items.Id.TrainedWand;
            int key = kind * 256 + subtype;
            return key >= 0 && key < _groundIconSlots.Length ? _groundIconSlots[key] : 0;
        }

        private static Sprite RetailGroundItemSprite(int slot)
        {
            if (slot == 0 || slot >= GroundIcons.Length) return null;
            if (GroundIcons[slot]) return GroundIcons[slot];

            if (!_groundIconAtlas) _groundIconAtlas = AssetMode.Load<Texture2D>("Tower/GroundItemIcons");
            if (!_groundIconAtlas) return null;
            float cellWidth = _groundIconAtlas.width / (float)GroundIconColumns;
            float cellHeight = _groundIconAtlas.height / (float)GroundIconRows;
            var rect = new Rect(slot % GroundIconColumns * cellWidth,
                _groundIconAtlas.height - (slot / GroundIconColumns + 1) * cellHeight, cellWidth, cellHeight);
            return GroundIcons[slot] = Sprite.Create(_groundIconAtlas, rect, new Vector2(0.5f, 0.5f),
                cellWidth, 0, SpriteMeshType.FullRect);
        }

        /// <summary>Eggs, quest items (kind 0x0D) and the rare drops (Bow Gun, Dark/Holy Sword, Trained Wand, Roche, ...) get a glow (Reimagined).</summary>
        private static bool HasGroundItemHalo(CoreItem item) =>
            item.Kind == MonsterEgg.Kind || item.Kind == QuestItemKind ||
            (item.Kind == Items.Kind.Sword && item.Subtype is 15 or DarkSword or 10) ||
            (item.Kind == Items.Kind.Shield && item.Subtype == DarkShield) ||
            (item.Kind == Items.Kind.Wand && item.Subtype is 2 or ArchmageWandSubtype) ||
            (item.Kind == Items.Kind.Fruit && item.Subtype == 7);

        private static Color GroundHaloColor(CoreItem item)
        {
            if (IsBlueCollar(item)) return new Color(.25f, .65f, 1f, .68f);
            if (item.Kind == MonsterEgg.Kind) return new Color(1f, .93f, .62f, .60f);
            if (item.Kind == QuestItemKind) return new Color(.30f, 1f, .88f, .64f);
            if (item.Kind == Items.Kind.Fruit) return new Color(.97f, .46f, .84f, .60f);
            return new Color(1f, .65f, .18f, .62f);
        }

        private GameObject CreateGroundItemView(Vector2Int cell, CoreItem item)
        {
            var view = CreateGroundItemViewCore(cell, item);
            if (view && AssetMode.IsReimagined && (HasGroundItemHalo(item) || IsBlueCollar(item)))
            {
                bool egg = item.Kind == MonsterEgg.Kind;
                GlowHalo.Attach(view.transform, GroundHaloColor(item), egg ? 1.1f : .9f,
                    bright: true);
            }
            return view;
        }

        private GameObject CreateGroundItemViewCore(Vector2Int cell, CoreItem item)
        {
            const float groundEggScale = 1.5f;
            float sizeMultiplier = item.Kind == MonsterEgg.Kind ? groundEggScale : 1f;
            int subtype = item.Kind == Items.Kind.Herb && item.Subtype is ShopMedicinalHerbSubtype or BundledHerbsSubtype or TowerBundledHerbsSubtype ? 1 : item.Subtype;
            string iconName = ItemIconName(item.Kind, subtype, GroundIconSlot(item.Kind, subtype));
            if (item.Kind == MonsterEgg.Kind)
            {
                var egg = CreateEggView(cell, item, WorldItemHeight + TowerGroundY(cell));
                if (egg)
                {
                    egg.transform.localScale *= sizeMultiplier;
                    BindGroundItemIcon(egg, iconName);
                    return egg;
                }
            }
            var sprite = ResolveItemDisplaySprite(item.Kind, subtype, false);
            if (!sprite)
            {
                var marker = CreateItemMarker(cell, "Tower Item", PrimitiveType.Sphere);
                marker.transform.localScale *= sizeMultiplier;
                BindGroundItemIcon(marker, iconName, 0.32f * WorldItemScale * sizeMultiplier);
                return marker;
            }

            var view = new GameObject($"Tower Item - {item.Kind:X2}:{item.Subtype:X2}");
            view.transform.SetParent(transform, false);
            view.transform.position = new Vector3(cell.x, WorldItemHeight + TowerGroundY(cell), cell.y);
            view.AddComponent<SpriteRenderer>().sprite = sprite;
            view.transform.localScale = Vector3.one * (0.32f * WorldItemScale * sizeMultiplier / Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y));
            view.AddComponent<CameraFacingSprite>();
            _generated.Add(view);
            BindGroundItemIcon(view, iconName);
            return view;
        }

        private GameObject CreateItemMarker(Vector2Int cell, string name, PrimitiveType shape) =>
            CreateMarker(cell, name, _accentMaterial, shape, 0.28f * WorldItemScale, WorldItemHeight);

        private static bool HasRetailHudFrames
        {
            get
            {
                if (!_retailHudFrames) _retailHudFrames = AssetMode.Load<Texture2D>("Tower/RetailHudFrames");
                // Four of the six original 128-square bands: 0, 1, 2 and 5 (stored as 3). Nothing drew 3 and 4.
                return _retailHudFrames && _retailHudFrames.width >= 128 &&
                    _retailHudFrames.height == _retailHudFrames.width * 4;
            }
        }

        private static void DrawFramePart(Rect destination, int band, float x, float y, float width,
            float height, bool flipX = false)
        {
            const float atlasWidth = 128f, atlasHeight = 512f;
            // Stay inside the slice when using bilinear filtering on neighboring pieces.
            float insetX = Mathf.Min(width * 0.25f, atlasWidth / (2f * _retailHudFrames.width));
            float insetY = Mathf.Min(height * 0.25f, atlasHeight / (2f * _retailHudFrames.height));
            var uv = new Rect((flipX ? x + width - insetX : x + insetX) / atlasWidth,
                1f - (band * 128f + y + height - insetY) / atlasHeight,
                (flipX ? -1f : 1f) * (width - insetX * 2f) / atlasWidth,
                (height - insetY * 2f) / atlasHeight);
            GUI.DrawTextureWithTexCoords(destination, _retailHudFrames, uv);
        }

        private static void DrawRetailHudPlaque(Rect rect)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!HasRetailHudFrames)
            {
                DrawHudPanel(rect);
                return;
            }
            DrawHudFill(new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, rect.height - 6f),
                new Color(0.015f, 0.045f, 0.15f, 0.96f));
            const float cap = 12f;
            DrawFramePart(new Rect(rect.x, rect.y, cap, rect.height), 3, 34, 32, 8, 16);
            DrawFramePart(new Rect(rect.x + cap, rect.y, rect.width - cap * 2f, rect.height), 3, 44, 32, 48, 16);
            DrawFramePart(new Rect(rect.xMax - cap, rect.y, cap, rect.height), 3, 34, 32, 8, 16, flipX: true);
        }

        private GUIStyle _compactGoldStyle;
        private float _compactGoldWidth;
        private string _compactGoldCachedText;

        private void DrawRetailTowerHud(float width, float height)
        {
            DrawPartyVitalsHud(width);
            var matrix = GUI.matrix;
            float safeBottomY = matrix.m11 > 0.001f ? (Screen.height - Screen.safeArea.yMin - matrix.m13) / matrix.m11 : height;
            float footerY = Mathf.Min(height, safeBottomY) - 43f;
            if (_compactGoldStyle == null)
                _compactGoldStyle = new GUIStyle(_bodyStyle) { padding = new RectOffset(), margin = new RectOffset(), wordWrap = false };
            string lootText = HudLootText();
            if (_compactGoldCachedText != lootText || _compactGoldWidth <= 0f)
            {
                _compactGoldCachedText = lootText;
                _compactGoldWidth = Mathf.Max(96f, Mathf.Ceil(CachedTextSize(_compactGoldStyle, lootText).x) + 34f);
            }
            float goldWidth = _compactGoldWidth;
            float groupWidth = 74f + 6f + goldWidth;
            float groupX = (width - groupWidth) * .5f;
            // The footer stays centered when the virtual controls switch handedness.
            var floor = new Rect(groupX, footerY, 74f, 35f);
            var gold = new Rect(floor.xMax + 6f, footerY, goldWidth, 35f);
            DrawRetailHudPlaque(floor);
            if (Event.current.type == EventType.Repaint)
                DrawFloorHudText(new Rect(floor.x + 12f, floor.y, 55f, floor.height));
            DrawRetailHudPlaque(gold);
            if (!_mobileControls || !OnScreenButtonsEnabled)
                DrawCornerSettingsButton(new Rect(gold.xMax + 8f, footerY - 17.5f, 52.5f, 52.5f), HudCoveredByMenu);
            if (Event.current.type == EventType.Repaint)
            {
                LoadCornerHudIcons();
                if (_hudGoldIcon)
                    GUI.DrawTexture(new Rect(gold.x + 6f, gold.center.y - 9f, 18f, 18f), _hudGoldIcon, ScaleMode.ScaleToFit, true);
                DrawInventoryFittedText(new Rect(gold.x + 27f, gold.y, gold.width - 30f, gold.height), lootText, _compactGoldStyle);
            }
        }

        private static void DrawTowerHpFill(Rect gauge, float fraction, Color color)
        {
            if (fraction <= 0f) return;
            var fill = new Rect(gauge.x + 2f, gauge.y + 2f, (gauge.width - 4f) * fraction, gauge.height - 4f);
            DrawHudFill(fill, color);
            DrawHudFill(new Rect(fill.x, fill.y, fill.width, 2f), Color.Lerp(color, Color.white, 0.35f));
            DrawHudFill(new Rect(fill.x, fill.yMax - 1f, fill.width, 1f), color * new Color(0.6f, 0.6f, 0.6f, 1f));
        }

        private static void DrawDialogueFrame(Rect rect, bool dialoguePole = false, bool pageCorner = false)
        {
            if (Event.current.type != EventType.Repaint || rect.width <= 0f || rect.height <= 0f) return;
            if (MobileControlsOverlay.CollectMenuCover) MobileControlsOverlay.AddMenuCover(MobileGuiScreenRect(rect));
            if (HasRetailHudFrames)
            {
                DrawHudFill(rect, WindowDesignSystem.Background);
                const float corner = 10f;
                const float edge = 8f;
                DrawFramePart(new Rect(rect.x, rect.y - edge * 0.5f, rect.width, edge), 2, 0, 112, 128, 8);
                DrawFramePart(new Rect(rect.x, rect.yMax - edge * 0.5f, rect.width, edge), 2, 0, 120, 128, 8);
                DrawFramePart(new Rect(rect.x - edge * 0.5f, rect.y, edge, rect.height), 2, 0, 48, 8, 64);
                DrawFramePart(new Rect(rect.xMax - edge * 0.5f, rect.y, edge, rect.height), 2, 0, 48, 8, 64, flipX: true);
                for (int i = 0; i < 4; i++)
                {
                    float x = (i & 1) == 0 ? rect.x : rect.xMax;
                    float y = i < 2 ? rect.y : rect.yMax;
                    DrawFramePart(new Rect(x - corner * 0.5f, y - corner * 0.5f, corner, corner),
                        2, 16 + (i & 1) * 8, 32 + (i / 2) * 8, 8, 8);
                }
                if (dialoguePole)
                {
                    float x = rect.x - 23f;
                    DrawFramePart(new Rect(x + 6f, rect.y - 11f, 8f, rect.height + 26f), 1, 120, 0, 8, 112);
                    DrawFramePart(new Rect(x, rect.y - 12f, 20f, 20f), 0, 0, 0, 16, 16);
                    DrawFramePart(new Rect(x, rect.yMax - 10f, 20f, 20f), 0, 0, 16, 16, 16);
                }
                if (pageCorner) DrawWindowPageCorner(rect);
                return;
            }
            DrawFlatHudPanel(rect);
            var bronze = new Color(0.49f, 0.28f, 0.10f);
            var gold = new Color(0.93f, 0.78f, 0.42f);
            var light = new Color(1f, 0.94f, 0.70f);
            DrawHudFill(new Rect(rect.x - 4f, rect.y, 4f, rect.height), bronze);
            DrawHudFill(new Rect(rect.x - 4f, rect.y, 1f, rect.height), gold);
            for (int corner = 0; corner < 4; corner++)
            {
                float x = (corner & 1) == 0 ? rect.x : rect.xMax;
                float y = corner < 2 ? rect.y : rect.yMax;
                DrawHudFill(new Rect(x - 4f, y - 4f, 8f, 8f), bronze);
                DrawHudFill(new Rect(x - 3f, y - 3f, 6f, 6f), gold);
                DrawHudFill(new Rect(x - 2f, y - 2f, 2f, 2f), light);
            }
            if (pageCorner) DrawWindowPageCorner(rect);
        }
    }
}
