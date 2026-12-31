using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private readonly List<FamiliarCrystal> _bellCrystals = new(2);
        private float _bellTicks;
        private Material _bellTint;
        private float _bellFlashStart;
        private Vector3 _bellPeak;

        private void StartBellFlash(int subtype)
        {
            // apply_room_holy_beam_item / use_item_to_level_up_eligible_actors:
            // 0x20C0C0 or 0x2020C0, low byte red, neutral 0x80 per channel.
            StartViewTint(new Vector3(1.5f, subtype == 1 ? 1.5f : .25f, .25f), true);
        }

        private void StartViewTint(Vector3 peak, bool chime)
        {
            if (chime) PlayRetailSound(RetailSfx.CoinBounce); // create_view_color_flash: 0x501
            if (!_bellTint)
            {
                var shader = AssetMode.Load<Shader>("Shaders/BellTint");
                if (!shader) return;
                _bellTint = new Material(shader) { hideFlags = HideFlags.DontSave };
            }
            _bellPeak = peak;
            _bellFlashStart = Time.time;
        }

        private void DrawBellFlash()
        {
            if (!_bellTint) return;
            // tick_view_color_flash: 32 steps into the tint, 16 back to neutral.
            float tick = (Time.time - _bellFlashStart) * 30f;
            if (tick >= 48f) return;
            float weight = tick < 32f ? tick / 32f : (48f - tick) / 16f;
            if (AssetMode.IsReimagined) weight = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(weight));
            _bellTint.SetVector("_Gain", Vector3.Lerp(Vector3.one, _bellPeak, weight));
            Graphics.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture, _bellTint);
        }

        private bool AdvanceBellCrystals(float delta)
        {
            float step = Mathf.Min(96f - _bellTicks, delta * 30f);
            _bellTicks += step;
            if (_player && _bellTicks < 96f)
            {
                var feet = _player.transform.position + Vector3.down * .55f;
                foreach (var crystal in _bellCrystals) crystal.Advance(step, feet, _gameCamera);
                return false;
            }
            ReleaseBellCrystals();
            return true;
        }

        private void ReleaseBellCrystals()
        {
            foreach (var crystal in _bellCrystals) crystal.Release();
            _bellCrystals.Clear();
            _bellTicks = 0f;
        }

        private void ClearBellPresentation()
        {
            ReleaseBellCrystals();
            _scrollFlashStart = -1f;
            if (_scrollFlash) Destroy(_scrollFlash);
            _scrollFlash = null;
            if (_bellTint) Destroy(_bellTint);
            _bellTint = null;
        }
    }
}
