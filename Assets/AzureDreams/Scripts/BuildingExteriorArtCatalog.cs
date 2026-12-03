using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>Maps captured source identities to HD artwork without conflating equal CLUT filenames.</summary>
    public sealed class BuildingExteriorArtCatalog : ScriptableObject
    {
        [Serializable] private struct Entry
        {
            [SerializeField] internal Texture2D native;
            [SerializeField] internal string resource;
        }

        [SerializeField] private Entry[] _entries = Array.Empty<Entry>();
        private Dictionary<Texture2D, string> _resources;

        internal bool TryResolve(Texture2D native, out string resource)
        {
            if (_resources == null)
            {
                _resources = new Dictionary<Texture2D, string>(_entries.Length);
                for (int i = 0; i < _entries.Length; i++)
                    if (_entries[i].native && !string.IsNullOrEmpty(_entries[i].resource))
                        _resources[_entries[i].native] = _entries[i].resource;
            }
            resource = null;
            return native && _resources.TryGetValue(native, out resource);
        }

        private void OnEnable() => _resources = null;
        // The Editor importer can replace entries while the catalog is already loaded.
        private void OnValidate() => _resources = null;
    }
}
