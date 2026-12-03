using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Reimagined: the fade-to-black of area/floor changes becomes a dissolve through a noise pattern
    /// (Shaders/ScreenDissolve); in the tower its edge glows in the floor's fractal colour. Classic keeps the
    /// flat fade. Not part of the original game.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private Material _dissolveMaterial;

        private bool DrawScreenDissolve(float progress)
        {
            if (!AssetMode.IsReimagined || Event.current.type != EventType.Repaint) return false;
            if (!_dissolveMaterial)
            {
                var shader = Resources.Load<Shader>("Shaders/ScreenDissolve");
                if (!shader) return false;
                _dissolveMaterial = new Material(shader) { name = "Screen dissolve (runtime)", hideFlags = HideFlags.DontSave };
            }
            bool tower = _area == Area.Tower;
            _dissolveMaterial.SetFloat("_Progress", Mathf.Clamp01(progress));
            _dissolveMaterial.SetFloat("_Mode", tower ? 1f : 0f);
            _dissolveMaterial.SetFloat("_Aspect", Screen.width / (float)Mathf.Max(1, Screen.height));
            _dissolveMaterial.SetColor("_RimColor", tower ? new Color(0.75f, 0.35f, 1f) : Color.black);
            Graphics.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture, _dissolveMaterial);
            return true;
        }
    }
}
