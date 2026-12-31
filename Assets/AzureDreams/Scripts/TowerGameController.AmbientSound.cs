using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Quiet background sounds of the Redesigned style (the original has none): wind and braziers in the tower; stream,
    /// fountain, breeze and birds in the open town. Each follows its nearest source: louder up close, from its side of the
    /// screen. They use the sound effect volume. Sounds: Tools/build_ambience.py.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const string AmbienceFolder = "Sfx/Ambience/";
        private const int BirdCalls = 5;
        private const float AmbientBedIdleReleaseSeconds = 12f;

        private sealed class AmbientBed
        {
            public string Name;
            public AudioSource Source;
            public float Level, Target, Pan, PanTarget, IdleSince;
            public bool Missing;
        }

        private readonly AmbientBed _fireBed = new() { Name = "Fire" }, _towerWindBed = new() { Name = "TowerWind" },
            _lavaBed = new() { Name = "Lava" }, _crystalBed = new() { Name = "Crystal" }, _forestBed = new() { Name = "Forest" },
            _riverBed = new() { Name = "River" }, _fountainBed = new() { Name = "Fountain" }, _breezeBed = new() { Name = "Breeze" },
            _barBed = new() { Name = "Bar" }, _smithyBed = new() { Name = "Smithy" }, _restaurantBed = new() { Name = "Restaurant" };
        private AmbientBed[] _ambientBeds;
        private readonly AudioClip[] _birdClips = new AudioClip[BirdCalls];
        private float _nextAmbientScan, _nextBirdCall;
        private int _cachedWaterCx = int.MinValue, _cachedWaterCz = int.MinValue, _cachedWaterScanCount = -1;
        private bool _cachedWaterFound;
        private Vector3 _cachedWaterPos;
        private TownTreeBirds _treeBirds;

        private bool AmbientSoundWanted => AssetMode.IsReimagined && Application.isPlaying && _sfxVolume > 0f && _player &&
            _titlePage == TitlePage.Closed && _prologue == Prologue.Off && !HomecomingPlaying && !_towerMoviePlaying && !_applicationUnfocused;

        private void UpdateAmbientSound()
        {
            bool wanted = AmbientSoundWanted;
            if (!wanted && _ambientBeds == null) return;
            _ambientBeds ??= new[] { _fireBed, _towerWindBed, _lavaBed, _crystalBed, _forestBed, _riverBed, _fountainBed, _breezeBed, _barBed, _smithyBed, _restaurantBed };
            bool town = wanted && _area == Area.Town && !_interior;
            bool indoors = wanted && _area == Area.Town && _interior;
            if (Time.unscaledTime >= _nextAmbientScan)
            {
                _nextAmbientScan = Time.unscaledTime + 0.2f;
                foreach (var bed in _ambientBeds) bed.Target = 0f;
                if (wanted && _area == Area.Tower)
                {
                    if (NearestBrazier(out var fire)) AimBed(_fireBed, fire, 9f, 0.75f);
                    if (InVolcanicFloor) _lavaBed.Target = 0.65f;
                    else if (InCrystalFloor) _crystalBed.Target = 0.55f;
                    else if (InDeepForestFloor) _forestBed.Target = 0.60f;
                }
                else if (town)
                {
                    if (NearestTownWater(out var water)) AimBed(_riverBed, water, 8.5f, 0.6f);
                    if (_fountainCollisionRoot) AimBed(_fountainBed, new Vector3(64f, 1.5f, 72f), 13f, 0.7f);
                }
                else if (indoors)
                {
                    string room = _interior.interiorId;
                    if (_homeBathRank >= 0) _fountainBed.Target = 0.22f;
                    else if (room == BarRoom) _barBed.Target = 0.45f;
                    else if (room == BlacksmithInterior) _smithyBed.Target = 0.48f;
                    else if (room == RestaurantRoom) _restaurantBed.Target = 0.45f;
                }
            }
            if (town) _breezeBed.Target = 0.65f * WindSoundLevel(_player.transform.position);
            else if (wanted && _area == Area.Tower && !InVolcanicFloor && !InCrystalFloor && !InDeepForestFloor)
                _towerWindBed.Target = 0.5f * WindSoundLevel(_player.transform.position);
            float step = Time.unscaledDeltaTime;
            foreach (var bed in _ambientBeds) TickBed(bed, step);
            if (town) TickBirdCalls();
        }

        /// <summary>The wind is heard 20% of the time: about 7 s around the peak of every second gust (see TownGust), silent otherwise.</summary>
        private static float WindSoundLevel(Vector3 at)
        {
            const float heard = 0.2f, twoGusts = 4f * Mathf.PI;
            float fromPeak = Mathf.Abs(Mathf.Repeat(TownGustPhase(at) - 0.5f * Mathf.PI + 0.5f * twoGusts, twoGusts) - 0.5f * twoGusts);
            float edge = Mathf.Clamp01(fromPeak / (0.5f * heard * twoGusts));
            float level = Mathf.Cos(0.5f * Mathf.PI * edge);
            return edge >= 1f ? 0f : level * level;
        }

        /// <summary>Volume and side for a source at that point; full only right beside it.</summary>
        private void AimBed(AmbientBed bed, Vector3 at, float range, float level)
        {
            var offset = at - _player.transform.position;
            offset.y = 0f;
            float near = Mathf.Clamp01(1f - offset.magnitude / range);
            bed.Target = level * near * near;
            bed.PanTarget = ScreenPan(at);
        }

        private void TickBed(AmbientBed bed, float step)
        {
            if (bed.Level == 0f && bed.Target == 0f && bed.Pan == bed.PanTarget && !bed.Source) return;
            bed.Level = Mathf.MoveTowards(bed.Level, bed.Target, step * 0.7f);
            bed.Pan = Mathf.MoveTowards(bed.Pan, bed.PanTarget, step * 1.5f);
            if (bed.Level <= 0.001f)
            {
                if (bed.Source)
                {
                    if (bed.Source.isPlaying) bed.Source.Stop();
                    if (bed.Target <= 0.001f)
                    {
                        if (bed.IdleSince <= 0f) bed.IdleSince = Time.unscaledTime;
                        else if (Time.unscaledTime - bed.IdleSince >= AmbientBedIdleReleaseSeconds)
                            ReleaseBed(bed);
                    }
                    else bed.IdleSince = 0f;
                }
                return;
            }
            bed.IdleSince = 0f;
            if (!bed.Source && !CreateBed(bed)) return;
            // Never exactly centred: on the web that would rewire the voice while it plays.
            bool directed = bed == _fireBed || bed == _riverBed || bed == _fountainBed;
            SetVoice(bed.Source, directed && _spatialSound ? Mathf.Abs(bed.Pan) < 0.01f ? 0.01f : bed.Pan : 0f, bed.Level * _sfxVolume);
            if (bed.Source.isPlaying) return;
            // The wind comes and goes: each gust is heard from another point of the loop.
            if (bed == _towerWindBed || bed == _breezeBed) bed.Source.time = bed.Source.clip.length * .99f * (float)_soundRandom.NextDouble();
            bed.Source.Play();
        }

        /// <summary>While an area is built, behind the fade: makes its loops, so that the first gust does not decode one in the
        /// middle of the game, and drops the other area's.</summary>
        private void PrepareAmbientSound(Area area)
        {
            if (area != Area.Tower) ReleaseRoomEchoes();
            if (!Application.isPlaying || !AssetMode.IsReimagined || _sfxVolume <= 0f) return;
            PrepareBed(_fireBed, area == Area.Tower);
            PrepareBed(_towerWindBed, area == Area.Tower);
            PrepareBed(_lavaBed, false);
            PrepareBed(_crystalBed, false);
            PrepareBed(_forestBed, false);
            PrepareBed(_riverBed, area == Area.Town);
            PrepareBed(_fountainBed, area == Area.Town);
            PrepareBed(_breezeBed, area == Area.Town);
            PrepareBed(_barBed, false);
            PrepareBed(_smithyBed, false);
            PrepareBed(_restaurantBed, false);
        }

        private void PrepareBed(AmbientBed bed, bool needed)
        {
            if (!needed) ReleaseBed(bed);
            else if (!bed.Source) CreateBed(bed);
        }

        private static void ReleaseBed(AmbientBed bed)
        {
            bed.Level = bed.Target = bed.IdleSince = 0f;
            if (!bed.Source) return;
            Destroy(bed.Source.clip);
            Destroy(bed.Source.gameObject);
            bed.Source = null;
        }

        private bool CreateBed(AmbientBed bed)
        {
            if (bed.Missing) return false;
            var data = AssetMode.Load<TextAsset>(AmbienceFolder + bed.Name);
            if (!data) { bed.Missing = true; return false; }
            // int32 rate, int16 mono samples: played as raw samples, so the loop has no gap on the web.
            // One SetData with the whole sound: on the web Unity copies up to the end of the clip whatever the length of the
            // array, so writing in pieces reads outside the memory and crashes the player (2026-12-24).
            var bytes = data.GetData<byte>();
            var pcm = bytes.GetSubArray(4, (bytes.Length - 4) & ~1).Reinterpret<short>(1);
            var clip = AudioClip.Create("Ambience " + bed.Name, pcm.Length, 1, bytes.GetSubArray(0, 4).Reinterpret<int>(1)[0], false);
            using (var samples = new Unity.Collections.NativeArray<float>(pcm.Length, Unity.Collections.Allocator.Temp,
                       Unity.Collections.NativeArrayOptions.UninitializedMemory))
            {
                var write = samples;
                for (int i = 0; i < pcm.Length; i++) write[i] = pcm[i] / 32768f;
                clip.SetData(samples.AsReadOnlySpan(), 0);
            }
            Resources.UnloadAsset(data);
            var holder = new GameObject(clip.name);
            holder.transform.SetParent(transform, false);
            bed.Source = holder.AddComponent<AudioSource>();
            bed.Source.playOnAwake = false;
            bed.Source.loop = true;
            bed.Source.clip = clip;
            return true;
        }

        /// <summary>Tab hidden, game disabled: silent at once. The next update brings it back softly.</summary>
        private void StopAmbientSound()
        {
            if (_ambientBeds == null) return;
            foreach (var bed in _ambientBeds)
            {
                bed.Level = bed.Target = 0f;
                if (bed.Source) bed.Source.Stop();
            }
        }

        private void ReleaseAmbientSound()
        {
            ReleaseBed(_fireBed);
            ReleaseBed(_towerWindBed);
            ReleaseBed(_lavaBed);
            ReleaseBed(_crystalBed);
            ReleaseBed(_forestBed);
            ReleaseBed(_riverBed);
            ReleaseBed(_fountainBed);
            ReleaseBed(_breezeBed);
            ReleaseBed(_barBed);
            ReleaseBed(_smithyBed);
            ReleaseBed(_restaurantBed);
            ReleaseRoomEchoes();
            ReleaseFootstepClips();
            _critterClips.Clear();
            for (int i = 0; i < _birdClips.Length; i++) _birdClips[i] = null;
            _cachedWaterCx = _cachedWaterCz = int.MinValue;
            _cachedWaterScanCount = -1;
        }

        private bool NearestBrazier(out Vector3 nearest)
        {
            nearest = default;
            float best = float.MaxValue;
            var koh = _player.transform.position;
            foreach (var fire in TowerBrazierFire.Lit)
            {
                if (!fire) continue;
                var pos = fire.transform.position;
                float distance = (pos - koh).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                nearest = pos;
            }
            return best < float.MaxValue;
        }

        // Preserve the z/x tie-break of the original square scan, stopping at the first hit.
        private static readonly Vector2Int[] WaterOffsets = BuildWaterOffsets();

        private static Vector2Int[] BuildWaterOffsets()
        {
            const int radius = 8, side = 2 * radius + 1;
            var offsets = new Vector2Int[side * side];
            int i = 0;
            for (int z = -radius; z <= radius; z++)
            for (int x = -radius; x <= radius; x++)
                offsets[i++] = new Vector2Int(x, z);
            System.Array.Sort(offsets, static (a, b) =>
            {
                int d = a.sqrMagnitude.CompareTo(b.sqrMagnitude);
                if (d != 0) return d;
                return a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x);
            });
            return offsets;
        }

        private bool NearestTownWater(out Vector3 nearest)
        {
            var koh = _player.transform.position;
            int cx = Mathf.RoundToInt(koh.x), cz = Mathf.RoundToInt(koh.z);
            if (cx == _cachedWaterCx && cz == _cachedWaterCz && _cachedWaterScanCount == _townWaterScanCount)
            {
                nearest = _cachedWaterPos;
                return _cachedWaterFound;
            }
            nearest = default;
            _cachedWaterFound = false;
            foreach (var offset in WaterOffsets)
            {
                int x = cx + offset.x, z = cz + offset.y;
                if (x < 0 || x >= RetailTownSize) continue;
                if (!_townWaterSurface.TryGetValue(z * RetailTownSize + x, out float surface)) continue;
                nearest = new Vector3(x, surface, z);
                _cachedWaterFound = true;
                break;
            }
            _cachedWaterCx = cx;
            _cachedWaterCz = cz;
            _cachedWaterScanCount = _townWaterScanCount;
            _cachedWaterPos = nearest;
            return _cachedWaterFound;
        }

        // From a bird that is really perched nearby; fewer in the late afternoon.
        private void TickBirdCalls()
        {
            if (Time.unscaledTime < _nextBirdCall) return;
            bool first = _nextBirdCall == 0f;
            _nextBirdCall = Time.unscaledTime + (2.5f + 6f * (float)_soundRandom.NextDouble()) * (_timeOfDaySeconds > 840f ? 2f : 1f);
            if (first || !_treeBirds || !_treeBirds.TryPerched(_player.transform.position, 15f, _soundRandom.Next(1000), out var at)) return;
            int index = _soundRandom.Next(BirdCalls);
            var clip = _birdClips[index] ? _birdClips[index] : (_birdClips[index] = AssetMode.Load<AudioClip>(AmbienceFolder + "Bird" + (1 + index)));
            float near = Mathf.Clamp01(1f - Vector3.Distance(at, _player.transform.position) / 20f);
            PlayPlacedClip(clip, 0.12f + 0.2f * near, at, 0.94f + 0.12f * (float)_soundRandom.NextDouble());
        }
    }
}
