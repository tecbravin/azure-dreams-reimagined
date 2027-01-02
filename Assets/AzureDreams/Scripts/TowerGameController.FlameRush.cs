using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    // Bowder's Flame Rush. The DS game lists the skill and says "when angry, its body bursts into flames"; its numbers
    // were not decoded, so range, strength, MP and chance are the remake's.
    public sealed partial class TowerGameController
    {
        private const int FlameRushRange = 4, FlameRushMp = 10, FlameRushOdds = 3;
        private const int FlameRushNum = 5, FlameRushDen = 4; // +25% attack
        private readonly List<FlameRushRun> _flameRushes = new(2);

        /// <summary>The runner on the turn clock: it reaches the victim before the damage of the phase is shown.</summary>
        private sealed class FlameRushRun
        {
            public Transform Runner;
            public Vector3 From, To;
            public int Flames;
            public bool Plain; // no flames: a unit dragged by Death Vacuum
            public bool ImpactShown;

            public void Sample(TowerGameController owner, float progress)
            {
                if (!Runner) return;
                float run = Mathf.Clamp01((progress - 0.12f) / 0.6f);
                Runner.position = Vector3.Lerp(From, To, run * run * (3f - 2f * run));
                if (Plain) return;
                // Flames on the body as it goes, left behind as a trail.
                int due = 1 + Mathf.FloorToInt(run * (MobileProfile.Active ? 3f : 5f));
                for (; Flames < due; Flames++)
                {
                    owner.PulseGlow(Runner.position + Vector3.up * .3f, new Color(1f, .45f, .12f), .7f, .4f);
                    owner.SpawnFx(owner.ImpactPrefab("FX_Fire"), Runner.position + Vector3.up * 0.15f);
                }
                if (!ImpactShown && run >= 1f)
                {
                    ImpactShown = true;
                    if (AssetMode.IsReimagined)
                    {
                        var pos = To + Vector3.up * 0.45f;
                        owner.SpellImpactVfx(pos, 0, Element.Fire, new Color(1f, 0.42f, 0.10f));
                        if (owner.isActiveAndEnabled) owner.StartCoroutine(owner.SpellLightFlash(pos, new Color(1f, 0.45f, 0.12f), 2.1f));
                        owner.ShakeCamera(0.08f, 0.18f);
                    }
                }
            }

            public void Cancel() { if (Runner) Runner.position = From; }
        }

        private bool TryWildFlameRush(CreatureState creature, ActorRecord target, Vector2Int targetCell)
        {
            var from = creature.Cell;
            // Next to the target it bites; the rush needs room to run.
            if (target == null || IsSacredTile(targetCell) || !IsAligned(from, targetCell) ||
                TileDistance(from, targetCell) is < 2 or > FlameRushRange) return false;
            var direction = HeadingStep(RoundedHeading(from, targetCell).Heading);
            return FlameRushVictim(creature.Actor, from, direction, out var landing) is { Actor: not null } seen && seen.Actor == target &&
                RollActorRange(FlameRushOdds) == 0 &&
                QueueFlameRush(creature.Actor, creature.View, from, direction, seen, landing);
        }

        /// <summary>First unit in the way and the tile where the runner stops; default if it cannot get there.</summary>
        private SpeciesTarget FlameRushVictim(ActorRecord runner, Vector2Int from, Vector2Int direction, out Vector2Int landing)
        {
            landing = from;
            if (direction == Vector2Int.zero || IsHeldByVine(runner)) return default;
            for (int i = 0; i < FlameRushRange; i++)
            {
                var next = landing + direction;
                if (TryActorAt(next, runner, out var victim))
                    return !IsSubmerged(victim) && CanStrike(landing, next) && (landing == from || landing != _stairCell)
                        ? new SpeciesTarget(victim, next) : default;
                if (!CanTowerStep(landing, direction)) return default;
                landing = next;
            }
            return default;
        }

        private SpeciesTarget FlameRushEnemy(ActorRecord familiar, Vector2Int from, Vector2Int direction, out Vector2Int landing)
        {
            var seen = FlameRushVictim(familiar, from, direction, out landing);
            return seen.Actor != null && CreatureIndexOf(seen.Actor) >= 0 ? seen : default;
        }

        private bool QueueFlameRush(ActorRecord runner, GameObject view, Vector2Int from, Vector2Int direction,
            SpeciesTarget target, Vector2Int landing)
        {
            if (target.Actor == null ||
                !QueueSpeciesAbility(runner, view, direction, FlameRushMp, (int)RetailSfx.MonsterAttack, false, () =>
                {
                    if (landing != from && !BellCellOccupied(landing) && !_walls.Contains(landing)) PlaceActorAt(runner, landing);
                })) return false;
            string name = TowerCombatName(runner);
            AddSpeciesMessage(T($"{name} bursts into flames and rushes!", $"{name} pega fogo e investe!"));
            int damage = WithItemCombatEffects(runner, Mathf.Max(1, runner.CurrentAttack * FlameRushNum / FlameRushDen),
                target.Actor, landing, target.Cell);
            QueueAbilityDamage(runner, target.Actor, damage, UnitElement(runner));
            if (view)
            {
                _flameRushes.Add(new FlameRushRun { Runner = view.transform, From = CellPosition(from), To = CellPosition(landing) });
                _specialPresentationDuration = Mathf.Max(_specialPresentationDuration, 0.42f + 0.05f * TileDistance(from, landing));
            }
            return true;
        }
    }
}
