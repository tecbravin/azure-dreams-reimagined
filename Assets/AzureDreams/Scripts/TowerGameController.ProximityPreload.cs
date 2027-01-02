using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private readonly Dictionary<string, string[]> _nearbyRoomArt = new(StringComparer.Ordinal);
        private string _nearbyPreloadRoom;
        private float _nextPreloadFocusCheck;
        private bool _nearbyRoomCatalogReady;
        private Vector3 _nearbyPreloadEntrance;
        private bool _nearbyPreloadEntranceValid;

        private static readonly char[] PreloadLineSeparators = { '\r', '\n' };

        internal static bool ShouldSwitchPreloadRoom(float currentSquared, float candidateSquared)
        {
            if (currentSquared > 22f * 22f) return true;
            if (currentSquared < 4f || candidateSquared >= currentSquared) return false;
            float maxCand = Mathf.Sqrt(currentSquared) - 2f;
            return candidateSquared <= maxCand * maxCand;
        }

        private void EnsureNearbyRoomCatalog()
        {
            if (_nearbyRoomCatalogReady) return;
            _nearbyRoomCatalogReady = true;
            var asset = Resources.Load<TextAsset>("Reimagined/town_interior_prefetch");
            if (!asset) return;
            var rooms = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            const string prefix = "Town/InteriorObjects/";
            foreach (string path in asset.text.Split(PreloadLineSeparators, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!path.StartsWith(prefix, StringComparison.Ordinal)) continue;
                int slash = path.IndexOf('/', prefix.Length);
                if (slash < 0) continue;
                string room = path.Substring(prefix.Length, slash - prefix.Length);
                if (!rooms.TryGetValue(room, out var paths))
                {
                    rooms[room] = paths = new List<string>();
                    TownResidentPlacementCatalog.CollectInteriorArt(room, paths);
                }
                paths.Add(path); // Retain walls -> floors -> furniture -> details ordering.
            }
            Resources.UnloadAsset(asset);
            foreach (var pair in rooms)
            {
                string activity = pair.Key switch
                {
                    RestaurantRoom => "Town/Restaurant/",
                    BowlingInterior => "Town/Minigames/Bowling",
                    GymRoom => "Town/Minigames/Gym",
                    ArcadeMoleRoom => "Town/Minigames/Soilclaw",
                    ArcadeBattingRoom => "Town/Minigames/Takopoo",
                    CasinoRoom => "Town/Minigames/Slot",
                    CasinoRouletteRoom => "Town/Minigames/Roulette",
                    _ => null
                };
                if (activity != null) StreamedTextures.CollectPaths(activity, pair.Value);
                _nearbyRoomArt[pair.Key] = pair.Value.ToArray();
            }
        }

        private void RefreshNearbyInteriorPreload()
        {
            if (Time.unscaledTime < _nextPreloadFocusCheck) return;
            _nextPreloadFocusCheck = Time.unscaledTime + .5f;
            EnsureNearbyRoomCatalog();
            string nearest = null;
            Vector3 entrance = default;
            float best = 18f * 18f;
            if (_player && AssetMode.IsReimagined)
            {
                if (_interior) nearest = TownInteriorScene.ArtRoom(_interior.interiorId);
                else
                {
                    var position = _player.transform.position;
                    foreach (var (door, room) in _facadeInteriors)
                    {
                        if (!door) continue;
                        float distance = HorizontalDistanceSquared(position, door.Threshold);
                        if (distance >= best) continue;
                        entrance = door.Threshold; best = distance; nearest = room == "KohHome" ? CurrentHomeScene() : room;
                    }
                    foreach (var project in _builtTownLots)
                    {
                        if (project.Interior == null) continue;
                        float distance = HorizontalDistanceSquared(position, new Vector3(project.Entrance.x, 0f, project.Entrance.y));
                        if (distance >= best) continue;
                        entrance = new Vector3(project.Entrance.x, 0f, project.Entrance.y); best = distance; nearest = project.Interior == "KohHome" ? CurrentHomeScene() : project.Interior;
                    }
                    if (_homeEntranceDoor && HorizontalDistanceSquared(position, _homeEntranceDoor.Threshold) < best)
                        { nearest = CurrentHomeScene(); entrance = _homeEntranceDoor.Threshold; best = HorizontalDistanceSquared(position, entrance); }
                }
            }
            if (!_interior && _player && _nearbyPreloadEntranceValid && nearest != _nearbyPreloadRoom &&
                !ShouldSwitchPreloadRoom(HorizontalDistanceSquared(_player.transform.position, _nearbyPreloadEntrance), nearest == null ? float.PositiveInfinity : best)) return;
            _nearbyPreloadEntrance = entrance;
            _nearbyPreloadEntranceValid = !_interior && nearest != null;
            if (nearest == _nearbyPreloadRoom) return;
            _nearbyPreloadRoom = nearest;
            _nextTownInteriorPath = 0;
            _townInteriorPaths = nearest != null && _nearbyRoomArt.TryGetValue(nearest, out var art) ? art : null;
        }

        private static float HorizontalDistanceSquared(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x, z = a.z - b.z;
            return x * x + z * z;
        }
    }
}
