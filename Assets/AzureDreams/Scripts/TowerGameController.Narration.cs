using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace AzureDreamsReimagined
{
    // Narration (owner, 2026-12-29): the voices of the Japanese version, in every language of the game for now.
    // Every dialogue window draws its text through DrawDialogueText, which tells which line is on screen.
    // A recording starts with its line, goes on while the lines it covers are shown and ends with the window.
    public sealed partial class TowerGameController
    {
        private const string NarrationPref = "ad_settings_narration";
        private bool _narrationEnabled = true;
        private string _narrationText, _narrationSpeaker, _narrationNextSpeaker;
        private int _narrationSeen = -10;
        private Narration.Line _narrationLine;
        private Narration.Take _narrationTake;
        private int _narrationPart;
        private float _narrationHeroCheck;
        private string _narrationClipName;
        private AudioSource _narrationSource;
        private Coroutine _narrationLoad;

        private void SetNarration(bool value)
        {
            if (value == _narrationEnabled) return;
            _narrationEnabled = value;
            PlayerPrefs.SetInt(NarrationPref, value ? 1 : 0);
            PlayerPrefs.Save();
            ApplyNarrationSetting();
            PlayRetailSound(RetailSfx.Confirm);
        }

        private void ApplyNarrationSetting()
        {
            Narration.Listening = _narrationEnabled;
            if (!_narrationEnabled) StopNarration();
        }

        /// <summary>The window with the speaker's name is drawn just before the text.</summary>
        private void NoteNarrationSpeaker(string speaker)
        {
            if (_narrationEnabled) _narrationNextSpeaker = speaker;
        }

        private void NoteNarration(string text)
        {
            if (!_narrationEnabled || Event.current.type != EventType.Repaint) return;
            ShowNarrationText(text, Time.frameCount);
        }

        private void ShowNarrationText(string text, int frame)
        {
            if (string.IsNullOrEmpty(text)) return;
            string speaker = _narrationNextSpeaker;
            _narrationNextSpeaker = null;
            bool reopened = frame - _narrationSeen > 2;
            _narrationSeen = frame;
            if (!reopened && text == _narrationText && speaker == _narrationSpeaker) return;
            _narrationText = text;
            _narrationSpeaker = speaker;
            BeginNarrationLine(Narration.OnScreen(text, out bool later), later, reopened);
        }

        private void BeginNarrationLine(Narration.Line line, bool later, bool reopened)
        {
            // A further page of the line already being spoken.
            if (line != null && line == _narrationLine && !reopened) return;
            _narrationLine = line;
            _narrationTake = Narration.Choose(line, _narrationSpeaker);
            if (_narrationTake != null && _narrationClipName != null && _narrationTake.k == _narrationClipName)
            {
                _narrationPart = -1; // the same recording goes on over this line
                return;
            }
            StopNarrationSound();
            _narrationPart = 0;
            if (_narrationTake?.c is not { Length: > 0 } || later) { _narrationTake = null; return; }
            PlayNarrationPart();
        }

        private void PlayNarrationPart()
        {
            StopNarrationSound();
            _narrationClipName = _narrationTake.c[_narrationPart];
            if (isActiveAndEnabled) _narrationLoad = StartCoroutine(LoadNarration(_narrationClipName));
        }

        private IEnumerator LoadNarration(string clipName)
        {
            using var request = UnityWebRequestMultimedia.GetAudioClip(StreamedMediaUrl("Voice/" + clipName + ".mp3"), AudioType.MPEG);
            yield return request.SendWebRequest();
            _narrationLoad = null;
            // Without the recording (no network) the text simply stays silent.
            if (request.result != UnityWebRequest.Result.Success) { _narrationClipName = null; yield break; }
            var clip = DownloadHandlerAudioClip.GetContent(request);
            if (!clip) { _narrationClipName = null; yield break; }
            clip.name = clipName;
            if (!_narrationSource)
            {
                _narrationSource = gameObject.AddComponent<AudioSource>();
                _narrationSource.playOnAwake = false;
                _narrationSource.spatialBlend = 0f;
            }
            _narrationSource.clip = clip;
            _narrationSource.volume = _sfxVolume;
            _narrationSource.Play();
        }

        private void StopNarrationSound()
        {
            if (_narrationLoad != null) StopCoroutine(_narrationLoad);
            _narrationLoad = null;
            _narrationClipName = null;
            if (!_narrationSource || !_narrationSource.clip) return;
            var clip = _narrationSource.clip;
            _narrationSource.Stop();
            _narrationSource.clip = null;
            Destroy(clip); // downloaded: nobody else holds it
        }

        private void StopNarration()
        {
            StopNarrationSound();
            _narrationLine = null;
            _narrationTake = null;
            _narrationText = null;
            _narrationNextSpeaker = null;
        }

        private void TickNarration()
        {
            if (!_narrationEnabled) return;
            if (Time.unscaledTime >= _narrationHeroCheck) // the name only changes in the prologue or with a save
            {
                _narrationHeroCheck = Time.unscaledTime + .5f;
                Narration.Hero = HeroName ?? string.Empty;
            }
            if (_narrationText == null) return;
            if (Time.frameCount - _narrationSeen > 2) { StopNarration(); return; }
            if (_narrationTake == null || _narrationLoad != null || AudioListener.pause || !Application.isFocused) return;
            if (!_narrationSource || !_narrationSource.clip || _narrationSource.isPlaying) return;
            // The line may have been several pages, each with its own recording: speak them one after the other.
            StopNarrationSound();
            if (_narrationPart + 1 >= (_narrationTake.c?.Length ?? 0)) { _narrationTake = null; return; }
            _narrationPart++;
            PlayNarrationPart();
        }
    }
}
