using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private SteamPlume _lavaSmoke;

        /// <summary>
        /// Owner request (2026-12-29): while Koh stands on lava he turns red (the caller's tint) and smoke rises from
        /// his feet. The smoke follows the "Particles" option. Returns whether he is on lava now.
        /// </summary>
        private bool UpdateLavaFeet()
        {
            bool burning = false;
            var feet = Vector3.zero;
            if (InVolcanicFloor && _area == Area.Tower && _player)
            {
                feet = _player.transform.position;
                // Where he is drawn, not the cell he is walking to: the red starts when he steps in.
                burning = IsLavaTile(new Vector2Int(Mathf.RoundToInt(feet.x), Mathf.RoundToInt(feet.z)));
            }
            if (burning && !_lavaSmoke && ParticlesEnabled)
            {
                _lavaSmoke = SteamPlume.Create("Lava smoke", transform, feet, new SteamPlume.Settings
                {
                    Puffs = 10, Spread = new Vector3(.24f, .02f, .16f), Rise = .95f, Life = 1.3f,
                    StartSize = .20f, EndSize = .62f, Opacity = .62f, Sway = .12f, Tint = new Color32(74, 64, 62, 255)
                });
                if (_lavaSmoke) _lavaSmoke.Strength = 0f;
            }
            if (!_lavaSmoke) return burning;
            _lavaSmoke.Strength = Mathf.MoveTowards(_lavaSmoke.Strength, burning ? 1f : 0f, Time.unscaledDeltaTime * 3f);
            bool visible = _lavaSmoke.Strength > 0f && _player;
            if (_lavaSmoke.gameObject.activeSelf != visible) _lavaSmoke.gameObject.SetActive(visible);
            if (visible)
            {
                // Slightly towards the viewer, so part of the smoke passes in front of him.
                var towards = _gameCamera ? -_gameCamera.transform.forward * .12f : Vector3.zero;
                _lavaSmoke.transform.position = _player.transform.position - Vector3.up * (TownActorFootOffset - .08f) + towards;
            }
            return burning;
        }
    }
}
