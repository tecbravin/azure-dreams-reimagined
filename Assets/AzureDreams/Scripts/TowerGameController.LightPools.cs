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
        private static TowerGameController s_shadowLights;
        private int _shadowLightCount;

        // Same smoothed, bounded list as the sprite shader. Planar vector points away from each light.
        internal static Vector3 LocalShadowPush(Vector3 floor)
        {
            var source = s_shadowLights;
            Vector3 push = Vector3.zero;
            if (!source) return push;
            floor.y += .55f;
            for (int i = 0; i < source._shadowLightCount; i++)
            {
                Vector4 p = source._lightPoolPositions[i];
                Vector3 d = floor - (Vector3)p;
                float falloff = 1f - d.sqrMagnitude * p.w;
                if (falloff <= 0f) continue;
                Vector4 c = source._lightPoolColors[i];
                float power = (.4f*c.x + .4f*c.y + .2f*c.z) * falloff * (2f - falloff);
                d.y = 0f;
                push += d * (power / Mathf.Sqrt(.16f + d.sqrMagnitude));
            }
            return Vector3.ClampMagnitude(push, 1f);
        }

        private const float LightPoolStrength = 0.35f;
        private const float LightPoolFadeSeconds = 0.2f;
        private static readonly int LightPosId = Shader.PropertyToID("_AzureLightPos");
        private static readonly int LightColorId = Shader.PropertyToID("_AzureLightColor");
        private static readonly int LightCountId = Shader.PropertyToID("_AzureLightCount");
        private static readonly int CloudShadowId = Shader.PropertyToID("_AzureCloudShadow");
        private float _cloudShadow;
        private static readonly int ActorLightId = Shader.PropertyToID("_AzureActorLight");
        private const float ReliefLight = 9f, ActorRim = 1.2f;
        private static readonly int ReliefLightId = Shader.PropertyToID("_AzureReliefLight");
        private static readonly int ActorRimId = Shader.PropertyToID("_AzureActorRim");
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
        private readonly Stack<SmoothLightPool> _smoothLightPoolFree = new(16);
        private readonly List<(float Distance, int Index)> _lightPoolOrder = new();
        private static readonly System.Comparison<(float Distance, int Index)> LightDistanceComparison =
            (a, b) => a.Distance.CompareTo(b.Distance);
        private int _brazierLightRevision = -1;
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

        private readonly Vector2Int[] _biomeLightCells = new Vector2Int[2];
        // The layout itself, not the floor number: the same floor is generated again on another visit.
        private RetailTowerFloor _biomeLightCachedLayout;
        private Vector2Int _biomeLightCachedCell = new(int.MinValue, int.MinValue);
        private int _biomeLightCachedKind = -1, _biomeLightCachedLimit, _biomeLightCachedCount;

        private int WriteBiomeHazardLightPool(int slot, int maxAdd)
        {
            int limit = Mathf.Min(maxAdd, MobileProfile.Active ? 1 : 2);
            if (limit <= 0) return 0;
            bool volcanic = InVolcanicFloor;
            int kind = volcanic ? 1 : 2;
            int found;
            if (_biomeLightCachedCell == _playerCell && _biomeLightCachedLayout == _towerFloorLayout?.Retail &&
                _biomeLightCachedKind == kind && _biomeLightCachedLimit == limit)
            {
                found = _biomeLightCachedCount;
            }
            else
            {
                found = 0;
                for (int k = 0; k < limit; k++)
                {
                    int bestDist = int.MaxValue;
                    Vector2Int bestCell = default;
                    for (int dz = -4; dz <= 4; dz++)
                    for (int dx = -4; dx <= 4; dx++)
                    {
                        int d = dx * dx + dz * dz;
                        if (d > 16 || d >= bestDist) continue;
                        var cell = new Vector2Int(_playerCell.x + dx, _playerCell.y + dz);
                        if (!InsideMap(cell)) continue;
                        if (!(volcanic ? IsLavaTile(cell) : IsSapphireIceTile(cell))) continue;
                        bool tooClose = false;
                        for (int p = 0; p < found; p++)
                        {
                            var diff = cell - _biomeLightCells[p];
                            if (diff.x * diff.x + diff.y * diff.y < 9) { tooClose = true; break; }
                        }
                        if (tooClose) continue;
                        bestDist = d;
                        bestCell = cell;
                    }
                    if (bestDist == int.MaxValue) break;
                    _biomeLightCells[found++] = bestCell;
                }
                _biomeLightCachedCell = _playerCell;
                _biomeLightCachedLayout = _towerFloorLayout?.Retail;
                _biomeLightCachedKind = kind;
                _biomeLightCachedLimit = limit;
                _biomeLightCachedCount = found;
            }
            for (int i = 0; i < found; i++)
            {
                var pos = CellPosition(_biomeLightCells[i]) + Vector3.up * 0.35f;
                float phase = Time.unscaledTime * (volcanic ? 3.2f : 1.9f) + i * 1.7f;
                float pulse = volcanic
                    ? 0.88f + 0.14f * Mathf.Sin(phase)
                    : 0.90f + 0.10f * Mathf.Sin(phase);
                Color glow = volcanic
                    ? new Color(1f, 0.36f, 0.06f) * (0.48f * pulse)
                    : new Color(0.24f, 0.68f, 1f) * (0.34f * pulse);
                _targetLightPositions[slot + i] = new Vector4(pos.x, pos.y, pos.z, volcanic ? 3.5f : 3.1f);
                _targetLightColors[slot + i] = new Vector4(glow.r, glow.g, glow.b, 0f);
                _targetLightSources[slot + i] = null;
            }
            return found;
        }

        private int WriteDeepForestLightPool(int slot, int maxAdd)
        {
            int limit = Mathf.Min(maxAdd, MobileProfile.Active ? 1 : 2);
            if (limit <= 0) return 0;
            int found;
            if (_biomeLightCachedCell == _playerCell && _biomeLightCachedLayout == _towerFloorLayout?.Retail &&
                _biomeLightCachedKind == 3 && _biomeLightCachedLimit == limit)
            {
                found = _biomeLightCachedCount;
            }
            else
            {
                found = 0;
                for (int k = 0; k < limit; k++)
                {
                    int bestDist = int.MaxValue;
                    Vector2Int bestCell = default;
                    for (int dz = -4; dz <= 4; dz++)
                    for (int dx = -4; dx <= 4; dx++)
                    {
                        int d = dx * dx + dz * dz;
                        if (d > 16 || d >= bestDist) continue;
                        var cell = new Vector2Int(_playerCell.x + dx, _playerCell.y + dz);
                        if (!InsideMap(cell) || !IsDeepForestWaterTile(cell)) continue;
                        bool tooClose = false;
                        for (int p = 0; p < found; p++)
                        {
                            var diff = cell - _biomeLightCells[p];
                            if (diff.x * diff.x + diff.y * diff.y < 9) { tooClose = true; break; }
                        }
                        if (tooClose) continue;
                        bestDist = d;
                        bestCell = cell;
                    }
                    if (bestDist == int.MaxValue) break;
                    _biomeLightCells[found++] = bestCell;
                }
                _biomeLightCachedCell = _playerCell;
                _biomeLightCachedLayout = _towerFloorLayout?.Retail;
                _biomeLightCachedKind = 3;
                _biomeLightCachedLimit = limit;
                _biomeLightCachedCount = found;
            }

            float t = Time.unscaledTime;
            int written = 0;
            for (int i = 0; i < found; i++)
            {
                var pos = CellPosition(_biomeLightCells[i]) + Vector3.up * 0.45f;
                float pulse = 0.85f + 0.15f * Mathf.Sin(t * 1.6f + i * 2.1f);
                Color glow = new Color(0.45f, 0.92f, 0.54f) * (0.30f * pulse);
                _targetLightPositions[slot + written] = new Vector4(pos.x, pos.y, pos.z, 3.2f);
                _targetLightColors[slot + written] = new Vector4(glow.r, glow.g, glow.b, 0f);
                _targetLightSources[slot + written] = null;
                written++;
            }
            if (written == 0 && _player)
            {
                // Soft drifting firefly/canopy dapple near Koh when no forest pool is adjacent.
                float angle = t * 0.42f;
                var pos = _player.transform.position + new Vector3(Mathf.Cos(angle) * 1.6f, 0.85f, Mathf.Sin(angle) * 1.6f);
                float pulse = 0.84f + 0.16f * Mathf.Sin(t * 2.1f);
                Color glow = new Color(0.62f, 0.95f, 0.46f) * (0.24f * pulse);
                _targetLightPositions[slot] = new Vector4(pos.x, pos.y, pos.z, 3.0f);
                _targetLightColors[slot] = new Vector4(glow.r, glow.g, glow.b, 0f);
                _targetLightSources[slot] = null;
                written = 1;
            }
            return written;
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
            // Spell lights register directly. Spawning items or projectiles does not change scene lighting.
            bool rescan = areaChanged || TowerBrazierFire.LightRevision != _brazierLightRevision || --_lightPoolRescan <= 0;
            if (areaChanged)
            {
                for (int i = 0; i < _smoothLightPools.Count; i++)
                {
                    _smoothLightPools[i].Source = null;
                    _smoothLightPoolFree.Push(_smoothLightPools[i]);
                }
                _smoothLightPools.Clear();
            }
            if (rescan)
            {
                _brazierLightRevision = TowerBrazierFire.LightRevision;
                _lightPoolScanArea = _area;
                _lightPoolScanInterior = _interior;
                _lightPoolRescan = 1200;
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
            TickGlowPulses(Time.deltaTime);
            spells = WriteGlowPools(spells, focus); // crystals, flashes and lasting magic (SpellGlows.cs)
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

            if (targetCount < MaxLightPools && _area == Area.Tower && AssetMode.IsReimagined && _player)
            {
                if (InVolcanicFloor || InCrystalFloor)
                    targetCount += WriteBiomeHazardLightPool(targetCount, MaxLightPools - targetCount);
                else if (InDeepForestFloor)
                    targetCount += WriteDeepForestLightPool(targetCount, MaxLightPools - targetCount);
            }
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
                    entry = _smoothLightPoolFree.Count > 0 ? _smoothLightPoolFree.Pop() : new SmoothLightPool();
                    entry.Source = source;
                    entry.IsSpell = isSpell;
                    entry.Position = _targetLightPositions[k];
                    entry.TargetColor = _targetLightColors[k];
                    entry.Blend = areaChanged ? 1f : Mathf.Min(1f, fadeStep);
                    entry.Matched = true;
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
                if (p.Blend <= 0.001f)
                {
                    p.Source = null;
                    _smoothLightPoolFree.Push(p);
                    _smoothLightPools.RemoveAt(i);
                }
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
                    var packedPosition = p.Position;
                    float poolRadius = Mathf.Max(.01f, packedPosition.w);
                    packedPosition.w = 1f / (poolRadius * poolRadius);
                    _lightPoolPositions[outCount] = packedPosition;
                    _lightPoolColors[outCount] = p.TargetColor * p.Blend;
                    outCount++;
                }
            }
            // The shader only reads the first outCount slots.
            if (outCount > 0)
            {
                Shader.SetGlobalVectorArray(LightPosId, _lightPoolPositions);
                Shader.SetGlobalVectorArray(LightColorId, _lightPoolColors);
            }
            Shader.SetGlobalFloat(LightCountId, outCount);
            _shadowLightCount = outCount;
            s_shadowLights = this;
            // Cloud shadows over the open town (Reimagined only), faded in and out, softening at dusk.
            float dusk = Mathf.SmoothStep(0f, 1f, (_timeOfDaySeconds / 60f - 10f) / 8f);
            UpdateSunAndDepth(dusk);
            UpdateRoomLight(); // lamps of the rooms (TowerGameController.RoomLight.cs)
            float cloudTarget = AssetMode.IsReimagined && !MobileProfile.Active && _area == Area.Town && !_interior
                ? Mathf.Lerp(1f, 0.55f, dusk) : 0f;
            _cloudShadow = Mathf.MoveTowards(_cloudShadow, cloudTarget, Time.unscaledDeltaTime * 2f);
            Shader.SetGlobalFloat(CloudShadowId, _cloudShadow);
            // Reimagined: characters lit by the same pools/clouds; smooth texel seams on close zoom.
            Shader.SetGlobalFloat(ActorLightId, AssetMode.IsReimagined ? 1f : 0f);
            // Relief turned towards the lights and the lit edge of the characters: not on phones (cost not measured there).
            bool fine = AssetMode.IsReimagined && !MobileProfile.Active;
            Shader.SetGlobalFloat(ReliefLightId, fine ? ReliefLight : 0f);
            Shader.SetGlobalFloat(ActorRimId, fine ? ActorRim : 0f);
            Shader.SetGlobalFloat(SharpPixelsId, AssetMode.IsReimagined ? 1f : 0f);
        }
    }
}
