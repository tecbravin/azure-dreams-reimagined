using System.Collections;
using UnityEngine;
using UnityEngine.Video;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// TOP_WS.STR: the camera climbs to the red window at the top of the tower. The original plays it on entering
    /// floor 40 while F_end_ending (0xA2, Beldo beaten) is off (action_control_dispatch_g00352.c, scene 0x21),
    /// then returns to the dungeon scene. The floor is already built behind the black screen.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const string TowerTopMovie = "Tower/TOP_WS.mp4";
        private VideoPlayer _towerMoviePlayer;
        private RenderTexture _towerMovieTexture;
        private bool _towerMoviePlaying, _towerMovieFinished, _towerMovieSkipNeedsRelease;
        private float _towerMovieSkipHold;

        private void TryPlayTowerTopMovie()
        {
            if (_towerMoviePlaying || _floor != TowerFloorRules.BeldoFloor || TownSaveVariables.GetBool(BeldoClearedKey)) return;
            _towerMoviePlaying = true;
            HideTowerTransitionControls();
            StartCoroutine(PlayTowerTopMovie());
        }

        private IEnumerator PlayTowerTopMovie()
        {
            _towerMovieFinished = false;
            _towerMovieSkipHold = 0f;
            _towerMovieSkipNeedsRelease = _cancel?.IsPressed() == true;
            ReleaseAreaMusic();
            try
            {
                var player = _towerMoviePlayer = gameObject.AddComponent<VideoPlayer>();
                player.playOnAwake = false;
                player.isLooping = false;
                player.source = VideoSource.Url;
                player.renderMode = VideoRenderMode.APIOnly;
                player.url = StreamedMediaUrl(TowerTopMovie);
                ConfigureCinematicAudio(player);
                player.loopPointReached += OnTowerMovieEnded;
                player.errorReceived += OnTowerMovieError;
                player.Prepare();
                float deadline = Time.realtimeSinceStartup + 8f;
                while (!_towerMovieFinished && !player.isPrepared && Time.realtimeSinceStartup < deadline) yield return null;
                if (!_towerMovieFinished && player.isPrepared)
                {
                    _towerMovieTexture = new RenderTexture(Mathf.Max(1, (int)player.width), Mathf.Max(1, (int)player.height),
                        0, RenderTextureFormat.ARGB32)
                    {
                        name = "Tower top movie",
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp
                    };
                    _towerMovieTexture.Create();
                    player.renderMode = VideoRenderMode.RenderTexture;
                    player.targetTexture = _towerMovieTexture;
                    PlayCinematic(player);
                    float length = (float)player.length;
                    deadline = Time.realtimeSinceStartup + (float.IsFinite(length) && length > 0f ? length + 5f : 12f);
                    while (!_towerMovieFinished && Time.realtimeSinceStartup < deadline) yield return null;
                }
                else if (!_towerMovieFinished) Debug.LogWarning("Tower movie preparation timed out: " + TowerTopMovie);
            }
            finally { ReleaseTowerMovie(); }
            if (_area == Area.Tower) PlayAreaMusic(TowerMusicCue(_floor));
        }

        private void OnTowerMovieEnded(VideoPlayer source)
        {
            if (source == _towerMoviePlayer) _towerMovieFinished = true;
        }

        private void OnTowerMovieError(VideoPlayer source, string message)
        {
            if (source != _towerMoviePlayer) return;
            Debug.LogWarning("Tower movie could not play: " + message);
            _towerMovieFinished = true;
        }

        /// <summary>Holds all input while the movie covers the floor; holding Cancel skips it, like the other films.</summary>
        private bool HandleTowerTopMovie()
        {
            if (!_towerMoviePlaying) return false;
            if (!Application.isFocused || _cancel?.IsPressed() != true)
            {
                _towerMovieSkipHold = 0f;
                _towerMovieSkipNeedsRelease = false;
            }
            else if (!_towerMovieSkipNeedsRelease && (_towerMovieSkipHold += Time.unscaledDeltaTime) >= KewneSkipHoldSeconds)
                _towerMovieFinished = true;
            return true;
        }

        private void DrawTowerTopMovie(float width, float height)
        {
            var screen = new Rect(0f, 0f, width, height);
            DrawHudFill(screen, Color.black);
            if (_towerMovieTexture && Event.current.type == EventType.Repaint) DrawPrologueFilm(screen, _towerMovieTexture);
            DrawDialogueSkipPrompt(width, _towerMovieSkipHold / KewneSkipHoldSeconds);
        }

        private void ReleaseTowerMovie()
        {
            _towerMoviePlaying = false;
            _towerMovieSkipHold = 0f;
            if (_towerMoviePlayer)
            {
                _towerMoviePlayer.loopPointReached -= OnTowerMovieEnded;
                _towerMoviePlayer.errorReceived -= OnTowerMovieError;
                _towerMoviePlayer.Stop();
                _towerMoviePlayer.targetTexture = null;
                Destroy(_towerMoviePlayer);
                _towerMoviePlayer = null;
            }
            if (!_towerMovieTexture) return;
            _towerMovieTexture.Release();
            Destroy(_towerMovieTexture);
            _towerMovieTexture = null;
        }
    }
}
