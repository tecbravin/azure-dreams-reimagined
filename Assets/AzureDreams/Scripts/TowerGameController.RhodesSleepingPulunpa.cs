using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private void SpawnRhodesSleepingPulunpa()
        {
            if (!_interior || _interior.interiorId != RhodesHouse) return;

            // Interior_21_rhodes_house geometry, surfaces 46/47: the canopy bed
            // spans x=9..11, z=17..18. Leave the pillow at the wall visible.
            const int species = (int)MonsterSpecies.PULUNPA;
            var bed = new Vector3(10.15f, 0.5f, 17.5f);
            var cell = new Vector2Int(Mathf.FloorToInt(bed.x), Mathf.FloorToInt(bed.z));
            var actor = SpawnActor(MonsterPrefab(MonsterSpecies.PULUNPA), cell,
                "Rhodes sleeping pink Pulunpa", species: species, palette: MonsterPaletteVariant.Fire);
            if (!actor) return;

            actor.transform.position = bed + Vector3.up * TownActorFootOffset;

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
