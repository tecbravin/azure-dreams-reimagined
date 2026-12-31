using UnityEngine;
using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    // Equipment Set (Reimagined): specific sword/wand + shield pairs grant Koh a named bonus.
    public sealed partial class TowerGameController
    {
        private enum EquipmentSet
        {
            None, BurningSkin, ManaSap, Terraform, IronFist, SteelResolve, Penicilin, Lifeline,
            KungFu, MeekWrath, DivineProtection, Corruption, HeroResolve, RiskManagement, Witcher
        }

        private string EquipmentSetLabel(EquipmentSet set) => set switch
        {
            EquipmentSet.BurningSkin => T("Burning Skin", "Pele Ardente"),
            EquipmentSet.ManaSap => T("Mana Sap", "Seiva de Mana"),
            EquipmentSet.Terraform => T("Terraform", "Terraformar"),
            EquipmentSet.IronFist => T("Iron Fist", "Punho de Ferro"),
            EquipmentSet.SteelResolve => T("Steel Resolve", "Resolução de Aço"),
            EquipmentSet.Penicilin => T("Penicilin", "Penicilina"),
            EquipmentSet.Lifeline => T("Lifeline", "Linha da Vida"),
            EquipmentSet.KungFu => "Kung Fu",
            EquipmentSet.MeekWrath => T("Meek Wrath", "Ira dos Mansos"),
            EquipmentSet.DivineProtection => T("Divine Protection", "Proteção Divina"),
            EquipmentSet.Corruption => T("Corruption", "Corrupção"),
            EquipmentSet.HeroResolve => T("Hero's Resolve", "Determinação do Herói"),
            EquipmentSet.RiskManagement => T("Risk Management", "Gestão de Risco"),
            EquipmentSet.Witcher => "Witcher",
            _ => null
        };

        // Koh's active set, or None. Frog form and missing gear never qualify.
        private EquipmentSet ActiveEquipmentSet()
        {
            if (_playerActor == null || IsFrog(_playerActor)) return EquipmentSet.None;
            var inventory = CarriedInventory;
            var weapon = inventory?.EquippedItem(PlayerEquipped, false);
            var shield = inventory?.EquippedItem(PlayerEquipped, true);
            if (weapon == null || shield == null || shield.Kind != ItemKind.Shield) return EquipmentSet.None;
            bool sword = weapon.Kind == ItemKind.Sword;
            bool wand = weapon.Kind == ItemKind.Wand;
            if (!sword && !wand) return EquipmentSet.None;
            int w = weapon.Subtype, s = shield.Subtype;
            // Shields: 1 Wood 2 Leather 3 Mirror 4 Copper 5 Iron 6 Steel 7 Diamond 8 Scorch 9 Ice 10 Earth 11 Live 12 Dark 13 Gold 14 Demon Hunter 15 Spike.
            // Swords: 1 Gold 2 Copper 3 Iron 4 Steel 5 Fire 6 Blizzard 7 Gulfwind 8 Vital 9 Dark 10 Holy 11/12 Seraphim 16 Rusty.
            // Wands: 1 Wooden 2 Trained 3 Life 5 Money 6 Scarlet 7 Stream 8 Gulf 9 Seal.
            if (sword)
            {
                if (s == 8 && w == 5) return EquipmentSet.BurningSkin;
                if (s == 9 && w == 6) return EquipmentSet.ManaSap;
                if (s == 10 && w == 7) return EquipmentSet.Terraform;
                if (s == 5 && w == 3) return EquipmentSet.IronFist;
                if (s == 6 && w == 4) return EquipmentSet.SteelResolve;
                if (s == 4 && w == 2) return EquipmentSet.Penicilin;
                if (s == 11 && w == 8) return EquipmentSet.Lifeline;
                if (s == 2 && w == 16) return EquipmentSet.MeekWrath;
                if (s == 7 && w == 10) return EquipmentSet.DivineProtection;
                if (s == 12 && w == 9) return EquipmentSet.Corruption;
                if (s == 3 && (w == 11 || w == 12)) return EquipmentSet.HeroResolve;
                if (s == 13 && w == 1) return EquipmentSet.RiskManagement;
            }
            else
            {
                if (s == 8 && w == 6) return EquipmentSet.BurningSkin;
                if (s == 9 && w == 7) return EquipmentSet.ManaSap;
                if (s == 10 && w == 8) return EquipmentSet.Terraform;
                if (s == 11 && w == 3) return EquipmentSet.Lifeline;
                if ((s == 1 || s == 2) && w == 1) return EquipmentSet.KungFu;
                if (s == 3 && w == 2) return EquipmentSet.HeroResolve;
                if (s == 13 && w == 5) return EquipmentSet.RiskManagement;
                if (s == 14 && w == 9) return EquipmentSet.Witcher;
            }
            return EquipmentSet.None;
        }

        private bool KohHasSet(EquipmentSet set) => ActiveEquipmentSet() == set;

        private bool IsEnemyOfKoh(ActorRecord actor) =>
            actor != null && actor != _playerActor && actor != _familiarActor && actor != _blueCollarAlly?.Actor;

        // Divine Protection: all damage -10%, rounded half up, never below 1.
        private int ApplyDivineProtection(int damage, ActorRecord target) =>
            damage > 0 && target == _playerActor && KohHasSet(EquipmentSet.DivineProtection)
                ? Mathf.Max(1, (damage * 9 + 5) / 10) : damage;

        // Terraform: before Koh's attack damage is calculated, raise his own tile one level
        // when the target stands on the same level or higher (no effect if Koh is already above it).
        private void TryTerraform(Vector2Int attackerCell, Vector2Int targetCell)
        {
            if (_area != Area.Tower || _towerFloorLayout?.Heights == null || !UsesManagedTowerLayout || InTowerTutorial) return;
            if (attackerCell != _playerCell || TowerTileHeight(targetCell) < TowerTileHeight(attackerCell)) return;
            int current = TowerTileHeight(attackerCell);
            int raised = current + TowerFloorManager.TerrainBlockHeight;
            if (raised >= 192) return;
            if (_trapTerrainChanges.TryGetValue(attackerCell, out var active))
                _trapTerrainChanges[attackerCell] = (active.Original + TowerFloorManager.TerrainBlockHeight, active.Until);
            ApplyTowerHeightChanges(cell => cell == attackerCell ? raised : TowerTileHeight(cell));
        }

        // Mana Sap: 10% chance to give 1 MP to each active familiar.
        private void TryManaSap()
        {
            if (!RollCombatItemEffect(10)) return;
            if ((_familiar || _carriedFamiliar) && _familiarActor != null && _familiarHealth > 0 && _familiarActor.MaxMp > 0)
                _familiarActor.CurrentMp = Mathf.Min(_familiarActor.MaxMp, _familiarActor.CurrentMp + PureHeartGain(_familiarActor, 1));
            var blue = _blueCollarAlly?.Actor;
            if (_blueCollarAlly != null && _blueCollarAlly.View && blue != null && blue.Hp > 0 && blue.MaxMp > 0)
                blue.CurrentMp = Mathf.Min(blue.MaxMp, blue.CurrentMp + PureHeartGain(blue, 1));
        }

        // Effects of the set on Koh's own successful hit (called after damage is known).
        private int ApplyKohSetOnHit(ActorRecord actor, ActorRecord target, int damage)
        {
            if (actor != _playerActor || damage <= 0 || !IsEnemyOfKoh(target)) return damage;
            var set = ActiveEquipmentSet();
            if (set == EquipmentSet.None) return damage;
            if (set == EquipmentSet.HeroResolve && RollCombatItemEffect(10)) damage *= 2;
            if (set == EquipmentSet.ManaSap) TryManaSap();
            if (set == EquipmentSet.MeekWrath && RollCombatItemEffect(30)) Status(target, StatusId.POISON, 8);
            if (set == EquipmentSet.Witcher && RollCombatItemEffect(20) && !Combat.HasStatus(target, StatusId.BLIND))
                Status(target, StatusId.BLIND, 4, exactTurns: true); // a longer blindness is not cut short
            return damage;
        }

        // Koh as the defender of a physical hit (after shields and elevation).
        private int ApplyKohSetOnDefense(ActorRecord target, int damage)
        {
            if (damage <= 0 || target != _playerActor) return damage;
            var set = ActiveEquipmentSet();
            if (set == EquipmentSet.SteelResolve && RollCombatItemEffect(10)) return 1;
            if (set == EquipmentSet.DivineProtection) return Mathf.Max(1, (damage * 9 + 5) / 10);
            return damage;
        }

        // Called while resolving a turn: Risk Management gold, Cover redirect, then Corruption redirect.
        private void ResolveSetDamageRedirect()
        {
            if (_pendingPlayerDamage <= 0) return;
            var set = ActiveEquipmentSet();
            if (set == EquipmentSet.RiskManagement && _area == Area.Tower && _towerRun != null)
            {
                _towerRun.AddLoot(Mathf.Max(1, EffectiveTowerFloor));
                _runLoot = _towerRun.RunLoot;
            }
            var cover = CoveringFamiliar();
            if (cover.Actor != null)
            {
                int redirected = Mathf.Max(1, _pendingPlayerDamage / 2);
                _pendingPlayerDamage = 0;
                if (cover.Actor == _familiarActor) _pendingFamiliarDamage += redirected;
                else _pendingBlueCollarDamage += redirected;
                if (AssetMode.IsReimagined && _area == Area.Tower && TowerViewOf(cover.Actor) is { } coverView && coverView.activeInHierarchy)
                {
                    var shieldColor = new Color(0.45f, 0.92f, 1f);
                    AzureDreamsReimagined.Rendering.ActorSpriteDepth.Flash(coverView, shieldColor);
                    AddDetail(coverView.transform.position + Vector3.up * 0.45f, Detail.Resist, shieldColor, 0.52f);
                    ShowCombatPopup(coverView, T("Covered", "Cobriu"), shieldColor, 0.9f);
                }
                AddSpeciesMessage(T($"{TowerCombatName(cover.Actor)} took the blow for Koh!",
                    $"{TowerCombatName(cover.Actor)} recebeu o golpe no lugar de Koh!"));
                return;
            }
            if (set != EquipmentSet.Corruption) return;
            bool red = _familiar && _familiarHealth > 0;
            bool blue = _blueCollarAlly != null && _blueCollarAlly.View && _blueCollarAlly.Actor.Hp > 0;
            if (!red && !blue) return;
            int total = _pendingPlayerDamage;
            _pendingPlayerDamage = 0;
            if (red && blue)
            {
                int half = total / 2;
                _pendingFamiliarDamage += total - half;
                _pendingBlueCollarDamage += half;
            }
            else if (red) _pendingFamiliarDamage += total;
            else _pendingBlueCollarDamage += total;
        }
    }
}
