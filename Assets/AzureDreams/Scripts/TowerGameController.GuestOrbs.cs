using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    // The owner's orbs, not in the original: Boing (Demoroid's evasion dance), Flash and Jinx. The Golden Orb is in GuestAbilities.
    public sealed partial class TowerGameController
    {
        private const int BoingSpell = 52, FlashSpell = 53, JinxSpell = 54;
        private const int BoingFamily = 20, FlashFamily = 21, JinxFamily = 22;
        private const int FlashPercent = 60, FlashCorridorRange = 3, JinxDrainPart = 16;
        private readonly Dictionary<ActorRecord, int> _drainedActors = new();
        private readonly List<ActorRecord> _pendingDrain = new();

        /// <summary>Orbs that act around whoever uses them instead of flying ahead.</summary>
        private static bool IsAreaOrb(int spell) => spell is AcidRainSpell or GoldStormSpell or BoingSpell or FlashSpell;

        private void QueueAreaOrbCues(int spell, ActorRecord caster, Vector2Int origin)
        {
            switch (spell)
            {
                case AcidRainSpell: QueueAcidRainCues(origin, BellRoomAt(origin)); return;
                case GoldStormSpell:
                    QueueGoldStormCues(origin, HurtAlliesAround(caster, origin, GoldStormHealRange));
                    return;
                case BoingSpell: PlayRetailSound((RetailSfx)0x812, at: CellPosition(origin)); break;
            }
            foreach (var foe in spell == FlashSpell ? FlashTargets(caster, origin) : new List<SpeciesTarget> { new(caster, origin) })
                _spellCues.Add(new SpellCue
                {
                    From = CellPosition(origin) + Vector3.up * 0.9f, To = CellPosition(foe.Cell) + Vector3.up * 0.4f, Family = 17,
                    Color = spell == FlashSpell ? new Color(1f, 1f, 0.85f) : new Color(1f, 0.55f, 0.85f),
                    Impact = spell == FlashSpell ? "FX_Lightning" : "FX_Magic",
                    Travel = spell == FlashSpell ? 0.12f : 0.3f, Sound = spell == FlashSpell ? 33 : 0
                });
        }

        /// <summary>Everybody against the caster in its room; in a corridor, within three tiles.</summary>
        private List<SpeciesTarget> FlashTargets(ActorRecord caster, Vector2Int origin)
        {
            int room = BellRoomAt(origin);
            var foes = new List<SpeciesTarget>();
            foreach (var creature in _creatures)
                if (creature.Actor != caster && creature.Health > 0 && !IsSubmerged(creature.Actor) && !IsObstacle(creature.Actor) &&
                    (room >= 0 ? BellRoomAt(creature.Cell) == room : TileDistance(origin, creature.Cell) <= FlashCorridorRange))
                    foes.Add(new SpeciesTarget(creature.Actor, creature.Cell));
            return foes;
        }

        private void ResolveFlashOrb(ActorRecord caster, Vector2Int origin)
        {
            foreach (var foe in FlashTargets(caster, origin))
            {
                string name = TowerCombatName(foe.Actor);
                _statusShruggedOff = false;
                if (RollSpawnRange(100) < FlashPercent && InflictSpeciesStatus(foe.Actor, StatusId.BLIND, BlindnessTurns))
                    AddSpeciesMessage(T($"{name} was blinded!", $"{name} ficou cego!"));
                else if (!_statusShruggedOff) AddSpeciesMessage(T($"{name} resisted.", $"{name} resistiu."));
            }
        }

        /// <summary>The curse of the Jinx Orb: half the luck and a sixteenth of the HP lost each turn. Like poison, it never kills.</summary>
        private void ResolveJinxOrb(ActorRecord target)
        {
            if (target == null || target.Hp == 0 || IsSubmerged(target) || IsObstacle(target) ||
                (target == _playerActor && _testInvulnerable)) return;
            string name = TowerCombatName(target);
            if (ResistsDebuff(target))
            {
                AddSpeciesMessage(T($"{name} resisted.", $"{name} resistiu."));
                return;
            }
            _jinxedActors[target] = JinxTurns;
            _drainedActors[target] = JinxTurns;
            BreakChaosRegeneration(target);
            AddSpeciesMessage(T($"{name} was cursed!", $"{name} foi amaldiçoado!"));
        }

        private void ResolveJinxDrain()
        {
            foreach (var actor in _pendingDrain)
            {
                int health = ItemTargetHealth(actor);
                int damage = ChaosBarrier(Mathf.Min(health - 1, (actor.MaxHp + JinxDrainPart - 1) / JinxDrainPart), actor);
                if (damage <= 0) continue;
                AdjustItemHealth(actor, -damage);
                actor.Hp = StatByte(health - damage);
                if (actor == _playerActor) _towerRun?.SetHealth(_health);
                int monster = CreatureIndexOf(actor);
                if (monster < 0 || SeesMonsterFight(_creatures[monster].Cell)) RecordTowerHazard(actor, damage, "the curse", "maldição");
            }
            _pendingDrain.Clear();
        }
    }
}
