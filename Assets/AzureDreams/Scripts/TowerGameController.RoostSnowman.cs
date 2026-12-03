using System.Collections;
using UnityEngine;
using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private GameObject _roostSnowman;

        // User-authored field scene: seven tiles west of Blume's initial position.
        private void SpawnRoostSnowman()
        {
            if (!UsingRetailTown || _interior || _roostSnowman || TownSaveVariables.GetInt(RoostQuestKey) < 2) return;
            var prefab = HatchedFamiliarPrefab((int)MonsterSpecies.SNOWMAN);
            if (!prefab) return;
            var position = RoostBlumePosition(RoostBlumeWestX + 1f - 7f);
            var snowman = SpawnActor(prefab, new Vector2Int(Mathf.FloorToInt(position.x), Mathf.FloorToInt(position.z)),
                "Roost's Snowman", species: (int)MonsterSpecies.SNOWMAN, groundedIdle: true);
            if (!snowman) return;
            foreach (var collider in snowman.GetComponentsInChildren<Collider>()) collider.enabled = false;
            snowman.transform.position = position;
            _roostSnowman = snowman;
            StartCoroutine(RoostSnowmanRoutine(snowman));
        }

        private bool RoostSnowmanBlocks(Vector3 position, float radius, Transform ignored)
        {
            if (!_roostSnowman || !_roostSnowman.activeInHierarchy || _roostSnowman.transform == ignored) return false;
            var at = _roostSnowman.transform.position;
            float reach = radius + RoostBlumeBlockRadius;
            return new Vector2(position.x - at.x, position.z - at.z).sqrMagnitude < reach * reach;
        }

        private IEnumerator RoostSnowmanRoutine(GameObject snowman)
        {
            var view = snowman ? snowman.GetComponentInChildren<MonsterTurnSpriteView>() : null;
            int heading = 1; // +x first
            float cycle = 0f;
            while (snowman)
            {
                for (int stop = 0; stop < 2 && snowman; stop++)
                {
                    // Very slow walk (~0.35 units/s) for about two cells, staying inside the row.
                    float walked = 0f;
                    while (snowman && walked < 2f)
                    {
                        // Leaving the open town (interior, tower, title) ends the walk; the Snowman is respawned on return.
                        if (_interior || _area != Area.Town || _townHeights == null) yield break;
                        var position = snowman.transform.position;
                        float step = Mathf.Min(2f - walked, 0.35f * Time.deltaTime);
                        if (step <= 0f) { yield return null; continue; }
                        float nextX = Mathf.Clamp(position.x + heading * step, RoostBlumeWestX - 7f, RoostBlumeEastX - 7f);
                        var next = RoostBlumePosition(nextX);
                        // Wait instead of walking into Koh.
                        if (_player && RoostSnowmanBlocks(_player.transform.position, TownActorRadius, null) &&
                            Mathf.Sign(_player.transform.position.x - position.x) == heading)
                        {
                            if (view) view.PresentMovement(new Vector3(heading, 0f, 0f), 0f, false);
                            yield return null;
                            continue;
                        }
                        walked += Mathf.Abs(nextX - position.x) + (Mathf.Approximately(nextX, position.x) ? 2f : 0f);
                        snowman.transform.position = next;
                        cycle += Time.deltaTime * 4f;
                        if (view) view.PresentMovement(new Vector3(heading, 0f, 0f), cycle, true);
                        yield return null;
                    }
                    if (!snowman) yield break;
                    if (view) view.PresentMovement(new Vector3(heading, 0f, 0f), 0f, false);
                    yield return new WaitForSeconds(0.6f);
                    // The Snowman is destroyed when Koh leaves the town (area change) - stop here, after every wait.
                    if (!snowman || _interior || _area != Area.Town) yield break;
                    // Snowman casts its own spell animation; no Blume pollen effect.
                    if (view) view.BeginAction(new Vector2Int(heading, 0), casting: true);
                    for (float t = 0f; t < 1.2f && snowman; t += Time.deltaTime)
                    {
                        if (view) view.PresentAction(t / 1.2f);
                        yield return null;
                    }
                    if (!snowman) yield break;
                    if (view) view.PresentAction(1f);
                    yield return new WaitForSeconds(0.8f);
                    if (!snowman || _interior || _area != Area.Town) yield break;
                }
                heading = -heading; // turn round and repeat the other way
            }
        }

    }
}
