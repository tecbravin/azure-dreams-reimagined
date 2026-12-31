using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // Tree beside the start plaza (also a tree in Classic mode: same retail coordinates, see placements.json).
        private static readonly Vector2[] CatAndBirdTrees = { new(61f, 47f), new(69f, 49f), new(80f, 55f) };

        private TownCatAndBirds _plazaCat;

        private bool TryPetPlazaCat()
        {
            if (!_plazaCat || !_plazaCat.isActiveAndEnabled || !_player || !_kohSprite || _interior ||
                _ridingAuraBike || _heldTownPot || _carriedItem != null || _townJumpVelocity != 0f ||
                TownLiftAttemptActive || (_townFlow && _townFlow.State.Current != TownGameState.State.TownIdle)) return false;
            if (!_plazaCat.TryPet(_kohSprite, _player.transform.position, _townFacing,
                _gameCamera ? _gameCamera.transform.right : Vector3.right)) return false;
            _townMomentum = Vector2.zero;
            if (_playerLocomotion) _playerLocomotion.Present(Vector3.zero, 0f, false);
            return true;
        }

        private void CreateTreeCatAndBirds()
        {
            if (!UsingRetailTown) return;
            foreach (var spot in CatAndBirdTrees)
            {
                if (IsBuiltLot(spot)) continue;
                var tree = new Vector3(spot.x, 0f, spot.y);
                var view = TownCatAndBirds.Create(transform, tree, TownTerrainHeight, _player ? _player.transform : null, PlayCritterSound);
                _plazaCat = view;
                if (view) _generated.Add(view.gameObject);
                CreateTreeBirds(spot);
                return;
            }
        }

        private readonly Dictionary<string, AudioClip> _critterClips = new();

        /// <summary>The cat's voice and the birds' wings (Tools/build_cat_sounds.py), both styles: only heard close by, louder beside it.</summary>
        private void PlayCritterSound(string clip, Vector3 at)
        {
            const float range = 10f;
            if (!_player || _area != Area.Town || _interior || _titlePage != TitlePage.Closed || _prologue != Prologue.Off ||
                HomecomingPlaying || _applicationUnfocused) return;
            var offset = at - _player.transform.position;
            offset.y = 0f;
            float near = 1f - offset.magnitude / range;
            if (near <= 0f) return;
            if (!_critterClips.TryGetValue(clip, out var audio) || !audio)
                _critterClips[clip] = audio = AssetMode.Load<AudioClip>("Sfx/Critters/" + clip);
            PlayPlacedClip(audio, 0.15f + 0.5f * near, at,
                0.96f + 0.08f * (float)_soundRandom.NextDouble());
        }

        [Serializable] private sealed class TreePerchCatalog { public TreePerchPlant[] plants; }
        [Serializable] private struct TreePerchPlant { public float x, z, height, radius; public int kind; }

        /// <summary>One or two birds in the crown of every other tree (TownTreeBirds): they fly off when Koh gets close.</summary>
        private void CreateTreeBirds(Vector2 catTree)
        {
            // Resources path used directly: the tree catalog sits under Reimagined/ but the trees exist in both art modes.
            var data = AssetMode.LoadLocal<TextAsset>("Reimagined/Town/Vegetation/placements");
            var catalog = data ? JsonUtility.FromJson<TreePerchCatalog>(data.text) : null;
            if (catalog?.plants == null) return;
            var seats = new List<Vector3>();
            int counter = 0;
            foreach (var plant in catalog.plants)
            {
                if (plant.kind != 0 || (plant.x == catTree.x && plant.z == catTree.y) || IsBuiltLot(new Vector2(plant.x, plant.z))) continue;
                int birds = 1 + (++counter % 2);
                float ground = TownTerrainHeight(new Vector3(plant.x, 0f, plant.z));
                for (int i = 0; i < birds; i++)
                {
                    float angle = (counter * 2.399f + i * 3.1f);
                    float radius = plant.radius * (.35f + .3f * i);
                    seats.Add(new Vector3(plant.x + Mathf.Cos(angle) * radius,
                        ground + plant.height * (.68f + .1f * i), plant.z + Mathf.Sin(angle) * radius));
                }
            }
            var view = TownTreeBirds.Create(transform, seats, _player ? _player.transform : null);
            if (view) _generated.Add(view.gameObject);
            _treeBirds = view; // their calls: AmbientSound.cs
        }
    }
}
