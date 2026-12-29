using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    // Five spells of Tao's Adventure for Guy, the boss of the 100th floor (owner's request). From the DS spell list:
    // Cutter "attacks all enemies with slicing wind", Salaban "bashes one enemy with a block of ice", Shocker "causes
    // lightning to strike, knocking enemies out", Fira "knocks enemies in a set area off their feet with fierce wind".
    // Metalbee knows Cutter too, wild or as a familiar (owner's request): the same spell, from its own level.
    // Whoosh has no description there. Power, range and MP are the remake's.
    public sealed partial class TowerGameController
    {
        private const int GuySpellOdds = 3, GuyParalysisTurns = 3;

        private readonly struct GuySpell
        {
            internal readonly string Name, Impact;
            internal readonly int Mp, Element, Power, Range, Push;
            internal readonly bool Single, Stuns;
            internal readonly Color Color;
            internal GuySpell(string name, int mp, int element, int power, int range, Color color, string impact,
                bool single = false, int push = 0, bool stuns = false)
            {
                Name = name; Mp = mp; Element = element; Power = power; Range = range; Color = color; Impact = impact;
                Single = single; Push = push; Stuns = stuns;
            }
        }

        private static readonly GuySpell[] GuySpells =
        {
            new("Cutter", 24, Element.Wind, 14, 8, new Color(0.7f, 1f, 0.75f), "FX_Lightning"),
            new("Whoosh", 12, Element.Wind, 14, 6, new Color(0.8f, 1f, 0.95f), "FX_Smoke", single: true, push: 3),
            new("Salaban", 18, Element.Water, 24, 8, new Color(0.6f, 0.9f, 1f), "FX_Water", single: true),
            new("Shocker", 24, Element.Wind, 14, 8, new Color(1f, 0.95f, 0.3f), "FX_Lightning", stuns: true),
            new("Fira Shock", 18, Element.Wind, 12, 3, new Color(0.75f, 1f, 0.6f), "FX_Smoke", push: 1),
        };

        private bool TryGuySpell(CreatureState guy)
        {
            if (!CanCastMagic(guy.Actor) || RollActorRange(GuySpellOdds) != 0) return false;
            var spell = GuySpells[RollActorRange(GuySpells.Length)];
            var foes = FoesAround(guy.Actor, guy.Cell, spell.Range);
            if (spell.Single)
                foes.RemoveAll(foe => !IsAligned(guy.Cell, foe.Cell) || !FamiliarHasSight(guy.Cell, foe.Cell, clearShot: true));
            if (foes.Count == 0) return false;
            var chosen = spell.Single ? new[] { foes[RollActorRange(foes.Count)] } : foes.ToArray();
            return CastGuySpell(guy, spell, chosen);
        }

        private const int CutterSpell = 57, CutterFamily = 25;
        private static GuySpell Cutter => GuySpells[0];

        /// <summary>Every opponent in sight; for Metalbee, only activates when a target is in a straight line.</summary>
        private bool CastCutter(ActorRecord caster, GameObject view, Vector2Int from, int level)
        {
            if (!CanCastMagic(caster)) return false;
            var foes = FoesAround(caster, from, Cutter.Range);
            if (caster.Species == (byte)MonsterSpecies.METALBEE)
                foes.RemoveAll(foe => !IsAligned(from, foe.Cell) || !FamiliarHasSight(from, foe.Cell, clearShot: true));
            return foes.Count > 0 && CastGuySpell(new CreatureState { Actor = caster, View = view, Cell = from }, Cutter, foes.ToArray(), level);
        }

        private bool TryWildCutter(CreatureState creature, bool aware) =>
            aware && WildSpell(creature.Actor) == CutterSpell && RollActorRange(GuestSkillOdds) == 0 &&
            CastCutter(creature.Actor, creature.View, creature.Cell, creature.Actor.Level);

        private bool CastGuySpell(CreatureState guy, GuySpell spell, SpeciesTarget[] foes, int level = 0)
        {
            if (level <= 0) level = guy.Actor.Level;
            string caster = IsGuy(guy.Actor) ? "Guy" : TowerCombatName(guy.Actor);
            var landings = new Vector2Int[foes.Length];
            if (!QueueSpeciesAbility(guy.Actor, guy.View, foes[0].Cell - guy.Cell, spell.Mp, (int)RetailSfx.Spell, true, () =>
                {
                    for (int i = 0; i < foes.Length; i++)
                    {
                        FinishShove(foes[i], landings[i]);
                        if (spell.Stuns) InflictByLuck(foes[i].Actor, StatusId.PARALYSIS, 16, GuyParalysisTurns, "was knocked out", "foi nocauteado");
                    }
                })) return false;
            AddSpeciesMessage(T($"{caster} cast {spell.Name}!", $"{caster} lançou {spell.Name}!"));
            for (int i = 0; i < foes.Length; i++)
            {
                var foe = foes[i];
                var away = new Vector2Int(System.Math.Sign(foe.Cell.x - guy.Cell.x), System.Math.Sign(foe.Cell.y - guy.Cell.y));
                landings[i] = StartShove(foe, away, spell.Push);
                for (int other = 0; other < i; other++) // two units cannot land on the same tile
                    if (landings[other] == landings[i]) landings[i] = foe.Cell;
                int damage = SpellOrImpactDamage(foe.Actor, spell.Power, level, spell.Element, guy.Actor);
                if (damage > 0) QueueAbilityDamage(guy.Actor, foe.Actor, damage, spell.Element);
                bool falls = spell.Stuns || spell.Element == Element.Water; // lightning and ice come from above
                _spellCues.Add(new SpellCue
                {
                    Direct = !spell.Single,
                    From = (falls ? CellPosition(foe.Cell) + Vector3.up * 3f : CellPosition(guy.Cell) + Vector3.up * 0.9f),
                    To = CellPosition(foe.Cell) + Vector3.up * 0.2f, Family = 17, Color = spell.Color, Impact = spell.Impact, Travel = 0.3f
                });
            }
            return true;
        }

        // ----- Being thrown back (also the Pulunpa boss's Tail Whip) ----------------------------------

        /// <summary>Where the unit ends when pushed, with the slide on the turn clock. Held units and bosses do not move.</summary>
        private Vector2Int StartShove(SpeciesTarget target, Vector2Int step, int tiles)
        {
            var landing = target.Cell;
            if (tiles <= 0 || step == Vector2Int.zero || IsHeldByVine(target.Actor) || IsBoss(target.Actor)) return landing;
            for (int i = 0; i < tiles && CanTowerStep(landing, step) && !BellCellOccupied(landing + step) &&
                 (target.Actor == _playerActor || landing + step != _stairCell); i++) landing += step;
            var body = target.Actor == _playerActor ? _player : ThrownEggOf(target.Actor)?.View ?? ActorView(target.Actor);
            if (landing == target.Cell || !body) return landing;
            _flameRushes.Add(new FlameRushRun
            {
                Runner = body.transform, From = CellPosition(target.Cell), To = CellPosition(landing), Plain = true
            });
            _specialPresentationDuration = Mathf.Max(_specialPresentationDuration, 0.5f);
            return landing;
        }

        private void FinishShove(SpeciesTarget target, Vector2Int landing)
        {
            if (landing == target.Cell || target.Actor.Hp == 0) return;
            bool free = !BellCellOccupied(landing) && !_walls.Contains(landing);
            PlaceActorAt(target.Actor, free ? landing : target.Cell, snapPlayerCamera: false);
        }
    }
}
