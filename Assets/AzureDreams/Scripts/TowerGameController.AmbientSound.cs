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

        private sealed class AmbientBed
        {
            public string Name;
            public AudioSource Source;
            public float Level, Target, Pan, PanTarget;
            public bool Missing;
        }

        private readonly AmbientBed _fireBed = new() { Name = "Fire" }, _towerWindBed = new() { Name = "TowerWind" },
            _riverBed = new() { Name = "River" }, _fountainBed = new() { Name = "Fountain" }, _breezeBed = new() { Name = "Breeze" };
        private AmbientBed[] _ambientBeds;
        private float _nextAmbientScan, _nextBirdCall;
        private TownTreeBirds _treeBirds;

        private bool AmbientSoundWanted => AssetMode.IsReimagined && Application.isPlaying && _sfxVolume > 0f && _player &&
            _titlePage == TitlePage.Closed && _prologue == Prologue.Off && !HomecomingPlaying && !_towerMoviePlaying && !_applicationUnfocused;

        private void UpdateAmbientSound()
        {
            bool wanted = AmbientSoundWanted;
            if (!wanted && _ambientBeds == null) return;
            _ambientBeds ??= new[] { _fireBed, _towerWindBed, _riverBed, _fountainBed, _breezeBed };
            bool town = wanted && _area == Area.Town && !_interior;
            if (Time.unscaledTime >= _nextAmbientScan)
            {
                _nextAmbientScan = Time.unscaledTime + 0.2f;
                foreach (var bed in _ambientBeds) bed.Target = 0f;
                if (wanted && _area == Area.Tower)
                {
                    if (NearestBrazier(out var fire)) AimBed(_fireBed, fire, 9f, 0.75f);
                }
                else if (town)
                {
                    if (NearestTownWater(8, out var water)) AimBed(_riverBed, water, 8.5f, 0.6f);
                    if (_fountainCollisionRoot) AimBed(_fountainBed, new Vector3(64f, 1.5f, 72f), 13f, 0.7f);
                }
            }
            if (town) _breezeBed.Target = 0.65f * WindSoundLevel(_player.transform.position);
            else if (wanted && _area == Area.Tower) _towerWindBed.Target = 0.5f * WindSoundLevel(_player.transform.position);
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
            bed.Level = Mathf.MoveTowards(bed.Level, bed.Target, step * 0.7f);
            bed.Pan = Mathf.MoveTowards(bed.Pan, bed.PanTarget, step * 1.5f);
            if (bed.Level <= 0.001f)
            {
                if (bed.Source && bed.Source.isPlaying) bed.Source.Stop();
                return;
            }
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
            if (!Application.isPlaying || !AssetMode.IsReimagined || _sfxVolume <= 0f) return;
            PrepareBed(_fireBed, area == Area.Tower);
            PrepareBed(_towerWindBed, area == Area.Tower);
            PrepareBed(_riverBed, area == Area.Town);
            PrepareBed(_fountainBed, area == Area.Town);
            PrepareBed(_breezeBed, area == Area.Town);
        }

        private void PrepareBed(AmbientBed bed, bool needed)
        {
            if (!needed) ReleaseBed(bed);
            else if (!bed.Source) CreateBed(bed);
        }

        private static void ReleaseBed(AmbientBed bed)
        {
            bed.Level = bed.Target = 0f;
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
            ReleaseBed(_riverBed);
            ReleaseBed(_fountainBed);
            ReleaseBed(_breezeBed);
        }

        private bool NearestBrazier(out Vector3 nearest)
        {
            nearest = default;
            float best = float.MaxValue;
            var koh = _player.transform.position;
            foreach (var fire in TowerBrazierFire.Lit)
            {
                if (!fire) continue;
                float distance = (fire.transform.position - koh).sqrMagnitude;
                if (distance >= best) continue;
                best = distance;
                nearest = fire.transform.position;
            }
            return best < float.MaxValue;
        }

        private bool NearestTownWater(int radius, out Vector3 nearest)
        {
            nearest = default;
            var koh = _player.transform.position;
            int cx = Mathf.RoundToInt(koh.x), cz = Mathf.RoundToInt(koh.z), best = int.MaxValue;
            for (int z = -radius; z <= radius; z++)
            for (int x = -radius; x <= radius; x++)
            {
                int distance = x * x + z * z;
                if (distance >= best || cx + x < 0 || cx + x >= RetailTownSize) continue;
                if (!_townWaterSurface.TryGetValue((cz + z) * RetailTownSize + cx + x, out float surface)) continue;
                best = distance;
                nearest = new Vector3(cx + x, surface, cz + z);
            }
            return best < int.MaxValue;
        }

        // From a bird that is really perched nearby; fewer in the late afternoon.
        private void TickBirdCalls()
        {
            if (Time.unscaledTime < _nextBirdCall) return;
            bool first = _nextBirdCall == 0f;
            _nextBirdCall = Time.unscaledTime + (2.5f + 6f * (float)_soundRandom.NextDouble()) * (_timeOfDaySeconds > 840f ? 2f : 1f);
            if (first || !_treeBirds || !_treeBirds.TryPerched(_player.transform.position, 15f, _soundRandom.Next(1000), out var at)) return;
            var clip = AssetMode.Load<AudioClip>(AmbienceFolder + "Bird" + (1 + _soundRandom.Next(BirdCalls)));
            float near = Mathf.Clamp01(1f - Vector3.Distance(at, _player.transform.position) / 20f);
            PlayPlacedClip(clip, 0.12f + 0.2f * near, at, 0.94f + 0.12f * (float)_soundRandom.NextDouble());
        }
    }
}
