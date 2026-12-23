using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private readonly List<(int Spell, int Level)> _commandSpells = new(MaxFamiliarSpells);
        private readonly Dictionary<ActorRecord, int> _pendingFamiliarSpells = new();
        private int _selectedCommandSpell, _redDraftSpell;
        private bool CommandHasLearnedSkill => HasLearnedSkill(InventoryCollarActor(_commandCollar)); // last of the base rows
        private int BaseCommandCount => (InventoryCollarActor(_commandCollar)?.Species == (byte)MonsterSpecies.U_BOAT
            ? 7 : HasSpeciesCommand(InventoryCollarActor(_commandCollar)) ? 6 : 5) + (CommandHasLearnedSkill ? 1 : 0);
        private int SpellCommandCount => BaseCommandCount + Mathf.Max(0, _commandSpells.Count - 1) * 2;
        private ManualOrder CommandOrderAt(int row) => CommandHasLearnedSkill && row == BaseCommandCount - 1 ? ManualOrder.Learned :
            row < BaseCommandCount ? (ManualOrder)row :
            (row - BaseCommandCount) % 2 == 0 ? ManualOrder.Magic : ManualOrder.Assist;
        private int CommandSpellAt(int row)
        {
            var order = CommandOrderAt(row);
            if (order is not (ManualOrder.Magic or ManualOrder.Assist)) return 0;
            int slot = row < BaseCommandCount ? 0 : 1 + (row - BaseCommandCount) / 2;
            return slot < _commandSpells.Count ? _commandSpells[slot].Spell : 0;
        }
        private string SpellCommandLabel(ManualOrder order, int spell)
        {
            if (spell == 0) return ManualOrderLabel(order);
            string name = CommandSpellName(spell);
            if (order == ManualOrder.Magic) return name;
            int element = MixSpellElement(spell, InventoryCollarActor(_commandCollar));
            return $"Mix Magic: {MixtureName(MixtureFor(spell).Type, element, CombatGear(_playerActor, false) != null)} ({name})";
        }
        // Names on the disc, SLUS_006.14 0x41624 (normal_name), in threes: fire, water, wind.
        private static readonly string[] CommandSpellNames =
        {
            "Breath", "NeaBreath", "NoaBreath", "Sled", "NeaSled", "NoaSled",
            "Brid", "NeaBrid", "NoaBrid", "Rise", "NeaRise", "NoaRise",
            "Poison", "NeaPoison", "NoaPoison", "DeaWall", "DeWall", "DeoWall",
            "DeaMirror", "DeMirror", "DeoMirror", "DeaRock", "DeRock", "DeoRock",
            "DeaHeal", "DeHeal", "DeoHeal", "DeaForth", "DeForth", "DeoForth",
            "LaBlind", "LeBlind", "LoBlind", "LaBind", "LeBind", "LoBind",
            "LaSleep", "LeSleep", "LoSleep", "LaDown", "LeDown", "LoDown",
            "LaGrave", "LeoGrave", "LoGrave", "Dark Wave", "Dark Wave", "Dark Wave", "Acid Rain", "Salal"
        };
        private static string CommandSpellName(int spell) => spell == RageSpell ? "Rage" : spell == HardbackSpell ? "Hardback" : spell == CutterSpell ? Cutter.Name :
            spell > 0 && spell <= CommandSpellNames.Length
            ? CommandSpellNames[spell - 1] : "?";
        private int OrderedFamiliarSpell(ActorRecord actor)
        {
            if (_pendingFamiliarSpells.TryGetValue(actor, out int spell) && spell > 0) return spell;
            return FamiliarMixSpell(actor);
        }
        private int FamiliarSpellLevel(ActorRecord actor, int spell)
        {
            for (int slot = 0; slot < MaxFamiliarSpells; slot++)
                if (actor.U8(SpellSlotOffset(slot)) == spell) return Mathf.Max(1, actor.U8(SpellSlotOffset(slot) + 1));
            return Mathf.Max(1, (int)actor.Level);
        }
        private int MixSpellElement(int spell, ActorRecord actor) => spell is >= 1 and <= 45
            ? ((spell - 1) % 3) switch { 0 => Element.Fire, 1 => Element.Water, _ => Element.Wind }
            : UnitElement(actor);
        // User preference: uniformly random affordable learned mixture, regardless of level.
        // Clay Halo describes highest-level priority instead; the reference is preserved unchanged.
        private int RandomFamiliarMixSpell(ActorRecord actor)
        {
            int selected = 0, eligible = 0;
            FillFamiliarSpellList(actor, _familiarAiSpells);
            foreach (var known in _familiarAiSpells)
            {
                var mix = MixtureFor(known.Spell);
                int cost = ConservedMpCost(actor, mix.Cost);
                if (mix.Type == Mixture.None || actor.MpRaw < cost && !_mpProtection.ContainsKey(actor)) continue;
                eligible++;
                int roll = _towerRun?.Rng is { } rng ? RollTowerRange(rng, eligible) : Random.Range(0, eligible);
                if (roll == 0) selected = known.Spell;
            }
            return selected;
        }
    }
}
