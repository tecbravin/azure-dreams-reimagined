using System.Collections;
using UnityEngine;
using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// The Blume handed to Roost tends his herb field (user request, not an original scene). From the first new day
    /// after the delivery (RoostFirstRewardDayKey), a Blume walks very slowly along a row of the raised herb field
    /// below Roost (town heights 0.5 at z 107–111, x 72–85), stops, plays its cast pose (MonsterTurnSpriteView
    /// BeginAction casting, the pose used for its native pollen spell) with a pollen puff; after two stops it turns
    /// round and does the same the other way.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const float RoostBlumeRowZ = 108.5f, RoostBlumeWestX = 76.5f, RoostBlumeEastX = 83.5f;
        // The height map gives the whole herb field 0.5, but the captured town mesh (Monsbaiya.obj) is flat at 0
        // along this row, so the Blume floated half a cell. Use the mesh ground.
        private const float RoostBlumeGroundY = 0f;
        private const float RoostBlumeBlockRadius = 0.35f;
        private static readonly WaitForSeconds RoostBlumePauseShort = new(0.6f);
        private static readonly WaitForSeconds RoostBlumePauseLong = new(0.8f);
        private GameObject _roostBlume;

        private Vector3 RoostBlumePosition(float x) => new(x, RoostBlumeGroundY + TownActorFootOffset, RoostBlumeRowZ);

        // Koh bumps into the Blume like into a resident (its own colliders stay off: they would push the actor).
        private bool RoostBlumeBlocks(Vector3 position, float radius, Transform ignored)
        {
            if (!_roostBlume || !_roostBlume.activeInHierarchy || _roostBlume.transform == ignored) return false;
            var at = _roostBlume.transform.position;
            float reach = radius + RoostBlumeBlockRadius;
            return new Vector2(position.x - at.x, position.z - at.z).sqrMagnitude < reach * reach;
        }

        private void SpawnRoostBlume()
        {
            if (!UsingRetailTown || _interior) return;
            SpawnRoostSnowman();
            int stage = TownSaveVariables.GetInt(RoostQuestKey);
            int firstDay = TownSaveVariables.GetInt(RoostFirstRewardDayKey, int.MaxValue);
            if (stage < 1) return;
            if (StoryDay < firstDay)
            {
                Debug.Log($"[RoostBlume] waiting for the next day (day {StoryDay}, appears on day {firstDay}).");
                return;
            }
            var prefab = HatchedFamiliarPrefab((int)MonsterSpecies.BLUME);
            if (!prefab) { Debug.LogWarning("[RoostBlume] no Blume prefab."); return; }
            var cell = new Vector2Int(Mathf.FloorToInt(RoostBlumeWestX + 1f), Mathf.FloorToInt(RoostBlumeRowZ));
            var blume = SpawnActor(prefab, cell, "Roost's Blume", species: (int)MonsterSpecies.BLUME, groundedIdle: true);
            if (!blume) { Debug.LogWarning("[RoostBlume] SpawnActor returned nothing."); return; }
            foreach (var collider in blume.GetComponentsInChildren<Collider>()) collider.enabled = false;
            blume.transform.position = RoostBlumePosition(RoostBlumeWestX + 1f);
            _roostBlume = blume;
            Debug.Log($"[RoostBlume] spawned at {blume.transform.position} (day {StoryDay}).");
            StartCoroutine(RoostBlumeRoutine(blume));
        }

        private IEnumerator RoostBlumeRoutine(GameObject blume)
        {
            var view = blume ? blume.GetComponentInChildren<MonsterTurnSpriteView>() : null;
            int heading = 1; // +x first
            float cycle = 0f;
            while (blume)
            {
                for (int stop = 0; stop < 2 && blume; stop++)
                {
                    // Very slow walk (~0.35 units/s) for about two cells, staying inside the row.
                    float walked = 0f;
                    while (blume && walked < 2f)
                    {
                        // Leaving the open town (interior, tower, title) ends the walk; the Blume is respawned on return.
                        if (_interior || _area != Area.Town || _townHeights == null) yield break;
                        var position = blume.transform.position;
                        float step = 0.35f * Time.deltaTime;
                        float nextX = Mathf.Clamp(position.x + heading * step, RoostBlumeWestX, RoostBlumeEastX);
                        walked += Mathf.Abs(nextX - position.x) + (Mathf.Approximately(nextX, position.x) ? 2f : 0f);
                        var next = RoostBlumePosition(nextX);
                        // Wait instead of walking into Koh.
                        if (_player && RoostBlumeBlocks(_player.transform.position, TownActorRadius, null) &&
                            Mathf.Sign(_player.transform.position.x - position.x) == heading)
                        {
                            if (view) view.PresentMovement(new Vector3(heading, 0f, 0f), 0f, false);
                            yield return null;
                            continue;
                        }
                        blume.transform.position = next;
                        cycle += Time.deltaTime * 4f;
                        if (view) view.PresentMovement(new Vector3(heading, 0f, 0f), cycle, true);
                        yield return null;
                    }
                    if (!blume) yield break;
                    if (view) view.PresentMovement(new Vector3(heading, 0f, 0f), 0f, false);
                    yield return RoostBlumePauseShort;
                    // The Blume is destroyed when Koh leaves the town (area change) - stop here, after every wait.
                    if (!blume || _interior || _area != Area.Town) yield break;
                    // Pollen release: the cast pose plus a puff of pollen.
                    if (view) view.BeginAction(new Vector2Int(heading, 0), casting: true);
                    RoostBlumePollen(blume.transform.position);
                    for (float t = 0f; t < 1.2f && blume; t += Time.deltaTime)
                    {
                        if (view) view.PresentAction(t / 1.2f);
                        yield return null;
                    }
                    if (!blume) yield break;
                    if (view) view.PresentAction(1f);
                    yield return RoostBlumePauseLong;
                    if (!blume || _interior || _area != Area.Town) yield break;
                }
                heading = -heading; // turn round and repeat the other way
            }
        }

        private void RoostBlumePollen(Vector3 position)
        {
            if (!SpellParticleMaterial()) return;
            if (_player && (_player.transform.position - position).sqrMagnitude > 225f) return;
            var center = position + Vector3.up * 0.55f;
            if (ReplayCombatBurst(PollenBurstKey, center, 2.5f)) return;
            var puff = NewSpellParticles("Blume pollen", null, center, MobileProfile.Active ? 24 : 40);
            var main = puff.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
            main.gravityModifier = -0.05f;
            main.startColor = new Color(1f, 0.85f, 0.45f);
            var emission = puff.emission;
            SetSingleBurst(emission, (short)(MobileProfile.Active ? 14 : 22));
            var shape = puff.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f;
            Fade(puff, new Color(1f, 0.9f, 0.55f), new Color(0.95f, 0.6f, 0.8f));
            PlayCombatBurst(PollenBurstKey, puff, 2.5f);
        }
    }
}
