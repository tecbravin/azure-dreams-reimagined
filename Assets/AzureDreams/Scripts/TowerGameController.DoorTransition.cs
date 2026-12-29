using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Fade-out / fade-in for building doorways and the passages between rooms. The screen darkens while the
    /// room is already loading, the scenery is swapped behind a black screen and then comes back while Koh is
    /// free to move again. Presentation of the remake (the durations are not taken from the original game);
    /// scenes that own a black screen (prologue, homecoming, scripted walks, race) keep their own timing.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const double StreamedRevealGraceSeconds = 2d;
        private const double ResidentRevealGraceSeconds = 1d; // added when the room's people are not ready either
        private const float DoorFadeOutSeconds = 0.22f;
        private const float DoorFadeInSeconds = 0.4f;
        // A loading hitch must not swallow the fade: one frame never advances it by more than this.
        private const float DoorFadeMaxStep = 1f / 30f;
        // Black frames after the swap, while the new actors set up their first pose.
        private const int DoorSettleFrames = 2;

        private float _doorFade;     // 0 clear .. 1 black (linear; eased when drawn)
        private bool _doorCovering;  // heading to black, or holding it until the new scenery is ready
        private bool _doorFadingOut; // darkening, with the old scenery still on screen
        private int _doorSettle;

        private bool DoorStillDarkening => _doorCovering && _doorFade < 1f;

        // True once the old scenery is being replaced (not while it is only darkening).
        private bool DoorSwapping => _changingInterior && !_doorFadingOut;

        private bool UsesDoorFade() => _titlePage == TitlePage.Closed && _prologue == Prologue.Off &&
            !HomecomingPlaying && _fadeToBlack < 0.99f && !InRaceCourse;

        /// <summary>Everyone in the room, or everyone Koh is about to see outside.</summary>
        private bool ResidentArtPending() => _player &&
            StreamedArtWait.Pending(_player.transform.position, _interior ? 1000f : 12f);

        private void BeginDoorFadeOut()
        {
            _doorCovering = true;
            _doorFadingOut = true;
            // Koh stops at the threshold instead of walking in place while the screen darkens.
            _townMomentum = Vector2.zero;
            _townWasMoving = _townWasRunningOnGround = false;
            if (_playerLocomotion) _playerLocomotion.Present(new Vector3(_townFacing.x, 0f, _townFacing.y), 0f, false);
            if (_playerAnimation)
            {
                _playerAnimation.PlaybackSpeed = 1f;
                _playerAnimation.Stop();
            }
        }

        private void RevealAfterDoor()
        {
            _doorCovering = false;
            _doorFadingOut = false;
            _doorSettle = DoorSettleFrames;
        }

        // Called from LateUpdate, so the screen can never stay black if a transition ends early.
        private void TickDoorFade()
        {
            StreamedArtWait.Tick();
            if (_doorCovering && !_changingInterior) RevealAfterDoor();
            float step = Mathf.Min(Time.unscaledDeltaTime, DoorFadeMaxStep);
            if (_doorCovering) _doorFade = Mathf.MoveTowards(_doorFade, 1f, step / DoorFadeOutSeconds);
            else if (_doorSettle > 0) _doorSettle--;
            else _doorFade = Mathf.MoveTowards(_doorFade, 0f, step / DoorFadeInSeconds);
            if (_doorFade >= 1f) _doorFadingOut = false;
        }

        // Drawn after the whole HUD so messages and money fade with the scene.
        private void DrawDoorFade(Matrix4x4 screenMatrix)
        {
            if (_doorFade <= 0f || Event.current.type != EventType.Repaint) return;
            GUI.matrix = screenMatrix;
            var color = GUI.color;
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture, ScaleMode.StretchToFill,
                false, 0f, new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 1f, _doorFade)), 0f, 0f);
            GUI.color = color;
        }
    }
}
