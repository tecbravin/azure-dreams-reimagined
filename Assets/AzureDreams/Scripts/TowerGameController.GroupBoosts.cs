using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Rage (Ti-Wu) and Hardback (Meturtle), spells asked for by the owner; not in the original. Attack or defense of the
    /// caster and its whole group rises by the level of the spell for ten turns, for 15 MP. Casting again renews it and
    /// keeps the higher bonus; it does not add up. Applied while a blow is worked out, so nothing has to be undone and
    /// the bonus may pass what the record's byte can hold.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const int RageSpell = 55, HardbackSpell = 56, RageFamily = 23, HardbackFamily = 24;
        private const int BoostMp = 15, BoostTurns = 10, WildBoostRange = 4;

        private readonly Dictionary<ActorRecord, (int Amount, int Turns)> _rage = new(), _hardback = new();
        private readonly List<ActorRecord> _boostGroup = new();

        private static bool IsBoostSpell(int spell) => spell is RageSpell or HardbackSpell;
        private Dictionary<ActorRecord, (int Amount, int Turns)> BoostsOf(int spell) => spell == RageSpell ? _rage : _hardback;

        private int RageBonus(ActorRecord actor) => actor != null && _rage.TryGetValue(actor, out var boost) ? boost.Amount : 0;
        private int HardbackBonus(ActorRecord actor) => actor != null && _hardback.TryGetValue(actor, out var boost) ? boost.Amount : 0;

        /// <summary>Adds Hardback to the defense prepared for one blow or spell; the caller restores both fields.</summary>
        private void ApplyHardback(ActorRecord target)
        {
            if (target == null || !_hardback.TryGetValue(target, out var boost)) return;
            int defense = target.CurrentDefense + boost.Amount;
            target.CurrentDefense = (byte)Mathf.Min(byte.MaxValue, defense);
            target.DefenseEquipBase = (byte)Mathf.Min(byte.MaxValue, target.DefenseEquipBase + Mathf.Max(0, defense - byte.MaxValue));
        }

        /// <summary>Koh, his familiars and the allies from eggs; for a wild caster, itself and the monsters close to it.</summary>
        private List<ActorRecord> BoostGroup(ActorRecord caster)
        {
            _boostGroup.Clear();
            int wild = CreatureIndexOf(caster);
            if (wild >= 0)
            {
                foreach (var creature in _creatures)
                    if (creature.Health > 0 && !IsObstacle(creature.Actor) &&
                        TileDistance(_creatures[wild].Cell, creature.Cell) <= WildBoostRange) _boostGroup.Add(creature.Actor);
                return _boostGroup;
            }
            if (_health > 0) _boostGroup.Add(_playerActor);
            if (_familiar && _familiarHealth > 0) _boostGroup.Add(_familiarActor);
            if (_blueCollarAlly?.View && _blueCollarAlly.Actor.Hp > 0) _boostGroup.Add(_blueCollarAlly.Actor);
            foreach (var ally in _thrownEggs)
                if (ally.View && ally.Turns > 0 && ally.Actor.Hp > 0) _boostGroup.Add(ally.Actor);
            return _boostGroup;
        }

        private void CastGroupBoost(ActorRecord caster, int spell, int level)
        {
            if (caster == null || caster.Hp == 0) return;
            level = Mathf.Max(1, SpellEffectLevel(level));
            var boosts = BoostsOf(spell);
            foreach (var actor in BoostGroup(caster))
            {
                int amount = boosts.TryGetValue(actor, out var old) ? Mathf.Max(old.Amount, level) : level;
                boosts[actor] = (amount, BoostTurns + 1); // the turn being resolved also counts down
                BenefitFlash(actor);
            }
            string name = TowerCombatName(caster);
            bool wild = CreatureIndexOf(caster) >= 0;
            AddSpeciesMessage(spell == RageSpell
                ? wild ? T($"{name} cast Rage! The monsters' attack rose by {level}!", $"{name} lançou Rage! O ataque dos monstros subiu {level}!")
                    : T($"{name} cast Rage! The group's attack rose by {level}!", $"{name} lançou Rage! O ataque do grupo subiu {level}!")
                : wild ? T($"{name} cast Hardback! The monsters' defense rose by {level}!", $"{name} lançou Hardback! A defesa dos monstros subiu {level}!")
                    : T($"{name} cast Hardback! The group's defense rose by {level}!", $"{name} lançou Hardback! A defesa do grupo subiu {level}!"));
        }

        private void TickGroupBoosts(ActorRecord actor)
        {
            Tick(_rage, T("attack", "ataque"));
            Tick(_hardback, T("defense", "defesa"));

            void Tick(Dictionary<ActorRecord, (int Amount, int Turns)> boosts, string what)
            {
                if (!boosts.TryGetValue(actor, out var boost)) return;
                if (boost.Turns > 1) { boosts[actor] = (boost.Amount, boost.Turns - 1); return; }
                boosts.Remove(actor);
                if (CreatureIndexOf(actor) < 0)
                    AddSpeciesMessage(T($"{TowerCombatName(actor)}'s {what} is back to normal.", $"Voltou ao normal: {what} de {TowerCombatName(actor)}."));
            }
        }

        /// <summary>A familiar that supports the group casts it when enemies are near and Koh does not have it.</summary>
        private bool WantsGroupBoost(ActorRecord familiar, Vector2Int from, int spell) =>
            !BoostsOf(spell).ContainsKey(_playerActor) && FoesAround(familiar, from, 5).Count > 0;

        private bool TryWildGroupBoost(CreatureState creature, ActorRecord target, int spell)
        {
            var actor = creature.Actor;
            if (target == null || BoostsOf(spell).ContainsKey(actor) || WildSpell(actor) != spell || !CanCastMagic(actor) ||
                RollActorRange(GuestSkillOdds) != 0) return false;
            int cost = NativeSpellCost(spell);
            if ((actor.MpRaw < ConservedMpCost(actor, cost) && !_mpProtection.ContainsKey(actor)) ||
                !SpendMonsterMp(actor, cost)) return false;
            QueueMonsterSpriteAction(creature.View, HeadingStep(CurrentHeading(actor)), casting: true);
            QueueSpellCue(spell, UnitElement(actor), creature.Cell, creature.Cell);
            _pendingSpeciesEffects.Add((actor, () => CastGroupBoost(actor, spell, actor.Level)));
            return true;
        }
    }
}
