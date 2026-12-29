using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Light pools (Shaders/AzureLightPools.hlsl): the scenery shaders are unlit, so the scene's point and
    /// spot lights (tower braziers, theatre spotlights, any light placed later) never lit the floor and
    /// walls around them. Spell cues take priority, then the nearest scene lights fill the 8 pools
    /// of warm light; the lights' own intensity animation (brazier flicker) carries over.
    /// A spot light's pool sits where its cone meets the area below it.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const int MaxLightPools = 8;
        private const float LightPoolStrength = 0.35f;
        private const float LightPoolFadeSeconds = 0.2f;
        private static readonly int LightPosId = Shader.PropertyToID("_AzureLightPos");
        private static readonly int LightColorId = Shader.PropertyToID("_AzureLightColor");
        private static readonly int LightCountId = Shader.PropertyToID("_AzureLightCount");
        private static readonly int CloudShadowId = Shader.PropertyToID("_AzureCloudShadow");
        private float _cloudShadow;
        private static readonly int ActorLightId = Shader.PropertyToID("_AzureActorLight");
        private static readonly int SharpPixelsId = Shader.PropertyToID("_AzureSharpPixels");

        private sealed class SmoothLightPool
        {
            public Light Source;
            public bool IsSpell;
            public Vector4 Position;
            public Vector4 TargetColor;
            public float Blend;
            public bool Matched;
        }

        private readonly List<Light> _poolLights = new();
        private readonly Vector4[] _lightPoolPositions = new Vector4[MaxLightPools];
        private readonly Vector4[] _lightPoolColors = new Vector4[MaxLightPools];
        private readonly Vector4[] _targetLightPositions = new Vector4[MaxLightPools];
        private readonly Vector4[] _targetLightColors = new Vector4[MaxLightPools];
        private readonly Light[] _targetLightSources = new Light[MaxLightPools];
        private readonly List<SmoothLightPool> _smoothLightPools = new(16);
        private readonly List<(float Distance, int Index)> _lightPoolOrder = new();
        private static readonly System.Comparison<(float Distance, int Index)> LightDistanceComparison =
            (a, b) => a.Distance.CompareTo(b.Distance);
        private int _lightPoolScanCount = -1;
        private Area _lightPoolScanArea;
        private Object _lightPoolScanInterior;
        private int _lightPoolRescan;

        // Use the same world-space inputs as the scenery and actor shaders. No Light
        // components or coroutines per projectile, even for whole-room rain.
        private int WriteSecondTowerElevatorLightPool(int slot, Vector3 focus)
        {
            var pos = _secondTowerElevator.position + Vector3.up * 0.45f;
            if ((pos - focus).sqrMagnitude > 25f) return 0; // within 5 tiles
            float pulse = 0.86f + 0.14f * Mathf.Sin(Time.unscaledTime * 2.6f);
            Color glow = new Color(0.86f, 0.42f, 1f) * (0.42f * pulse);
            _targetLightPositions[slot] = new Vector4(pos.x, pos.y, pos.z, 3.4f);
            _targetLightColors[slot] = new Vector4(glow.r, glow.g, glow.b, 0f);
            _targetLightSources[slot] = null;
            return 1;
        }

        private int WriteElevatorLightPool(int slot, Vector3 focus)
        {
            var pos = _elevatorPlatform.position + Vector3.up * 0.45f;
            if (!_elevatorAscending && (pos - focus).sqrMagnitude > 25f) return 0; // within 5 tiles
            float pulse = _elevatorAscending
                ? 1.15f + 0.15f * Mathf.Sin(Time.unscaledTime * 8f)
                : 0.85f + 0.12f * Mathf.Sin(Time.unscaledTime * 2.4f);
            Color glow = new Color(0.55f, 0.82f, 1f) * ((_elevatorAscending ? 0.55f : 0.34f) * pulse);
            _targetLightPositions[slot] = new Vector4(pos.x, pos.y, pos.z, _elevatorAscending ? 4.2f : 3.2f);
            _targetLightColors[slot] = new Vector4(glow.r, glow.g, glow.b, 0f);
            _targetLightSources[slot] = null;
            return 1;
        }

        private int WriteBiomeHazardLightPool(int slot)
        {
            bool volcanic = InVolcanicFloor;
            int bestDist = int.MaxValue;
            Vector2Int bestCell = default;
            for (int dz = -2; dz <= 2; dz++)
            for (int dx = -2; dx <= 2; dx++)
            {
                int d = dx * dx + dz * dz;
                if (d >= bestDist) continue;
                var cell = new Vector2Int(_playerCell.x + dx, _playerCell.y + dz);
                if (!InsideMap(cell)) continue;
                if (volcanic ? IsLavaTile(cell) : IsSapphireIceTile(cell))
                {
                    bestDist = d;
                    bestCell = cell;
                }
            }
            if (bestDist == int.MaxValue) return 0;
            var pos = CellPosition(bestCell) + Vector3.up * 0.35f;
            float pulse = volcanic
                ? 0.88f + 0.14f * Mathf.Sin(Time.unscaledTime * 3.2f)
                : 0.90f + 0.10f * Mathf.Sin(Time.unscaledTime * 1.9f);
            Color glow = volcanic
                ? new Color(1f, 0.36f, 0.06f) * (0.48f * pulse)
                : new Color(0.24f, 0.68f, 1f) * (0.34f * pulse);
            _targetLightPositions[slot] = new Vector4(pos.x, pos.y, pos.z, volcanic ? 3.4f : 3.0f);
            _targetLightColors[slot] = new Vector4(glow.r, glow.g, glow.b, 0f);
            _targetLightSources[slot] = null;
            return 1;
        }

        private int WriteSpellPools(int limit)
        {
            int count = 0;
            foreach (var cue in _spellCues)
            {
                if (cue.LightPower <= .001f) continue;
                Vector3 p = cue.LightCentre;
                bool covered = false;
                for (int i = 0; i < count; i++)
                {
                    Vector3 other = _targetLightPositions[i];
                    if ((other - p).sqrMagnitude < 1.44f) { covered = true; break; }
                }
                if (covered) continue;
                Color c = cue.Color * cue.LightPower;
                _targetLightPositions[count] = new Vector4(p.x, p.y, p.z, cue.LightRadius);
                _targetLightColors[count] = new Vector4(c.r, c.g, c.b, 0f);
                _targetLightSources[count] = null;
                if (++count == limit) break;
            }
            return count;
        }

        private void UpdateLightPools()
        {
            bool areaChanged = _lightPoolScanArea != _area || _lightPoolScanInterior != (Object)_interior;
            bool rescan = areaChanged || _generated.Count != _lightPoolScanCount || --_lightPoolRescan <= 0;
            if (areaChanged) _smoothLightPools.Clear();
            if (rescan)
            {
                _lightPoolScanCount = _generated.Count;
                _lightPoolScanArea = _area;
                _lightPoolScanInterior = _interior;
                _lightPoolRescan = 300;
                _poolLights.Clear();
                foreach (var light in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                    if (light.type is LightType.Point or LightType.Spot) _poolLights.Add(light);
            }

            var focus = _player ? _player.transform.position : _gameCamera ? _gameCamera.transform.position : Vector3.zero;
            _lightPoolOrder.Clear();
            for (int i = 0; i < _poolLights.Count; i++)
            {
                var light = _poolLights[i];
                if (!light || !light.isActiveAndEnabled || light.intensity <= 0.01f) continue;
                _lightPoolOrder.Add(((light.transform.position - focus).sqrMagnitude, i));
            }
            int spells = _area == Area.Tower && AssetMode.IsReimagined && _spellCues.Count != 0
                ? WriteSpellPools(MobileProfile.Active ? 2 : 4) : 0;
            if (_lightPoolOrder.Count > MaxLightPools - spells)
                _lightPoolOrder.Sort(LightDistanceComparison);
            int targetCount = Mathf.Min(MaxLightPools, spells + _lightPoolOrder.Count);
            for (int k = spells; k < targetCount; k++)
            {
                var light = _poolLights[_lightPoolOrder[k - spells].Index];
                var transform = light.transform;
                Vector3 centre = transform.position;
                float radius = light.range;
                if (light.type == LightType.Spot)
                {
                    // The lit spot: part way along the cone, as wide as the cone is there.
                    float reach = light.range * 0.6f;
                    centre += transform.forward * reach;
                    radius = Mathf.Max(0.5f, reach * Mathf.Tan(light.spotAngle * 0.5f * Mathf.Deg2Rad) * 1.4f);
                }
                var color = light.color * Mathf.Min(light.intensity, 4f) * LightPoolStrength;
                _targetLightPositions[k] = new Vector4(centre.x, centre.y, centre.z, radius);
                _targetLightColors[k] = new Vector4(color.r, color.g, color.b, 0f);
                _targetLightSources[k] = light;
            }

            if (targetCount < MaxLightPools && _area == Area.Tower && AssetMode.IsReimagined && _player &&
                (InVolcanicFloor || InCrystalFloor))
                targetCount += WriteBiomeHazardLightPool(targetCount);
            if (targetCount < MaxLightPools && _area == Area.Tower && AssetMode.IsReimagined && _elevatorPlatform)
                targetCount += WriteElevatorLightPool(targetCount, focus);
            if (targetCount < MaxLightPools && HasSecondTowerElevator && AssetMode.IsReimagined)
                targetCount += WriteSecondTowerElevatorLightPool(targetCount, focus);

            // Smooth ~0.2 s fade-in/fade-out when the nearest 8 scene lights change or a spell pool displaces them.
            float fadeStep = Time.unscaledDeltaTime / LightPoolFadeSeconds;
            for (int i = 0; i < _smoothLightPools.Count; i++) _smoothLightPools[i].Matched = false;

            for (int k = 0; k < targetCount; k++)
            {
                Light source = _targetLightSources[k];
                bool isSpell = source == null;
                SmoothLightPool entry = null;
                if (!isSpell)
                {
                    for (int i = 0; i < _smoothLightPools.Count; i++)
                    {
                        var p = _smoothLightPools[i];
                        if (!p.Matched && !p.IsSpell && p.Source == source) { entry = p; break; }
                    }
                }
                else
                {
                    float bestSq = 2.25f;
                    Vector3 targetPos = _targetLightPositions[k];
                    for (int i = 0; i < _smoothLightPools.Count; i++)
                    {
                        var p = _smoothLightPools[i];
                        if (p.Matched || !p.IsSpell) continue;
                        float sq = ((Vector3)p.Position - targetPos).sqrMagnitude;
                        if (sq < bestSq) { bestSq = sq; entry = p; }
                    }
                }

                if (entry == null)
                {
                    entry = new SmoothLightPool
                    {
                        Source = source,
                        IsSpell = isSpell,
                        Position = _targetLightPositions[k],
                        TargetColor = _targetLightColors[k],
                        Blend = areaChanged ? 1f : Mathf.Min(1f, fadeStep),
                        Matched = true
                    };
                    _smoothLightPools.Add(entry);
                }
                else
                {
                    entry.Matched = true;
                    entry.Position = _targetLightPositions[k];
                    entry.TargetColor = _targetLightColors[k];
                    entry.Blend = Mathf.MoveTowards(entry.Blend, 1f, fadeStep);
                }
            }

            for (int i = _smoothLightPools.Count - 1; i >= 0; i--)
            {
                var p = _smoothLightPools[i];
                if (p.Matched) continue;
                p.Blend = Mathf.MoveTowards(p.Blend, 0f, fadeStep);
                if (p.Blend <= 0.001f) _smoothLightPools.RemoveAt(i);
            }

            // Pick up to 8 strongest active pools (matches first, then fading ones) for the shader arrays.
            int outCount = 0;
            for (int pass = 0; pass < 2 && outCount < MaxLightPools; pass++)
            {
                bool wantMatched = pass == 0;
                for (int i = 0; i < _smoothLightPools.Count && outCount < MaxLightPools; i++)
                {
                    var p = _smoothLightPools[i];
                    if (p.Matched != wantMatched) continue;
                    _lightPoolPositions[outCount] = p.Position;
                    _lightPoolColors[outCount] = p.TargetColor * p.Blend;
                    outCount++;
                }
            }
            for (int k = outCount; k < MaxLightPools; k++)
                _lightPoolPositions[k] = _lightPoolColors[k] = Vector4.zero;

            Shader.SetGlobalVectorArray(LightPosId, _lightPoolPositions);
            Shader.SetGlobalVectorArray(LightColorId, _lightPoolColors);
            Shader.SetGlobalFloat(LightCountId, outCount);
            // Cloud shadows over the open town (Reimagined only), faded in and out, softening at dusk.
            float dusk = Mathf.SmoothStep(0f, 1f, (_timeOfDaySeconds / 60f - 10f) / 8f);
            float cloudTarget = AssetMode.IsReimagined && !MobileProfile.Active && _area == Area.Town && !_interior
                ? Mathf.Lerp(1f, 0.55f, dusk) : 0f;
            _cloudShadow = Mathf.MoveTowards(_cloudShadow, cloudTarget, Time.unscaledDeltaTime * 2f);
            Shader.SetGlobalFloat(CloudShadowId, _cloudShadow);
            // Reimagined: characters lit by the same pools/clouds; smooth texel seams on close zoom.
            Shader.SetGlobalFloat(ActorLightId, AssetMode.IsReimagined ? 1f : 0f);
            Shader.SetGlobalFloat(SharpPixelsId, AssetMode.IsReimagined ? 1f : 0f);
        }
    }
}
