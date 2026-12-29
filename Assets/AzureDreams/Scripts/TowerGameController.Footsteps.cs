using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Subtle procedural footsteps by surface (stone, wood, grass) in the Redesigned style,
    /// with gentle pitch variation and an option to disable in Settings.
    /// Water footsteps continue to be handled by StreamWading.cs.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private enum FootstepSurface { Stone, Wood, Grass }

        private const float FootstepStride = 0.72f;
        private const float SwimStrokeStride = 0.85f;
        private AudioClip _stoneStepClip, _woodStepClip, _grassStepClip, _iceSlideClip, _lavaSizzleClip, _plantCutClip, _doorClip, _mapPaperClip, _lowHealthPulseClip, _trapRearmClip, _eggWarmClip, _potBreakClip, _eggHatchClip;
        private float _lastFootstepWalkCycle, _footstepDistance, _swimStrokeDistance, _lastBowlingPinSoundAt;
        private bool _wasKohLowOnHealth;
        private Vector2Int _lastFootstepTowerCell;
        private Area _lastFootstepArea = (Area)(-1);
        private int _lastFootstepFloor = int.MinValue;

        private void UpdateFootsteps()
        {
            UpdateLowHealthAudioAlert();
            if (!_footstepsEnabled || !AssetMode.IsReimagined || !Application.isPlaying || _sfxVolume <= 0f || !_player ||
                _titlePage != TitlePage.Closed || _prologue != Prologue.Off || HomecomingPlaying || _towerMoviePlaying ||
                _applicationUnfocused || _ridingAuraBike)
            {
                _lastFootstepWalkCycle = _townWalkCycle;
                _footstepDistance = _swimStrokeDistance = 0f;
                return;
            }

            if (_area != _lastFootstepArea || _floor != _lastFootstepFloor)
            {
                _lastFootstepArea = _area;
                _lastFootstepFloor = _floor;
                _lastFootstepTowerCell = _playerCell;
                _lastFootstepWalkCycle = _townWalkCycle;
                _footstepDistance = _swimStrokeDistance = 0f;
                return;
            }

            if (_area == Area.Town)
            {
                float walked = Mathf.Max(0f, (_townWalkCycle - _lastFootstepWalkCycle) / 0.65f);
                _lastFootstepWalkCycle = _townWalkCycle;
                if (_poolKohSwimming)
                {
                    _footstepDistance = 0f;
                    _swimStrokeDistance += walked;
                    if (_swimStrokeDistance >= SwimStrokeStride)
                    {
                        _swimStrokeDistance %= SwimStrokeStride;
                        if (!_townSplashClip) _townSplashClip = AssetMode.Load<AudioClip>("Sfx/Town/WaterStep");
                        if (_townSplashClip)
                            PlayPlacedClip(_townSplashClip, 0.26f, _player.transform.position,
                                0.78f + 0.10f * (float)_soundRandom.NextDouble());
                    }
                    return;
                }
                _swimStrokeDistance = 0f;
                if (_wasWading || _townJumpHeight > 0.01f)
                {
                    _footstepDistance = 0f;
                    return;
                }
                _footstepDistance += walked;
                if (_footstepDistance < FootstepStride) return;
                _footstepDistance %= FootstepStride;
                var pos = _player.transform.position;
                bool onBridge = !_interior && !float.IsNegativeInfinity(TownBridgeTop(pos));
                PlayFootstep(_interior != null || onBridge ? FootstepSurface.Wood : FootstepSurface.Stone);
            }
            else if (_area == Area.Tower)
            {
                if (_playerCell == _lastFootstepTowerCell) return;
                int dist = Mathf.Abs(_playerCell.x - _lastFootstepTowerCell.x) + Mathf.Abs(_playerCell.y - _lastFootstepTowerCell.y);
                _lastFootstepTowerCell = _playerCell;
                if (dist > 2) return; // teleport / warp
                if (IsDeepForestWaterTile(_playerCell)) return;
                PlayFootstep(InDeepForestFloor ? FootstepSurface.Grass : FootstepSurface.Stone);
            }
        }

        private void PlayFootstep(FootstepSurface surface, float gainScale = 1f, Vector3? at = null)
        {
            var clip = GetFootstepClip(surface);
            if (!clip) return;
            float pitch = (gainScale > 1.1f ? 0.86f : 0.90f) + 0.16f * (float)_soundRandom.NextDouble();
            float gain = (surface == FootstepSurface.Grass ? 0.16f : 0.14f) * gainScale;
            PlayPlacedClip(clip, gain, at ?? (_player ? _player.transform.position : (Vector3?)null), pitch);
        }

        private void PlayTownLandingFootstep(Vector3 position)
        {
            if (!_footstepsEnabled || !AssetMode.IsReimagined || !Application.isPlaying || _sfxVolume <= 0f) return;
            bool onBridge = !_interior && !float.IsNegativeInfinity(TownBridgeTop(position));
            PlayFootstep(_interior != null || onBridge ? FootstepSurface.Wood : FootstepSurface.Stone, 1.45f, position);
        }

        private void PlayIceSlideSound(Vector3 position)
        {
            if (!AssetMode.IsReimagined || !Application.isPlaying || _sfxVolume <= 0f) return;
            if (!_iceSlideClip) _iceSlideClip = BuildIceSlideClip();
            if (_iceSlideClip)
                PlayPlacedClip(_iceSlideClip, 0.24f, position, 0.94f + 0.12f * (float)_soundRandom.NextDouble());
        }

        private void PlayLavaSizzleSound(Vector3 position)
        {
            if (!AssetMode.IsReimagined || !Application.isPlaying || _sfxVolume <= 0f) return;
            if (!_lavaSizzleClip) _lavaSizzleClip = BuildLavaSizzleClip();
            if (_lavaSizzleClip)
                PlayPlacedClip(_lavaSizzleClip, 0.32f, position, 0.92f + 0.16f * (float)_soundRandom.NextDouble());
        }

        private void PlayPlantCutSound(Vector3 position)
        {
            if (!AssetMode.IsReimagined || !Application.isPlaying || _sfxVolume <= 0f) return;
            if (!_plantCutClip) _plantCutClip = BuildPlantCutClip();
            if (_plantCutClip)
                PlayPlacedClip(_plantCutClip, 0.30f, position, 0.92f + 0.16f * (float)_soundRandom.NextDouble());
        }

        private void PlayInteriorDoorSound(bool entering)
        {
            if (!AssetMode.IsReimagined || !Application.isPlaying || _sfxVolume <= 0f) return;
            if (!_doorClip) _doorClip = BuildInteriorDoorClip();
            if (_doorClip)
                PlayPlacedClip(_doorClip, 0.28f, null, entering ? 1.04f : 0.94f);
        }

        private void PlayMapPaperSound(bool opening)
        {
            if (!AssetMode.IsReimagined || !Application.isPlaying || _sfxVolume <= 0f) return;
            if (!_mapPaperClip) _mapPaperClip = BuildMapPaperClip();
            if (_mapPaperClip)
                PlayPlacedClip(_mapPaperClip, 0.22f, null, opening ? 1.06f : 0.90f);
        }

        private void PlayTrapRearmSound(Vector3 position, bool disarm = false)
        {
            if (!Application.isPlaying || _sfxVolume <= 0f) return;
            if (!AssetMode.IsReimagined) { PlayRetailSound(RetailSfx.Confirm, 0.45f, position); return; }
            if (!_trapRearmClip) _trapRearmClip = BuildTrapRearmClip();
            if (_trapRearmClip)
            {
                float pitch = (disarm ? 0.78f : 0.95f) + 0.08f * (float)_soundRandom.NextDouble();
                PlayPlacedClip(_trapRearmClip, 0.30f, position, pitch);
            }
        }

        private void PlayEggWarmSound(int heat)
        {
            if (!AssetMode.IsReimagined || !Application.isPlaying || _sfxVolume <= 0f) return;
            if (!_eggWarmClip) _eggWarmClip = BuildEggWarmClip();
            if (_eggWarmClip)
            {
                float pitch = 0.85f + 0.35f * Mathf.Clamp01(heat / 100f);
                PlayPlacedClip(_eggWarmClip, 0.24f, _player ? _player.transform.position : (Vector3?)null, pitch);
            }
        }

        private void PlayEggHatchSound(Vector3 position)
        {
            if (!Application.isPlaying || _sfxVolume <= 0f) return;
            if (!AssetMode.IsReimagined) { PlayRetailSound(RetailSfx.Summon, 0.55f, position); return; }
            if (!_eggHatchClip) _eggHatchClip = BuildEggHatchClip();
            if (_eggHatchClip) PlayPlacedClip(_eggHatchClip, 0.38f, position, 1f);
            PlayRetailSound(RetailSfx.SandSparkle, 0.38f, position);
        }

        private void PlayBowlingPinClatter(Vector3? position)
        {
            if (!AssetMode.IsReimagined || !Application.isPlaying || _sfxVolume <= 0f) return;
            if (Time.unscaledTime - _lastBowlingPinSoundAt < 0.045f) return;
            _lastBowlingPinSoundAt = Time.unscaledTime;
            var clip = GetFootstepClip(FootstepSurface.Wood);
            if (clip) PlayPlacedClip(clip, 0.34f, position, 1.15f + 0.30f * (float)_soundRandom.NextDouble());
        }

        private void PlayPotBreakSound(Vector3 position)
        {
            if (!AssetMode.IsReimagined || !Application.isPlaying || _sfxVolume <= 0f) return;
            if (!_potBreakClip) _potBreakClip = BuildPotBreakClip();
            if (_potBreakClip)
                PlayPlacedClip(_potBreakClip, 0.36f, position, 0.92f + 0.16f * (float)_soundRandom.NextDouble());
        }

        private void UpdateLowHealthAudioAlert()
        {
            bool low = _area == Area.Tower && _lowHealthBorderEnabled && KohLowOnHealth;
            if (low && !_wasKohLowOnHealth && AssetMode.IsReimagined && Application.isPlaying && _sfxVolume > 0f)
            {
                if (!_lowHealthPulseClip) _lowHealthPulseClip = BuildLowHealthPulseClip();
                if (_lowHealthPulseClip) PlayRetailClip(_lowHealthPulseClip, 0.34f);
            }
            _wasKohLowOnHealth = low;
        }

        private void ReleaseFootstepClips()
        {
            if (_stoneStepClip) { Destroy(_stoneStepClip); _stoneStepClip = null; }
            if (_woodStepClip) { Destroy(_woodStepClip); _woodStepClip = null; }
            if (_grassStepClip) { Destroy(_grassStepClip); _grassStepClip = null; }
            if (_iceSlideClip) { Destroy(_iceSlideClip); _iceSlideClip = null; }
            if (_lavaSizzleClip) { Destroy(_lavaSizzleClip); _lavaSizzleClip = null; }
            for (int i=0; i<_propBreakSounds.Length; i++)
                if (_propBreakSounds[i]) { Destroy(_propBreakSounds[i]); _propBreakSounds[i]=null; }
            if (_plantCutClip) { Destroy(_plantCutClip); _plantCutClip = null; }
            if (_doorClip) { Destroy(_doorClip); _doorClip = null; }
            if (_mapPaperClip) { Destroy(_mapPaperClip); _mapPaperClip = null; }
            if (_lowHealthPulseClip) { Destroy(_lowHealthPulseClip); _lowHealthPulseClip = null; }
            if (_trapRearmClip) { Destroy(_trapRearmClip); _trapRearmClip = null; }
            if (_eggWarmClip) { Destroy(_eggWarmClip); _eggWarmClip = null; }
            if (_potBreakClip) { Destroy(_potBreakClip); _potBreakClip = null; }
            if (_eggHatchClip) { Destroy(_eggHatchClip); _eggHatchClip = null; }
        }

        private static AudioClip BuildEggHatchClip()
        {
            const int rate = 22050;
            int count = (int)(rate * 0.24f);
            var samples = new float[count];
            uint state = 0xE66Au;
            float prev = 0f;
            for (int i = 0; i < count; i++)
            {
                state = state * 1664525u + 1013904223u;
                float white = ((state >> 8) * (1f / 8388608f)) - 1f;
                float hp = white - prev * 0.85f;
                prev = white;
                float t = i / (float)rate;
                // Crisp eggshell crack (two pops) + bright gentle birth chime
                float crack = Mathf.Exp(-t * 55f) + 0.75f * Mathf.Exp(-70f * Mathf.Abs(t - 0.048f));
                float t2 = t - 0.055f;
                float chime = t2 > 0f
                    ? (Mathf.Sin(2f * Mathf.PI * 880f * t2) + 0.5f * Mathf.Sin(2f * Mathf.PI * 1318.5f * t2)) * Mathf.Exp(-t2 * 14f) * 0.35f
                    : 0f;
                samples[i] = Mathf.Clamp(hp * crack * 0.55f + chime, -1f, 1f);
            }
            var clip = AudioClip.Create("Egg Hatch", count, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip BuildPotBreakClip()
        {
            const int rate = 22050;
            int count = (int)(rate * 0.18f);
            var samples = new float[count];
            uint state = 0x907Bu;
            float prev = 0f;
            for (int i = 0; i < count; i++)
            {
                state = state * 1664525u + 1013904223u;
                float white = ((state >> 8) * (1f / 8388608f)) - 1f;
                float hp = white - prev * 0.84f;
                prev = white;
                float t = i / (float)rate;
                // Ceramic shatter: sharp crack + resonant terracotta shards
                float shards = (Mathf.Sin(2f * Mathf.PI * 1420f * t) + 0.55f * Mathf.Sin(2f * Mathf.PI * 2280f * t)
                    + 0.35f * Mathf.Sin(2f * Mathf.PI * 3190f * t)) * Mathf.Exp(-t * 24f) * 0.28f;
                float burst = Mathf.Exp(-t * 36f) + 0.55f * Mathf.Exp(-65f * Mathf.Abs(t - 0.032f))
                    + 0.30f * Mathf.Exp(-55f * Mathf.Abs(t - 0.078f));
                samples[i] = Mathf.Clamp(shards + hp * burst * 0.52f, -1f, 1f);
            }
            var clip = AudioClip.Create("Town Pot Break", count, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip BuildEggWarmClip()
        {
            const int rate = 22050;
            int count = (int)(rate * 0.16f);
            var samples = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                float u = i / (float)count;
                // Gentle rising warm hum
                float f = 260f + 95f * u;
                float tone = Mathf.Sin(2f * Mathf.PI * f * t) + 0.35f * Mathf.Sin(2f * Mathf.PI * f * 1.5f * t);
                float env = Mathf.Sin(u * Mathf.PI) * Mathf.Exp(-u * 1.6f);
                samples[i] = Mathf.Clamp(tone * env * 0.55f, -1f, 1f);
            }
            var clip = AudioClip.Create("Egg Warm", count, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip BuildTrapRearmClip()
        {
            const int rate = 22050;
            int count = (int)(rate * 0.12f);
            var samples = new float[count];
            uint state = 0x7A49u;
            float prev = 0f;
            for (int i = 0; i < count; i++)
            {
                state = state * 1664525u + 1013904223u;
                float white = ((state >> 8) * (1f / 8388608f)) - 1f;
                float hp = white - prev * 0.8f;
                prev = white;
                float t = i / (float)rate;
                // Crisp mechanical latch click + short metallic spring ring
                float click = t < 0.025f ? hp * Mathf.Exp(-t * 140f) * 0.65f : 0f;
                float t2 = t - 0.022f;
                float metal = t2 > 0f
                    ? (Mathf.Sin(2f * Mathf.PI * 1180f * t2) + 0.45f * Mathf.Sin(2f * Mathf.PI * 1890f * t2)) * Mathf.Exp(-t2 * 38f) * 0.42f
                    : 0f;
                samples[i] = Mathf.Clamp(click + metal, -1f, 1f);
            }
            var clip = AudioClip.Create("Trap Rearm", count, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip BuildMapPaperClip()
        {
            const int rate = 22050;
            int count = (int)(rate * 0.11f);
            var samples = new float[count];
            uint state = 0x9A9Eu;
            float prev = 0f, lp = 0f;
            for (int i = 0; i < count; i++)
            {
                state = state * 1664525u + 1013904223u;
                float white = ((state >> 8) * (1f / 8388608f)) - 1f;
                float hp = white - prev * 0.88f;
                prev = white;
                lp += (hp - lp) * 0.42f;
                float u = i / (float)count;
                float env = Mathf.Sin(u * Mathf.PI) * Mathf.Exp(-u * 1.8f);
                samples[i] = Mathf.Clamp(lp * env * 0.75f, -1f, 1f);
            }
            var clip = AudioClip.Create("Map Paper", count, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip BuildLowHealthPulseClip()
        {
            const int rate = 22050;
            int count = (int)(rate * 0.28f);
            var samples = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                // Soft double heartbeat thump (lub-dub)
                float beat1 = t < 0.11f ? Mathf.Sin(2f * Mathf.PI * 68f * t) * Mathf.Exp(-t * 28f) : 0f;
                float t2 = t - 0.13f;
                float beat2 = t2 > 0f ? Mathf.Sin(2f * Mathf.PI * 56f * t2) * Mathf.Exp(-t2 * 24f) * 0.78f : 0f;
                samples[i] = Mathf.Clamp((beat1 + beat2) * 0.85f, -1f, 1f);
            }
            var clip = AudioClip.Create("Low Health Pulse", count, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip BuildLavaSizzleClip()
        {
            const int rate = 22050;
            int count = (int)(rate * 0.24f);
            var samples = new float[count];
            uint state = 0xFA1Au;
            float prev = 0f;
            for (int i = 0; i < count; i++)
            {
                state = state * 1664525u + 1013904223u;
                float white = ((state >> 8) * (1f / 8388608f)) - 1f;
                float u = i / (float)count;
                float t = i / (float)rate;
                float hiss = white - prev * 0.72f;
                prev = white;
                float pop = Mathf.Sin(2f * Mathf.PI * (140f + 90f * u) * t) * Mathf.Exp(-u * 9f) * 0.35f;
                float env = Mathf.Sin(Mathf.Min(1f, u * 10f) * Mathf.PI * 0.5f) * Mathf.Exp(-u * 3.4f);
                samples[i] = Mathf.Clamp((hiss * 0.65f + pop) * env, -1f, 1f);
            }
            var clip = AudioClip.Create("Volcanic Lava Sizzle", count, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip BuildPlantCutClip()
        {
            const int rate = 22050;
            int count = (int)(rate * 0.14f);
            var samples = new float[count];
            uint state = 0x51A5u;
            float prev = 0f, lp = 0f;
            for (int i = 0; i < count; i++)
            {
                state = state * 1664525u + 1013904223u;
                float white = ((state >> 8) * (1f / 8388608f)) - 1f;
                float u = i / (float)count;
                float t = i / (float)rate;
                float hp = white - prev * 0.85f;
                prev = white;
                lp += (hp - lp) * 0.45f;
                float snap = Mathf.Sin(2f * Mathf.PI * (780f - 320f * u) * t) * Mathf.Exp(-u * 14f) * 0.4f;
                float env = Mathf.Sin(Mathf.Min(1f, u * 8f) * Mathf.PI * 0.5f) * Mathf.Exp(-u * 4.2f);
                samples[i] = Mathf.Clamp((lp * 0.8f + snap) * env, -1f, 1f);
            }
            var clip = AudioClip.Create("Plant Cut", count, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip BuildInteriorDoorClip()
        {
            const int rate = 22050;
            int count = (int)(rate * 0.17f);
            var samples = new float[count];
            uint state = 0xD00Au;
            float lp = 0f;
            for (int i = 0; i < count; i++)
            {
                state = state * 1664525u + 1013904223u;
                float white = ((state >> 8) * (1f / 8388608f)) - 1f;
                lp += (white - lp) * 0.18f;
                float u = i / (float)count;
                float t = i / (float)rate;
                // Soft wooden latch click + brief warm creak
                float latch = u < 0.25f ? Mathf.Sin(2f * Mathf.PI * 520f * t) * Mathf.Exp(-u * 28f) * 0.45f : 0f;
                float wood = (Mathf.Sin(2f * Mathf.PI * (165f + 22f * u) * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * 290f * t))
                    * Mathf.Sin(u * Mathf.PI) * Mathf.Exp(-u * 3.5f) * 0.45f;
                samples[i] = Mathf.Clamp(latch + wood + lp * Mathf.Exp(-u * 6f) * 0.25f, -1f, 1f);
            }
            var clip = AudioClip.Create("Interior Door", count, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip BuildIceSlideClip()
        {
            const int rate = 22050;
            int count = (int)(rate * 0.20f);
            var samples = new float[count];
            uint state = 0xC1CEu;
            float prev = 0f, prev2 = 0f;
            for (int i = 0; i < count; i++)
            {
                state = state * 1664525u + 1013904223u;
                float white = ((state >> 8) * (1f / 8388608f)) - 1f;
                float u = i / (float)count;
                float t = i / (float)rate;
                // Band-shaped airy scrape + faint crystalline sheen
                float hp = white - prev * 0.78f;
                prev = white;
                float bp = prev2 + (hp - prev2) * 0.35f;
                prev2 = bp;
                float shimmer = Mathf.Sin(2f * Mathf.PI * (2400f - 500f * u) * t) * 0.08f;
                float env = Mathf.Sin(Mathf.Min(1f, u * 5f) * Mathf.PI * 0.5f) * Mathf.Exp(-u * 2.6f);
                samples[i] = Mathf.Clamp((bp * 0.7f + shimmer) * env, -1f, 1f);
            }
            var clip = AudioClip.Create("Crystal Ice Slide", count, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private AudioClip GetFootstepClip(FootstepSurface surface) => surface switch
        {
            FootstepSurface.Wood => _woodStepClip ? _woodStepClip : (_woodStepClip = BuildFootstepClip(surface)),
            FootstepSurface.Grass => _grassStepClip ? _grassStepClip : (_grassStepClip = BuildFootstepClip(surface)),
            _ => _stoneStepClip ? _stoneStepClip : (_stoneStepClip = BuildFootstepClip(surface))
        };

        private static AudioClip BuildFootstepClip(FootstepSurface surface)
        {
            const int rate = 22050;
            int count = surface == FootstepSurface.Stone ? (int)(rate * 0.048f)
                : surface == FootstepSurface.Wood ? (int)(rate * 0.068f)
                : (int)(rate * 0.080f);
            var samples = new float[count];
            uint state = surface == FootstepSurface.Stone ? 0x5101u : surface == FootstepSurface.Wood ? 0x7702u : 0x9903u;
            float lp = 0f, prev = 0f;
            for (int i = 0; i < count; i++)
            {
                state = state * 1664525u + 1013904223u;
                float white = ((state >> 8) * (1f / 8388608f)) - 1f;
                float t = i / (float)rate;
                float u = i / (float)count;
                float sample;
                if (surface == FootstepSurface.Stone)
                {
                    lp += (white - lp) * 0.28f;
                    float tap = Mathf.Sin(2f * Mathf.PI * 340f * t) * Mathf.Exp(-u * 10f) * 0.35f;
                    sample = (lp * 0.75f + tap) * Mathf.Exp(-u * 7.5f);
                }
                else if (surface == FootstepSurface.Wood)
                {
                    lp += (white - lp) * 0.14f;
                    float body = (Mathf.Sin(2f * Mathf.PI * 195f * t) + 0.45f * Mathf.Sin(2f * Mathf.PI * 335f * t)) * 0.55f;
                    sample = (body + lp * 0.35f) * Mathf.Sin(Mathf.Min(1f, u * 6f) * Mathf.PI * 0.5f) * Mathf.Exp(-u * 6.0f);
                }
                else
                {
                    float hp = white - prev * 0.82f;
                    prev = white;
                    float env = Mathf.Sin(u * Mathf.PI) * Mathf.Exp(-u * 2.4f);
                    sample = hp * env * 0.55f;
                }
                samples[i] = Mathf.Clamp(sample, -1f, 1f);
            }
            var clip = AudioClip.Create("Footstep " + surface, count, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
