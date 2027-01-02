using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class KohSpriteView
    {
        // Red and Blue Sand (player action 0x2E): Koh turns to the camera, flourishes the sword and holds it up
        // (cels 0..6), or raises the shield (cel 7). Tower/KohSandPose, see Tools/extract_koh_sand_pose.py.
        internal const int SandCels = 8, SandRaisedSword = 6, SandRaisedShield = 7;
        private const int SandOff = -2, SandTurning = -1;
        private const int SandWeaponRows = EquipmentSwords + EquipmentWands;

        [System.Serializable] private sealed class SandCel { public int ticks, weaponBehind, shieldBehind, anchorX, anchorY; }
        [System.Serializable] private sealed class SandLayout { public SandCel[] cels; }

        private int _sandCel = SandOff, _sandTurn, _facingOctant = 4;
        private SandLayout _sandLayout;
        private Sprite[] _sandFrames;
        private Texture2D _sandWeapons, _sandShields;
        private SpriteRenderer _sandWeaponView, _sandShieldView;
        private Sprite _sandWeaponSprite, _sandShieldSprite;
        private int _sandWeaponKey = -1, _sandShieldKey = -1;

        // Until the HD bank "sand" exists, Redesigned holds the raised-arm cel of the HD lift bank; these pixels move
        // the held item from the native hand to that hand.
        private static readonly Vector2 HdSwordShift = new(11.5f, 1f), HdShieldShift = new(-8f, 2f);

        /// <summary>45-degree steps until Koh looks at the camera.</summary>
        internal int SandTurnSteps => (4 - _facingOctant) & 7;

        internal int SandCelTicks(int cel) => LoadSandLayout() ? _sandLayout.cels[cel].ticks : 8;

        internal void PresentSandTurn(int steps)
        {
            _sandCel = SandTurning;
            _sandTurn = steps;
        }

        internal void PresentSandCel(int cel) => _sandCel = Mathf.Clamp(cel, 0, SandCels - 1);

        internal void EndSand()
        {
            _sandCel = SandOff;
            _sandTurn = 0;
            if (_sandWeaponView) _sandWeaponView.enabled = false;
            if (_sandShieldView) _sandShieldView.enabled = false;
            ReleaseSandEquipment();
        }

        // Sand is rare: its sheets (4 MB) are not kept in memory between uses.
        private static void ReleaseSandSprite(Sprite sprite)
        {
            if (!sprite) return;
            Rendering.SpriteCells.Remove(sprite);
            if (Application.isPlaying) Destroy(sprite);
            else DestroyImmediate(sprite);
        }

        private void ReleaseSandEquipment()
        {
            Drop(_sandWeaponView, ref _sandWeaponSprite);
            Drop(_sandShieldView, ref _sandShieldSprite);
            _sandWeaponKey = _sandShieldKey = -1;
            _sandWeapons = _sandShields = null;

            static void Drop(SpriteRenderer view, ref Sprite sprite)
            {
                if (view) view.sprite = null;
                ReleaseSandSprite(sprite);
                sprite = null;
            }
        }

        /// <summary>World position of the raised sword tip or shield, where the sparkles start.</summary>
        internal Vector3 SandAnchor(int cel, Camera camera)
        {
            var feet = transform.position + Vector3.down * TowerGameController.TownActorFootOffset;
            if (!LoadSandLayout()) return feet + Vector3.up;
            var offset = new Vector2(_sandLayout.cels[cel].anchorX, _sandLayout.cels[cel].anchorY) + SandHdShift(cel);
            offset /= RetailPixelsPerUnit;
            return camera ? feet + camera.transform.right * offset.x + camera.transform.up * offset.y
                : feet + new Vector3(offset.x, offset.y, 0f);
        }

        private int ApplySandOctant(int octant)
        {
            _facingOctant = octant;
            return _sandCel == SandTurning ? (octant + _sandTurn) & 7 : _sandCel >= 0 ? 4 : octant;
        }

        private bool LoadSandLayout()
        {
            if (_sandLayout != null) return true;
            var json = AssetMode.Load<TextAsset>("Tower/KohSandPose");
            var layout = json ? JsonUtility.FromJson<SandLayout>(json.text) : null;
            if (layout?.cels == null || layout.cels.Length != SandCels) return false;
            _sandLayout = layout;
            return true;
        }

        private Sprite HdSandFrame(int cel) => HdPoseFrame("sand", cel, SandCels, 1, CellSize, RetailPixelsPerUnit,
            new Vector2(CellSize * .5f, 11f));

        private bool SandUsesLiftArm => AssetMode.IsReimagined && _liftFrames != null && !HdSandFrame(0) && HdLiftRaised(0);

        private Vector2 SandHdShift(int cel) => !SandUsesLiftArm ? Vector2.zero : cel == SandRaisedShield ? HdShieldShift : HdSwordShift;

        private bool PresentSandFrame()
        {
            if (_sandCel < 0 || !LoadSandLayout()) return false;
            Sprite sprite;
            if (SandUsesLiftArm) sprite = HdLiftRaised(0);
            else
            {
                sprite = HdSandFrame(_sandCel);
                if (!sprite)
                {
                    if (_sandFrames == null)
                    {
                        var atlas = AssetMode.Load<Texture2D>("Tower/KohSandPose");
                        if (!atlas || atlas.width != SandCels * CellSize || atlas.height != CellSize) return false;
                        _sandFrames = new Sprite[SandCels];
                        for (int i = 0; i < SandCels; i++)
                            _sandFrames[i] = Sprite.Create(atlas, new Rect(i * CellSize, 0, CellSize, CellSize),
                                new Vector2(.5f, 11f / CellSize), RetailPixelsPerUnit, 0, SpriteMeshType.FullRect);
                    }
                    sprite = _sandFrames[_sandCel];
                }
            }
            _renderer.sprite = sprite;
            _renderer.flipX = false;
            return true;
        }

        /// <summary>The equipped weapon and shield as the original draws them in each of these cels.</summary>
        private void PresentSandEquipment()
        {
            if (_sandCel < 0 || !_renderer.enabled || !LoadSandLayout())
            {
                if (_sandWeaponView) _sandWeaponView.enabled = false;
                if (_sandShieldView) _sandShieldView.enabled = false;
                return;
            }
            var cel = _sandLayout.cels[_sandCel];
            bool lift = SandUsesLiftArm;
            int pose = !lift ? _sandCel : _sandCel == SandRaisedShield ? SandRaisedShield : SandRaisedSword;
            int weapon = _weaponRow is >= 0 and < SandWeaponRows ? _weaponRow : -1;
            // Remake shields borrow the silhouette of the shield they are recoloured from (CustomShieldAtlases).
            int shield = _shieldRow <= -2 ? (-2 - _shieldRow) switch { 0 => 6, 1 => 3, 3 => 5, _ => 7 } : _shieldRow - SandWeaponRows;
            var tint = _shieldRow <= -2 ? (-2 - _shieldRow) switch
            {
                0 => new Color(.45f, .35f, .6f), 1 => new Color(1f, .85f, .35f), 3 => new Color(.5f, .52f, .57f), _ => new Color(.5f, .65f, 1f)
            } : Color.white;
            // Glove offsets in native pixels relative to the Classic equipment layers.
            bool hd = !lift && AssetMode.IsReimagined && HdSandFrame(pose);
            Vector2 swordGrip = pose switch
            {
                2 => new(1, -1), 3 => new(3, 0), 4 => new(6, -2), 5 => new(2, 0),
                6 => new(-1, 1), 7 => new(2, 0), _ => Vector2.zero
            };
            Vector2 shieldGrip = pose switch
            {
                1 => new(-2, -6), 3 => new(-2, 0), 6 => new(-2, 0), 7 => new(-1, 6),
                _ => Vector2.zero
            };
            Show(ref _sandWeaponView, ref _sandWeaponSprite, ref _sandWeaponKey, ref _sandWeapons, "Tower/KohSandWeapons",
                lift && pose == SandRaisedShield ? -1 : weapon, SandWeaponRows, cel.weaponBehind != 0 && !lift, Color.white, HdSwordShift);
            Show(ref _sandShieldView, ref _sandShieldSprite, ref _sandShieldKey, ref _sandShields, "Tower/KohSandShields",
                lift && pose != SandRaisedShield ? -1 : shield, EquipmentShields, cel.shieldBehind != 0 && !lift, tint, HdShieldShift);

            void Show(ref SpriteRenderer view, ref Sprite sprite, ref int key, ref Texture2D sheet, string path, int row, int rows,
                bool behind, Color color, Vector2 shift)
            {
                if (row < 0 || row >= rows) { if (view) view.enabled = false; return; }
                if (!sheet) sheet = AssetMode.Load<Texture2D>(path);
                if (!sheet) return;
                int wanted = row * SandCels + pose;
                if (key != wanted || !sprite)
                {
                    var pack = ResidentAtlasPack.Load(path, sheet, CellSize, SandCels, rows * SandCels);
                    if (pack == null && (sheet.width != SandCels * CellSize || sheet.height != rows * CellSize)) return;
                    ReleaseSandSprite(sprite);
                    key = wanted;
                    sprite = ResidentAtlasPack.Cut(sheet, pack, wanted, new Rect(pose * CellSize, (rows - 1 - row) * CellSize, CellSize, CellSize),
                        new Vector2(.5f, 11f / CellSize), RetailPixelsPerUnit);
                }
                SetHandSprite(ref view, sprite, "Koh sand equipment");
                view.enabled = true;
                view.color = _renderer.color * color;
                view.flipX = false;
                view.transform.localScale = Vector3.one;
                view.transform.localRotation = Quaternion.identity;
                view.transform.localPosition = (lift ? shift : hd ? (view == _sandWeaponView ? swordGrip : shieldGrip) : Vector2.zero) / RetailPixelsPerUnit;
                view.sortingOrder = _renderer.sortingOrder + (behind ? -1 : 1);
            }
        }

        private void ReleaseSandFrames()
        {
            ReleaseSandEquipment();
            if (_sandFrames == null) return;
            foreach (var frame in _sandFrames) ReleaseSandSprite(frame);
            _sandFrames = null;
        }
    }
}
