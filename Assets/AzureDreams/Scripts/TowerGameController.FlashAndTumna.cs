using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    // Two skills given by the owner; not in the original.
    // Holip: Mega Flash. The DS lists only the name; what it does here (blinds everybody in sight) is the remake's.
    // Dynamon: Tumna, named after the fruit that makes frogs. Six turns, 40% and 15 MP are the owner's; the range is ours.
    public sealed partial class TowerGameController
    {
        private const int MegaFlashMp = 14, MegaFlashRange = 4, MegaFlashLimit = 32, MegaFlashTurns = 5;
        private const int TumnaMp = 15, TumnaPercent = 40, TumnaTurns = 6, TumnaRange = 4;

        private bool TryWildMegaFlash(CreatureState creature, ActorRecord target) =>
            target != null && !Combat.HasStatus(target, StatusId.BLIND) && RollActorRange(GuestSkillOdds) == 0 &&
            FoesAround(creature.Actor, creature.Cell, MegaFlashRange).Exists(foe => foe.Actor == target) &&
            QueueMegaFlash(creature.Actor, creature.View, creature.Cell);

        /// <summary>Nothing is spent when nobody is in sight.</summary>
        private bool QueueMegaFlash(ActorRecord holip, GameObject view, Vector2Int from)
        {
            var foes = new List<SpeciesTarget>(FoesAround(holip, from, MegaFlashRange));
            if (foes.Count == 0) return false;
            if (!QueueSpeciesAbility(holip, view, HeadingStep(CurrentHeading(holip)), MegaFlashMp, (int)RetailSfx.Spell, true, () =>
                {
                    foreach (var foe in foes)
                    {
                        var victim = foe.Actor;
                        if (victim.Hp == 0 || IsSubmerged(victim) || (victim == _playerActor && _testInvulnerable)) continue;
                        string name = TowerCombatName(victim);
                        int luck = TargetLuck(victim);
                        _statusShruggedOff = false;
                        // Exact turns: any other blindness lasts twenty.
                        if ((luck <= 0 || RollSpawnRange(luck) < MegaFlashLimit) && !Combat.HasStatus(victim, StatusId.BLIND))
                            Status(victim, StatusId.BLIND, MegaFlashTurns, exactTurns: true);
                        if (Combat.HasStatus(victim, StatusId.BLIND)) AddSpeciesMessage(T($"{name} was blinded!", $"{name} ficou cego!"));
                        else if (!_statusShruggedOff) AddSpeciesMessage(T($"{name} resisted.", $"{name} resistiu."));
                    }
                })) return false;
            if (AssetMode.IsReimagined)
            {
                // One soft beam regardless of how many enemies are in sight.
                var source = CellPosition(from) + Vector3.up * .48f;
                _spellCues.Add(new SpellCue
                {
                    From = source, To = source, Family = MegaFlashArt, Direct = true,
                    Color = new Color(1f, .86f, .54f), Sound = 33
                });
                return true;
            }
            foreach (var foe in foes)
                _spellCues.Add(new SpellCue
                {
                    Direct = true, To = CellPosition(foe.Cell) + Vector3.up * 0.4f, Family = 17,
                    Color = new Color(1f, 1f, 0.85f), Impact = "FX_Lightning", Travel = 0.12f, Sound = 33
                });
            return true;
        }

        private bool TryWildTumna(CreatureState creature, ActorRecord target, Vector2Int targetCell) =>
            CanTumna(new SpeciesTarget(target, targetCell)) &&
            TryWildLine(creature, target, targetCell, TumnaRange, out var direction) &&
            QueueTumna(creature.Actor, creature.View, creature.Cell, direction, new SpeciesTarget(target, targetCell));

        private static bool CanTumna(SpeciesTarget target) => target.Actor != null && !IsFrog(target.Actor);

        private bool QueueTumna(ActorRecord dynamon, GameObject view, Vector2Int from, Vector2Int direction, SpeciesTarget target)
        {
            var victim = target.Actor;
            var endCell = victim != null ? target.Cell : from;
            if (victim == null)
                for (int i = 0; i < TumnaRange && HasThrowPassage(endCell, direction); i++) endCell += direction;
            // Against the party it lands after Koh has acted, and that turn counts down too.
            int turns = TumnaTurns + (CreatureIndexOf(dynamon) >= 0 ? 1 : 0);
            if (!QueueSpeciesAbility(dynamon, view, direction, TumnaMp, (int)RetailSfx.Spell, true, () =>
                {
                    if (victim == null || victim.Hp == 0) return;
                    string name = TowerCombatName(victim);
                    if (IsFrog(victim))
                    {
                        AddSpeciesMessage(T($"{name} is already a frog.", $"{name} já é um sapo."));
                        return;
                    }
                    _statusShruggedOff = false;
                    if (RollSpawnRange(100) < TumnaPercent && InflictSpeciesStatus(victim, StatusId.FROG, turns))
                        AddSpeciesMessage(T($"{name} turned into a frog!", $"{name} virou sapo!"));
                    else if (!_statusShruggedOff) AddSpeciesMessage(T($"{name} resisted.", $"{name} resistiu."));
                })) return false;
            _spellCues.Add(new SpellCue
            {
                From = CellPosition(from) + Vector3.up * 0.9f, To = CellPosition(endCell) + Vector3.up * 0.5f, Family = 17,
                EnchantmentArt = AssetMode.IsReimagined ? Enchantment.Tumna : Enchantment.None,
                Color = new Color(0.45f, 1f, 0.35f), Impact = "FX_Magic", Travel = 0.3f
            });
            return true;
        }
    }
}
