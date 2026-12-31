using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private SteamPlume _lavaSmoke;
        private readonly SteamPlume[] _lavaPoolPlumes = new SteamPlume[2];
        private Vector2Int _lavaPlumeScanCell = new(int.MinValue, int.MinValue);
        private RetailTowerFloor _lavaPlumeLayout; // the layout itself: a floor number is generated again on another visit
        private readonly Vector2Int[] _lavaPlumeCells = new Vector2Int[2];
        private int _lavaPlumeCount;
        private int _lavaPoolActiveCount;

        private void UpdateNearbyLavaPoolSteam()
        {
            bool active = AssetMode.IsReimagined && ParticlesEnabled && InVolcanicFloor && _area == Area.Tower && _player;
            if (!active)
            {
                if (_lavaPoolActiveCount <= 0) return;
                int stillActive = 0;
                for (int i = 0; i < _lavaPoolPlumes.Length; i++)
                {
                    var plume = _lavaPoolPlumes[i];
                    if (!plume || !plume.gameObject.activeSelf) continue;
                    plume.Strength = Mathf.MoveTowards(plume.Strength, 0f, Time.unscaledDeltaTime * 3f);
                    if (plume.Strength <= 0f) plume.gameObject.SetActive(false);
                    else stillActive++;
                }
                _lavaPoolActiveCount = stillActive;
                return;
            }
            int limit = MobileProfile.Active ? 1 : _lavaPoolPlumes.Length;
            if (_lavaPlumeScanCell != _playerCell || _lavaPlumeLayout != _towerFloorLayout?.Retail)
            {
                _lavaPlumeScanCell = _playerCell;
                _lavaPlumeLayout = _towerFloorLayout?.Retail;
                _lavaPlumeCount = 0;
                int bestDist0 = int.MaxValue, bestDist1 = int.MaxValue;
                Vector2Int best0 = default, best1 = default;
                for (int dz = -5; dz <= 5; dz++)
                for (int dx = -5; dx <= 5; dx++)
                {
                    int d = dx * dx + dz * dz;
                    if (d > 25 || d >= bestDist1) continue;
                    var cell = new Vector2Int(_playerCell.x + dx, _playerCell.y + dz);
                    if (!InsideMap(cell) || !IsLavaTile(cell)) continue;
                    if (d < bestDist0)
                    {
                        if (bestDist0 < int.MaxValue)
                        {
                            var diff = best0 - cell;
                            if (diff.x * diff.x + diff.y * diff.y >= 9) { bestDist1 = bestDist0; best1 = best0; }
                        }
                        bestDist0 = d; best0 = cell;
                    }
                    else if (limit > 1 && bestDist0 < int.MaxValue)
                    {
                        var diff = cell - best0;
                        if (diff.x * diff.x + diff.y * diff.y >= 9) { bestDist1 = d; best1 = cell; }
                    }
                }
                if (bestDist0 < int.MaxValue) _lavaPlumeCells[_lavaPlumeCount++] = best0;
                if (limit > 1 && bestDist1 < int.MaxValue) _lavaPlumeCells[_lavaPlumeCount++] = best1;
            }

            int livePools = 0;
            for (int i = 0; i < _lavaPoolPlumes.Length; i++)
            {
                bool wanted = i < _lavaPlumeCount;
                if (wanted && !_lavaPoolPlumes[i])
                {
                    _lavaPoolPlumes[i] = SteamPlume.Create("Lava pool heat", transform, CellPosition(_lavaPlumeCells[i]),
                        new SteamPlume.Settings
                        {
                            Puffs = 7, Spread = new Vector3(.34f, .02f, .34f), Rise = 1.25f, Life = 2.1f,
                            StartSize = .26f, EndSize = .76f, Opacity = .28f, Sway = .18f,
                            Tint = new Color32(255, 138, 66, 255)
                        });
                    if (_lavaPoolPlumes[i]) _lavaPoolPlumes[i].Strength = 0f;
                }
                var plume = _lavaPoolPlumes[i];
                if (!plume) continue;
                plume.Strength = Mathf.MoveTowards(plume.Strength, wanted ? 1f : 0f, Time.unscaledDeltaTime * 2f);
                bool visible = plume.Strength > 0f;
                if (plume.gameObject.activeSelf != visible) plume.gameObject.SetActive(visible);
                if (visible) livePools++;
                if (wanted)
                {
                    var targetPos = CellPosition(_lavaPlumeCells[i]) + Vector3.up * 0.08f;
                    if ((plume.transform.position - targetPos).sqrMagnitude > 1e-5f)
                        plume.transform.position = Vector3.Lerp(plume.transform.position, targetPos,
                            Mathf.Clamp01(Time.unscaledDeltaTime * 6f));
                }
            }
            _lavaPoolActiveCount = livePools;
        }

        /// <summary>
        /// Owner request (2026-12-29): while Koh stands on lava he turns red (the caller's tint) and smoke rises from
        /// his feet. The smoke follows the "Particles" option. Returns whether he is on lava now.
        /// </summary>
        private bool UpdateLavaFeet()
        {
            UpdateNearbyLavaPoolSteam();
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
                    Puffs = MobileProfile.Active ? 6 : 10, Spread = new Vector3(.24f, .02f, .16f), Rise = .95f, Life = 1.3f,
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
