using AzureDreams.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        [SerializeField] private string _liftBinding = "<Keyboard>/x";
        private InputAction _liftAction;
        private GameObject _carriedView;
        private CreatureState _carriedMonster;
        private DungeonItemEntry _carriedItem;
        private bool _carriedSalvage;
        private bool _carriedFamiliar;
        private ActorRecord _landingMonster;
        private bool _landingFamiliar;
        private GameObject _releasedView;
        private Vector3 _releaseFrom, _releaseTo;
        private Vector3? _releaseImpact;
        private bool _releaseThrown;
        private GameObject _salvageMarker;

        // Species flags transcribed from JustDevinMonsterMechanics.json.
        private static bool IsLiftable(byte species) => (MonsterSpecies)species is
            MonsterSpecies.ARACHNE or MonsterSpecies.BARONG or MonsterSpecies.CLOWN or
            MonsterSpecies.DREAMIN or MonsterSpecies.GARUDA or MonsterSpecies.GRIFFON or
            MonsterSpecies.KEWNE or MonsterSpecies.KID or MonsterSpecies.PICKET or
            MonsterSpecies.PULUNPA or MonsterSpecies.STEALTH or MonsterSpecies.TROLL or
            MonsterSpecies.TYRANT or MonsterSpecies.U_BOAT or MonsterSpecies.UNICORN or
            MonsterSpecies.VIPER or MonsterSpecies.VOLCANO or MonsterSpecies.ZU;

        public bool TryTowerLift()
        {
            if (IsFrog(_playerActor)) return false;
            if (!CanUseLift()) return false;
            if (KohSkipsAction) return TryTowerAction(Vector2Int.zero);
            if (_carriedView) return ReleaseCarriedObject(_towerFacing, false);

            var front = _playerCell + _towerFacing;
            if (_npcCells.Contains(front)) return FailTowerLift();
            int index = CreatureAt(front);
            if (index < 0) index = CreatureAt(_playerCell);
            bool familiar = index < 0 && _familiar && (_familiarCell == front || _familiarCell == _playerCell);
            if (index >= 0 || familiar)
            {
                var actor = familiar ? _familiarActor : _creatures[index].Actor;
                if (IsSubmerged(actor)) return FailTowerLift();
                bool unusual = !IsLiftable(actor.Species) && SeedAllowsHandling(actor);
                if (!IsLiftable(actor.Species) && !unusual)
                {
                    _message = T("That monster is too heavy to lift.", "Esse monstro é pesado demais para levantar.");
                    return ResistTowerLift(actor);
                }
                // Use the run RNG. Awake hostile monsters resist one attempt in four.
                if (!familiar && !MonsterExhausted(actor) && !Combat.HasStatus(actor, StatusId.SLEEP) && (unusual ? _towerRun.Rng.Next() % 8 < 3 : _towerRun.Rng.Next() % 4 == 0))
                {
                    _message = T("The monster resists your lift.", "O monstro resiste.");
                    return ResistTowerLift(actor);
                }
                if (familiar)
                {
                    _carriedFamiliar = true;
                    _carriedView = _familiar;
                    _carriedView.GetComponent<KewneSpriteView>()?.SetCarried(true);
                    _familiar = null;
                    // The carried view follows Koh, but only Koh occupies his tile.
                    SetActorCell(actor, new Vector2Int(-1, -1));
                    Animate(_familiarAnimation, false);
                }
                else
                {
                    _carriedMonster = _creatures[index];
                    _creatures.RemoveAt(index);
                    _carriedView = _carriedMonster.View;
                    Animate(_carriedMonster.Animation, false);
                }
            }
            else if (!TakeFloorObject(front) && !TakeFloorObject(_playerCell))
            {
                return FailTowerLift();
            }

            PlayRetailSound(RetailSfx.Lift, at: CellPosition(_playerCell));
            PresentCarry(0f);
            // Picking up a floor item only changes ownership; monsters and
            // familiars still spend a turn when lifted, as before.
            if (_carriedItem != null) return true;
            return TryTowerAction(Vector2Int.zero);
        }

        private void DropCarriedObjectForFrog()
        {
            if (!_carriedView || _area != Area.Tower) return;
            Vector2Int landing = _playerCell + _towerFacing;
            bool available = CanDropFrogObjectAt(landing);
            int side = _towerFloorLayout?.SideLength ?? 64;
            for (int radius = 1; !available && radius < side; radius++)
            for (int y = -radius; !available && y <= radius; y++)
            for (int x = -radius; !available && x <= radius; x++)
            {
                if (Mathf.Max(Mathf.Abs(x),Mathf.Abs(y)) != radius) continue;
                var cell = _playerCell + new Vector2Int(x,y);
                if (!CanDropFrogObjectAt(cell)) continue;
                landing = cell; available = true;
            }
            // A completely surrounded Koh can still release at his feet rather
            // than retain a held object in frog form.
            if (!available) { landing = _playerCell; available = CanDropFrogObjectAt(landing); }
            if (!available) return;
            if (_carriedItem != null && _towerItemTraps?.TryPlaceItem(landing,_carriedItem) != true) return;
            bool monster = _carriedMonster.Actor != null || _carriedFamiliar;
            var view = _carriedView;
            if (_carriedFamiliar)
            {
                _familiar = view; _familiarCell = landing;
                SetActorCell(_familiarActor,landing);
                view.GetComponent<KewneSpriteView>()?.SetCarried(false);
            }
            else if (_carriedMonster.Actor != null)
            {
                _carriedMonster.Cell = landing;
                SetActorCell(_carriedMonster.Actor,landing);
                _creatures.Add(_carriedMonster);
            }
            else if (_carriedSalvage) { _lootCell = landing; _hasLoot = true; }
            else _itemMarkers[landing] = view;
            view.transform.position = ThrowLandingPosition(landing,monster);
            if (view.TryGetComponent<BoxCollider>(out var collider)) collider.enabled = true;
            _carriedView = null; _carriedItem = null; _carriedMonster = default;
            _carriedFamiliar = _carriedSalvage = false;
            ResetTowerPushHold();
        }

        private bool CanDropFrogObjectAt(Vector2Int cell) => CanLandObject(cell) &&
            _towerFloorLayout?.IsWalkable(cell.x,cell.y) == true &&
            _towerItemTraps?.GetItemAt(cell) == null;

        private bool CanUseLift() => _area == Area.Tower && !_turnBusy && !_elevatorAscending && !MonsterDenPlaying &&
            _player && _mapView != MapView.Full;

        private int CreatureAt(Vector2Int cell)
        {
            for (int i = 0; i < _creatures.Count; i++)
                if (_creatures[i].Cell == cell) return i;
            return -1;
        }

        private bool TakeFloorObject(Vector2Int cell)
        {
            if (IsFrog(_playerActor)) return false;
            if (_hasLoot && cell == _lootCell && _salvageMarker)
            {
                _hasLoot = false;
                _carriedSalvage = true;
                _carriedView = _salvageMarker;
                return true;
            }
            if (IsBlueCollar(_towerItemTraps?.GetItemAt(cell)))
            {
                PutGroundItemInBag(cell);
                return false;
            }
            if (!_itemMarkers.TryGetValue(cell, out var view) || !view) return false;
            _carriedItem = _towerItemTraps?.TakeItem(cell);
            if (_towerItemTraps != null && _carriedItem == null) return false;
            _itemMarkers.Remove(cell);
            _carriedView = view;
            return true;
        }

        private bool CanLandObject(Vector2Int cell) =>
            InsideMap(cell) && !_walls.Contains(cell) && !_npcCells.Contains(cell) &&
            cell != _stairCell && (!_familiar || cell != _familiarCell) &&
            (_carriedMonster.Actor == null || !IsSacredTile(cell)) &&
            CreatureAt(cell) < 0 && ThrownEggBlocking(cell) == null &&
            !_itemMarkers.ContainsKey(cell) && (!_hasLoot || cell != _lootCell);

        private bool HasThrowPassage(Vector2Int from, Vector2Int step)
        {
            if (!CanTowerStep(from, step)) return false;
            if (step.x == 0 || step.y == 0) return true;
            return CanTowerStep(from, new Vector2Int(step.x, 0)) &&
                CanTowerStep(from, new Vector2Int(0, step.y));
        }

        private Vector3 ThrowLandingPosition(Vector2Int cell, bool actor) =>
            actor ? CellPosition(cell) : new Vector3(cell.x, WorldItemHeight + TowerGroundY(cell), cell.y);

        private static Vector3 ReleaseArc(Vector3 from, Vector3 to, float progress, bool throwing)
        {
            float t = !throwing && AssetMode.IsReimagined ? Mathf.SmoothStep(0f, 1f, progress) : progress;
            return Vector3.Lerp(from, to, t) + Vector3.up * (throwing ? Mathf.Sin(progress * Mathf.PI) * 0.9f : 0f);
        }

        private const int PlayerThrowRange = 8;

        private bool WithinThrowRange(Vector2Int cell) =>
            Mathf.Max(Mathf.Abs(cell.x - _playerCell.x), Mathf.Abs(cell.y - _playerCell.y)) <= PlayerThrowRange;

        // Use the tower grid for collisions. Visual colliders (including floor and loot)
        // are not obstacles, and the arc is only presentation.
        private bool PlayerThrowPassage(Vector2Int from, Vector2Int direction) =>
            HasTowerPassage(from, direction) && CanStrike(from, from + direction);

        private bool CanReceiveThrow(Vector2Int cell) =>
            CanLandObject(cell) && !(_blueCollarAlly?.View && _blueCollarAlly.Cell == cell) &&
            (_carriedItem == null || _towerItemTraps == null || DiscardCellHasRoom(cell));

        private bool TryBounceLanding(Vector2Int origin, out Vector2Int landing)
        {
            for (int i = 0; i < 8; i++)
            {
                var (x, y) = DirStep.Step(i);
                var step = new Vector2Int(x, y);
                var neighbor = origin + step;
                if (neighbor == _playerCell || !WithinThrowRange(neighbor) ||
                    !PlayerThrowPassage(origin, step) || !CanReceiveThrow(neighbor)) continue;
                landing = neighbor;
                return true;
            }
            landing = _playerCell;
            return false;
        }

        private (Vector2Int landing, Vector2Int? struckCell, bool impact, int target,
            bool hitFamiliar, bool hitBlue, ThrownEggAlly hitAlly) TraceRelease(Vector2Int direction, bool throwing, bool isMonster)
        {
            var landing = _playerCell;
            bool impact = false;
            bool hitFamiliar = false;
            bool hitBlue = false;
            ThrownEggAlly hitAlly = null;
            int target = -1;
            var previous = _playerCell;
            Vector2Int? struckCell = null;
            for (int distance = 1; distance <= (throwing ? PlayerThrowRange : 1); distance++)
            {
                var cell = previous + direction;
                bool passage = throwing ? PlayerThrowPassage(previous, direction) : HasThrowPassage(previous, direction);
                bool adjacentStrike = throwing && distance == 1 && CanStrike(previous, cell);
                if (!passage && !adjacentStrike)
                {
                    impact = InsideMap(cell);
                    break;
                }

                int enemy = CreatureAt(cell);
                if (enemy >= 0 && IsSubmerged(_creatures[enemy].Actor)) enemy = -1;
                bool familiar = _familiar && cell == _familiarCell && !IsSubmerged(_familiarActor);
                bool blue = _blueCollarAlly != null && _blueCollarAlly.View && _blueCollarAlly.Actor.Hp > 0 &&
                    cell == _blueCollarAlly.Cell && !IsSubmerged(_blueCollarAlly.Actor);
                var ally = ThrownEggBlocking(cell);
                if (ally != null && IsSubmerged(ally.Actor)) ally = null;
                bool hitsUnit = enemy >= 0 || familiar || blue || ally != null;
                if (hitsUnit)
                {
                    struckCell = cell;
                    target = enemy;
                    hitFamiliar = familiar;
                    hitBlue = blue;
                    hitAlly = ally;
                    impact = true;
                    break;
                }
                if (!passage) { impact = true; break; }
                if (throwing ? CanReceiveThrow(cell) : CanLandObject(cell))
                {
                    landing = cell;
                }
                previous = cell;
            }

            // At point blank, rebound beside the target or Koh, never onto another actor.
            if (throwing && isMonster && landing == _playerCell &&
                (!struckCell.HasValue || !TryBounceLanding(struckCell.Value, out landing)))
            {
                if (!TryBounceLanding(_playerCell, out landing) && _towerItemTraps != null &&
                    TryFindDiscardCell(_playerCell, out var spare, discarding: true, forThrow: true))
                    landing = spare;
            }

            return (landing, struckCell, impact, target, hitFamiliar, hitBlue, hitAlly);
        }

        private bool ReleaseCarriedObject(Vector2Int direction, bool throwing)
        {
            if (!CanUseLift() || !IsTowerAttackDirection(direction)) return false;
            if (KohSkipsAction) return TryTowerAction(Vector2Int.zero);
            Vector3 releaseOrigin = _carriedView.transform.position;
            if (throwing && TryThrowAtFallenKewne(direction, out bool thrownAtKewne)) return thrownAtKewne;
            bool isMonster = _carriedMonster.Actor != null || _carriedFamiliar;
            var (landing, struckCell, impact, target, hitFamiliar, hitBlue, hitAlly) = TraceRelease(direction, throwing, isMonster);
            Vector3 flightEnd = struckCell.HasValue
                ? CellPosition(struckCell.Value) - new Vector3(direction.x, 0f, direction.y).normalized * .33f
                : ThrowLandingPosition(landing, isMonster);
            if (throwing && _carriedItem != null && (target >= 0 || hitFamiliar || hitBlue || hitAlly != null || _carriedItem.Kind == MonsterEgg.Kind))
            {
                var hit = target >= 0 ? _creatures[target].Actor : hitFamiliar ? _familiarActor : hitBlue ? _blueCollarAlly.Actor : hitAlly?.Actor;
                Vector2Int impactCell = target >= 0 ? _creatures[target].Cell : hitFamiliar ? _familiarCell : hitBlue ? _blueCollarAlly.Cell : hitAlly?.Cell ?? landing;
                return ThrowInventoryItem(hit, impactCell, landing, flightEnd);
            }

            // A thrown item always leaves Koh's hands: with no room ahead it drops on the nearest free tile.
            if (throwing && _carriedItem != null && landing == _playerCell && !CanReceiveThrow(landing) &&
                TryFindDiscardCell(_playerCell, out var spare, forThrow: true)) landing = spare;

            if (landing == _playerCell && (isMonster || !throwing || !CanLandObject(landing)))
            {
                _message = T("There is no free tile to put it down.", "Não há espaço livre para colocá-lo no chão.");
                return false;
            }

            if (_carriedItem != null && _towerItemTraps?.TryPlaceItem(landing, _carriedItem) != true)
                return false;

            TryTowerFace(direction);
            _releasedView = _carriedView;
            _releaseFrom = releaseOrigin;
            _releaseTo = ThrowLandingPosition(landing, isMonster);
            _releaseImpact = throwing && struckCell.HasValue ? flightEnd : null;
            _releaseThrown = throwing;
            PlayRetailSound(throwing ? RetailSfx.Throw : RetailSfx.PutDown, at: CellPosition(_playerCell));

            int releasedIndex = -1;
            int familiarImpactDamage = 0;
            if (_carriedFamiliar)
            {
                _familiar = _carriedView;
                _familiar.GetComponent<KewneSpriteView>()?.SetCarried(false);
                _familiarCell = landing;
                _landingFamiliar = true;
                if (throwing && impact)
                {
                    familiarImpactDamage = SpellOrImpactDamage(_familiarActor, 4, 1);
                    AdjustItemHealth(_familiarActor, -familiarImpactDamage);
                }
            }
            else if (isMonster)
            {
                _carriedMonster.Cell = landing;
                _landingMonster = _carriedMonster.Actor;
                releasedIndex = _creatures.Count;
                _creatures.Add(_carriedMonster);
            }
            else if (_carriedSalvage)
            {
                _lootCell = landing;
                _hasLoot = true;
            }
            else
            {
                _itemMarkers.Add(landing, _carriedView);
            }
            _carriedView = null;
            _carriedMonster = default;
            _carriedItem = null;
            _carriedFamiliar = _carriedSalvage = false;

            TryTowerAction(Vector2Int.zero);
            _landingMonster = null;
            _landingFamiliar = false;
            if (throwing && impact)
            {
                RecordTowerHit(_playerActor, _familiarActor, familiarImpactDamage);
                if (releasedIndex >= 0)
                    QueueCreatureDamage(_playerActor, releasedIndex, SpellOrImpactDamage(_creatures[releasedIndex].Actor, 4, 1));
                if (isMonster && target >= 0)
                    QueueCreatureDamage(_playerActor, target, SpellOrImpactDamage(_creatures[target].Actor, 8, 1));
                if (isMonster && hitFamiliar)
                {
                    int damage = SpellOrImpactDamage(_familiarActor, 8, 1);
                    _pendingFamiliarDamage += damage;
                    RecordTowerHit(_playerActor, _familiarActor, damage, needsActiveFamiliar: true);
                }
                if (isMonster && hitBlue && _blueCollarAlly != null)
                {
                    int damage = SpellOrImpactDamage(_blueCollarAlly.Actor, 8, 1);
                    _pendingBlueCollarDamage += damage;
                    RecordTowerHit(_playerActor, _blueCollarAlly.Actor, damage, needsActiveFamiliar: false);
                }
            }
            if (!throwing) _message = T("You set the object down.", "Você coloca o objeto no chão.");
            return true;
        }

        private bool ThrowInventoryItem(ActorRecord hit, Vector2Int impact, Vector2Int landing, Vector3 flightEnd)
        {
            var item = _carriedItem;
            var view = _carriedView;
            if (!TryTowerAction(Vector2Int.zero)) return false;
            _releasedView = view;
            _releaseFrom = view.transform.position;
            _releaseImpact = null;
            _releaseTo = flightEnd;
            _releaseThrown = true;
            PlayRetailSound(RetailSfx.Throw, at: CellPosition(_playerCell));
            _carriedItem = null;
            _carriedView = null;
            _pendingItemCommand = () =>
            {
                RemoveGenerated(view);
                ResolveThrownItem(item, hit, impact, landing);
            };
            return true;
        }

        private bool ThrowInFlight => _releasedView && _releaseThrown;

        private static float ThrowFlightDuration(Vector3 from, Vector3 to)
        {
            float distance = new Vector2(to.x - from.x, to.z - from.z).magnitude;
            return Mathf.Clamp(0.35f + 0.055f * distance, 0.35f, 0.8f);
        }

        private void PresentCarry(float progress)
        {
            if (_carriedView) PlaceHeldView(_carriedView, _carriedFamiliar || _carriedMonster.Actor != null);
            if (_releasedView)
            {
                if (_releaseImpact is Vector3 contact)
                {
                    const float hitTime = .72f;
                    if (progress < hitTime)
                        _releasedView.transform.position = ReleaseArc(_releaseFrom, contact, progress / hitTime, true);
                    else
                    {
                        float u = Mathf.Clamp01((progress - hitTime) / (1f - hitTime));
                        float horiz = AssetMode.IsReimagined ? 1f - (1f - u) * (1f - u) : u;
                        float bounce = AssetMode.IsReimagined ? Mathf.Sin(u * Mathf.PI) * 0.32f : 0f;
                        _releasedView.transform.position = Vector3.Lerp(contact, _releaseTo, horiz) + Vector3.up * bounce;
                    }
                }
                else _releasedView.transform.position = ReleaseArc(_releaseFrom, _releaseTo, progress, _releaseThrown);
                if (progress >= 1f) _releasedView = null;
            }
        }

        private void PlaceHeldView(GameObject view, bool actor = false)
        {
            if (!_player || !view) return;
            Vector2 facing = _area == Area.Town ? _townFacing : (Vector2)_towerFacing;
            Vector3 hand = _kohSprite ? _kohSprite.LiftHandPosition(_gameCamera, facing) : _player.transform.position + Vector3.up;
            if (actor) hand += Vector3.up * TownActorFootOffset;
            else if (view.TryGetComponent<SpriteRenderer>(out var renderer) && renderer.sprite)
            {
                Vector3 up = _gameCamera ? _gameCamera.transform.up : Vector3.up;
                hand -= up * (renderer.sprite.bounds.min.y * renderer.transform.lossyScale.y);
            }
            view.transform.position = hand;
        }

        private void ResetCarry()
        {
            ClearLiftAttempt();
            _carriedView = _releasedView = _salvageMarker = null;
            _carriedMonster = default;
            _carriedItem = null;
            _carriedFamiliar = _carriedSalvage = false;
            _landingMonster = null;
            _landingFamiliar = false;
        }
    }
}
