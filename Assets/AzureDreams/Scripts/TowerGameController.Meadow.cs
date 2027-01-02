using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Redesigned town only: tufts of grass and small flowers on the open lawn, moved by the same gusts as the trees and
    /// giving way under Koh's feet. Decoration without collision. Places: Tools/build_town_meadow.py, always the same.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private static readonly string[] s_meadowKinds =
            { "GrassShort", "GrassLeft", "GrassSeed", "Clover", "GrassDense", "Herb", "Daisy", "Buttercup", "PinkFlower" };
        private static readonly float[] s_meadowHeights = { .24f, .33f, .4f, .2f, .3f, .27f, .36f, .34f, .37f };
        private static readonly int MeadowActorId = Shader.PropertyToID("_AzureMeadowActor");
        private Texture2D _meadowAtlas;
        private bool _meadowShown;

        private void BuildTownMeadow()
        {
            _meadowShown = false;
            if (!AssetMode.IsReimagined) return;
            var places = AssetMode.Load<TextAsset>(TownDetailArt + "MeadowPlaces");
            _meadowAtlas = AssetMode.Load<Texture2D>(TownDetailArt + "Meadow");
            var cells = TownDetailCells("Meadow");
            var material = NewTownDetailMaterial("HD meadow", _meadowAtlas, .045f);
            if (!places || cells == null || !material) return;
            material.SetFloat("_Part", 1f);
            material.SetFloat("_Gain", 1.4f); // the lawn painted underneath is brighter than the plants' art
            byte[] data = places.bytes;
            const int bytes = 8;
            const float blockSize = 16f;
            int step = MobileProfile.Active ? 2 : 1; // phones: every second plant
            var blocks = new Dictionary<Vector2Int, (List<int> plants, ulong key)>();
            for (int i = 0; i + bytes <= data.Length; i += bytes * step)
            {
                var at = PlantPlace(data, i);
                if (IsBuiltLot(new Vector2(at.x, at.z))) continue;
                var block = new Vector2Int(Mathf.FloorToInt(at.x / blockSize), Mathf.FloorToInt(at.z / blockSize));
                if (!blocks.TryGetValue(block, out var entry)) entry = (new List<int>(), MeshKey(MeshKeyStart, 61));
                entry.plants.Add(i);
                blocks[block] = (entry.plants, MeshKey(entry.key, i));
            }
            var root = new GameObject("Redesigned - meadow");
            root.transform.SetParent(transform, false);
            _generated.Add(root);
            foreach (var (plants, key) in blocks.Values)
            {
                if (!KeptTownMesh(key, out var mesh))
                {
                    var builder = new TownDetailBuilder(cells, transform.worldToLocalMatrix);
                    foreach (int i in plants)
                    {
                        int kind = Mathf.Min(data[i + 6], s_meadowKinds.Length - 1);
                        float turn = (i * .6180339f) % 1f;
                        builder.Plant(s_meadowKinds[kind], PlantPlace(data, i), s_meadowHeights[kind] * data[i + 7] / 128f, turn,
                            kind > 5 ? .9f : .84f + .16f * turn);
                    }
                    mesh = builder.Finish("HD meadow");
                    KeepTownMesh(key, mesh);
                }
                AddTownDetailRenderer(root.transform, "Meadow block", mesh, material);
            }
            BuildDryTufts(root.transform, cells, material);
            _meadowShown = true;
        }

        /// <summary>Dry tufts on the sand outside the walls, in loose groups; clear of the gate's road and of the canal.</summary>
        private void BuildDryTufts(Transform parent, Dictionary<string, Rect> cells, Material material)
        {
            int groups = MobileProfile.Active ? 70 : 150;
            ulong key = MeshKey(MeshKey(MeshKeyStart, 71), groups);
            if (!KeptTownMesh(key, out var mesh))
            {
                var random = new System.Random(71);
                float Roll(float low, float high) => low + (high - low) * (float)random.NextDouble();
                var builder = new TownDetailBuilder(cells, transform.worldToLocalMatrix) { Tint = new Color(1f, .70f, .55f) };
                for (int g = 0; g < groups; g++)
                {
                    // In front of the south wall, and a few along the two side walls.
                    int side = g % 5;
                    float x = side == 0 ? Roll(-6f, 7f) : side == 1 ? Roll(121f, 134f) : Roll(-8f, 136f);
                    float z = side < 2 ? Roll(8f, 120f) : Roll(122.2f, 138f);
                    int count = 2 + random.Next(4);
                    for (int i = 0; i < count; i++)
                    {
                        float px = x + Roll(-.55f, .55f), pz = z + Roll(-.45f, .45f), size = Roll(.20f, .36f), turn = Roll(0f, 1f), light = Roll(.72f, 1f);
                        string kind = random.Next(3) switch { 0 => "GrassSeed", 1 => "GrassLeft", _ => "GrassShort" };
                        if (px > 55f && px < 68f) continue;
                        builder.Plant(kind, new Vector3(px, 0f, pz), size, turn, light);
                    }
                }
                mesh = builder.Finish("HD dry tufts");
                KeepTownMesh(key, mesh);
            }
            AddTownDetailRenderer(parent, "Dry tufts", mesh, material);
        }

        private static Vector3 PlantPlace(byte[] data, int i) => new(BitConverter.ToInt16(data, i) / 200f,
            BitConverter.ToInt16(data, i + 2) / 200f, BitConverter.ToInt16(data, i + 4) / 200f);

        /// <summary>Per frame in the open town.</summary>
        private void UpdateMeadow()
        {
            if (!_meadowShown || _area != Area.Town || _interior || !_player) return;
            var koh = _player.transform.position;
            Shader.SetGlobalVector(MeadowActorId, new Vector4(koh.x, koh.y - TownActorFootOffset - _townJumpHeight, koh.z,
                _townJumpHeight > .25f ? 0f : .5f));
        }
    }
}
