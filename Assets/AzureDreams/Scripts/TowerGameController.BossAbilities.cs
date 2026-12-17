using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Boss skills of the second tower (owner's rules, not in the original).
    /// Floor 60, Manoeva: every blow it survives makes two copies of itself; the Vital Sword prevents it.
    /// Floor 80, Mandara: SpineWall raises thorny vines (60 HP) on the six tiles in front of it. A unit standing
    /// on one of them takes LaGrave damage instead and its leg is held: for three turns it cannot leave its tile,
    /// but may do anything else.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const int SpineWallRange = 6, SpineWallVineHp = 60, SpineWallHoldTurns = 3;
        private const int SpineWallSpell = 43; // LaGrave: power, MP cost and fire element
        private const int SpineWallOdds = 3; // one turn in three with somebody lined up
        private const int ManoevaBossCopies = 2;

        private sealed class VineHold
        {
            public Vector2Int Cell;
            public int Turns;
            public GameObject View;
        }

        private readonly List<(ActorRecord Caster, Vector2Int Direction)> _pendingSpineWalls = new();
        private readonly HashSet<ActorRecord> _vines = new();
        private readonly Dictionary<ActorRecord, VineHold> _vineHolds = new();
        private readonly List<ActorRecord> _vineHoldScratch = new();
        private float _vineHoldNotice;

        private bool IsVine(ActorRecord actor) => actor != null && _vines.Contains(actor);

        /// <summary>Held by a vine: no step, but every other action. Being moved off the tile breaks the hold.</summary>
        private bool IsHeldByVine(ActorRecord actor) => actor != null && _vineHolds.TryGetValue(actor, out var hold) &&
            TryActorCell(actor, out var cell) && cell == hold.Cell;

        private bool TryQueueSpineWall(ActorRecord actor, GameObject view, Vector2Int from, Vector2Int targetCell)
        {
            if (!IsBoss(actor) || TileDistance(from, targetCell) is < 1 or > SpineWallRange || !IsAligned(from, targetCell) ||
                actor.MpRaw < NativeSpellCost(SpineWallSpell) || RollActorRange(SpineWallOdds) != 0) return false;
            var direction = new Vector2Int(System.Math.Sign(targetCell.x - from.x), System.Math.Sign(targetCell.y - from.y));
            for (var cell = from; cell != targetCell; cell += direction)
                if (!HasThrowPassage(cell, direction)) return false;
            if (!QueueSpeciesAbility(actor, view, direction, NativeSpellCost(SpineWallSpell) / 256, 0x80C, true, null)) return false;
            _pendingSpineWalls.Add((actor, direction));
            return true;
        }

        /// <summary>Runs before the phase commits its damage, like the Glacier's boulder.</summary>
        private void ResolveSpineWalls()
        {
            foreach (var (caster, direction) in _pendingSpineWalls)
            {
                int index = CreatureIndexOf(caster);
                if (index < 0 || _creatureDamage.ForTarget(index) >= _creatures[index].Health) continue;
                AddSpeciesMessage(T($"{TowerCombatName(caster)} cast SpineWall!", $"{TowerCombatName(caster)} lançou SpineWall!"));
                var cell = _creatures[index].Cell;
                for (int i = 0; i < SpineWallRange && HasThrowPassage(cell, direction); i++)
                {
                    cell += direction;
                    if (TryActorAt(cell, caster, out var victim))
                    {
                        if (victim.Species != RockSpecies) CatchInVine(caster, victim, cell, i);
                    }
                    else if (IsOpenSpeciesTile(cell)) RaiseVine(cell, i);
                }
            }
            _pendingSpineWalls.Clear();
        }

        private void RaiseVine(Vector2Int cell, int order)
        {
            if (_creatures.Count + _thrownEggs.Count >= SpeciesSpawnLimit) return;
            // Same inert obstacle as Volcano's rock: it can be struck by anybody and never acts.
            var actor = CreateTowerEnemy((MonsterSpecies)RockSpecies, 1, allowSpawnSleep: false);
            actor.MaxHp = actor.Hp = SpineWallVineHp;
            SetActorCell(actor, cell);
            _vines.Add(actor);
            _creatures.Add(new CreatureState { Actor = actor, Cell = cell, Health = actor.Hp, View = CreateVineView(cell, false, order) });
        }

        private void QueueFireHazardDamage(ActorRecord caster, ActorRecord victim, int damage)
        {
            int enemy = CreatureIndexOf(victim);
            if (enemy >= 0) QueueCreatureDamage(caster, enemy, damage, element: Element.Fire);
            else
            {
                if (victim == _playerActor) _pendingPlayerDamage += damage;
                else if (victim == _familiarActor) _pendingFamiliarDamage += damage;
                else if (victim == _blueCollarAlly?.Actor) _pendingBlueCollarDamage += damage;
                else victim.Hp = StatByte(victim.Hp - damage);
                RecordTowerHit(caster, victim, damage, needsActiveFamiliar: victim == _familiarActor, element: Element.Fire);
            }
        }

        private void CatchInVine(ActorRecord caster, ActorRecord victim, Vector2Int cell, int order)
        {
            int damage = SpellOrImpactDamage(victim, DirectSpellPower(SpineWallSpell), caster.Level, Element.Fire, caster);
            QueueFireHazardDamage(caster, victim, damage);
            if (_vineHolds.Remove(victim, out var old) && old.View) RemoveGenerated(old.View);
            // The turn being resolved also counts down, hence the extra one.
            _vineHolds[victim] = new VineHold { Cell = cell, Turns = SpineWallHoldTurns + 1, View = CreateVineView(cell, true, order) };
            AddSpeciesMessage(T($"A vine holds {TowerCombatName(victim)} by the leg!", $"Uma vinha prende a perna de {TowerCombatName(victim)}!"));
        }

        private GameObject CreateVineView(Vector2Int cell, bool hold, int order)
        {
            var view = CreateMarker(cell, hold ? "Vine hold" : "SpineWall vine", _wallMaterial, PrimitiveType.Cube, 1f, 0f);
            view.AddComponent<SpineVineView>().Initialize(hold, cell.x * 7 + cell.y * 13, order * 0.06f);
            return view;
        }

        private void TickVineHolds()
        {
            if (_vineHolds.Count == 0) return;
            _vineHoldScratch.Clear();
            _vineHoldScratch.AddRange(_vineHolds.Keys);
            foreach (var actor in _vineHoldScratch)
            {
                var hold = _vineHolds[actor];
                if (IsHeldByVine(actor) && actor.Hp > 0 && --hold.Turns > 0) continue;
                _vineHolds.Remove(actor);
                if (hold.View) RemoveGenerated(hold.View);
                if (hold.Turns <= 0)
                    AddSpeciesMessage(T($"The vine lets go of {TowerCombatName(actor)}.", $"A vinha solta {TowerCombatName(actor)}."));
            }
        }

        /// <summary>Koh turns towards the step but stays; no turn is spent, so another action can be chosen.</summary>
        private bool RefuseHeldStep()
        {
            if (!IsHeldByVine(_playerActor)) return false;
            ResetTowerPushHold();
            if (Time.unscaledTime < _vineHoldNotice) return true;
            _vineHoldNotice = Time.unscaledTime + 2f;
            _message = T("A vine holds your leg. You cannot walk, but you can still act.",
                "Uma vinha prende sua perna. Você não pode andar, mas ainda pode agir.");
            return true;
        }

        private void ResetBossAbilities()
        {
            _pendingSpineWalls.Clear();
            _vines.Clear();
            _vineHolds.Clear(); // the views belong to the floor and go with it
        }

        // ----- Manoeva -----------------------------------------------------------------------

        private Vector2Int? FindManoevaCopyCell(Vector2Int cell)
        {
            foreach (var step in BellSteps)
            {
                var candidate = cell + step;
                if (!InsideMap(candidate) || _walls.Contains(candidate) || _npcCells.Contains(candidate) || candidate == _stairCell ||
                    BellCellOccupied(candidate) || _towerItemTraps?.GetItemAt(candidate) != null) continue;
                return candidate;
            }
            return null;
        }

        /// <summary>
        /// The boss keeps its own HP; each copy is born with half of what the boss has left, as a split Manoeva is,
        /// and looks exactly like it. The copies are ordinary Manoevas.
        /// </summary>
        private void CopyBossManoeva(ActorRecord boss, int damage, Vector2Int cell)
        {
            int left = boss.Hp - CapBossDamage(damage, boss);
            if (left <= 0) return;
            int made = 0;
            for (; made < ManoevaBossCopies && _creatures.Count < SpeciesSpawnLimit; made++)
            {
                if (FindManoevaCopyCell(cell) is not { } open) break;
                SpawnManagedCreature(open, MonsterSpecies.MANOEVA, levelOverride: boss.Level, allowSpawnSleep: false,
                    paletteOverride: _floorBoss?.Palette ?? MonsterPaletteVariant.Enemy);
                var copy = _creatures[^1];
                copy.Health = Mathf.Max(1, left / 2);
                copy.Actor.Hp = StatByte(copy.Health);
                _creatures[^1] = copy;
                var sprite = copy.View.GetComponentInChildren<MonsterTurnSpriteView>(true);
                if (sprite && _floorBoss?.HdPalette != null) sprite.SetHdVariant(_floorBoss.HdPalette);
            }
            if (made > 0)
                AddSpeciesMessage(T($"{TowerCombatName(boss)} makes copies of itself!", $"{TowerCombatName(boss)} criou cópias de si!"));
        }
    }
}
