using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// UV corrections that only the Redesigned town shows, kept as the few vertices they change and applied to
    /// whatever mesh the filter displays. The town mesh is several MB: the fence and the well used to hold a full
    /// copy each, and a style switch edited those copies instead of the one on screen.
    /// </summary>
    internal sealed class TownUvPatches
    {
        private sealed class Patch
        {
            internal MeshFilter Filter;
            internal Mesh Owned;
            internal int[] Indices;
            internal Vector2[] Native, Redesigned;
        }

        private readonly List<Patch> _patches = new();

        internal int Count => _patches.Count;

        /// <param name="generated">Tells whether a mesh was made by the game and may be edited. Imported ones are copied first.</param>
        internal void Add(MeshFilter filter, List<Vector2> native, Dictionary<int, Vector2> changes, string label, Func<Mesh, bool> generated)
        {
            if (changes.Count == 0) return;
            var patch = new Patch
            {
                Filter = filter, Indices = new int[changes.Count],
                Native = new Vector2[changes.Count], Redesigned = new Vector2[changes.Count]
            };
            int count = 0;
            foreach (var change in changes)
            {
                patch.Indices[count] = change.Key;
                patch.Native[count] = native[change.Key];
                patch.Redesigned[count++] = change.Value;
            }
            if (generated == null || !generated(filter.sharedMesh))
            {
                patch.Owned = UnityEngine.Object.Instantiate(filter.sharedMesh);
                patch.Owned.name = filter.sharedMesh.name + label;
                filter.sharedMesh = patch.Owned;
            }
            _patches.Add(patch);
        }

        internal void Refresh()
        {
            foreach (var patch in _patches)
            {
                var mesh = patch.Filter ? patch.Filter.sharedMesh : null;
                if (!mesh) continue;
                var uv = TownMeshScratch.Uv(mesh);
                var values = AssetMode.IsReimagined ? patch.Redesigned : patch.Native;
                for (int i = 0; i < patch.Indices.Length; i++) uv[patch.Indices[i]] = values[i];
                mesh.SetUVs(0, uv);
            }
        }

        internal void Release()
        {
            foreach (var patch in _patches)
            {
                if (!patch.Owned) continue;
                if (Application.isPlaying) UnityEngine.Object.Destroy(patch.Owned); else UnityEngine.Object.DestroyImmediate(patch.Owned);
            }
            _patches.Clear();
        }
    }
}
