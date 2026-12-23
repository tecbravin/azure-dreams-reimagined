using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    // Howhoot's Evil Eye. The DS game says it "uses its evil eyes to steal the life of a nearby enemy"; its numbers were
    // not decoded, so range, power, MP and chance are the remake's.
    public sealed partial class TowerGameController
    {
        private const int EvilEyeRange = 3, EvilEyeMp = 12, EvilEyePower = 8, EvilEyeOdds = 3;

        // Rolled each turn, not once per actor like the original abilities: the MP limits how often it can be used.
        private bool TryWildEvilEye(CreatureState creature, ActorRecord target, Vector2Int targetCell)
        {
            var from = creature.Cell;
            if (target == null || IsSacredTile(targetCell) || !IsAligned(from, targetCell) ||
                TileDistance(from, targetCell) > EvilEyeRange) return false;
            var direction = HeadingStep(RoundedHeading(from, targetCell).Heading);
            return FirstActorAlong(creature.Actor, from, direction, EvilEyeRange).Actor == target &&
                RollActorRange(EvilEyeOdds) == 0 &&
                QueueEvilEye(creature.Actor, creature.View, from, direction, new SpeciesTarget(target, targetCell));
        }

        /// <summary>First enemy the familiar would stare at; allies and obstacles block the stare.</summary>
        private SpeciesTarget EvilEyeTarget(ActorRecord familiar, Vector2Int from, Vector2Int direction)
        {
            var seen = FirstActorAlong(familiar, from, direction, EvilEyeRange);
            return seen.Actor != null && CreatureIndexOf(seen.Actor) >= 0 && !IsSubmerged(seen.Actor) &&
                (MonsterSpecies)seen.Actor.Species is not (MonsterSpecies.WALL_OF_FIRE or MonsterSpecies.WALL_OF_ICE or
                    MonsterSpecies.WALL_OF_STORM or MonsterSpecies.ROCK) ? seen : default;
        }

        private bool QueueEvilEye(ActorRecord caster, GameObject view, Vector2Int from, Vector2Int direction, SpeciesTarget target)
        {
            if (target.Actor == null) return false;
            int stolen = 0;
            string name = TowerCombatName(caster), victim = TowerCombatName(target.Actor);
            if (!QueueSpeciesAbility(caster, view, direction, EvilEyeMp, (int)RetailSfx.Spell, true, () =>
                {
                    if (stolen <= 0)
                    {
                        AddSpeciesMessage(T($"{victim} resisted.", $"{victim} resistiu."));
                        return;
                    }
                    int before = ItemTargetHealth(caster);
                    AdjustItemHealth(caster, stolen);
                    ShowItemRecovery(caster, ItemTargetHealth(caster) - before, 0);
                    AddSpeciesMessage(T($"{name}'s evil eye stole {stolen} HP from {victim}!",
                        $"O mau-olhado de {name} roubou {stolen} PV de {victim}!"));
                })) return false;
            int damage = SpellOrImpactDamage(target.Actor, EvilEyePower, caster.Level, 0, caster);
            stolen = Mathf.Min(damage, ItemTargetHealth(target.Actor));
            if (damage > 0) QueueAbilityDamage(caster, target.Actor, damage, 0);
            QueueEvilEyeCues(from, target.Cell, damage > 0);
            return true;
        }

        // The stare flashes to the victim; then its life comes back as a red light.
        private void QueueEvilEyeCues(Vector2Int from, Vector2Int to, bool drains)
        {
            Vector3 eyes = CellPosition(from) + Vector3.up * 0.7f, body = CellPosition(to) + Vector3.up * 0.3f;
            _spellCues.Add(new SpellCue
            {
                From = eyes, To = body, Family = 17, Color = new Color(1f, 0.85f, 0.2f), Impact = "FX_Smoke", Travel = 0.16f
            });
            if (!drains) return;
            _spellCues.Add(new SpellCue
            {
                From = body, To = eyes, Family = 17, Color = new Color(1f, 0.18f, 0.25f), Travel = 0.42f, Delay = 0.3f
            });
        }
    }
}
