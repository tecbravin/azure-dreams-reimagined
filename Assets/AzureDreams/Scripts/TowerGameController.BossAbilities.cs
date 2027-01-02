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
            public ActorRecord Captor; // Gonphanto's Capture; null for a vine
        }

        private readonly List<(ActorRecord Caster, Vector2Int Direction)> _pendingSpineWalls = new();
        private readonly HashSet<ActorRecord> _vines = new();
        private readonly Dictionary<ActorRecord, VineHold> _vineHolds = new();
        private readonly List<ActorRecord> _vineHoldScratch = new();
        private float _vineHoldNotice;

        private bool IsVine(ActorRecord actor) => actor != null && _vines.Contains(actor);

        /// <summary>Held by a vine: no step, but every other action. Being moved off the tile breaks the hold.</summary>
        private bool IsHeldByVine(ActorRecord actor) => actor != null && _vineHolds.TryGetValue(actor, out var hold) &&
            TryActorCell(actor, out var cell) && cell == hold.Cell && CaptorHolds(hold.Captor, cell);

        private bool TryQueueSpineWall(ActorRecord actor, GameObject view, Vector2Int from, Vector2Int targetCell)
        {
            if (!IsBoss(actor) || TileDistance(from, targetCell) is < 1 or > SpineWallRange || !IsAligned(from, targetCell) ||
                actor.MpRaw < NativeSpellCost(SpineWallSpell) || RollActorRange(SpineWallOdds) != 0) return false;
            var direction = new Vector2Int(System.Math.Sign(targetCell.x - from.x), System.Math.Sign(targetCell.y - from.y));
            for (var cell = from; cell != targetCell; cell += direction)
                if (!HasThrowPassage(cell, direction)) return false;
            if (!QueueSpeciesAbility(actor, view, direction, NativeSpellCost(SpineWallSpell) / 256, 0x80C, true, null)) return false;
            PresentBossSkillWindup(actor, view, new Color(1f, 0.45f, 0.16f));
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
                if (hold.Captor != null)
                {
                    if (actor.Hp > 0) AddSpeciesMessage(T($"{TowerCombatName(actor)} is free again.", $"{TowerCombatName(actor)} se soltou."));
                }
                else if (hold.Turns <= 0)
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
            _message = IsCaptured(_playerActor)
                ? T("You are captured! You cannot walk, but you can still act.", "Você está preso! Não pode andar, mas ainda pode agir.")
                : T("A vine holds your leg. You cannot walk, but you can still act.",
                "Uma vinha prende sua perna. Você não pode andar, mas ainda pode agir.");
            return true;
        }

        private const int ChargeRange = 5;
        private readonly SpriteRenderer[] _chargeWarnings = new SpriteRenderer[ChargeRange];
        private ActorRecord _chargingNyuel, _runningNyuel;
        private Vector2Int _chargeImpact;
        private Vector2Int _chargeFrom, _chargeStep;
        private int _chargeLength, _chargeTurn;
        private int _nextRoar, _nextSwap;
        private readonly HashSet<ActorRecord> _bossCopies = new();

        private void ClearNyuelCharge()
        {
            for (int i = 0; i < _chargeLength; i++)
            {
                if (_chargeWarnings[i]) RemoveGenerated(_chargeWarnings[i].gameObject);
                _chargeWarnings[i] = null;
            }
            _chargingNyuel = null;
            _chargeLength = 0;
        }

        private bool ChargePassage(Vector2Int cell, Vector2Int step)
        {
            if (!CanTowerStep(cell, step)) return false;
            int index = CreatureAt(cell + step);
            return index < 0 || _creatures[index].Actor.Species != RockSpecies;
        }

        private bool MarkNyuelCharge(CreatureState boss, Vector2Int target)
        {
            int distance = TileDistance(boss.Cell, target);
            if (distance is < 1 or > ChargeRange || !IsAligned(boss.Cell, target) ||
                boss.Actor.MpRaw < 512 || IsHeldByVine(boss.Actor) || IsSacredTile(target)) return false;
            var step = (target - boss.Cell) / distance;
            int length = 0;
            while (length < ChargeRange && ChargePassage(boss.Cell + step * length, step)) length++;
            if (length < distance || !QueueSpeciesAbility(boss.Actor, boss.View, step, 2, 0x80C, true, null)) return false;
            _chargingNyuel = boss.Actor;
            _chargeTurn = _completedTowerTurns;
            _chargeFrom = boss.Cell;
            _chargeStep = step;
            _chargeLength = length;
            for (int i = 0; i < length; i++)
                _chargeWarnings[i] = RainMarker(boss.Cell + step * (i + 1));
            PresentBossSkillWindup(boss.Actor, boss.View, new Color(1f, 0.52f, 0.18f));
            AddSpeciesMessage(T("Nyuel is preparing to charge!", "Nyuel está preparando uma investida!"));
            return true;
        }

        // Resolve after ordinary movement so an occupied destination cannot be shared.
        private void RunNyuelCharge()
        {
            var actor = _chargingNyuel;
            if (actor == null || _completedTowerTurns <= _chargeTurn) return;
            int index = CreatureIndexOf(actor);
            if (index >= 0 && actor.Hp > 0 && _creatures[index].Cell == _chargeFrom &&
                !IsHeldByVine(actor) && _creatureDamage.ForTarget(index) < _creatures[index].Health)
            {
                var boss = _creatures[index];
                var cell = _chargeFrom;
                var landing = cell;
                for (int i = 0; i < _chargeLength && ChargePassage(cell, _chargeStep); i++)
                {
                    cell += _chargeStep;
                    if (IsSacredTile(cell)) continue;
                    if (!TryActorAt(cell, actor, out var victim))
                    {
                        if (cell != _stairCell) landing = cell;
                        continue;
                    }
                    if (victim.Hp == 0) continue;
                    if (victim != _playerActor && victim != _familiarActor && victim != _blueCollarAlly?.Actor)
                    {
                        StrikeBystander(boss, cell);
                        continue;
                    }
                    int damage = WithItemCombatEffects(actor, actor.CurrentAttack, victim, boss.Cell, cell);
                    if (victim == _playerActor) _pendingPlayerDamage += damage;
                    else if (victim == _familiarActor) _pendingFamiliarDamage += damage;
                    else _pendingBlueCollarDamage += damage;
                    RecordTowerHit(actor, victim, damage, needsActiveFamiliar: victim == _familiarActor);
                    QueueKrakenShock(actor, victim, damage);
                    QueueViperAttackDown(actor, victim, damage);
                    QueueNyuelStatus(actor, victim, cell, StatusId.SPEED, damage);
                }
                if (cell != _chargeFrom)
                {
                    _runningNyuel = actor;
                    _chargeImpact = cell;
                    _specialPresentationDuration = Mathf.Max(_specialPresentationDuration,
                        .12f + .035f * TileDistance(_chargeFrom, cell));
                    if (AssetMode.IsReimagined)
                    {
                        if (ParticlesEnabled)
                            for (var dustCell = _chargeFrom; dustCell != cell; dustCell += _chargeStep)
                                SpawnFx(_fxDust, CellPosition(dustCell) + Vector3.up * 0.15f);
                        ShakeCamera(0.09f, 0.22f);
                    }
                }
                SetActorCell(actor, landing);
                boss.Cell = landing;
                _creatures[index] = boss;
                PlayRetailSound(RetailSfx.MonsterAttack, at: CellPosition(landing));
                AddSpeciesMessage(T("Nyuel charged!", "Nyuel avançou!"));
            }
            ClearNyuelCharge();
        }

        private bool TryBossRoar(CreatureState boss)
        {
            if (_completedTowerTurns < _nextRoar) return false;
            bool InRange(ActorRecord actor, Vector2Int cell) =>
                actor != null && actor.Hp > 0 && TileDistance(boss.Cell, cell) <= 4;
            bool koh = InRange(_playerActor, _playerCell);
            bool red = _familiar && InRange(_familiarActor, _familiarCell);
            bool blue = _blueCollarAlly?.View && InRange(_blueCollarAlly.Actor, _blueCollarAlly.Cell);
            if (!koh && !red && !blue) return false;
            _nextRoar = _completedTowerTurns + 7;
            QueueMonsterSpriteAction(boss.View, _playerCell - boss.Cell, casting: true);
            PresentBossSkillWindup(boss.Actor, boss.View, new Color(1f, 0.72f, 0.24f));
            _pendingSpeciesEffects.Add((boss.Actor, () =>
            {
                if (AssetMode.IsReimagined)
                {
                    var roarPos = CellPosition(boss.Cell) + Vector3.up * 0.55f;
                    AddDetail(roarPos, Detail.Finisher, new Color(1f, 0.72f, 0.24f), 0.58f);
                    PulseGlow(roarPos, new Color(1f, .72f, .24f), .7f);
                    ShakeCamera(0.07f, 0.18f);
                }
                AddSpeciesMessage(T("Pulunpa used Fierce Roar!", "Pulunpa usou Rugido Feroz!"));
                if (koh) RoarAt(_playerActor);
                if (red && _familiar) RoarAt(_familiarActor);
                if (blue && _blueCollarAlly?.View) RoarAt(_blueCollarAlly.Actor);
            }));
            return true;
        }

        private void RoarAt(ActorRecord target)
        {
            if (target == null || target.Hp == 0) return;
            string name = TowerCombatName(target);
            _statusShruggedOff = false;
            if (RollActorRange(100) < 40 && InflictSpeciesStatus(target, StatusId.CONFUSION, SpeciesStatusTurns))
                AddSpeciesMessage(T($"{name} is confused!", $"{name} ficou em confusão!"));
            else if (!_statusShruggedOff)
            {
                GuardFeedback(target, false);
                AddSpeciesMessage(T($"{name} resisted.", $"{name} resistiu."));
            }
        }

        private bool TryManoevaSwap(CreatureState boss)
        {
            if (_completedTowerTurns < _nextSwap || _bossCopies.Count == 0) return false;
            ActorRecord partner = null;
            int count = 0;
            foreach (var copy in _creatures)
                if (copy.Health > 0 && copy.Actor.Hp > 0 && _bossCopies.Contains(copy.Actor) &&
                    RollActorRange(++count) == 0) partner = copy.Actor;
            if (partner == null) return false;
            _pendingSpeciesEffects.Add((boss.Actor, () =>
            {
                if (partner.Hp == 0 || !TryActorCell(partner, out var to) || !TryActorCell(boss.Actor, out var from)) return;
                RevertManoevaDisguise(boss.Actor);
                RevertManoevaDisguise(partner);
                PlaceActorAt(boss.Actor, to);
                PlaceActorAt(partner, from);
                _nextSwap = _completedTowerTurns + 5;
                SpawnFx(_fxMagic, CellPosition(from));
                SpawnFx(_fxMagic, CellPosition(to));
                if (AssetMode.IsReimagined && isActiveAndEnabled)
                {
                    var swapGlow = new Color(0.75f, 0.35f, 1f);
                    StartCoroutine(SpellLightFlash(CellPosition(from) + Vector3.up * 0.45f, swapGlow, 1.7f));
                    StartCoroutine(SpellLightFlash(CellPosition(to) + Vector3.up * 0.45f, swapGlow, 1.7f));
                }
                PlayRetailSound((RetailSfx)0x705, at: CellPosition(to));
                AddSpeciesMessage(T("Manoeva swapped places with a copy!", "Manoeva trocou de lugar com uma cópia!"));
            }));
            return true;
        }

        private void ResetBossAbilities()
        {
            _pendingSpineWalls.Clear();
            ClearNyuelCharge();
            ResetBossPresentation();
            _nextRoar = _nextSwap = 0;
            _bossCopies.Clear();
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
                    (_blueCollarAlly?.View && candidate == _blueCollarAlly.Cell) ||
                    BellCellOccupied(candidate) || IsReservedThisTurn(candidate) || _towerItemTraps?.GetItemAt(candidate) != null) continue;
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
                if (!SpawnManagedCreature(open, MonsterSpecies.MANOEVA, levelOverride: boss.Level, allowSpawnSleep: false,
                    paletteOverride: _floorBoss?.Palette ?? MonsterPaletteVariant.Enemy)) break;
                var copy = _creatures[^1];
                ReserveSpawnTile(copy.Actor);
                _bossCopies.Add(copy.Actor);
                copy.Health = Mathf.Max(1, left / 2);
                copy.Actor.Hp = StatByte(copy.Health);
                _creatures[^1] = copy;
                var sprite = copy.View.GetComponentInChildren<MonsterTurnSpriteView>(true);
                if (sprite && _floorBoss?.HdPalette != null) sprite.SetHdVariant(_floorBoss.HdPalette);
                if (AssetMode.IsReimagined)
                {
                    var spawnPos = CellPosition(open) + Vector3.up * 0.35f;
                    AddDetail(spawnPos, Detail.Splash, new Color(0.62f, 0.72f, 1f), 0.42f);
                    if (ParticlesEnabled) SpawnFx(_fxMagic, spawnPos);
                }
            }
            if (made > 0)
                AddSpeciesMessage(T($"{TowerCombatName(boss)} makes copies of itself!", $"{TowerCombatName(boss)} criou cópias de si!"));
        }
    }
}
