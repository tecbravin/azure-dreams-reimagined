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
            internal bool sharedHd;
            internal bool cropped; // its shader can show part of a page
            internal int authoredAtlasSize;
            internal string resource;
            internal MaterialPropertyBlock original, active;
            internal Texture2D applied;
            internal Bounds bounds;
        }

        private static readonly int MainTex = Shader.PropertyToID("_MainTex");
        private static readonly int TexelSize = Shader.PropertyToID("_MainTex_TexelSize");
        private static readonly int AuthoredAtlasSize = Shader.PropertyToID("_AuthoredAtlasSize");
        private readonly List<Binding> _bindings = new();
        private bool _configured;
        private float _nextNearbyCheck;

        public void Configure(GameObject exteriorRoot, Transform sharedHdRoot = null)
        {
            if (_configured || !exteriorRoot) return;
            var catalog = AssetMode.Load<BuildingExteriorArtCatalog>("Town/BuildingExteriors/Catalog");
            if (!catalog) return;
            _configured = true;
            foreach (var renderer in exteriorRoot.GetComponentsInChildren<Renderer>(true))
            {
                var mesh = renderer.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                // Arched leaves switch mesh and texture together in TownHouseDoor.
                if (renderer.name == "Door leaf" && renderer.GetComponentInParent<TownHouseDoor>() is { HasArchedLeaf: true }) continue;
                var materials = renderer.sharedMaterials;
                var global = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(global);
                for (int i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    if (!material || !material.HasProperty(MainTex)) continue;
                    if (mesh && i < mesh.subMeshCount && mesh.GetIndexCount(i) == 0) continue; // e.g. flat flowers replaced by the 3D garden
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
                    var bounds = SurfaceBounds(renderer, mesh, i);
                    _bindings.Add(new Binding { renderer = renderer, index = i, resource = resource, bounds = bounds,
                        cropped = material.HasProperty(HdPageCrops.Id), authoredAtlasSize = native.width, original = original, active = active,
                        sharedHd = sharedHdRoot && renderer.transform.IsChildOf(sharedHdRoot) });
                    StreamedTextures.RegisterLocation(resource, bounds);
                }
            }
            RefreshStyle();
        }

        // The captured city is one renderer with many material slots: using renderer.bounds would
        // treat every building as nearby. Submesh bounds locate the surfaces that use this atlas.
        private static Bounds SurfaceBounds(Renderer renderer, Mesh mesh, int index)
        {
            if (!mesh || index >= mesh.subMeshCount) return renderer.bounds;
            Bounds local = mesh.GetSubMesh(index).bounds;
            if (local.size.sqrMagnitude < .000001f) return renderer.bounds;
            Matrix4x4 matrix = renderer.localToWorldMatrix;
            Vector3 center = matrix.MultiplyPoint3x4(local.center), size = local.extents;
            Vector3 x = matrix.MultiplyVector(new Vector3(size.x, 0f, 0f));
            Vector3 y = matrix.MultiplyVector(new Vector3(0f, size.y, 0f));
            Vector3 z = matrix.MultiplyVector(new Vector3(0f, 0f, size.z));
            Vector3 extent = new(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
                Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
            return new Bounds(center, extent * 2f);
        }

        private bool _sharedInClassic;

        /// <summary>Classic borrows the redesigned pieces of the shared root only while asked to (Cherrl's open window).</summary>
        internal void ShowSharedInClassic(bool show)
        {
            if (_sharedInClassic == show) return;
            _sharedInClassic = show;
            RefreshStyle();
        }

        private bool Wanted(Binding binding) => AssetMode.IsReimagined || binding.sharedHd && _sharedInClassic;

        private void Update()
        {
            if (!StreamedTextures.Async || Time.unscaledTime < _nextNearbyCheck) return;
            _nextNearbyCheck = Time.unscaledTime + .5f;
            for (int i = 0; i < _bindings.Count; i++)
            {
                var binding = _bindings[i];
                if (!Wanted(binding)) continue;
                // Load within 28 tiles; keep until 40 to avoid churn at the boundary.
                if (binding.applied && !StreamedTextures.NearFocus(binding.bounds, 40f)) RestoreDistantBinding(binding);
                if (!binding.applied) ApplyBinding(binding);
            }
        }

        private void RestoreDistantBinding(Binding binding)
        {
            Texture2D detached = binding.applied;
            Restore(binding);
            // Aliased logical paths may share one atlas; retain the lease while any
            // other property block still uses that same texture instance.
            for (int i = 0; i < _bindings.Count; i++)
                if (_bindings[i].applied && _bindings[i].applied == detached) return;
            StreamedTextures.ReleaseOwnerPath(binding.resource, this);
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
            if (!path.StartsWith("Town/BuildingExteriors/", System.StringComparison.Ordinal)) return;
            for (int i = 0; i < _bindings.Count; i++)
                if (_bindings[i].resource == path && Wanted(_bindings[i]))
                    ApplyBinding(_bindings[i]);
        }

        private void RefreshStyle()
        {
            for (int i = 0; i < _bindings.Count; i++)
            {
                var binding = _bindings[i];
                if (Wanted(binding)) ApplyBinding(binding);
                else if (binding.applied) RestoreDistantBinding(binding);
            }
        }

        private void ApplyBinding(Binding binding)
        {
            if (!binding.renderer) return;
            if (StreamedTextures.Async && !binding.applied && !StreamedTextures.NearFocus(binding.bounds, 28f)) return;
            var texture = binding.sharedHd ? StreamedTextures.GetForOwner(binding.resource, this) :
                AssetMode.LoadForOwner<Texture2D>(binding.resource, this);
            if (!texture || !HdPageCrops.TryGet(binding.resource, texture, out var crop) ||
                !binding.cropped && crop != HdPageCrops.Whole) { Restore(binding); return; }
            if (binding.applied == texture) return;
            binding.applied = texture;
            binding.active.SetTexture(MainTex, texture);
            if (binding.cropped) binding.active.SetVector(HdPageCrops.Id, crop);
            binding.active.SetVector(TexelSize, new Vector4(1f / texture.width, 1f / texture.height,
                texture.width, texture.height));
            binding.active.SetFloat(AuthoredAtlasSize, binding.authoredAtlasSize);
            binding.renderer.SetPropertyBlock(binding.active, binding.index);
        }

        private void Restore()
        {
            for (int i = 0; i < _bindings.Count; i++) Restore(_bindings[i]);
            // Property blocks no longer reference streamed art before releasing its lease.
            StreamedTextures.ReleaseOwner(this);
        }

        private static void Restore(Binding binding)
        {
            binding.applied = null;
            if (binding.renderer)
                binding.renderer.SetPropertyBlock(binding.original.isEmpty ? null : binding.original, binding.index);
        }
    }
}
