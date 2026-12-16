using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Video;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private VideoPlayer _videoTapPlayer;
        private string _videoTapUrl;
        private float _videoTapTime = -1f;
        private Vector2 _videoTapPosition;
        private bool _videoTapWasTouch, _prologueFilmSkipRequested, _videoTapTitleAscent;

        private bool HandleVideoDoubleTap()
        {
            bool credits = _homecomingScene == HomecomingScene.Credits;
            bool titleAscent = !credits && _titlePage == TitlePage.Main &&
                Time.unscaledTime - _titleMainStarted < TitleMenuArrivalSeconds;
            VideoPlayer video = credits ? _beldoCreditsPlayer : _towerMoviePlaying ? _towerMoviePlayer : _titlePage == TitlePage.Opening ? _openingPlayer :
                _prologue is Prologue.BirthFilm or Prologue.StormFilm or Prologue.TowerFilm or Prologue.TimeSkipFilm
                    ? _prologuePlayer : _homecomingScene == HomecomingScene.Credits ? _beldoCreditsPlayer : null;
            // Reset between clips, including opening clips reusing the same player.
            if (titleAscent != _videoTapTitleAscent || video != _videoTapPlayer || (video && video.url != _videoTapUrl))
            {
                _videoTapTitleAscent = titleAscent;
                _videoTapPlayer = video;
                _videoTapUrl = video ? video.url : null;
                _videoTapTime = -1f;
            }
            if (_settingsOpen || (!titleAscent && !credits && (!video || !video.isPlaying))) { _videoTapTime = -1f; return false; }
            var touch = Touchscreen.current?.primaryTouch;
            bool touched = touch != null && touch.press.wasReleasedThisFrame;
            Vector2 position;
            if (touched) position = touch.position.ReadValue();
            else if (touch?.press.isPressed != true && Mouse.current?.leftButton.wasReleasedThisFrame == true)
                position = Mouse.current.position.ReadValue();
            else return false;
            if (!credits && _mobileControls && _mobileControls.BlocksScreenPoint(position)) return false;
            if (!RegisterVideoDoubleTap(position, touched, Time.unscaledTime)) return false;
            // CaptureMobileGuiTap ran earlier this frame. Do not let this same
            // release activate a menu option that only became visible now.
            _mobileTapConsumedFrame = Time.frameCount;
            if (titleAscent)
                _titleMainStarted = Time.unscaledTime - TitleMenuArrivalSeconds - 1f;
            else if (credits) SkipBeldoCredits();
            else if (_towerMoviePlaying) _towerMovieFinished = true;
            else if (video == _openingPlayer) AdvanceOpening(video);
            else if (video == _prologuePlayer) _prologueFilmSkipRequested = true;
            else SkipBeldoCredits();
            return true;
        }

        private bool RegisterVideoDoubleTap(Vector2 position, bool touched, float now)
        {
            float radius = Mathf.Max(32f, UnityEngine.Device.Screen.height / 15f);
            bool twice = _videoTapTime >= 0f && now - _videoTapTime <= .35f &&
                touched == _videoTapWasTouch && (position - _videoTapPosition).sqrMagnitude <= radius * radius;
            _videoTapTime = twice ? -1f : now;
            _videoTapPosition = position;
            _videoTapWasTouch = touched;
            return twice;
        }
    }
}
