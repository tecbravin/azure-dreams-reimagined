using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class KohSpriteView
    {
        // KohLocomotion: right glove XY and left wrist ZW in 192px cells, top-left origin.
        // Rows start facing down and turn towards screen left. Idle, then eight walk poses.
        // Hidden hands follow the forearm behind the torso. Right-facing poses swap near hands.
        private static readonly Vector4[,] TowerGloves =
        {
            { new(81, 113, 112, 111), new(77, 116, 114, 115), new(78, 119, 115, 114), new(78, 116, 114, 115), new(79, 113, 111, 111), new(77, 116, 114, 116), new(76, 115, 114, 118), new(78, 113, 112, 117), new(79, 110, 113, 114) },
            { new(81, 113, 108, 113), new(85, 111, 104, 117), new(81, 119, 110, 117), new(79, 116, 114, 116), new(74, 110, 118, 113), new(78, 114, 114, 115), new(81, 111, 113, 117), new(85, 118, 106, 117), new(88, 113, 96, 114) },
            { new(89, 111, 101, 112), new(98, 111, 92, 116), new(90, 111, 106, 117), new(82, 109, 108, 117), new(78, 101, 115, 116), new(83, 108, 105, 116), new(93, 112, 101, 117), new(102, 114, 87, 113), new(108, 115, 82, 108) },
            { new(113, 108, 82, 109), new(116, 114, 75, 111), new(111, 110, 85, 119), new(105, 108, 87, 119), new(97, 103, 91, 114), new(105, 107, 88, 115), new(111, 111, 85, 120), new(120, 111, 79, 112), new(121, 116, 72, 107) },
            { new(118, 109, 75, 107), new(115, 115, 75, 106), new(115, 109, 76, 105), new(116, 104, 79, 111), new(118, 101, 83, 111), new(117, 104, 79, 112), new(121, 108, 79, 110), new(118, 114, 78, 106), new(115, 115, 79, 101) },
            { new(109, 110, 79, 108), new(117, 113, 76, 110), new(106, 120, 80, 111), new(106, 118, 86, 108), new(101, 115, 95, 101), new(105, 115, 86, 107), new(108, 121, 81, 111), new(114, 113, 72, 111), new(120, 110, 70, 116) },
            { new(93, 114, 104, 110), new(104, 120, 91, 111), new(84, 120, 101, 111), new(83, 121, 110, 110), new(76, 120, 113, 101), new(85, 121, 108, 108), new(92, 122, 100, 112), new(107, 117, 90, 114), new(111, 112, 85, 115) },
            { new(85, 116, 110, 112), new(88, 121, 108, 109), new(81, 123, 111, 116), new(78, 120, 112, 114), new(74, 114, 117, 108), new(77, 119, 113, 112), new(80, 121, 111, 110), new(87, 121, 107, 115), new(96, 117, 105, 111) },
        };

        // Grip points in the 4x equipment sheets. Motion wands change angle with each step.
        private static readonly Vector2[] SwordGrip = { new(99, 152), new(101, 153), new(117, 148), new(138, 148), new(159, 156) };
        private static readonly Vector2[] ShieldGrip = { new(172, 140), new(163, 146), new(134, 151), new(101, 145), new(89, 138) };
        private static readonly Vector2[,] WandGrip =
        {
            { new(28, 38), new(31, 35), new(28, 38), new(27, 34), new(23, 26), new(27, 34), new(28, 38), new(31, 35), new(33, 37) },
            { new(48, 34), new(48, 38), new(48, 34), new(48, 35), new(45, 33), new(48, 35), new(48, 34), new(48, 38), new(45, 40) },
            { new(51, 35), new(50, 37), new(51, 35), new(48, 35), new(44, 58), new(48, 30), new(51, 35), new(50, 37), new(46, 36) },
            { new(30, 29), new(31, 33), new(30, 29), new(30, 59), new(29, 57), new(30, 59), new(30, 29), new(31, 33), new(31, 35) },
            { new(37, 31), new(39, 35), new(37, 31), new(37, 60), new(35, 56), new(37, 60), new(37, 31), new(39, 35), new(39, 35) },
        };

        private bool PlaceTowerEquipment(SpriteRenderer hand, bool shield, bool wand, int octant, int facingRow)
        {
            int column = _locomotionPoseIndex % AtlasColumns;
            if (_inTown || _reimaginedLocomotionLayout?.rows != 8 || !UsesReimaginedGait) return false;
            bool hop = ShowsHdHop(octant);
            if (!hop && (uint)column > FramesPerCycle) return false;

            int row = _reimaginedLocomotionLayout.rowByOctant[octant];
            if (_renderer.sprite != _reimaginedLocomotionFrames[row * AtlasColumns + column]) return false;
            var pose = hop ? HopGlove(row) : TowerGloves[row, column];
            var point = shield ? new Vector2(pose.z, pose.w) : new Vector2(pose.x, pose.y);
            point.y = _reimaginedLocomotionLayout.cellSize - point.y;
            var glove = (point - Rendering.SpriteCells.Pivot(_renderer.sprite)) / _renderer.sprite.pixelsPerUnit;

            var grip = shield ? ShieldGrip[facingRow] : wand ? WandGrip[facingRow, hop ? 0 : column] : SwordGrip[facingRow];
            grip.y = (wand ? HdWandMotionCellSize : HdStaticWeaponCellSize) - grip.y;
            var offset = grip / HdKohWeaponPixelsPerUnit - Rendering.SpriteCells.Pivot(hand.sprite) / hand.sprite.pixelsPerUnit;
            hand.flipX = row > 4;
            if (hand.flipX) offset.x = -offset.x;
            hand.transform.localPosition = glove - offset;
            hand.transform.localRotation = Quaternion.identity;
            bool behind = shield ? row >= 5 : row is >= 1 and <= 4;
            hand.sortingOrder = _renderer.sortingOrder + (behind ? -1 : 1);
            return true;
        }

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
        private readonly ResidentAtlasPack[] _hdKohStaticWeaponPacks = new ResidentAtlasPack[EquipmentRows + CustomShieldAtlases.Length];
        private readonly ResidentAtlasPack[] _hdKohWandMotionPacks = new ResidentAtlasPack[EquipmentWands];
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
                string path = $"Tower/KohWeaponsHD/{family}{subtype:00}";
                atlas = AssetMode.Load<Texture2D>(path);
                var pack = ResidentAtlasPack.Load(path, atlas, HdStaticWeaponCellSize, AtlasRows, AtlasRows);
                if (!atlas || pack == null && (atlas.width != AtlasRows * HdStaticWeaponCellSize ||
                    atlas.height != HdStaticWeaponCellSize)) return false;
                _hdKohStaticWeaponPacks[row] = pack;
                _hdKohStaticWeaponAtlases[row] = atlas;
            }

            sprite = _hdKohStaticWeaponFrames[row, facingRow];
            if (!sprite)
            {
                var pivot = new Vector2(0.5f, 11f / CellSize);
                sprite = ResidentAtlasPack.Cut(atlas, _hdKohStaticWeaponPacks[row], facingRow,
                    new Rect(facingRow * HdStaticWeaponCellSize, 0, HdStaticWeaponCellSize, HdStaticWeaponCellSize),
                    pivot, HdKohWeaponPixelsPerUnit);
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
                string path = $"Tower/KohWeaponsHD/WandMotion{subtypeIndex + 1:00}";
                atlas = AssetMode.Load<Texture2D>(path);
                var pack = ResidentAtlasPack.Load(path, atlas, HdWandMotionCellSize, WandPoseColumns, AtlasRows * WandPoseColumns);
                if (!atlas || pack == null && (atlas.width != WandPoseColumns * HdWandMotionCellSize ||
                    atlas.height != AtlasRows * HdWandMotionCellSize)) return false;
                _hdKohWandMotionPacks[subtypeIndex] = pack;
                _hdKohWandMotionAtlases[subtypeIndex] = atlas;
                _hdKohWandMotionFrames[subtypeIndex] = new Sprite[AtlasRows * WandPoseColumns];
            }

            int localIndex = index % (AtlasRows * WandPoseColumns);
            sprite = _hdKohWandMotionFrames[subtypeIndex][localIndex];
            if (!sprite)
            {
                int row = localIndex / WandPoseColumns;
                int column = localIndex % WandPoseColumns;
                sprite = ResidentAtlasPack.Cut(atlas, _hdKohWandMotionPacks[subtypeIndex], localIndex,
                    new Rect(column * HdWandMotionCellSize,
                        (AtlasRows - row - 1) * HdWandMotionCellSize,
                        HdWandMotionCellSize, HdWandMotionCellSize),
                    new Vector2(0.5f, 0.5f), HdKohWeaponPixelsPerUnit);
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
            Rendering.SpriteCells.Remove(sprite);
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
