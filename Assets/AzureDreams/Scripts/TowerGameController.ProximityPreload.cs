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

        private void EnsureNearbyRoomCatalog()
        {
            if (_nearbyRoomCatalogReady) return;
            _nearbyRoomCatalogReady = true;
            var asset = Resources.Load<TextAsset>("Reimagined/town_interior_prefetch");
            if (!asset) return;
            var rooms = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            const string prefix = "Town/InteriorObjects/";
            foreach (string path in asset.text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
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
            if (_player && AssetMode.IsReimagined)
            {
                if (_interior) nearest = _interior.interiorId;
                else
                {
                    var position = _player.transform.position;
                    float best = 18f * 18f;
                    foreach (var (door, room) in _facadeInteriors)
                    {
                        if (!door) continue;
                        float distance = HorizontalDistanceSquared(position, door.Threshold);
                        if (distance >= best) continue;
                        best = distance; nearest = room == "KohHome" ? CurrentHomeScene() : room;
                    }
                    foreach (var project in _builtTownLots)
                    {
                        if (project.Interior == null) continue;
                        float distance = HorizontalDistanceSquared(position, new Vector3(project.Entrance.x, 0f, project.Entrance.y));
                        if (distance >= best) continue;
                        best = distance; nearest = project.Interior == "KohHome" ? CurrentHomeScene() : project.Interior;
                    }
                    if (_homeEntranceDoor && HorizontalDistanceSquared(position, _homeEntranceDoor.Threshold) < best)
                        nearest = CurrentHomeScene();
                }
            }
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
