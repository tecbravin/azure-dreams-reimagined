using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    // Pulunpa's collar-jack (original; Documentation/PulunpaTrigger.md). An enemy Pulunpa of level 10 or more that
    // stands next to both Koh and one of his familiars sends that familiar back to the bag, takes its collar and
    // fights on Koh's side. The collar is locked until that Pulunpa is defeated, turned into a frog or left behind.
    // Owner (2026-12-29): the boss Pulunpa does it too, but stays an enemy and holds one collar at a time.
    public sealed partial class TowerGameController
    {
        private const int CollarJackLevel = 10; // spawn_pulunpa.c: entity_spawn_variant_code >= 10
        private const int CollarJackMp = 8;     // spend_actor_mp(work, 0x800)
        private ActorRecord _redCollarThief, _blueCollarThief;
        private readonly List<(MonsterTurnSpriteView View, GameObject Actor, bool Sounded)> _collarJackPresentations = new(1);

        private bool CollarTaken(bool blue)
        {
            var thief = blue ? _blueCollarThief : _redCollarThief;
            if (thief == null || thief.Hp == 0 || _area != Area.Tower) return false;
            foreach (var ally in _thrownEggs)
                if (ally.Actor == thief && ally.View) return true;
            return CreatureIndexOf(thief) is >= 0 and var at && _creatures[at].Boss; // the boss keeps the collar as an enemy
        }

        private string CollarTakenMessage => T("Pulunpa has the collar, so the familiar cannot be taken out.",
            "Pulunpa está com o colar, então o familiar não pode ser invocado.");

        /// <summary>A thief that is gone, or that becomes a frog, gives the collar back for good.</summary>
        private void ReleaseLostCollars()
        {
            if (_redCollarThief != null && (!CollarTaken(false) || IsFrog(_redCollarThief))) _redCollarThief = null;
            if (_blueCollarThief != null && (!CollarTaken(true) || IsFrog(_blueCollarThief))) _blueCollarThief = null;
        }

        private bool TryCollarJack(CreatureState creature, Vector2Int kohCell)
        {
            var thief = creature.Actor;
            if (creature.Boss && (thief == _redCollarThief || thief == _blueCollarThief)) return false;
            if (thief.Species != (byte)MonsterSpecies.PULUNPA || thief.Level < CollarJackLevel ||
                TileDistance(creature.Cell, kohCell) != 1 || !CanStrike(creature.Cell, kohCell)) return false;
            // scan_angle.c walks the eight neighbours and keeps the last familiar it finds.
            ActorRecord victim = null;
            Vector2Int towards = default;
            for (int heading = 0; heading < 8; heading++)
            {
                var step = HeadingStep(heading);
                var cell = creature.Cell + step;
                var found = _familiar && !_carriedFamiliar && _familiarCell == cell ? _familiarActor :
                    _blueCollarAlly?.View && _blueCollarAlly.Cell == cell ? _blueCollarAlly.Actor : null;
                if (found == null || found.Hp == 0 || IsSubmerged(found) || IsCaptured(found)) continue;
                victim = found;
                towards = step;
            }
            if (victim == null || !SpendMonsterMp(thief, CollarJackMp * 256)) return false;
            string familiar = TowerCombatName(victim);
            QueueMonsterSpriteAction(creature.View, towards, casting: true, silent: true);
            var view = creature.View ? creature.View.GetComponentInChildren<MonsterTurnSpriteView>() : null;
            if (view && view.BeginCollarJack(towards))
            {
                _collarJackPresentations.Add((view, creature.View, false));
                _specialPresentationDuration = Mathf.Max(_specialPresentationDuration, MonsterTurnSpriteView.CollarJackDuration);
            }
            // Runs after this phase's damage and defeats, like the other species actions.
            _pendingSpeciesEffects.Add((thief, () => ResolveCollarJack(thief, victim, familiar)));
            return true;
        }

        /// <summary>The original gives these Pulunpas a darker green of their own; a genus (Ray, seed) keeps its colours.</summary>
        private static void ShowCollarJackColours(GameObject view, bool show)
        {
            var sprite = view ? view.GetComponentInChildren<MonsterTurnSpriteView>(true) : null;
            if (!sprite) return;
            sprite.SetHdVariant(show ? "jack" : null);
            sprite.SetClassicPalette(show ? MonsterPalettes.PulunpaJack : null);
        }

        private void ResolveCollarJack(ActorRecord thief, ActorRecord victim, string familiar)
        {
            int index = CreatureIndexOf(thief);
            if (index < 0 || !_creatures[index].View) return;
            string name = TowerCombatName(thief);
            AddSpeciesMessage(T($"{name}'s collar-jack attack!", $"{name} usou o roubo de colar!"));
            bool blue = _blueCollarAlly?.View && _blueCollarAlly.Actor == victim;
            if (victim.Hp == 0 || !blue && (victim != _familiarActor || !_familiar || _carriedFamiliar)) return;
            if (blue)
            {
                PutBlueCollarFamiliarInBag(true);
                _blueCollarThief = thief;
            }
            else
            {
                PutFamiliarInBag(true);
                _redCollarThief = thief;
            }
            var creature = _creatures[index];
            if (!creature.Boss) // changing sides would end the boss fight without a victory
            {
                _creatures.RemoveAt(index);
                thief.Hp = StatByte(creature.Health);
                _thrownEggs.Add(new ThrownEggAlly { View = creature.View, Cell = creature.Cell, Actor = thief, Turns = int.MaxValue });
            }
            AddSpeciesMessage(T($"Took over {familiar}'s collar!", $"Tomou o colar de {familiar}!"));
        }

        private void SampleCollarJack(float progress)
        {
            for (int i = 0; i < _collarJackPresentations.Count; i++)
            {
                var show = _collarJackPresentations[i];
                if (show.Sounded || progress < MonsterTurnSpriteView.CollarJackSoundAt) continue;
                if (show.Actor) PlayRetailSound((RetailSfx)0x808, at: show.Actor.transform.position);
                show.Sounded = true;
                _collarJackPresentations[i] = show;
            }
        }

        private void ClearCollarJackPresentations()
        {
            foreach (var show in _collarJackPresentations)
                if (show.View) show.View.EndCollarJack();
            _collarJackPresentations.Clear();
        }

        /// <summary>
        /// Floors 21 and 22 list Pulunpa twice (level 1 and, one in three or five, level 16). The roll looks ahead of
        /// the floor's generator instead of consuming it, so floors of shared seed codes stay the same.
        /// </summary>
        private int? PulunpaFloorLevel(MonsterSpecies species, EnemyFloor floor)
        {
            if (species != MonsterSpecies.PULUNPA || floor?.entries == null || _towerRun?.Rng is not { } rng) return null;
            int total = 0;
            foreach (var entry in floor.entries)
                if (entry.unitId == (int)species) total += entry.likelihood;
            if (total <= 0) return null;
            var peek = new RetailRng(rng.Seed ^ 0x5bd1e995u);
            peek.Next();
            int roll = RollTowerRange(peek, total);
            foreach (var entry in floor.entries)
                if (entry.unitId == (int)species && (roll -= entry.likelihood) < 0) return entry.level;
            return null;
        }
    }
}
