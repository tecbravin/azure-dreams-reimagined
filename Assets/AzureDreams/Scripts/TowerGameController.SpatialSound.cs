using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Stereo for the retail effects, which are mono and used to play in the centre: an effect that happens somewhere
    /// comes from that side of the screen. In the tower the Redesigned style adds a short stone echo, a separate baked
    /// file played with the untouched original (Tools/build_tower_room_tails.py). Menu sounds stay centred and dry.
    /// The web player has no pan, mixer effects or reverb, only basic 3D: there the voice is placed around the listener.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const string SpatialSoundPref = "ad_settings_spatial_sound";
        private const int SpatialVoices = 12;
        internal const float SpatialWidth = .65f; // never a sound in one ear only

        private bool _spatialSound = true;
        private AudioListener _soundListener;
        private readonly List<AudioSource> _spatialVoices = new();
        private int _nextSpatialVoice;
        private readonly Dictionary<string, AudioClip> _roomEchoes = new();
        private ArtStyle _roomEchoStyle;

        private void SetSpatialSound(bool value)
        {
            if (value == _spatialSound) return;
            _spatialSound = value;
            PlayerPrefs.SetInt(SpatialSoundPref, value ? 1 : 0);
            PlayerPrefs.Save();
            PlayRetailSound(RetailSfx.Confirm);
        }

        /// <summary>-1 left edge of the screen, 0 centre, 1 right edge. The camera already includes the town's mirrored view.</summary>
        private float ScreenPan(Vector3 at)
        {
            if (!_gameCamera) return 0f;
            var point = _gameCamera.WorldToViewportPoint(at);
            return point.z <= 0f ? 0f : Mathf.Clamp(point.x * 2f - 1f, -1f, 1f);
        }

        /// <summary>Sets the voice's side and volume. Without a position it is the plain centred sound.</summary>
        private void PlaceVoice(AudioSource voice, Vector3? at, float volume) =>
            SetVoice(voice, at.HasValue && _spatialSound ? ScreenPan(at.Value) : 0f, volume);

        private void SetVoice(AudioSource voice, float pan, float volume)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (!_soundListener) _soundListener = FindAnyObjectByType<AudioListener>();
            if (pan == 0f || !_soundListener)
            {
                if (voice.spatialBlend != 0f) voice.spatialBlend = 0f;
                voice.volume = volume;
                return;
            }
            if (voice.transform.parent != _soundListener.transform) voice.transform.SetParent(_soundListener.transform, false);
            float angle = pan * Mathf.PI * .5f;
            voice.transform.localPosition = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            voice.dopplerLevel = 0f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            voice.minDistance = 10f; // always at full level: only the side matters
            voice.maxDistance = 1000f;
            voice.spatialBlend = SpatialWidth;
            voice.volume = Mathf.Min(1f, volume * SpatialMakeup(pan));
#else
            if (voice.spatialBlend != 0f) voice.spatialBlend = 0f;
            float targetPan = pan * SpatialWidth;
            if (voice.panStereo != targetPan) voice.panStereo = targetPan;
            voice.volume = volume;
#endif
        }

        /// <summary>The browser's equal-power panner lowers the summed level of a blended voice; this keeps it even across the screen.</summary>
        internal static float SpatialMakeup(float pan)
        {
            float x = (pan + 1f) * Mathf.PI * .25f;
            float left = 1f - SpatialWidth + SpatialWidth * Mathf.Cos(x), right = 1f - SpatialWidth + SpatialWidth * Mathf.Sin(x);
            return Mathf.Sqrt(2f / (left * left + right * right));
        }

        private void PlayPlacedClip(AudioClip clip, float gain, Vector3? at, float pitch = 1f)
        {
            if (!Application.isPlaying || _sfxVolume <= 0f || !clip) return;
            PlaceVoice(FreeSpatialVoice(), at, gain * _sfxVolume);
            var voice = _spatialVoices[_nextSpatialVoice];
            voice.clip = clip;
            voice.pitch = pitch;
            voice.Play();
        }

        private AudioSource FreeSpatialVoice()
        {
            for (int i = 0; i < SpatialVoices; i++)
            {
                int index = (_nextSpatialVoice + 1 + i) % SpatialVoices;
                while (_spatialVoices.Count <= index) _spatialVoices.Add(null);
                if (_spatialVoices[index] && _spatialVoices[index].isPlaying) continue;
                return SpatialVoice(index);
            }
            return SpatialVoice((_nextSpatialVoice + 1) % SpatialVoices); // all busy: the oldest one gives way
        }

        private AudioSource SpatialVoice(int index)
        {
            _nextSpatialVoice = index;
            if (_spatialVoices[index]) return _spatialVoices[index];
            var holder = new GameObject("Placed sound " + index);
            holder.transform.SetParent(transform, false);
            var voice = holder.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            return _spatialVoices[index] = voice;
        }

        private AudioClip RoomEcho(string clipName)
        {
            if (_roomEchoStyle != AssetMode.Current)
            {
                _roomEchoStyle = AssetMode.Current;
                _roomEchoes.Clear();
            }
            if (!_roomEchoes.TryGetValue(clipName, out var echo))
                _roomEchoes[clipName] = echo = AssetMode.IsReimagined ? AssetMode.Load<AudioClip>("Sfx/TowerRoom/" + clipName) : null;
            return echo;
        }

        private void PlayRoomEcho(AudioClip dry, float gain)
        {
            if (!_spatialSound || _area != Area.Tower || !dry) return;
            // Open forest floors absorb stone reverb; crystal caverns ring a bit brighter.
            float biomeScale = InDeepForestFloor ? 0.25f : InCrystalFloor ? 1.15f : 1f;
            var echo = RoomEcho(dry.name);
            if (echo) PlayRetailClip(echo, gain * biomeScale);
        }

        /// <summary>With the other tower preparations, so that the first blow of a run already has its echo.</summary>
        private void PreloadRoomEchoes()
        {
            if (!_spatialSound || !AssetMode.IsReimagined) return;
            foreach (string name in new[] { "601", "700", "804", "805", "816", "80E" })
            {
                var echo = RoomEcho(name);
                if (echo && echo.loadState == AudioDataLoadState.Unloaded) echo.LoadAudioData();
            }
        }

        private void ReleaseRoomEchoes()
        {
            if (_roomEchoes.Count == 0) return;
            foreach (var echo in _roomEchoes.Values)
                if (echo) Resources.UnloadAsset(echo);
            _roomEchoes.Clear();
        }
    }
}
