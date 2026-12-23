using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Holy Scroll, after apply_holy_beam_tile_item.c: blesses the user's tile for 20 turns (sound 0x816),
    /// cures the user's confusion and, when thrown at a monster, brings that monster to Koh's side.
    /// </summary>
    public sealed partial class TowerGameController
    {
        // The original refuses species 0x31 and above (Ghosh, Beldo and the other scripted actors).
        private const byte HolyScrollSpeciesLimit = 0x31;
        private static bool TakesHolySide(ActorRecord actor) =>
            actor.Species < HolyScrollSpeciesLimit || IsGuestMonster(actor.Species);
        private ActorRecord _holySideSwitch;

        private void ApplyHolyScroll(ActorRecord actor, Vector2Int cell, string thrownItem = null)
        {
            CreateSacredTile(cell);
            string message = T("The hex was enveloped in the Holy Beam.", "A casa foi envolvida pelo Feixe Sagrado.");
            if (actor != null && Combat.HasStatus(actor, StatusId.CONFUSION))
            {
                Status(actor, StatusId.CONFUSION, 0);
                string name = TowerCombatName(actor);
                message = JoinTowerMessages(message, T($"{name} recovered from confusion.", $"{name} se recuperou da confusão."));
            }
            if (thrownItem != null && actor != null && TakesHolySide(actor) && CreatureIndexOf(actor) >= 0)
            {
                string monster = TowerCombatName(actor);
                message = JoinTowerMessages(T($"{thrownItem} hits {monster}.", $"{thrownItem} atinge {monster}."), message);
                // The creature list is indexed by the damage queues: change sides after they are resolved.
                _holySideSwitch = actor;
            }
            _message = message;
        }

        // The original only sets ACTOR_PLAYER_SIDE, without a timer: the monster fights for Koh for as long as
        // he stays on the floor. Here it joins the temporary allies, which do the same.
        private void ResolveHolySideSwitch()
        {
            var actor = _holySideSwitch;
            _holySideSwitch = null;
            if (actor == null) return;
            int index = CreatureIndexOf(actor);
            if (index < 0 || _creatures[index].Health <= 0 || !_creatures[index].View) return;
            var creature = _creatures[index];
            // Anything it was carrying for a quest, or had stolen, would be lost with its defeat.
            if (creature.CarriesWaterMedal) DropWaterMedal(creature.Cell);
            DropEnemyStolenItem(actor, creature.Cell);
            DropViperCarriedEgg(actor, creature.Cell);
            _creatures.RemoveAt(index);
            actor.Hp = StatByte(creature.Health);
            _thrownEggs.Add(new ThrownEggAlly { View = creature.View, Cell = creature.Cell, Actor = actor, Turns = int.MaxValue });
        }
    }
}
