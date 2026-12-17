using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Black Nyuel, the boss of the second tower's 50th floor (owner's rules, not in the original): it heals itself
    /// and, when it decides to walk, covers two tiles. It still acts only once per turn.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const int NyuelHealOdds = 3, NyuelHealBelowPercent = 60;

        private bool IsNyuelBoss(ActorRecord actor) =>
            actor != null && actor.Species == (byte)MonsterSpecies.NYUEL && IsBoss(actor);

        /// <summary>Ordinary monsters wait until they are nearly dead; the boss heals earlier, one turn in three.</summary>
        private bool NyuelBossWantsHealing(CreatureState creature) => IsNyuelBoss(creature.Actor) && creature.Health > 0 &&
            creature.Health * 100 < MonsterMaxHealth(creature.Actor) * NyuelHealBelowPercent && RollActorRange(NyuelHealOdds) == 0;

        /// <summary>Plans the second tile from where the first one ends; it may turn, and stops beside its target.</summary>
        private void PlanNyuelSecondStep(CreatureState creature, Vector2Int firstStep, bool hasTarget, Vector2Int targetCell,
            bool aware, Vector2Int kohCell, Vector2Int? summonCell, Vector2Int? reserved, bool confused, bool blind)
        {
            if (firstStep == Vector2Int.zero || confused || !WalksTwoTiles(creature.Actor)) return;
            creature.Cell += firstStep; // a copy: the real creature has not moved yet
            _thiefFollowUps[creature.Actor] = Vector2Int.zero; // the planned walk shared with thieves: zero = one tile
            if (hasTarget && CanStrike(creature.Cell, targetCell)) return;
            _thiefFollowUps[creature.Actor] =
                EnemyMoveStep(creature, hasTarget, targetCell, aware, kohCell, summonCell, reserved, false, blind);
        }

        private bool WalksTwoTiles(ActorRecord actor) => IsNyuelBoss(actor) && MovementSpeedTurns(actor) >= 0 && !IsHeldByVine(actor);
    }
}
