using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class KohSpriteView
    {
        private const int HdKohWeaponScale = 4;
        private const int HdStaticWeaponCellSize = 256;
        private const int HdWandMotionCellSize = 128;
        private const float HdKohWeaponPixelsPerUnit = RetailPixelsPerUnit * HdKohWeaponScale;
        // The approved HD body has narrower forearms than the retail silhouette. These native-pixel
        // offsets bring the shield's inner grip onto that forearm without moving weapons or Classic art.
        private static readonly Vector2[] HdShieldForearmOffsets =
        {
            new(-4f, -1f), new(-3f, -1f), new(0f, -1f), new(6f, -1f), new(4f, -1f)
        };

        private Vector2 HdShieldForearmOffset(int facingRow, int octant)
        {
            if (!AssetMode.IsReimagined || !_renderer.sprite || !_reimaginedLocomotionAtlas ||
                _renderer.sprite.texture != _reimaginedLocomotionAtlas) return Vector2.zero;
            var offset = HdShieldForearmOffsets[facingRow];
            if (octant is >= 1 and <= 3) offset.x = -offset.x;
            return offset / RetailPixelsPerUnit;
        }

        private readonly Texture2D[] _hdKohStaticWeaponAtlases = new Texture2D[EquipmentRows + CustomShieldAtlases.Length];
        private readonly bool[] _hdKohStaticWeaponLoadAttempted = new bool[EquipmentRows + CustomShieldAtlases.Length];
        private readonly Sprite[,] _hdKohStaticWeaponFrames = new Sprite[EquipmentRows + CustomShieldAtlases.Length, AtlasRows];
        private readonly Texture2D[] _hdKohWandMotionAtlases = new Texture2D[EquipmentWands];
        private readonly bool[] _hdKohWandMotionLoadAttempted = new bool[EquipmentWands];
        private readonly Sprite[][] _hdKohWandMotionFrames = new Sprite[EquipmentWands][];

        private bool TryGetHdStaticEquipmentFrame(int row, int facingRow, out Sprite sprite)
        {
            sprite = null;
            if (!AssetMode.IsReimagined || (uint)row >= _hdKohStaticWeaponAtlases.Length ||
                (uint)facingRow >= AtlasRows) return false;

            var atlas = _hdKohStaticWeaponAtlases[row];
            if (!atlas)
            {
                if (_hdKohStaticWeaponLoadAttempted[row]) return false;
                _hdKohStaticWeaponLoadAttempted[row] = true;
                string family;
                int subtype;
                if (row < EquipmentSwords) { family = "Sword"; subtype = row + 1; }
                else if (row < EquipmentSwords + EquipmentWands) { family = "WandStatic"; subtype = row - EquipmentSwords + 1; }
                else if (row < EquipmentRows) { family = "Shield"; subtype = row - EquipmentSwords - EquipmentWands + 1; }
                else { family = "CustomShield"; subtype = row - EquipmentRows + 1; }
                atlas = AssetMode.Load<Texture2D>($"Tower/KohWeaponsHD/{family}{subtype:00}");
                if (!atlas || atlas.width != AtlasRows * HdStaticWeaponCellSize ||
                    atlas.height != HdStaticWeaponCellSize) return false;
                _hdKohStaticWeaponAtlases[row] = atlas;
            }

            sprite = _hdKohStaticWeaponFrames[row, facingRow];
            if (!sprite)
            {
                var pivot = new Vector2(0.5f, 11f / CellSize);
                sprite = Sprite.Create(atlas,
                    new Rect(facingRow * HdStaticWeaponCellSize, 0, HdStaticWeaponCellSize, HdStaticWeaponCellSize),
                    pivot, HdKohWeaponPixelsPerUnit, 0, SpriteMeshType.FullRect);
                _hdKohStaticWeaponFrames[row, facingRow] = sprite;
            }
            return true;
        }

        private bool TryGetHdWandMotionFrame(int index, out Sprite sprite)
        {
            sprite = null;
            if (!AssetMode.IsReimagined || (uint)index >= EquipmentWands * AtlasRows * WandPoseColumns ||
                _wandHandOffsets == null || (uint)index >= _wandHandOffsets.Length) return false;

            int subtypeIndex = index / (AtlasRows * WandPoseColumns);
            var atlas = _hdKohWandMotionAtlases[subtypeIndex];
            if (!atlas)
            {
                if (_hdKohWandMotionLoadAttempted[subtypeIndex]) return false;
                _hdKohWandMotionLoadAttempted[subtypeIndex] = true;
                atlas = AssetMode.Load<Texture2D>($"Tower/KohWeaponsHD/WandMotion{subtypeIndex + 1:00}");
                if (!atlas || atlas.width != WandPoseColumns * HdWandMotionCellSize ||
                    atlas.height != AtlasRows * HdWandMotionCellSize) return false;
                _hdKohWandMotionAtlases[subtypeIndex] = atlas;
                _hdKohWandMotionFrames[subtypeIndex] = new Sprite[AtlasRows * WandPoseColumns];
            }

            int localIndex = index % (AtlasRows * WandPoseColumns);
            sprite = _hdKohWandMotionFrames[subtypeIndex][localIndex];
            if (!sprite)
            {
                int row = localIndex / WandPoseColumns;
                int column = localIndex % WandPoseColumns;
                sprite = Sprite.Create(atlas,
                    new Rect(column * HdWandMotionCellSize,
                        (AtlasRows - row - 1) * HdWandMotionCellSize,
                        HdWandMotionCellSize, HdWandMotionCellSize),
                    new Vector2(0.5f, 0.5f),
                    HdKohWeaponPixelsPerUnit, 0, SpriteMeshType.FullRect);
                _hdKohWandMotionFrames[subtypeIndex][localIndex] = sprite;
            }
            return true;
        }

        private static bool IsHdKohWeaponSprite(Sprite sprite) =>
            sprite && Mathf.Approximately(sprite.pixelsPerUnit, HdKohWeaponPixelsPerUnit);

        private void OnHdKohEquipmentStreamReady(string path)
        {
            const string prefix = "Tower/KohWeaponsHD/";
            if (string.IsNullOrEmpty(path) || !path.StartsWith(prefix, System.StringComparison.Ordinal)) return;
            string file = path.Substring(prefix.Length);
            int numberStart = file.Length - 2;
            if (numberStart < 0 || !int.TryParse(file.Substring(numberStart), out int number)) return;
            if (file.StartsWith("Sword", System.StringComparison.Ordinal) && number is >= 1 and <= EquipmentSwords)
                _hdKohStaticWeaponLoadAttempted[number - 1] = false;
            else if (file.StartsWith("WandStatic", System.StringComparison.Ordinal) && number is >= 1 and <= EquipmentWands)
                _hdKohStaticWeaponLoadAttempted[EquipmentSwords + number - 1] = false;
            else if (file.StartsWith("WandMotion", System.StringComparison.Ordinal) && number is >= 1 and <= EquipmentWands)
                _hdKohWandMotionLoadAttempted[number - 1] = false;
        }

        private void ResetHdKohEquipmentCache()
        {
            for (int row = 0; row < _hdKohStaticWeaponFrames.GetLength(0); row++)
            for (int facing = 0; facing < _hdKohStaticWeaponFrames.GetLength(1); facing++)
            {
                var sprite = _hdKohStaticWeaponFrames[row, facing];
                if (sprite) DestroyHdKohWeaponSprite(sprite);
                _hdKohStaticWeaponFrames[row, facing] = null;
            }
            System.Array.Clear(_hdKohStaticWeaponLoadAttempted, 0, _hdKohStaticWeaponLoadAttempted.Length);

            for (int family = 0; family < _hdKohWandMotionFrames.Length; family++)
            {
                var frames = _hdKohWandMotionFrames[family];
                if (frames != null)
                    foreach (var sprite in frames)
                        if (sprite) DestroyHdKohWeaponSprite(sprite);
                _hdKohWandMotionFrames[family] = null;
                _hdKohWandMotionAtlases[family] = null;
                _hdKohWandMotionLoadAttempted[family] = false;
            }

            for (int row = 0; row < _hdKohStaticWeaponAtlases.Length; row++)
                _hdKohStaticWeaponAtlases[row] = null;
        }

        private static void DestroyHdKohWeaponSprite(Sprite sprite)
        {
            if (Application.isPlaying) Destroy(sprite);
            else DestroyImmediate(sprite);
        }

        private bool TryGetHdCustomShieldFrame(int index, int facingRow, out Sprite sprite)
        {
            int row = EquipmentRows + index;
            return TryGetHdStaticEquipmentFrame(row, facingRow, out sprite);
        }
    }
}
