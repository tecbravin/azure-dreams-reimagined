using System;
using System.Runtime.CompilerServices;
using UnityEngine;
using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Owner rules of 2026-12-25 for the familiars' own decisions (a direct command always comes first):
    /// - a familiar with a spell that can be mixed starts with Mix Magic, until the player chooses another behaviour for it;
    ///   the choice is kept with the familiar, also between tower runs;
    /// - Follow and Mix Magic do not walk up to an enemy: they go around it or stay where they are;
    /// - under every order except waiting, a familiar with Salal removes the ailments of Koh;
    /// - "Prefer magic" with a cure spell cures itself below 30% HP.
    /// </summary>
    public sealed partial class TowerGameController
    {
        // ----- starting behaviour --------------------------------------------------------------

        private sealed class ChosenAi { internal FamiliarAi Ai; }
        private static readonly ConditionalWeakTable<ActorRecord, ChosenAi> ChosenAis = new();

        private static void RememberChosenAi(ActorRecord actor, FamiliarAi ai) => ChosenAis.GetOrCreateValue(actor).Ai = ai;

        private const char ChosenAiMark = '~';

        /// <summary>Written right after the actor's bytes (the bag list has fields of its own after them); nothing when the
        /// player never chose.</summary>
        private static string ChosenAiField(ActorRecord actor) =>
            ChosenAis.TryGetValue(actor, out var chosen) ? ChosenAiMark.ToString() + (int)chosen.Ai : string.Empty;

        private static void ReadChosenAi(ActorRecord actor, string slot)
        {
            ChosenAis.Remove(actor); // the record may have held another familiar
            var fields = slot.Split('@');
            var record = fields.Length > 3 ? fields[3].Split(ChosenAiMark) : fields;
            if (fields.Length > 3 && record.Length > 1 && int.TryParse(record[1], out int ai) &&
                ai is >= (int)FamiliarAi.Wait and <= FamiliarAiCount) RememberChosenAi(actor, (FamiliarAi)ai);
        }

        private FamiliarAi StartingAi(ActorRecord actor) =>
            ChosenAis.TryGetValue(actor, out var chosen) ? chosen.Ai : KnowsMixableSpell(actor) ? FamiliarAi.MixMagic : FamiliarAi.Direct;

        private bool FamiliarHasAnySpell(ActorRecord actor)
        {
            if (actor == null) return false;
            if (_manoevaCopied.TryGetValue(actor, out var copied) && copied.Spells.Count > 0) return true;
            for (int slot = 0; slot < MaxFamiliarSpells; slot++)
            {
                int id = actor.U8(SpellSlotOffset(slot));
                if (id > 0 && SpellFamily(id) >= 0) return true;
            }
            return SpeciesSpell(actor.Species) > 0;
        }

        private bool FamiliarAiOptionEnabled(ActorRecord actor, FamiliarAi ai) =>
            ai is not (FamiliarAi.MixMagic or FamiliarAi.Support) || FamiliarHasAnySpell(actor);

        private FamiliarAi FirstSelectableAi(ActorRecord actor, FamiliarAi preferred) =>
            FamiliarAiOptionEnabled(actor, preferred) ? preferred : FamiliarAi.Direct;

        private FamiliarAi MoveFamiliarAiCursor(ActorRecord actor, FamiliarAi current, int step)
        {
            int index = System.Array.IndexOf(FamiliarAiMenuOrder, current);
            if (index < 0) index = 0;
            if (step == 0) return FirstSelectableAi(actor, FamiliarAiMenuOrder[index]);
            int dir = step > 0 ? 1 : -1;
            for (int next = index + dir; next >= 0 && next < FamiliarAiCount; next += dir)
            {
                var candidate = FamiliarAiMenuOrder[next];
                if (FamiliarAiOptionEnabled(actor, candidate)) return candidate;
            }
            return FirstSelectableAi(actor, current);
        }

        // Same spells as FamiliarMixSpell, without its shared list: OrdersFor may be asked while that list is being read.
        private bool KnowsMixableSpell(ActorRecord actor)
        {
            bool learned = false;
            for (int slot = 0; slot < MaxFamiliarSpells; slot++)
            {
                int id = actor.U8(SpellSlotOffset(slot));
                if (id <= 0 || SpellFamily(id) < 0) continue;
                learned = true;
                if (MixtureFor(id).Type != Mixture.None) return true;
            }
            int native = learned ? 0 : SpeciesSpell(actor.Species);
            return native > 0 && MixtureFor(native).Type != Mixture.None;
        }

        // ----- keeping clear of enemies --------------------------------------------------------

        // Out of the room, contact is lost at AwarenessLossDistance: one tile before that, staying with Koh matters more.
        private bool KeepsClearOfEnemies(ActorRecord actor)
        {
            if (IsFamiliarLost(actor) || (actor == _familiarActor && _familiarWaiting)) return false;
            var orders = OrdersFor(actor);
            if (orders.MovementOverride != 1 && orders.Ai is not (FamiliarAi.Follow or FamiliarAi.MixMagic)) return false;
            var cell = new Vector2Int(actor.TileX, actor.TileY);
            var koh = new Vector2Int(_playerActor.TileX, _playerActor.TileY);
            int room = ActorRoomAt(cell);
            return TileDistance(cell, koh) < AwarenessLossDistance - 1 || (room >= 0 && room == ActorRoomAt(koh));
        }

        /// <summary>On this tile an enemy the party can see would be within striking distance.</summary>
        private bool StepsIntoEnemy(Vector2Int cell)
        {
            for (int i = 0; i < _creatures.Count; i++)
            {
                var enemy = _creatures[i];
                if (enemy.Health <= 0 || TileDistance(cell, enemy.Cell) > 1 || enemy.Actor.Species == RockSpecies ||
                    IsVine(enemy.Actor) || IsSubmerged(enemy.Actor) || IsInvisible(enemy.Actor) ||
                    _manoevaDisguised.ContainsKey(enemy.Actor)) continue;
                if (CanStrike(cell, enemy.Cell)) return true;
            }
            return false;
        }

        // The usual step to the collar position, unless it ends beside an enemy. Then only a tile that is clear and nearer
        // to Koh will do; otherwise it waits (never back and forth: every step taken must bring it nearer).
        private Vector2Int CautiousFollowStep(ActorRecord actor, Vector2Int from, Vector2Int koh, Vector2Int? reserved,
            Vector2Int? otherDestination)
        {
            var step = FamiliarFollowStep(actor, from, koh, reserved, otherDestination, false);
            if (step == Vector2Int.zero || !KeepsClearOfEnemies(actor) || !StepsIntoEnemy(from + step)) return step;
            var goal = koh + FamiliarFormationTargetOffset(actor);
            var open = FamiliarStepTest(actor, from, koh, reserved, otherDestination);
            var best = Vector2Int.zero;
            var bestScore = FamiliarPositionScore(from, koh, goal);
            for (int heading = 0; heading < 8; heading++)
            {
                var trial = HeadingStep(heading);
                if (!open(trial) || StepsIntoEnemy(from + trial)) continue;
                var score = FamiliarPositionScore(from + trial, koh, goal);
                if (score.CompareTo(bestScore) >= 0) continue;
                best = trial;
                bestScore = score;
            }
            return best;
        }

        // ----- ailments of Koh -----------------------------------------------------------------

        private bool TryCleanseKoh(ActorRecord actor, GameObject view, Vector2Int from)
        {
            if (!HasAilment(_playerActor) || IsSubmerged(actor) || IsFrog(actor) || !CanCastMagic(actor) ||
                Combat.HasStatus(actor, StatusId.CONFUSION) || Combat.HasStatus(actor, StatusId.BLIND) ||
                TileDistance(from, _playerCell) > 4 || !FamiliarHasSight(from, _playerCell, true)) return false;
            FillFamiliarSpellList(actor, _familiarAiSpells);
            foreach (var known in _familiarAiSpells)
                if (SpellFamily(known.Spell) == SalalFamily)
                    return TryFamiliarAiSpell(actor, view, from, known.Spell, known.Level, FamiliarMagic.Heal, kohKnown: true, enemy: -1);
            return false;
        }

        // ----- cure ----------------------------------------------------------------------------

        private bool SavesItself(ActorRecord actor)
        {
            int health = actor == _familiarActor ? _familiarHealth : actor.Hp;
            int full = actor == _familiarActor ? FamiliarMaxHealth : actor.MaxHp;
            return health > 0 && health * 10 < full * 3 && OrdersFor(actor).Ai == FamiliarAi.Support;
        }
    }
}
