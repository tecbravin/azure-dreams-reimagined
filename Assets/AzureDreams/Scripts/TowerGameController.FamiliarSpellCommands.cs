using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private readonly List<(int Spell, int Level)> _commandSpells = new(MaxFamiliarSpells);
        private readonly List<ManualOrder> _commandBaseOrders = new(8);
        private readonly Dictionary<ActorRecord, int> _pendingFamiliarSpells = new();
        private int _selectedCommandSpell, _redDraftSpell;
        private bool CommandHasMagic => _commandSpells.Count > 0;
        private void RebuildCommandBaseOrders(ActorRecord actor)
        {
            _commandBaseOrders.Clear();
            _commandBaseOrders.Add(ManualOrder.Attack);
            if (CommandHasMagic)
            {
                _commandBaseOrders.Add(ManualOrder.Magic);
                _commandBaseOrders.Add(ManualOrder.Assist);
            }
            _commandBaseOrders.Add(ManualOrder.Move);
            _commandBaseOrders.Add(ManualOrder.Wait);
            if (HasSpeciesCommand(actor)) _commandBaseOrders.Add(ManualOrder.Species);
            if (EffectiveSpecies(actor) == (byte)MonsterSpecies.CAPRAN) _commandBaseOrders.Add(ManualOrder.SecondarySpecies);
            if (EffectiveSpecies(actor) == (byte)MonsterSpecies.U_BOAT) _commandBaseOrders.Add(ManualOrder.Scout);
            if (HasLearnedSkill(actor)) _commandBaseOrders.Add(ManualOrder.Learned);
            if (IsManoevaCopied(actor)) _commandBaseOrders.Add(ManualOrder.RevertForm);
        }
        private int BaseCommandCount => _commandBaseOrders.Count;
        private int SpellCommandCount => BaseCommandCount + Mathf.Max(0, _commandSpells.Count - 1) * 2;
        private ManualOrder CommandOrderAt(int row)
        {
            if (row >= 0 && row < BaseCommandCount) return _commandBaseOrders[row];
            return (row - BaseCommandCount) % 2 == 0 ? ManualOrder.Magic : ManualOrder.Assist;
        }
        private int CommandSpellAt(int row)
        {
            var order = CommandOrderAt(row);
            if (order is not (ManualOrder.Magic or ManualOrder.Assist)) return 0;
            int slot = row < BaseCommandCount ? 0 : 1 + (row - BaseCommandCount) / 2;
            return slot < _commandSpells.Count ? _commandSpells[slot].Spell : 0;
        }
        private static string FormatMpCost(int rawCost)
        {
            if (rawCost <= 0) return "0";
            float mp = rawCost / 256f;
            return Mathf.Approximately(mp, Mathf.Round(mp))
                ? Mathf.RoundToInt(mp).ToString()
                : mp.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        }

        private string MpCostTag(ActorRecord actor, int rawCost)
        {
            int effective = actor != null ? ConservedMpCost(actor, rawCost) : rawCost;
            if (actor != null && _doubleMpCost.ContainsKey(actor)) effective *= 2;
            return $"({FormatMpCost(effective)} {T("MP", "PM")})";
        }

        private int SpeciesCommandMp(ActorRecord actor) => actor == null ? 0 : (MonsterSpecies)EffectiveSpecies(actor) switch
        {
            MonsterSpecies.U_BOAT => 0,
            MonsterSpecies.VOLCANO => 4,
            MonsterSpecies.GLACIER => 8,
            MonsterSpecies.BLUME => 16,
            MonsterSpecies.DREAMIN => 12,
            MonsterSpecies.HOWHOOT => EvilEyeMp,
            MonsterSpecies.BOWDER or MonsterSpecies.GUNDAGAL or MonsterSpecies.LEOSTAR => FlameRushMp,
            MonsterSpecies.MADILLON or MonsterSpecies.KING_MADILLON => CurlUpMp,
            MonsterSpecies.METURTLE => ShellMp,
            MonsterSpecies.HOLIP => MegaFlashMp,
            MonsterSpecies.DYNAMON => TumnaMp,
            MonsterSpecies.HOOTKUN => GlanceMp,
            MonsterSpecies.LOUIE => DeathVacuumMp,
            MonsterSpecies.GONPHANTO => CaptureMp,
            MonsterSpecies.GECOLA => SelfDestructMp,
            MonsterSpecies.DEMOROID => DanceMp,
            MonsterSpecies.BLOODY => BloodsuckingMp,
            MonsterSpecies.CAPRAN => GooMp,
            MonsterSpecies.ZU => 8,
            MonsterSpecies.MANDARA => 8,
            MonsterSpecies.NOISE => 4,
            MonsterSpecies.CYCLONE => 4,
            MonsterSpecies.SABER or MonsterSpecies.SNOWMAN => 4,
            MonsterSpecies.WEADOG => 0,
            MonsterSpecies.BALOON => BaloonLiftMp,
            MonsterSpecies.MANOEVA => ManoevaCopyMp,
            MonsterSpecies.GOLEM => GolemPunchMp,
            MonsterSpecies.TYRANT => IsBerserk(actor) ? BerserkMp : 0,
            MonsterSpecies.KILLER => PsychedMp,
            MonsterSpecies.STEALTH => IsInvisible(actor) ? 0 : VanishMp,
            MonsterSpecies.GARUDA => GarudaSeizeMp,
            _ => 0
        };

        private int LearnedSkillMp(ActorRecord actor) => actor == null ? 0 : (MonsterSpecies)EffectiveSpecies(actor) switch
        {
            MonsterSpecies.DREAMIN => JinxMp,
            MonsterSpecies.BLUME => SporesMp,
            MonsterSpecies.KRAKEN => InkMp,
            MonsterSpecies.WEADOG => FangsMp,
            MonsterSpecies.MISSURE => CoverMp,
            MonsterSpecies.TYRANT => TailWhipMp,
            _ => 0
        };

        private string SpellCommandLabel(ManualOrder order, int spell)
        {
            var actor = InventoryCollarActor(_commandCollar);
            if (spell == 0) return ManualOrderLabel(order);
            string name = CommandSpellName(spell);
            if (order == ManualOrder.Magic) return $"{name} {MpCostTag(actor, NativeSpellCost(spell))}";
            int element = MixSpellElement(spell, actor);
            return $"Mix Magic: {MixtureName(MixtureFor(spell).Type, element, CombatGear(_playerActor, false) != null)} ({name}) {MpCostTag(actor, MixtureFor(spell).Cost)}";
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
            "LaGrave", "LeoGrave", "LoGrave", "Dark Wave", "Dark Wave", "Dark Wave", "Acid Rain", "Filwel"
        };
        private static string CommandSpellName(int spell) => spell == RageSpell ? "Rage" : spell == HardbackSpell ? "Hardback" : spell == GoldStormSpell ? "Gold Storm" : spell == CutterSpell ? Cutter.Name :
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
            if (_manoevaCopied.TryGetValue(actor, out var copied))
                foreach (var entry in copied.Spells)
                    if (entry.Spell == spell) return Mathf.Max(1, entry.Level);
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
