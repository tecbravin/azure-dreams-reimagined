using UnityEngine;
using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private bool BossGarudaHasLivingFamiliarInSight(Vector2Int from)
        {
            if (_familiar && _familiarActor != null && _familiarHealth > 0 && _familiarActor.Hp > 0 &&
                !IsSubmerged(_familiarActor) && !_manoevaDisguised.ContainsKey(_familiarActor) &&
                !IsInvisible(_familiarActor) && BossGarudaCanSeeFamiliar(from, _familiarCell)) return true;

            var blue = _blueCollarAlly;
            if (blue != null && blue.View && blue.Actor != null && blue.Actor.Hp > 0 && !IsSubmerged(blue.Actor) &&
                !IsInvisible(blue.Actor) && !_manoevaDisguised.ContainsKey(blue.Actor) && BossGarudaCanSeeFamiliar(from, blue.Cell)) return true;
            for (int i = 0; i < _thrownEggs.Count; i++)
            {
                var ally = _thrownEggs[i];
                if (ally.View && ally.Turns > 0 && ally.Actor.Hp > 0 && !IsSubmerged(ally.Actor) && !IsInvisible(ally.Actor) &&
                    BossGarudaCanSeeFamiliar(from, ally.Cell)) return true;
            }
            return false;
        }

        private bool BossGarudaCanSeeFamiliar(Vector2Int from, Vector2Int target)
        {
            int distance = TileDistance(from, target);
            int room = ActorRoomAt(from);
            bool sharesRoom = room >= 0 && room == ActorRoomAt(target);
            return (sharesRoom || distance < AwarenessGainDistance) && FamiliarHasSight(from, target);
        }

        /// <summary>
        /// Garuda's two retreat triggers are checked after simultaneous damage is committed,
        /// so several attacks in one phase cannot make it teleport before the hit is resolved.
        /// If a single capped hit crosses both thresholds, both one-time escapes are honored.
        /// </summary>
        private void ResolveGarudaBossRetreats(ref CreatureState creature)
        {
            if (!creature.Boss || _floorBoss?.Species != MonsterSpecies.GARUDA ||
                creature.Actor.Species != (byte)MonsterSpecies.GARUDA || creature.Health <= 0) return;

            int maxHealth = creature.Actor.MaxHp;
            if (maxHealth <= 0) return;
            if (!creature.GarudaEscaped66 && creature.Health * 100 < maxHealth * 66 &&
                TryTeleportBossAway(ref creature)) creature.GarudaEscaped66 = true;
            if (!creature.GarudaEscaped33 && creature.Health * 100 < maxHealth * 33 &&
                TryTeleportBossAway(ref creature)) creature.GarudaEscaped33 = true;
        }

        private bool TryTeleportBossAway(ref CreatureState creature)
        {
            Vector2Int destination = default;
            int greatestPartyDistance = -1;
            for (int y = 1; y < ActiveMapSize - 1; y++)
            for (int x = 1; x < ActiveMapSize - 1; x++)
            {
                var candidate = new Vector2Int(x, y);
                if (!CanGarudaBossTeleportTo(candidate, creature.Actor)) continue;
                int partyDistance = TileDistance(candidate, _playerCell);
                if (_familiar && _familiarActor != null && _familiarHealth > 0 && _familiarActor.Hp > 0)
                    partyDistance = Mathf.Min(partyDistance, TileDistance(candidate, _familiarCell));
                if (_blueCollarAlly?.View && _blueCollarAlly.Actor.Hp > 0)
                    partyDistance = Mathf.Min(partyDistance, TileDistance(candidate, _blueCollarAlly.Cell));
                for (int i = 0; i < _thrownEggs.Count; i++)
                {
                    var ally = _thrownEggs[i];
                    if (ally.View && ally.Turns > 0 && ally.Actor.Hp > 0)
                        partyDistance = Mathf.Min(partyDistance, TileDistance(candidate, ally.Cell));
                }
                if (partyDistance <= greatestPartyDistance) continue;
                greatestPartyDistance = partyDistance;
                destination = candidate;
            }
            if (greatestPartyDistance < 0) return false;

            Vector2Int from = creature.Cell;
            creature.Cell = destination;
            SetActorCell(creature.Actor, destination);
            SpawnFx(_fxMagic, CellPosition(from), TrapAnimationSpeed);
            if (creature.View) creature.View.transform.position = CellPosition(destination);
            SpawnFx(_fxMagic, CellPosition(destination), TrapAnimationSpeed);
            PlayTrapSound("705", CellPosition(destination));
            AddSpeciesMessage(T("Garuda vanishes and reappears far away!", "Garuda desaparece e reaparece longe!"));
            return true;
        }

        private bool CanGarudaBossTeleportTo(Vector2Int cell, ActorRecord boss)
        {
            if (!InsideMap(cell) || cell == _stairCell || cell == _playerCell || _walls.Contains(cell) ||
                _npcCells.Contains(cell) || IsSacredTile(cell) || TrapAt(cell) is { IsActive: true }) return false;
            if (_towerFloorLayout != null && !_towerFloorLayout.IsWalkable(cell.x, cell.y)) return false;
            if (_familiar && _familiarActor != null && _familiarHealth > 0 && _familiarActor.Hp > 0 && cell == _familiarCell) return false;
            if (_blueCollarAlly != null && _blueCollarAlly.View && _blueCollarAlly.Actor.Hp > 0 && cell == _blueCollarAlly.Cell) return false;
            for (int i = 0; i < _creatures.Count; i++)
                if (_creatures[i].Actor != boss && _creatures[i].Health > 0 && _creatures[i].Cell == cell) return false;
            for (int i = 0; i < _thrownEggs.Count; i++)
                if (_thrownEggs[i].View && _thrownEggs[i].Turns > 0 && _thrownEggs[i].Actor.Hp > 0 && _thrownEggs[i].Cell == cell) return false;
            return true;
        }
    }
}
