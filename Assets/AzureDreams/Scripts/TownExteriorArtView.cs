using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>Swaps only registered exterior texture slots, preserving authored materials and other effects.</summary>
    public sealed class TownExteriorArtView : MonoBehaviour
    {
        private sealed class Binding
        {
            internal Renderer renderer;
            internal int index;
            internal int authoredAtlasSize;
            internal string resource;
            internal MaterialPropertyBlock original, active;
        }

        private static readonly int MainTex = Shader.PropertyToID("_MainTex");
        private static readonly int TexelSize = Shader.PropertyToID("_MainTex_TexelSize");
        private static readonly int AuthoredAtlasSize = Shader.PropertyToID("_AuthoredAtlasSize");
        private readonly List<Binding> _bindings = new();
        private bool _configured;

        public void Configure(GameObject exteriorRoot)
        {
            if (_configured || !exteriorRoot) return;
            var catalog = AssetMode.Load<BuildingExteriorArtCatalog>("Town/BuildingExteriors/Catalog");
            if (!catalog) return;
            _configured = true;
            foreach (var renderer in exteriorRoot.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                var global = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(global);
                for (int i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    if (!material || !material.HasProperty(MainTex)) continue;
                    var original = new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(original, i);
                    // A per-material block takes precedence over the renderer-wide door-leaf block.
                    var effective = original.isEmpty ? global : original;
                    var native = effective.GetTexture(MainTex) as Texture2D;
                    if (!native) native = material.GetTexture(MainTex) as Texture2D;
                    if (!catalog.TryResolve(native, out string resource)) continue;
                    var active = new MaterialPropertyBlock();
                    if (original.isEmpty) renderer.GetPropertyBlock(active);
                    else renderer.GetPropertyBlock(active, i);
                    _bindings.Add(new Binding { renderer = renderer, index = i, resource = resource,
                        authoredAtlasSize = native.width, original = original, active = active });
                }
            }
            RefreshStyle();
        }

        private void OnEnable()
        {
            AssetMode.Changed += RefreshStyle;
            StreamedTextures.Ready += OnStreamedTextureReady;
            RefreshStyle();
        }

        private void OnDisable()
        {
            AssetMode.Changed -= RefreshStyle;
            StreamedTextures.Ready -= OnStreamedTextureReady;
            Restore();
        }

        // A streamed exterior texture finished downloading: apply just the bindings that use it.
        private void OnStreamedTextureReady(string path)
        {
            if (!AssetMode.IsReimagined || !path.StartsWith("Town/BuildingExteriors/", System.StringComparison.Ordinal)) return;
            for (int i = 0; i < _bindings.Count; i++)
                if (_bindings[i].resource == path) ApplyBinding(_bindings[i]);
        }

        private void RefreshStyle()
        {
            if (!AssetMode.IsReimagined) { Restore(); return; }
            for (int i = 0; i < _bindings.Count; i++) ApplyBinding(_bindings[i]);
        }

        private static void ApplyBinding(Binding binding)
        {
            if (!binding.renderer) return;
            var texture = AssetMode.Load<Texture2D>(binding.resource);
            if (!texture) { Restore(binding); return; }
            binding.active.SetTexture(MainTex, texture);
            binding.active.SetVector(TexelSize, new Vector4(1f / texture.width, 1f / texture.height,
                texture.width, texture.height));
            binding.active.SetFloat(AuthoredAtlasSize, binding.authoredAtlasSize);
            binding.renderer.SetPropertyBlock(binding.active, binding.index);
        }

        private void Restore()
        {
            for (int i = 0; i < _bindings.Count; i++) Restore(_bindings[i]);
        }

        private static void Restore(Binding binding)
        {
            if (binding.renderer)
                binding.renderer.SetPropertyBlock(binding.original.isEmpty ? null : binding.original, binding.index);
        }
    }
}
