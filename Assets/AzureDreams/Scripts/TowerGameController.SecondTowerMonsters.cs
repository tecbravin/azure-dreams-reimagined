using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Second tower only, requested by the owner (not original): Killer, Maximum and Dragon also hunt the other
    /// monsters and keep the experience, and wild monsters may use their species' hidden spell.
    /// </summary>
    public sealed partial class TowerGameController
    {
        // Struck this phase: the victim stays on the tile the attack was aimed at.
        private readonly HashSet<ActorRecord> _huntedThisPhase = new();
        private readonly Dictionary<ActorRecord, int> _monsterMirrors = new();

        private bool HuntsMonsters(ActorRecord actor) => InSecondTower &&
            (MonsterSpecies)actor.Species is MonsterSpecies.KILLER or MonsterSpecies.MAXIMUM or MonsterSpecies.DRAGON;

        private bool CanBeHunted(CreatureState prey, ActorRecord hunter) =>
            prey.Actor != hunter && prey.Health > 0 && prey.Actor.Hp > 0 && prey.Actor.Species is >= 1 and <= 47 &&
            prey.Actor != _landingMonster && !IsSubmerged(prey.Actor) && !IsInvisible(prey.Actor) &&
            !_manoevaDisguised.ContainsKey(prey.Actor);

        // Fights elsewhere on the floor are resolved without sounds, log lines or a pause in Koh's walk.
        private bool SeesMonsterFight(Vector2Int cell)
        {
            if (TileDistance(cell, _playerCell) <= CombatMovementRadius) return true;
            int room = ActorRoomAt(_playerCell);
            return room >= 0 && room == ActorRoomAt(cell);
        }

        private bool IsUnseenMonsterFight(ActorRecord attacker, ActorRecord target)
        {
            if (!InSecondTower || attacker == null || target == null) return false;
            int from = CreatureIndexOf(attacker), to = CreatureIndexOf(target);
            return from >= 0 && to >= 0 && !SeesMonsterFight(_creatures[from].Cell) && !SeesMonsterFight(_creatures[to].Cell);
        }

        private bool HasSeenCreatureHit()
        {
            for (int i = 0; i < _creatureHits.Count; i++)
                if (!IsUnseenMonsterFight(_creatureHits[i].Attacker, _creatures[_creatureHits[i].TargetIndex].Actor)) return true;
            return false;
        }

        private int WildSpell(ActorRecord actor)
        {
            if (BossSpell(actor) is var own && own > 0) return own;
            var profile = UnitProfile(actor.Species);
            int native = profile?.nativeSpellId ?? 0;
            return native > 0 || !InSecondTower ? native : profile?.hiddenSpellId ?? 0;
        }

        // ability_eligibility.c: actor flags14 bit0x10000 latches this 1/4 gate once.
        private bool WildSpellGate(ActorRecord actor, Vector2Int from)
        {
            // A boss with its own spells casts one turn in four instead of rolling once for its whole life.
            if (_floorBoss?.Spells != null && IsBoss(actor))
                return RollActorRange(4) == 0 && !Combat.HasStatus(actor, StatusId.MAGIC_BIND) && CanCastMagic(actor);
            var mind = MindOf(actor);
            if (!mind.SpellGateRolled)
            {
                mind.SpellGateRolled = true;
                mind.SpellGateEnabled = TileDistance(from, _playerCell) < 17 &&
                    RollActorRange(4) == 0 && !Combat.HasStatus(actor, StatusId.MAGIC_BIND);
            }
            return mind.SpellGateEnabled && CanCastMagic(actor);
        }

        private bool MonsterMirrorActive(ActorRecord actor) => actor != null && _monsterMirrors.ContainsKey(actor);

        private void TickMonsterMirrors()
        {
            if (_monsterMirrors.Count == 0) return;
            foreach (var actor in new List<ActorRecord>(_monsterMirrors.Keys))
                if (actor.Hp == 0 || --_monsterMirrors[actor] <= 0) _monsterMirrors.Remove(actor);
        }

        /// <summary>Hidden spells that are neither damage, status nor healing: DeWall, DeMirror, DeRock and LoDown.</summary>
        private bool TryHiddenSupportSpell(CreatureState creature, ActorRecord target, Vector2Int targetCell)
        {
            var actor = creature.Actor;
            var from = creature.Cell;
            if (!InSecondTower || target == null || IsSubmerged(actor)) return false;
            int spell = WildSpell(actor), family = SpellFamily(spell);
            if (family is not (5 or 6 or 7 or 13) || !WildSpellGate(actor, from)) return false;
            int distance = TileDistance(from, targetCell);
            var direction = HeadingStep(RoundedHeading(from, targetCell).Heading);
            var front = from + direction;
            bool useful = family switch
            {
                5 => !Combat.HasStatus(actor, WallProtectionStatus(spell)),
                6 => !MonsterMirrorActive(actor),
                7 => distance >= 2 && HasTowerPassage(from, direction) && front != _stairCell && front != _playerCell &&
                    !BellCellOccupied(front) && !_itemMarkers.ContainsKey(front),
                _ => distance <= WildSpellRange[spell] && target.Level > 1 && !IsSacredTile(targetCell) &&
                    IsAligned(from, targetCell) && FamiliarHasSight(from, targetCell, clearShot: true)
            };
            // One chance in four per turn, so a monster with the gift does not spend every turn casting.
            if (!useful || RollActorRange(4) != 0) return false;
            int cost = NativeSpellCost(spell);
            if ((actor.MpRaw < ConservedMpCost(actor, cost) && !_mpProtection.ContainsKey(actor)) ||
                !SpendMonsterMp(actor, cost)) return false;

            RevertManoevaDisguise(actor);
            bool reflected = family == 13 && ReflectMonsterSpell(target);
            if (family == 13 && CreatureIndexOf(target) >= 0) _huntedThisPhase.Add(target);
            int element = UnitElement(actor);
            string caster = TowerCombatName(actor);
            if (SeesMonsterFight(from))
            {
                QueueMonsterSpriteAction(creature.View, direction, casting: true);
                var end = family == 7 ? front : family == 13 && !reflected ? targetCell : from;
                QueueSpellCue(spell, element, from, end, reflected ? targetCell : null);
                AddSpeciesMessage(T($"{caster} casts {CommandSpellName(spell)}.", $"{caster} usa {CommandSpellName(spell)}."));
            }
            _pendingSpeciesEffects.Add((actor, () =>
            {
                if (family == 6)
                {
                    _monsterMirrors[actor] = 8;
                    return;
                }
                var victim = reflected ? actor : target;
                if (victim.Hp == 0) return;
                int level = victim.Level;
                ResolveCrystalBall(spell, element, actor, victim, from, front, direction, front, actor.Level);
                if (family != 13 || victim.Level >= level || IsUnseenMonsterFight(actor, victim)) return;
                string name = TowerCombatName(victim);
                AddSpeciesMessage(T($"{name} drops to level {victim.Level}.", $"{name} caiu para o nível {victim.Level}."));
            }));
            return true;
        }
    }
}
