using AzureDreams.Core;
using UnityEngine;
using ItemKind = AzureDreams.Core.ItemSystem.Kind;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// What each species eats and what a thrown item does, from the original item callbacks
    /// (D_800DD6B8, dispatch_item_target_action.c, feed_egg_to_monster.c, feed_actor_restore_mp.c).
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const byte RosesSubtype = 12;
        private const byte FrogSpecies = 46, SalamanderSpecies = 47;
        // D_800DD704 by item kind: attack power of a thrown item that has no effect of its own.
        private static readonly byte[] ThrownItemPower = { 0, 1, 1, 1, 4, 2, 4, 4, 2, 2, 4, 2, 2, 2, 2, 16, 8, 8, 6, 8 };

        private static bool IsRoses(DungeonItemEntry item) =>
            item != null && item.Kind == CollarKind && item.Subtype == RosesSubtype;

        // Story items and the collar are kept out of a familiar's mouth: the original lets them be lost.
        private static bool IsKeptFromFamiliar(DungeonItemEntry item) =>
            IsBlueCollar(item) || IsPortableElevator(item) || IsRay(item) || (item.Kind == QuestItemKind && !IsOctopusDumplings(item)) ||
            item.Kind == ItemKind.Familiar || Equipped(item);

        // Nothing but food: no effect beyond the MP it restores.
        private static bool IsPlainFood(DungeonItemEntry item) =>
            item.Kind is not (ItemKind.Herb or ItemKind.Fruit or ItemKind.Seed or ItemKind.Ball) &&
            !IsMeat(item) && !IsRoses(item) && !IsOctopusDumplings(item);

        // Item definition flag 0x8000 (SLUS_006.14 item records).
        private static bool IsMetalFood(DungeonItemEntry item) =>
            IsMetalItem(item) || (item.Kind == ItemKind.Shield && item.Subtype == MirrorShield) ||
            (item.Kind == ItemKind.Wand && item.Subtype == ItemSystem.Id.TrainedWand) ||
            (item.Kind == CollarKind && item.Subtype == 14); // Ring

        /// <summary>entity_action_selectors (0x800DDE84): 0 refuses, 1 +3 MP, 2 +50 MP, 3 +100 MP.</summary>
        private static int FoodMode(ActorRecord actor, DungeonItemEntry item)
        {
            byte species = IsFrog(actor) ? FrogSpecies : actor.Species;
            if (species == SalamanderSpecies) return 0;
            bool dragonKin = species is 3 or 4, picket = species == 32, frog = species == FrogSpecies;
            bool vegetarian = species is 13 or 14;
            if (IsPitaFruit(item) || IsMeat(item)) return dragonKin || frog ? 1 : 3;
            if (item.Kind is ItemKind.Herb or ItemKind.Fruit or ItemKind.Seed || IsRoses(item) || IsOctopusDumplings(item))
                return vegetarian || picket ? 2 : 1;
            if (item.Kind == MonsterEgg.Kind) return frog ? 0 : vegetarian ? 1 : species == 36 ? 3 : 2;
            // Owner rule: bells count as metal (the original files them with everything else).
            if (IsMetalFood(item)) return dragonKin ? 3 : picket ? 2 : 0;
            return dragonKin ? 1 : picket ? 2 : 0;
        }

        private static int FoodMp(int mode) => mode switch { 1 => 3, 2 => 50, 3 => 100, _ => 0 };

        private void FeedMp(ActorRecord actor, DungeonItemEntry item) =>
            actor.CurrentMp = Mathf.Min(actor.MaxMp, actor.CurrentMp + PureHeartGain(actor, FoodMp(FoodMode(actor, item))));

        private bool RefusesFood(ActorRecord actor, DungeonItemEntry item) => item.Kind != ItemKind.Ball &&
            (Combat.HasStatus(actor, StatusId.ANOREXIA) || FoodMode(actor, item) == 0);

        private void ReportRefusedFood(ActorRecord actor, DungeonItemEntry item)
        {
            string name = TowerCombatName(actor), food = InventoryItemName(item);
            _message = T($"{name} doesn't want {food}.", $"{name} não quer {food}.");
        }

        /// <summary>Refused food ends on the floor; plain food only restores MP. True when nothing else applies.</summary>
        private bool ResolveFeeding(DungeonItemEntry item, ActorRecord target)
        {
            if (target == _playerActor || item.Kind == ItemKind.Ball) return false;
            if (RefusesFood(target, item))
            {
                ReportRefusedFood(target, item);
                DropItemNear(FruitTargetCell(target) ?? _playerCell, item);
                return true;
            }
            if (!IsPlainFood(item)) return false;
            int mp = target.CurrentMp;
            FeedMp(target, item);
            PlayRetailSound(RetailSfx.FeedFamiliar);
            ShowItemRecovery(target, 0, target.CurrentMp - mp);
            if (target.CurrentMp > mp) BenefitFlash(target);
            string name = TowerCombatName(target), food = InventoryItemName(item);
            _message = T($"{name} ate {food}.", $"{name} comeu {food}.");
            return true;
        }

        private void DropItemNear(Vector2Int cell, DungeonItemEntry item)
        {
            if (!TryFindDiscardCell(cell, out var free) || !PlaceInventoryItem(free, OffBody(item))) return;
            PlayRetailSound(RetailSfx.PutDown);
        }

        // process_record_and_update_linked_state.c: the item strikes with its kind's power and is lost; a miss leaves
        // it on the floor. The projectile's own accuracy is not decoded: Koh's bare-handed value is used.
        private void ResolveThrownImpact(DungeonItemEntry item, ActorRecord target, Vector2Int impact)
        {
            if (IsTrollWeapon(item) && IsTroll(target) && RollActorRange(2) == 0)
            {
                var old = target.Weapon;
                target.Weapon = OffBody(item);
                if (old != null) DropItemNear(impact, old);
                PlayRetailSound(RetailSfx.Equip);
                string name = TowerCombatName(target), weapon = InventoryItemName(item);
                _message = T($"{name} equipped {weapon}.", $"{name} equipou {weapon}.");
                return;
            }
            int kind = (int)item.Kind;
            int power = kind >= 0 && kind < ThrownItemPower.Length ? ThrownItemPower[kind] : 2;
            var projectile = new ActorRecord { CurrentAttack = (byte)power, Luck = AttackLuck(_playerActor) };
            int evasions = _turnEvasions.Count;
            int damage = WithItemCombatEffects(projectile, power, target, _playerCell, impact);
            if (_turnEvasions.Count > evasions)
            {
                _turnEvasions[_turnEvasions.Count - 1] = (_playerActor, target);
                DropItemNear(impact, item);
                return;
            }
            if (_turnCriticals.Remove((projectile, target))) NoteTowerCritical(_playerActor, target);
            int enemy = CreatureIndexOf(target);
            if (enemy >= 0)
            {
                QueueCreatureDamage(_playerActor, enemy, damage);
                return;
            }
            if (target == _familiarActor) _pendingFamiliarDamage += damage;
            else if (target == _blueCollarAlly?.Actor) _pendingBlueCollarDamage += damage;
            else target.Hp = StatByte(target.Hp - damage);
            RecordTowerHit(_playerActor, target, damage, needsActiveFamiliar: target == _familiarActor);
        }

        // apply_monster_egg_reversion_item.c: evolved species return to the form they came from.
        private static byte EggSpeciesAfterRoche(ActorRecord actor) =>
            // Guests that evolve go back one form as well.
            (MonsterSpecies)actor.Species is MonsterSpecies.KING_MADILLON ? (byte)MonsterSpecies.MADILLON :
            (MonsterSpecies)actor.Species is MonsterSpecies.HOWHOOT ? (byte)MonsterSpecies.HOOTKUN :
            (MonsterSpecies)actor.Species is MonsterSpecies.DEMOROID ? (byte)MonsterSpecies.AGOIL :
            (MonsterSpecies)actor.Species is MonsterSpecies.GUNDAGAL ? (byte)MonsterSpecies.BOWDER :
            (MonsterSpecies)actor.Species is MonsterSpecies.LEOSTAR ? (byte)MonsterSpecies.GUNDAGAL :
            (byte)(actor.Species is 3 or 5 or 7 or 9 or 11 or 13 or 15 or 17 or 19 ? actor.Species + 1 : actor.Species);
    }
}
