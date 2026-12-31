using System.Collections;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Floor 40 staging: Beldo's retail forms, the sealed ultimate egg, Guy's sword and the camera during the
    /// confrontation. Retail map cells; the retail scene starts with Koh on (32, 49), Beldo twelve tiles ahead,
    /// the sword sixteen tiles ahead and the egg on the middle of the room.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private static readonly Vector2Int BeldoStartCell = new(32, 37), BeldoSwordCell = new(32, 33),
            BeldoSealCell = new(32, 32);
        private BeldoSealView _beldoSeal;
        private AudioSource _beldoSealAudio;
        private Vector3? _beldoCameraFocus;

        private MonsterTurnSpriteView BeldoSprite()
        {
            int enemy = BeldoCreatureIndex();
            return enemy >= 0 && _creatures[enemy].View
                ? _creatures[enemy].View.GetComponentInChildren<MonsterTurnSpriteView>() : null;
        }

        /// <summary>Called once Beldo has been spawned on his floor.</summary>
        private void PrepareBeldoArena()
        {
            _beldoCameraFocus = null;
            var view = BeldoSprite();
            if (!view || !view.UseRetailBeldo()) return;
            var cell = _creatures[BeldoCreatureIndex()].Cell;
            view.FaceDirection(_playerCell - cell);
            if (_towerFloorLayout.Retail == null) return;
            // clear_center_tile_flags_when_enabled: the 3 x 3 tiles around the seal stay closed during the fight.
            for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    var closed = BeldoSealCell + new Vector2Int(x, y);
                    AddTowerWall(closed);
                    _towerFloorLayout.CloseCell(closed);
                }
            CreateBeldoSeal();
            // Retail view of the room: from the entrance, with Beldo and the egg ahead. The player may still turn.
            _cameraYawOffset = 180f;
        }

        private void CreateBeldoSeal()
        {
            var root = new GameObject("Beldo seal - 40F");
            root.transform.SetParent(transform, true);
            _generated.Add(root);
            // Retail floor item: a Hikewne egg, warmth 50. It is scenery here; the reward comes with the victory.
            var eggItem = MonsterEgg.CreateTowerSpawn(
                (byte)AzureDreams.Core.MonsterSpecies.HIKEWNE, identified: true, color: 0, heat: 50);
            var egg = CreateEggView(BeldoSealCell, eggItem, WorldItemHeight + TowerGroundY(BeldoSealCell));
            if (egg)
            {
                egg.transform.localScale *= 1.5f; // The size of eggs lying on the floor.
                // Same ground icon binding as every floor egg, so the Redesigned egg art replaces the retail one.
                BindGroundItemIcon(egg, ItemIconName(eggItem.Kind, eggItem.Subtype, GroundIconSlot(eggItem.Kind, eggItem.Subtype)));
            }

            GameObject sword = null;
            SpriteRenderer glow = null;
            var beldo = BeldoSprite();
            if (beldo && beldo.TryGetBeldoSword(out var swordSprite))
            {
                swordSprite = PlantedSeraphimSprite(swordSprite);
                sword = new GameObject("Guy's sword - 40F");
                sword.transform.SetParent(root.transform, true);
                sword.transform.position = CellPosition(BeldoSwordCell);
                var body = CreateBeldoSwordSprite(sword.transform, "Sprite", swordSprite, beldo.transform.lossyScale);
                sword.AddComponent<Rendering.ActorSpriteDepth>();
                // The retail blink doubles the colour: the same picture added once more on top.
                glow = CreateBeldoSwordSprite(body.transform, "Glow", swordSprite, Vector3.one);
                glow.transform.localPosition = new Vector3(0f, 0f, -0.002f);
            }
            var centre = CellPosition(BeldoSealCell);
            centre.y = TowerGroundY(BeldoSealCell) + 0.025f;
            _beldoSeal = root.AddComponent<BeldoSealView>();
            _beldoSeal.Configure(AssetMode.Load<Texture2D>("Tower/Retail/Beldo/Symbol"),
                Resources.Load<Shader>("Shaders/FusionGlow"), centre, egg ? egg.transform : null, sword, glow,
                PlayBeldoSealBlink);
        }

        private static Sprite s_plantedSeraphimHd;

        /// <summary>
        /// Redesigned: the HD Seraphim (Tools/build_planted_seraphim_hd.py) in place of the retail planted sword
        /// (Beldo bank pose 647, 11x21 px). Same world height and the same buried pivot as the retail cel.
        /// </summary>
        private static Sprite PlantedSeraphimSprite(Sprite retail)
        {
            if (!AssetMode.IsReimagined) return retail;
            if (s_plantedSeraphimHd) return s_plantedSeraphimHd;
            var texture = AssetMode.Load<Texture2D>("Tower/Retail/Beldo/SwordPlanted");
            if (!texture) return retail;
            texture.filterMode = FilterMode.Bilinear;
            float ppu = retail.pixelsPerUnit * texture.height / retail.rect.height;
            var pivot = new Vector2(0.5f, retail.pivot.y / retail.rect.height);
            return s_plantedSeraphimHd = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), pivot, ppu,
                0, SpriteMeshType.FullRect);
        }

        private static SpriteRenderer CreateBeldoSwordSprite(Transform parent, string name, Sprite sprite, Vector3 scale)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            child.transform.localScale = scale;
            // Actors stand with their feet below the cell position.
            if (name == "Sprite") child.transform.localPosition = Vector3.down * TownActorFootOffset;
            var renderer = child.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            if (name == "Sprite") child.AddComponent<Rendering.CameraFacingSprite>();
            return renderer;
        }

        /// <summary>Sound 0x818 restarts with every blink of the sword, as one retail voice does.</summary>
        private void PlayBeldoSealBlink()
        {
            if (_sfxVolume <= 0f) return;
            var clip = AssetMode.Load<AudioClip>($"Sfx/Retail/{(int)RetailSfx.TerrainShift:X3}");
            if (!clip) return;
            if (!_beldoSealAudio)
            {
                _beldoSealAudio = gameObject.AddComponent<AudioSource>();
                _beldoSealAudio.playOnAwake = false;
                _beldoSealAudio.spatialBlend = 0f;
            }
            _beldoSealAudio.clip = clip;
            _beldoSealAudio.volume = _sfxVolume * 0.65f;
            _beldoSealAudio.Play();
        }

        // ------------------------------------------------------------------ script steps

        private void BeldoBeginStaging()
        {
            var view = BeldoSprite();
            if (!view || !_player) return;
            view.BeldoScripted = true;
            var cell = _creatures[BeldoCreatureIndex()].Cell;
            view.FaceDirection(_playerCell - cell);
            _beldoCameraFocus = CellPosition(cell) + Vector3.down * TownActorFootOffset;
        }

        /// <summary>Script command 0xF8: Kewne leaves Koh and fuses with Beldo's arm.</summary>
        private IEnumerator BeldoFusion(int generation)
        {
            // advance_beldo_large_mode: Kewne darts and vanishes into Beldo (9 frames) before the fusion pose.
            yield return BeldoKewneAbsorbed(generation);
            if (generation != _beldoGeneration) yield break;
            var view = BeldoSprite();
            if (view) view.BeldoFuse();
            yield return BeldoWait(43);
        }

        /// <summary>Pose scripts 5 and 17: turn to the seal, call the sword, turn back to Koh.</summary>
        private IEnumerator BeldoBreakSeal(int generation)
        {
            if (generation != _beldoGeneration) yield break;
            if (_beldoSeal) _beldoSeal.Charge();
            var view = BeldoSprite();
            var stand = _beldoCameraFocus;
            Vector3? sealMid = stand.HasValue && _beldoSeal
                ? Vector3.Lerp(stand.Value, CellPosition(BeldoSealCell) + Vector3.down * TownActorFootOffset, 0.5f)
                : null;
            if (sealMid.HasValue && !AssetMode.IsReimagined) _beldoCameraFocus = sealMid;
            // Retail facings 2..6 (45 degree steps from +x towards +y): from Koh round to the middle of the room.
            for (int facing = 2; facing <= 6; facing++)
            {
                if (generation != _beldoGeneration) yield break;
                FaceBeldo(view, facing);
                if (sealMid.HasValue && AssetMode.IsReimagined)
                {
                    float u = Mathf.SmoothStep(0f, 1f, (facing - 2) / 4f);
                    _beldoCameraFocus = Vector3.Lerp(stand.Value, sealMid.Value, u);
                }
                yield return BeldoWait(facing == 6 ? 7 : 2);
            }
            if (sealMid.HasValue) _beldoCameraFocus = sealMid;
            if (generation != _beldoGeneration) yield break;
            if (view) view.BeldoSummonSword();
            yield return BeldoWait(26);
            if (generation != _beldoGeneration) yield break;
            if (_beldoSeal) _beldoSeal.Release();
            yield return BeldoWait(5);
            if (_beldoSeal) _beldoSeal.TakeSword();
            yield return BeldoWait(5);
            if (generation != _beldoGeneration) yield break;
            PlayRetailSound(RetailSfx.SealBreak);
            yield return BeldoWait(61);
            for (int facing = 5; facing >= 2; facing--)
            {
                if (generation != _beldoGeneration) yield break;
                FaceBeldo(view, facing);
                yield return BeldoWait(facing == 2 ? 11 : 2);
            }
            _beldoCameraFocus = stand;
        }

        private static void FaceBeldo(MonsterTurnSpriteView view, int retailFacing)
        {
            if (!view) return;
            float angle = retailFacing * Mathf.PI / 4f;
            view.FaceDirection(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)));
        }

        /// <summary>The arm swung with "The blood is yours" (pose script 4).</summary>
        private void BeldoArmGesture()
        {
            var view = BeldoSprite();
            if (view) view.BeldoGesture();
        }

        /// <summary>Pose script 14: Beldo faces Koh, sword in hand, as the rescue begins.</summary>
        private void BeldoRescueStaging()
        {
            var view = BeldoSprite();
            if (!view) return;
            view.BeldoScripted = true;
            view.BeldoStand(MonsterTurnSpriteView.BeldoForm.Sword);
            view.FaceDirection(_playerCell - _creatures[BeldoCreatureIndex()].Cell);
        }

        /// <summary>Pose script 15: he shakes while the fusion gives way.</summary>
        private void BeldoShakePose()
        {
            var view = BeldoSprite();
            if (view) view.BeldoShake(true);
        }

        /// <summary>Pose script 16: after four frames Kewne comes off his arm.</summary>
        private IEnumerator BeldoSeparate(int generation)
        {
            yield return BeldoWait(4);
            if (generation != _beldoGeneration) yield break;
            var view = BeldoSprite();
            if (view)
            {
                view.BeldoShake(false);
                view.BeldoStand(MonsterTurnSpriteView.BeldoForm.Human);
            }
        }

        private void BeldoEndStaging()
        {
            EndBeldoKewneStaging();
            _beldoCameraFocus = null;
            var view = BeldoSprite();
            if (!view) return;
            view.BeldoScripted = false;
            view.BeldoShake(false);
        }

        /// <summary>The confrontation looks at Beldo instead of Koh.</summary>
        private Vector3 FrameBeldoScene(Vector3 playerTarget) =>
            _beldoScene == BeldoScene.Introduction && _beldoCameraFocus.HasValue ? _beldoCameraFocus.Value : playerTarget;
    }
}
