using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private void SpawnRhodesSleepingPulunpa()
        {
            if (!_interior || _interior.interiorId != RhodesHouse) return;

            // The bed's mattress is the raised plane at y=.5 in the captured
            // The bed is along the north side of the room (captured supports at
            // x=11..12 and x=23..24, z=11..12); place the sprite on its center.
            const int species = (int)MonsterSpecies.PULUNPA;
            const float mattressHeight = 1f;
            var cell = new Vector2Int(17, 11);
            var actor = SpawnActor(MonsterPrefab(MonsterSpecies.PULUNPA), cell,
                "Rhodes sleeping pink Pulunpa", species: species, palette: MonsterPaletteVariant.Fire);
            if (!actor) return;

            actor.transform.position = RetailTownActorPosition(new Vector3(17.5f, 0f, 11.5f), TownActorFootOffset);
            var position = actor.transform.position;
            position.y = mattressHeight + TownActorFootOffset;
            actor.transform.position = position;

            var locomotion = actor.GetComponent<ActorLocomotionView>();
            locomotion?.Present(Vector3.forward, 0f, false);

            var sprite = actor.GetComponentInChildren<MonsterTurnSpriteView>(true);
            if (sprite)
            {
                // Fire is the native pink Pulunpa genus on the Classic atlas;
                // Redesigned uses the dedicated custom pink LUT.
                sprite.SetHdVariant("pink");
                sprite.PresentStatus(sleeping: true, exhausted: false, paralyzed: false);
            }

            // The actor is intentionally absent from _townPeople: it has no
            // dialogue/interaction facing. Occupancy and a low capsule collider
            // still make it a solid object on the mattress.
            foreach (var existing in actor.GetComponentsInChildren<Collider>(true))
                existing.enabled = false;
            var collider = actor.AddComponent<CapsuleCollider>();
            collider.direction = 1;
            collider.radius = 0.36f;
            collider.height = 0.9f;
            collider.center = new Vector3(0f, 0.45f - TownActorFootOffset, 0f);
            AddNpcCell(cell);
        }
    }
}
