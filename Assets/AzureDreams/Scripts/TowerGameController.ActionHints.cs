using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private float _emptyInteractionAt = float.NegativeInfinity;
        private float _sortPulseAt = float.NegativeInfinity;
        private const float NearZoom = .55f, FarZoom = 1.8f;

        private void SignalUnavailableAction()
        {
            if (AssetMode.IsReimagined) _emptyInteractionAt = Time.unscaledTime;
        }

        private void ApplyPlayerZoom(float requested)
        {
            _cameraZoom = Mathf.Clamp(requested, NearZoom, FarZoom);
        }

        private void DrawActionHints(float width, float height)
        {
            if (Event.current.type != EventType.Repaint ||
                _inventoryOpen || HudCoveredByMenu || !_player || !_gameCamera) return;
            DrawTownInteractHint(width, height);
            if (!AssetMode.IsReimagined) return;

            float now = Time.unscaledTime;
            float age = (now - _emptyInteractionAt) / .38f;
            if (age < 1f)
            {
                var point = _gameCamera.WorldToViewportPoint(_player.transform.position + Vector3.up * 1.65f);
                if (point.z > 0f)
                {
                    var center = new Vector2(point.x * width, (1f - point.y) * height - age * 9f);
                    float alpha = 1f - age * age;
                    var ink = new Color(1f, .79f, .42f, alpha);
                    var ring = new Rect(center.x - 9f, center.y - 9f, 18f, 18f);
                    GUI.DrawTexture(ring, Texture2D.whiteTexture, ScaleMode.StretchToFill, true,
                        0f, new Color(.05f, .04f, .1f, .8f * alpha), 0f, 9f);
                    GUI.DrawTexture(ring, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, ink, 2f, 9f);
                    var matrix = GUI.matrix;
                    GUIUtility.RotateAroundPivot(-45f, center);
                    DrawHudFill(new Rect(center.x - 8f, center.y - 1f, 16f, 2f), ink);
                    GUI.matrix = matrix;
                }
            }
        }
    }
}
