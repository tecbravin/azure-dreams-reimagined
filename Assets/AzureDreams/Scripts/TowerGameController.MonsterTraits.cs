using System.Collections.Generic;
using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    // Passive monster traits that act on a specific event. Bits come from unit_progression.talentIds
    // (retail actor +0x54). Stat, status-immunity and leveling traits live next to their own systems.
    public sealed partial class TowerGameController
    {
        private const int MpConservationTalent = 0x00000100; // Cyclone
        private const int AttackGuardTalent = 0x00004000;    // Viper
        private const int RoarProofTalent = 0x00040000;      // Flame, Ifrit
        private const int StealProofTalent = 0x00080000;     // Griffon, Grineut

        // Retail roll_actor_stack_split(target, 0x10): lowers ATK when rand % target luck < 16.
        private const int ViperAttackDownChance = 16;

        private readonly List<(ActorRecord Attacker, ActorRecord Target)> _pendingAttackDowns = new();

        // spend_actor_mp: talent 0x100 halves every MP cost, rounding up (8.8 units).
        private static int ConservedMpCost(ActorRecord actor, int rawCost)
        {
            if (HasTalent(actor, MpConservationTalent)) rawCost = (rawCost + 1) >> 1;
            // A boss with more than 255 MP holds MP / divisor and pays costs / divisor (BossMpDivisor).
            if (actor != null && BossMpDivisor.TryGetValue(actor, out int divisor)) rawCost = (rawCost + divisor - 1) / divisor;
            return rawCost;
        }

        // Retail party-shared resistances (check_entity_flag_4000, is_linked_entity_flagged_80000,
        // advance_eligible_actor_or_perform_action): an active familiar protects Koh and the other one.
        // Monsters outside the party only have their own talent.
        private bool IsTraitProtected(ActorRecord target, int talent)
        {
            if (target == null) return false;
            bool party = target == _playerActor || target == _familiarActor || target == _blueCollarAlly?.Actor;
            return party ? HasActiveFamiliarImmunity(_playerActor, talent) : HasTalent(target, talent);
        }

        // Viper's strike (update_staged_movement_and_restore_actor) can lower the target's ATK.
        private void QueueViperAttackDown(ActorRecord attacker, ActorRecord target, int damage)
        {
            if (damage > 0 && attacker != null && target != null && !IsFrog(attacker) &&
                attacker.Species is (byte)MonsterSpecies.VIPER or (byte)MonsterSpecies.METALBEE)
                _pendingAttackDowns.Add((attacker, target));
        }

        private void ResolveViperAttackDowns()
        {
            foreach (var (attacker, target) in _pendingAttackDowns)
            {
                if (attacker.Species == (byte)MonsterSpecies.METALBEE)
                {
                    ResolveSting(target);
                    continue;
                }
                if (target.Hp == 0 || target.CurrentAttack < 2 || (target == _playerActor && _testInvulnerable) ||
                    IsTraitProtected(target, AttackGuardTalent) ||
                    HasSharedTalent(target, EuphoriaTalent)) continue;
                int luck = TargetLuck(target);
                if (luck > 0 && RollSpawnRange(luck) >= ViperAttackDownChance) continue;
                target.CurrentAttack--;
                PlayRetailSound(RetailSfx.TrapSlow, at: TowerActorPosition(target)); // 0x615
                string name = TowerCombatName(target);
                bool party = target == _playerActor || target == _familiarActor || target == _blueCollarAlly?.Actor;
                // Retail D_800E1A88/9D for the party, D_800E1AC2/D0 for other monsters.
                AddSpeciesMessage(party
                    ? T($"At the same time, {name}'s attacking power has weakened!",
                        $"Ao mesmo tempo, o poder de ataque de {name} enfraqueceu!")
                    : T($"It reduced {name}'s attacking power!", $"O poder de ataque de {name} foi reduzido!"));
            }
            _pendingAttackDowns.Clear();
        }
    }
}
