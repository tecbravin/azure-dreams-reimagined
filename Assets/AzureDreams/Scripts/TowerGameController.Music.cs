using UnityEngine;
using System.Collections.Generic;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#else
using System.Collections;
using UnityEngine.Networking;
#endif

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const string SelfiMusicCue = "SelfiTheme.mp3";
        private const string FortuneTellerMusicCue = "FortuneTeller";
        // Classic plays Media/Music/<cue>.ogg, rendered from the disc's own KDT sequences and VAB
        // instruments (Tools/adsnd).  Reimagined prefers Media/Reimagined/Music/<cue>.ogg|.mp3 (see
        // AssetMode).  Location and event rules keep using their original cue names; a ".mp3" suffix on
        // a cue is historical and only selects the file stem.
        // Redesigned tracks are shipped as Vorbis/MP3: FMOD cannot decode the Opus-in-MP4 sources.
        private static readonly string[] MusicExtensions = { ".ogg", ".mp3" };
        private AudioSource _backgroundMusic;
        private AudioSource _levelUpMusic;
        private bool _levelUpMusicActive;
        private string _playingMusicCue;
        private bool _playingMusicLoop = true;
        private float _musicDuck = 1f;
        private float _musicDuckUntil;
        private bool _musicFadingOut;

        private void TriggerMusicDuck(float seconds = 1.25f) =>
            _musicDuckUntil = Mathf.Max(_musicDuckUntil, Time.unscaledTime + seconds);

        private bool ShouldDuckAreaMusic =>
            Time.unscaledTime < _musicDuckUntil || IsDialogueWindowActive || _beldoAwaiting || _tutorialDialogue > 0;

        private void UpdateMusicDucking()
        {
            if (_musicFadingOut || _playingMusicCue == null) return;
            float target = ShouldDuckAreaMusic ? 0.70f : 1f;
            float speed = target < _musicDuck ? 2.4f : 0.7f;
            float next = Mathf.MoveTowards(_musicDuck, target, Time.unscaledDeltaTime * speed);
            if (Mathf.Approximately(next, _musicDuck)) return;
            _musicDuck = next;
            ApplyAreaMusicVolume(DefaultMusicVolume * _bgmVolume);
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void AzureBgmPlay(string url, float volume, int loop);
        [DllImport("__Internal")] private static extern void AzureBgmSetVolume(float volume);
        [DllImport("__Internal")] private static extern void AzureBgmPause(int pause);
        [DllImport("__Internal")] private static extern void AzureBgmStop();
#else
        private Coroutine _musicLoad;
        private UnityWebRequest _musicRequest;
#endif

        private string TowerMusicCue(int floor)
        {
            // Second tower: setup_dungeon_floor_encounters picks the music group with rng & 7 on every floor.
            if (floor >= SecondTowerFirstFloor) return SecondTowerMusicCue;
            if (floor >= TowerFloorRules.BeldoFloor) return "VeiledGenuine.mp3";
            // Retail selects the normal music bank using integer division by five.
            return $"Tower{Mathf.Clamp(floor / 5, 0, 7) + 1}";
        }

        /// <summary>Music file, relative to StreamingAssets/Media, for the current asset mode.</summary>
        internal static string MusicFileName(string cue)
        {
            bool mp3 = cue.EndsWith(".mp3", System.StringComparison.Ordinal);
            string baseCue = mp3 ? cue[..^4] : cue;
            // Owner-supplied Redesigned-only track; the original room retains the town theme.
            if (baseCue == FortuneTellerMusicCue && !AssetMode.IsReimagined) return "Music/Town.ogg";
            if (AssetMode.IsReimagined)
                foreach (string extension in MusicExtensions)
                {
                    string redesigned = "Music/" + baseCue + extension;
                    if (AssetMode.HasMediaOverlay(redesigned)) return AssetMode.OverlayFolder + "/" + redesigned;
                }
            return "Music/" + baseCue + ".ogg";
        }

        private static AudioType MusicAudioType(string file) =>
            file.EndsWith(".mp3", System.StringComparison.OrdinalIgnoreCase) ? AudioType.MPEG :
            AudioType.OGGVORBIS;

        private void PlayAreaMusic(string cue, bool loop = true)
        {
            // The victory rain scene owns audio until the reunion/credits finish.
            if (cue == "Town" && (HomecomingPlaying || (_area == Area.Town && BeldoHomecomingPending))) return;
            if (_playingMusicCue == cue) return;
            StopLevelUpMusic(resumeBackground: false);
            _playingMusicCue = cue;
            _playingMusicLoop = loop;
            _musicFadingOut = false;
            string file = MusicFileName(cue);
            string url = StreamedMediaUrl(file);
#if UNITY_WEBGL && !UNITY_EDITOR
            AzureBgmPlay(url, DefaultMusicVolume * _bgmVolume * _musicDuck, loop ? 1 : 0);
#else
            CancelMusicLoad();
            FadeOutOldMusic();
            _musicLoad = StartCoroutine(LoadAreaMusic(url, cue, MusicAudioType(file), loop));
#endif
        }

#if !UNITY_WEBGL || UNITY_EDITOR
        private IEnumerator LoadAreaMusic(string url, string cue, AudioType audioType, bool loop)
        {
            var request = UnityWebRequestMultimedia.GetAudioClip(url, audioType);
            _musicRequest = request;
            request.timeout = 20;
            ((DownloadHandlerAudioClip)request.downloadHandler).streamAudio = true;
            yield return request.SendWebRequest();
            if (request.result == UnityWebRequest.Result.Success)
            {
                if (!_backgroundMusic)
                {
                    _backgroundMusic = gameObject.AddComponent<AudioSource>();
                    _backgroundMusic.playOnAwake = false;
                    _backgroundMusic.loop = loop;
                    _backgroundMusic.spatialBlend = 0f;
                }
                _areaMusicVolume = DefaultMusicVolume * _bgmVolume;
                _areaMusicGain = 0f;
                _backgroundMusic.volume = 0f;
                _backgroundMusic.loop = loop;
                _backgroundMusic.clip = DownloadHandlerAudioClip.GetContent(request);
                _backgroundMusic.Play();
                StartCoroutine(FadeInMusic(_backgroundMusic));
                if (_levelUpMusicActive || _fusionPlaying) _backgroundMusic.Pause();
            }
            else
            {
                Debug.LogWarning($"Background music '{cue}' could not load: {request.error}", this);
                _playingMusicCue = null;
            }
            request.Dispose();
            _musicRequest = null;
            _musicLoad = null;
        }

        private void CancelMusicLoad()
        {
            if (_musicLoad != null) StopCoroutine(_musicLoad);
            _musicLoad = null;
            if (_musicRequest == null) return;
            _musicRequest.Abort();
            _musicRequest.Dispose();
            _musicRequest = null;
        }

        // A track change: the old one fades while the new one loads and comes in softly.
        private const float MusicFadeOut = 0.6f, MusicFadeIn = 0.5f;
        private float _areaMusicVolume, _areaMusicGain = 1f;
        private AudioSource _oldMusic;

        private void FadeOutOldMusic()
        {
            ReleaseOldMusic();
            if (!_backgroundMusic) return;
            if (!isActiveAndEnabled || !_backgroundMusic.isPlaying || _backgroundMusic.volume <= 0.001f)
            {
                ReleaseMusicClip();
                return;
            }
            _oldMusic = _backgroundMusic;
            _backgroundMusic = null;
            StartCoroutine(FadeOldMusic(_oldMusic));
        }

        private IEnumerator FadeOldMusic(AudioSource source)
        {
            float from = source.volume;
            for (float elapsed = 0f; source && source == _oldMusic && elapsed < MusicFadeOut; elapsed += Time.unscaledDeltaTime)
            {
                source.volume = from * (1f - elapsed / MusicFadeOut);
                yield return null;
            }
            if (source && source == _oldMusic) ReleaseOldMusic();
        }

        private void ReleaseOldMusic()
        {
            if (!_oldMusic) return;
            var clip = _oldMusic.clip;
            _oldMusic.Stop();
            Destroy(_oldMusic);
            _oldMusic = null;
            if (clip) Destroy(clip);
        }

        private IEnumerator FadeInMusic(AudioSource source)
        {
            for (float elapsed = 0f; source && source == _backgroundMusic && elapsed < MusicFadeIn; elapsed += Time.unscaledDeltaTime)
            {
                _areaMusicGain = elapsed / MusicFadeIn;
                source.volume = _areaMusicVolume * _areaMusicGain;
                yield return null;
            }
            if (!source || source != _backgroundMusic) yield break;
            _areaMusicGain = 1f;
            source.volume = _areaMusicVolume;
        }

        private void ReleaseMusicClip()
        {
            ReleaseOldMusic();
            if (!_backgroundMusic) return;
            var clip = _backgroundMusic.clip;
            _backgroundMusic.Stop();
            _backgroundMusic.clip = null;
            if (clip) Destroy(clip);
        }
#endif

        private void SetAreaMusicPaused(bool paused)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            AzureBgmPause(paused ? 1 : 0);
#else
            if (paused) ReleaseOldMusic(); // a scene or fanfare takes over at once
            if (!_backgroundMusic) return;
            if (paused) _backgroundMusic.Pause();
            else _backgroundMusic.UnPause();
#endif
        }

        private void SetAreaMusicVolume() => ApplyAreaMusicVolume(DefaultMusicVolume * _bgmVolume);

        private void ApplyAreaMusicVolume(float volume)
        {
            float effective = volume * _musicDuck;
#if UNITY_WEBGL && !UNITY_EDITOR
            AzureBgmSetVolume(effective);
#else
            _areaMusicVolume = effective;
            if (_backgroundMusic) _backgroundMusic.volume = effective * _areaMusicGain;
#endif
        }

        /// <summary>Scripted fade before a cue change. The next PlayAreaMusic restores the volume.</summary>
        private System.Collections.IEnumerator FadeOutAreaMusic(float seconds)
        {
            _musicFadingOut = true;
            float volume = DefaultMusicVolume * _bgmVolume;
            for (float elapsed = 0f; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
            {
                ApplyAreaMusicVolume(volume * (1f - elapsed / seconds));
                yield return null;
            }
            ApplyAreaMusicVolume(0f);
            _musicFadingOut = false;
        }

        private void ReleaseAreaMusic()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (_playingMusicCue != null) AzureBgmStop();
#else
            CancelMusicLoad();
            ReleaseMusicClip();
#endif
            _playingMusicCue = null;
        }

        private void PrepareLevelUpMusic()
        {
            if (_levelUpMusic) return;
            var clip = AssetMode.Load<AudioClip>("Music/LevelUp");
            if (!clip) return;
            _levelUpMusic = gameObject.AddComponent<AudioSource>();
            _levelUpMusic.playOnAwake = false;
            _levelUpMusic.spatialBlend = 0f;
            _levelUpMusic.clip = clip;
            if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
        }

        private void PlayLevelUpMusic()
        {
            if (_area != Area.Tower || _levelUpMusicActive) return;
            if (!_levelUpMusic) PrepareLevelUpMusic();
            if (!_levelUpMusic || _levelUpMusic.clip.loadState != AudioDataLoadState.Loaded) return;
            _levelUpMusic.volume = DefaultMusicVolume * _bgmVolume;
            SetAreaMusicPaused(true);
            _levelUpMusicActive = true;
            _levelUpMusic.Play();
        }

        private void TickLevelUpMusic()
        {
            if (_levelUpMusicActive && !AudioListener.pause && !_fusionPlaying &&
                (!_levelUpMusic || !_levelUpMusic.isPlaying))
                StopLevelUpMusic(resumeBackground: true);
        }

        private void StopLevelUpMusic(bool resumeBackground)
        {
            if (!_levelUpMusicActive) return;
            _levelUpMusicActive = false;
            if (_levelUpMusic) _levelUpMusic.Stop();
            if (resumeBackground && !_fusionPlaying) SetAreaMusicPaused(false);
        }
    }
}

