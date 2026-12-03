using System.Collections;
using UnityEngine;
using UnityEngine.Video;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const string BeldoCreditsMovie = "Ending/Credits.mp4";
        private VideoPlayer _beldoCreditsPlayer;
        private RenderTexture _beldoCreditsTexture;
        private bool _beldoCreditsFinished, _beldoCreditsSkipNeedsRelease;
        private float _beldoCreditsSkipHold;

        private IEnumerator PlayBeldoCredits()
        {
            ReleaseBeldoCredits();
            ReleaseAreaMusic();
            _homecomingScene = HomecomingScene.Credits;
            _beldoCreditsFinished = false;
            _beldoCreditsSkipNeedsRelease = _cancel?.IsPressed() == true;
            _beldoCreditsPlayer = gameObject.AddComponent<VideoPlayer>();
            _beldoCreditsPlayer.playOnAwake = false;
            _beldoCreditsPlayer.isLooping = false;
            _beldoCreditsPlayer.source = VideoSource.Url;
            _beldoCreditsPlayer.renderMode = VideoRenderMode.APIOnly;
            _beldoCreditsPlayer.url = StreamedMediaUrl(BeldoCreditsMovie);
            ConfigureCinematicAudio(_beldoCreditsPlayer);
            _beldoCreditsPlayer.loopPointReached += OnBeldoCreditsEnded;
            _beldoCreditsPlayer.errorReceived += OnBeldoCreditsError;
            _beldoCreditsPlayer.Prepare();
            float deadline = Time.realtimeSinceStartup + 12f;
            while (!_beldoCreditsFinished && !_beldoCreditsPlayer.isPrepared && Time.realtimeSinceStartup < deadline)
                yield return null;

            if (!_beldoCreditsFinished && _beldoCreditsPlayer.isPrepared)
            {
                _beldoCreditsTexture = new RenderTexture(
                    Mathf.Max(1, (int)_beldoCreditsPlayer.width), Mathf.Max(1, (int)_beldoCreditsPlayer.height),
                    0, RenderTextureFormat.ARGB32)
                {
                    name = "Beldo ending credits",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                _beldoCreditsTexture.Create();
                _beldoCreditsPlayer.renderMode = VideoRenderMode.RenderTexture;
                _beldoCreditsPlayer.targetTexture = _beldoCreditsTexture;
                PlayCinematic(_beldoCreditsPlayer);
                float length = (float)_beldoCreditsPlayer.length;
                deadline = Time.realtimeSinceStartup + (float.IsFinite(length) && length > 0f ? length + 15f : 300f);
                while (!_beldoCreditsFinished && Time.realtimeSinceStartup < deadline) yield return null;
            }
            else if (!_beldoCreditsFinished)
                Debug.LogWarning("Ending credits preparation timed out: " + BeldoCreditsMovie);

            ReleaseBeldoCredits();
            _homecomingScene = HomecomingScene.Closing;
        }

        private void OnBeldoCreditsEnded(VideoPlayer source)
        {
            if (source == _beldoCreditsPlayer) _beldoCreditsFinished = true;
        }

        private void OnBeldoCreditsError(VideoPlayer source, string message)
        {
            if (source != _beldoCreditsPlayer) return;
            Debug.LogWarning("Ending credits could not play: " + message);
            _beldoCreditsFinished = true;
        }

        private void HandleBeldoCreditsSkip()
        {
            bool held = Application.isFocused && _cancel?.IsPressed() == true;
            if (!held)
            {
                _beldoCreditsSkipHold = 0f;
                _beldoCreditsSkipNeedsRelease = false;
                return;
            }
            if (_beldoCreditsSkipNeedsRelease) return;
            _beldoCreditsSkipHold += Time.unscaledDeltaTime;
            if (_beldoCreditsSkipHold >= KewneSkipHoldSeconds) SkipBeldoCredits();
        }

        private void SkipBeldoCredits()
        {
            if (_homecomingScene != HomecomingScene.Credits) return;
            _beldoCreditsFinished = true;
            _beldoCreditsSkipHold = 0f;
            if (_beldoCreditsPlayer) _beldoCreditsPlayer.Stop();
        }

        private void DrawBeldoCredits(float width, float height)
        {
            var screen = new Rect(0f, 0f, width, height);
            DrawHudFill(screen, Color.black);
            if (_beldoCreditsTexture && Event.current.type == EventType.Repaint)
                DrawPrologueFilm(screen, _beldoCreditsTexture);
            DrawDialogueSkipPrompt(width, _beldoCreditsSkipHold / KewneSkipHoldSeconds);
            if (CrispButton(new Rect(width - 144f, height - 40f, 128f, 28f), T("Skip credits", "Pular créditos")))
                SkipBeldoCredits();
        }

        private void ReleaseBeldoCredits()
        {
            if (_beldoCreditsPlayer)
            {
                _beldoCreditsPlayer.loopPointReached -= OnBeldoCreditsEnded;
                _beldoCreditsPlayer.errorReceived -= OnBeldoCreditsError;
                _beldoCreditsPlayer.Stop();
                _beldoCreditsPlayer.targetTexture = null;
                _beldoCreditsPlayer.enabled = false;
                Destroy(_beldoCreditsPlayer);
                _beldoCreditsPlayer = null;
            }
            if (_beldoCreditsTexture)
            {
                _beldoCreditsTexture.Release();
                Destroy(_beldoCreditsTexture);
                _beldoCreditsTexture = null;
            }
            _beldoCreditsSkipHold = 0f;
        }
    }
}
