using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    // Second skills learned at level 40 (owner's rules, names from Tao's Adventure): Blume's Poison Spores, Kraken's Inky
    // Hell, Weadog's Poison Fangs, Dreamin's Jinx and Missure's Cover. Wild ones of that level use them too, except Cover.
    public sealed partial class TowerGameController
    {
        private const int LearnedSkillLevel = 40, LearnedSkillRange = 2, LearnedSkillLimit = 32;
        private const int SporesMp = 14, InkMp = 14, FangsMp = 8, CoverMp = 8, CoverTurns = 5, JinxMp = 12, JinxTurns = 8;
        private readonly Dictionary<ActorRecord, int> _coveringActors = new(), _jinxedActors = new();

        private bool HasLearnedSkill(ActorRecord actor) => actor != null &&
            (_manoevaCopied.TryGetValue(actor, out var copied) ? copied.HasLearnedSkill
                : actor.Level >= LearnedSkillLevel && LearnsSkill(actor.Species));

        private static bool LearnsSkill(int species) => (MonsterSpecies)species is
            MonsterSpecies.DREAMIN or MonsterSpecies.BLUME or MonsterSpecies.KRAKEN or MonsterSpecies.WEADOG or
            MonsterSpecies.MISSURE or MonsterSpecies.TYRANT;

        private string LearnedSkillLabel(ActorRecord actor) => (MonsterSpecies)EffectiveSpecies(actor) switch
        {
            MonsterSpecies.DREAMIN => T("Jinx", "Azaração"),
            MonsterSpecies.BLUME => T("Poison Spores", "Esporos venenosos"),
            MonsterSpecies.KRAKEN => T("Inky Hell", "Inferno de tinta"),
            MonsterSpecies.WEADOG => T("Poison Fangs", "Presas venenosas"),
            MonsterSpecies.MISSURE => T("Cover", "Cobrir"),
            MonsterSpecies.TYRANT => T("Tail Whip", "Chicotada de cauda"),
            _ => string.Empty
        };

        /// <summary>Whether the familiar has anybody to use it on; Cover only needs Koh.</summary>
        private bool CanUseLearnedSkill(ActorRecord actor, Vector2Int from) => (MonsterSpecies)EffectiveSpecies(actor) switch
        {
            MonsterSpecies.MISSURE => true,
            MonsterSpecies.WEADOG or MonsterSpecies.TYRANT => FirstBitten(actor, from).Actor != null,
            _ => FoesAround(actor, from, LearnedSkillRange).Count > 0
        };

        private bool TryWildLearnedSkill(CreatureState creature) =>
            HasLearnedSkill(creature.Actor) && creature.Actor.Species != (byte)MonsterSpecies.MISSURE &&
            CanUseLearnedSkill(creature.Actor, creature.Cell) && RollActorRange(GuestSkillOdds) == 0 &&
            UseLearnedSkill(creature.Actor, creature.View, creature.Cell);

        private bool UseLearnedSkill(ActorRecord actor, GameObject view, Vector2Int from)
        {
            if (!HasLearnedSkill(actor)) return false;
            switch ((MonsterSpecies)EffectiveSpecies(actor))
            {
                case MonsterSpecies.BLUME:
                    return QueueCloud(actor, view, from, SporesMp, StatusId.POISON, new Color(0.55f, 0.85f, 0.2f),
                        T($"{TowerCombatName(actor)} scattered Poison Spores!", $"{TowerCombatName(actor)} espalhou esporos venenosos!"),
                        "was poisoned", "foi envenenado");
                case MonsterSpecies.KRAKEN:
                    return QueueCloud(actor, view, from, InkMp, StatusId.BLIND, new Color(0.12f, 0.08f, 0.2f),
                        T($"{TowerCombatName(actor)} used Inky Hell!", $"{TowerCombatName(actor)} usou o inferno de tinta!"),
                        "was blinded", "ficou cego");
                case MonsterSpecies.DREAMIN:
                    return QueueJinx(actor, view, from);
                case MonsterSpecies.WEADOG:
                    return QueuePoisonFangs(actor, view, from, FirstBitten(actor, from));
                case MonsterSpecies.TYRANT:
                    return QueueTailWhip(actor, view, from, FirstBitten(actor, from));
                case MonsterSpecies.MISSURE:
                    if (!QueueSpeciesAbility(actor, view, HeadingStep(CurrentHeading(actor)), CoverMp, (int)RetailSfx.PutDown, true, null))
                        return false;
                    _coveringActors[actor] = CoverTurns + 1; // the turn being resolved also counts down
                    BenefitFlash(actor);
                    if (AssetMode.IsReimagined && view)
                        AddDetail(view.transform.position + Vector3.up * 0.55f, Detail.Buff, new Color(0.42f, 0.95f, 0.65f), 0.72f);
                    if (view) PulseGlow(view.transform.position, new Color(.42f, .95f, .65f), .5f);
                    AddSpeciesMessage(T($"{TowerCombatName(actor)} covers Koh!", $"{TowerCombatName(actor)} está cobrindo Koh!"));
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>A cloud over every opponent within two tiles; each one may resist with its luck.</summary>
        private bool QueueCloud(ActorRecord caster, GameObject view, Vector2Int from, int mp, sbyte status, Color color,
            string message, string english, string portuguese)
        {
            var foes = FoesAround(caster, from, LearnedSkillRange).ToArray();
            if (foes.Length == 0 || !QueueSpeciesAbility(caster, view, foes[0].Cell - from, mp, (int)RetailSfx.Spell, true, () =>
                {
                    foreach (var foe in foes) InflictByLuck(foe.Actor, status, LearnedSkillLimit, SpeciesStatusTurns, english, portuguese);
                })) return false;
            AddSpeciesMessage(message);
            foreach (var foe in foes)
                _spellCues.Add(new SpellCue
                {
                    Direct = true, To = CellPosition(foe.Cell) + Vector3.up * 0.25f, Family = 17,
                    Color = color, Impact = "FX_Smoke", Travel = 0.3f
                });
            return true;
        }

        /// <summary>Bad luck: half the luck of every opponent within two tiles, for accuracy, criticals and resistance.</summary>
        private bool QueueJinx(ActorRecord caster, GameObject view, Vector2Int from)
        {
            var foes = FoesAround(caster, from, LearnedSkillRange).FindAll(foe => !_jinxedActors.ContainsKey(foe.Actor));
            if (foes.Count == 0 || !QueueSpeciesAbility(caster, view, foes[0].Cell - from, JinxMp, (int)RetailSfx.Spell, true, () =>
                {
                    foreach (var foe in foes)
                    {
                        if (foe.Actor.Hp == 0 || ResistsDebuff(foe.Actor)) continue;
                        string name = TowerCombatName(foe.Actor);
                        int luck = TargetLuck(foe.Actor);
                        if (luck > 0 && RollSpawnRange(luck) >= LearnedSkillLimit)
                        {
                            GuardFeedback(foe.Actor, false);
                            AddSpeciesMessage(T($"{name} resisted.", $"{name} resistiu."));
                            continue;
                        }
                        _jinxedActors[foe.Actor] = JinxTurns;
                        if (AssetMode.IsReimagined && !IsSubmerged(foe.Actor) && TowerViewOf(foe.Actor) is { } foeView && foeView.activeInHierarchy)
                            AddDetail(foeView.transform.position + Vector3.up * 0.62f, Detail.Debuff, new Color(0.72f, 0.25f, 0.95f), 0.78f);
                        PulseGlow(CellPosition(foe.Cell), new Color(.72f, .25f, .95f), .5f);
                        AddSpeciesMessage(T($"{name} was jinxed!", $"{name} ficou azarado!"));
                    }
                })) return false;
            AddSpeciesMessage(T($"{TowerCombatName(caster)} used Jinx!", $"{TowerCombatName(caster)} usou a azaração!"));
            foreach (var foe in foes)
                _spellCues.Add(new SpellCue
                {
                    Direct = true, To = CellPosition(foe.Cell) + Vector3.up * 0.5f, Family = 17,
                    Color = new Color(0.6f, 0.15f, 0.7f), Impact = "FX_Smoke", Travel = 0.35f
                });
            return true;
        }

        private SpeciesTarget FirstBitten(ActorRecord actor, Vector2Int from)
        {
            foreach (var foe in FoesAround(actor, from, 1))
                if (CanStrike(from, foe.Cell)) return foe;
            return default;
        }

        private bool QueuePoisonFangs(ActorRecord dog, GameObject view, Vector2Int from, SpeciesTarget target)
        {
            int damage = 0;
            if (target.Actor == null || !QueueSpeciesAbility(dog, view, target.Cell - from, FangsMp, (int)RetailSfx.MonsterAttack, false, () =>
                {
                    if (damage > 0) InflictByLuck(target.Actor, StatusId.POISON, LearnedSkillLimit, SpeciesStatusTurns, "was poisoned", "foi envenenado");
                })) return false;
            AddSpeciesMessage(T($"{TowerCombatName(dog)} used Poison Fangs!", $"{TowerCombatName(dog)} usou as presas venenosas!"));
            damage = WithItemCombatEffects(dog, dog.CurrentAttack, target.Actor, from, target.Cell);
            QueueAbilityDamage(dog, target.Actor, damage, UnitElement(dog));
            return true;
        }

        /// <summary>Familiar in the Covering status (5 turns): takes damage aimed at Koh at half strength.</summary>
        private SpeciesTarget CoveringFamiliar()
        {
            if (_coveringActors.Count == 0) return default;
            if (_familiar && _familiarHealth > 0 && Covers(_familiarActor)) return new SpeciesTarget(_familiarActor, _familiarCell);
            if (_blueCollarAlly?.View && Covers(_blueCollarAlly.Actor))
                return new SpeciesTarget(_blueCollarAlly.Actor, _blueCollarAlly.Cell);
            return default;
            bool Covers(ActorRecord actor) => actor.Hp > 0 && _coveringActors.ContainsKey(actor) &&
                !ItemImmobilized(actor) && !IsFrog(actor);
        }

        /// <summary>Spell a species learns by itself at level 40, 0 if none (owner's rule: Unigon, DeForth).</summary>
        private static int LevelSpell(int species) => species == (int)MonsterSpecies.UNIGON ? DeForthSpell : 0;
        private const int DeForthSpell = 29;

        /// <summary>On a level gained from 40 on, writes the spell in a free slot next to the ones it knows. Null if nothing to say.</summary>
        private string LearnLevelSpell(ActorRecord actor, int oldLevel, int level)
        {
            int spell = LevelSpell(actor.Species);
            if (spell == 0 || level <= oldLevel || level < LearnedSkillLevel) return null;
            spell = SpellForElement(spell, UnitElement(actor));
            var known = FamiliarSpellList(actor);
            if (known.Exists(entry => SpellFamily(entry.Spell) == SpellFamily(spell))) return null;
            bool active = actor == _familiarActor || actor == _blueCollarAlly?.Actor;
            string name = active ? TowerCombatName(actor) : null, title = CommandSpellName(spell);
            if (known.Count >= MaxFamiliarSpells)
                return active && oldLevel < LearnedSkillLevel
                    ? T($"{name} cannot learn {title}: it already knows {MaxFamiliarSpells} spells.",
                        $"{name} não pode aprender {title}: já conhece {MaxFamiliarSpells} magias.") : null;
            known.Add((spell, level));
            for (int slot = 0; slot < known.Count; slot++) WriteSpellSlot(actor, slot, known[slot].Spell, known[slot].Level);
            return active ? T($"{name} learned {title}!", $"{name} aprendeu {title}!") : null;
        }

        private string LearnedSkillMessage(ActorRecord actor, int oldLevel, int level) =>
            oldLevel < LearnedSkillLevel && level >= LearnedSkillLevel && LearnsSkill(actor.Species) &&
            (actor == _familiarActor || actor == _blueCollarAlly?.Actor)
                ? T($"{TowerCombatName(actor)} learned {LearnedSkillLabel(actor)}!", $"{TowerCombatName(actor)} aprendeu {LearnedSkillLabel(actor)}!")
                : null;
    }
}
