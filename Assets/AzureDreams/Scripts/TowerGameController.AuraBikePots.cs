using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Running a pot over with the Aura Bike breaks it (user request): same dust and shard animation as a pot
    /// thrown at a wall (TowerGameController.TownPots.cs), and the bike keeps going instead of bumping into it.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const float AuraBikePotReach = 0.6f;

        private void SmashTownPotsUnderBike(Vector3 position, float feet)
        {
            for (int i = _townPots.Count - 1; i >= 0; i--)
            {
                var pot = _townPots[i];
                if (!pot || pot == _heldTownPot) continue;
                var at = pot.transform.position;
                if (new Vector2(at.x - position.x, at.z - position.z).sqrMagnitude > AuraBikePotReach * AuraBikePotReach) continue;
                if (at.y > feet + 1.2f || at.y < feet - 1.2f) continue;
                if (!TownContactInWater(at + Vector3.up * TownActorFootOffset)) SpawnFx(_fxDust, at);
                PlayPotBreakSound(at);
                if (pot.ShardFrames != null)
                    StartCoroutine(PlayPotShards(pot.ShardFrames, new Vector3(at.x, TownTerrainHeight(at), at.z)));
                _townPots.RemoveAt(i);
                RemoveGenerated(pot.gameObject);
                ReleasePooledTownItem(at);
            }
        }
    }
}
