using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private readonly Dictionary<Vector2Int, (GameObject View, int Turns)> _maliciousTiles = new();
        private float _scrollFlashStart = -1f;
        private Material _scrollFlash;

        // DUNGEON.BIN table 0xF7C68. Failure texts 800E1567/15A2/1788/1863.
        private static string ScrollNoEffect() => T("But, nothing happened.", "Mas nada aconteceu.");

        private void ApplyScroll(DungeonItemEntry item, ActorRecord actor)
        {
            switch (item.Subtype)
            {
                case 1:
                case 2:
                    var cell = actor == _playerActor ? _playerCell :
                        actor == _familiarActor ? _familiarCell : actor == _blueCollarAlly?.Actor ?
                        _blueCollarAlly.Cell : _creatures.Find(c => c.Actor == actor).Cell;
                    ApplyTileScroll(item, actor, cell, null);
                    break;
                case 3:
                    // 800C2130: blue view tint, including the corridor failure.
                    StartViewTint(new Vector3(.25f, .25f, 1.5f), true);
                    if (BellRoomAt(_playerCell) < 0) _message = ScrollNoEffect();
                    else RevealTowerTraps(rearm: true);
                    break;
                case 5:
                    StartViewTint(Vector3.one * 1.5f, false);
                    PlayRetailSound(RetailSfx.Restore);
                    if (_playerActor != null) Status(_playerActor, StatusId.CURSE, 0);
                    // 800C3440 checks both equipped slots independently.
                    bool weapon = PurifyEquipped(false);
                    bool shield = PurifyEquipped(true);
                    if (!weapon && !shield) _message = ScrollNoEffect();
                    break;
                case 6:
                    if (LevelTowerFloor()) StartScrollFlash();
                    else _message = ScrollNoEffect();
                    break;
                case 7:
                    StartScrollFlash();
                    TurnGroundItemsIntoGold();
                    break;
            }
        }

        private bool PurifyEquipped(bool shield)
        {
            var item = CarriedInventory?.EquippedItem(PlayerEquipped, shield);
            if (!Inventory.IsCursedEquipment(item)) return false;
            item.Flags = (byte)(item.Flags & ~Inventory.CursedEquipmentFlag);
            string name = InventoryItemName(item);
            _message = T($"{name}'s curse was lifted.", $"A maldição de {name} foi removida.");
            return true;
        }

        private void ApplyTileScroll(DungeonItemEntry item, ActorRecord actor, Vector2Int cell, string thrown)
        {
            if (item.Subtype == 1)
            {
                PlayRetailSound(RetailSfx.HolyTile);
                ApplyHolyScroll(actor, cell, thrown);
                return;
            }

            // 800C2F2C creates the same 20-turn circle with subtractive beams.
            PlayRetailSound(RetailSfx.MaliciousTile);
            CreateScrollTile(cell, true);
            string name = TowerCombatName(actor);
            if (thrown != null) _message = T($"{thrown} hits {name}.", $"{thrown} atinge {name}.");
            _message = T("The hex was enveloped in a malicious light.", "Uma luz maligna envolveu a casa.");
            Status(actor, StatusId.CONFUSION, 16);
            if (Combat.HasStatus(actor, StatusId.CONFUSION))
                _message = T($"{name} has become confused.", $"{name} entrou em confusão.");
        }

        // flatten_floor_terrain and convert_ground_items_to_gold: type 212 (1,8).
        private void StartScrollFlash()
        {
            PlayRetailSound(RetailSfx.ScrollFlash);
            if (!_scrollFlash)
            {
                var shader = AssetMode.Load<Shader>("Shaders/BellTint");
                if (!shader) return;
                _scrollFlash = new Material(shader) { hideFlags = HideFlags.DontSave };
                _scrollFlash.SetInt("_Src", (int)UnityEngine.Rendering.BlendMode.One);
                _scrollFlash.SetInt("_Dst", (int)UnityEngine.Rendering.BlendMode.One);
                _scrollFlash.SetFloat("_Add", 1f);
            }
            _scrollFlashStart = Time.unscaledTime;
        }

        private void DrawScrollFlash()
        {
            if (!_scrollFlash || _area != Area.Tower) return;
            int frame = Mathf.FloorToInt((Time.unscaledTime - _scrollFlashStart) * 30f);
            if (frame < 0 || frame >= 8) return;
            _scrollFlash.SetVector("_Gain", Vector3.one * ((8 - frame) * 24f / 255f));
            Graphics.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture, _scrollFlash);
        }
    }
}
