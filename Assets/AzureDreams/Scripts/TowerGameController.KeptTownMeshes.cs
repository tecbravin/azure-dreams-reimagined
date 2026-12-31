using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Generated town meshes that come out identical at every rebuild (the garden and the combined vegetation).
    /// The town is rebuilt each time Koh leaves a building, and making them again was a third of that work.
    /// The key is made of everything the mesh depends on. They live on the GPU only (~6 MB) and go away in the tower.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const ulong MeshKeyStart = 14695981039346656037UL;
        private static ulong MeshKey(ulong key, int value) => (key ^ (uint)value) * 1099511628211UL;

        private readonly Dictionary<ulong, Mesh> _keptTownMeshes = new();
        private readonly HashSet<ulong> _usedTownMeshes = new(); // by the town being built

        private bool KeptTownMesh(ulong key, out Mesh mesh)
        {
            _usedTownMeshes.Add(key);
            return _keptTownMeshes.TryGetValue(key, out mesh) && mesh;
        }

        private void KeepTownMesh(ulong key, Mesh mesh)
        {
            mesh.UploadMeshData(true); // only drawn: no copy in RAM
            _keptTownMeshes[key] = mesh;
        }

        /// <summary>At the end of a town build: a new construction or the Classic style left some without use.</summary>
        private void ReleaseUnusedTownMeshes()
        {
            List<ulong> gone = null;
            foreach (var pair in _keptTownMeshes)
                if (!_usedTownMeshes.Contains(pair.Key)) (gone ??= new List<ulong>()).Add(pair.Key);
            if (gone == null) return;
            foreach (ulong key in gone)
            {
                DestroyKeptTownMesh(_keptTownMeshes[key]);
                _keptTownMeshes.Remove(key);
            }
        }

        private void ReleaseKeptTownMeshes()
        {
            foreach (var mesh in _keptTownMeshes.Values) DestroyKeptTownMesh(mesh);
            _keptTownMeshes.Clear();
        }

        private static void DestroyKeptTownMesh(Mesh mesh)
        {
            if (!mesh) return;
            if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
        }
    }
}
