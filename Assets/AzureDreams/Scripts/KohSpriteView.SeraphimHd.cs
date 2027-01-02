using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class KohSpriteView
    {
        // The cinematic sheet contains six right-facing poses with the Seraphim already in both hands.
        // Each pivot is the measured ground contact in the 512px cell, including the sword outside the body.
        private static readonly Vector2[] SeraphimFeet =
        {
            new(210, 89), new(268, 88), new(276, 135),
            new(295, 109), new(218, 107), new(186, 85)
        };
        private Sprite[] _seraphimFrames;
        private bool _seraphimLoadAttempted;
        private bool _usingSeraphimFrame;

        internal static int SeraphimHdFrameIndex(int cel) => cel switch
        {
            1 => 1, 2 => 2, 3 => 3, 4 => 4, 5 => 5,
            6 => 0, 7 => 0, 8 => 0, 9 => 0, _ => -1
        };

        private bool PresentSeraphimHdFrame()
        {
            int index = SeraphimHdFrameIndex(_strikeCel);
            if (index < 0) return false;
            if (!_seraphimLoadAttempted)
            {
                _seraphimLoadAttempted = true;
                var sheet = AssetMode.Load<Texture2D>("Tower/KohSeraphimStrikeHD");
                if (sheet && sheet.width == 1536 && sheet.height == 1024)
                {
                    _seraphimFrames = new Sprite[SeraphimFeet.Length];
                    for (int i = 0; i < _seraphimFrames.Length; i++)
                        _seraphimFrames[i] = Sprite.Create(sheet,
                            new Rect(i % 3 * 512, (1 - i / 3) * 512, 512, 512),
                            SeraphimFeet[i] / 512f, 380f, 0, SpriteMeshType.FullRect);
                }
            }
            if (_seraphimFrames == null) return false;
            _renderer.sprite = _seraphimFrames[index];
            // The art is a side-view cinematic. Mirror in screen space as the camera turns.
            Vector3 facing = new(_facing.x, 0f, _facing.y);
            _renderer.flipX = _gameplayCamera && Vector3.Dot(facing, _gameplayCamera.transform.right) < -.05f;
            _usingSeraphimFrame = true;
            return true;
        }

        private void ReleaseSeraphimHdFrames()
        {
            if (_seraphimFrames != null)
                foreach (var frame in _seraphimFrames) if (frame) Destroy(frame);
            _seraphimFrames = null;
            _seraphimLoadAttempted = _usingSeraphimFrame = false;
        }
    }
}