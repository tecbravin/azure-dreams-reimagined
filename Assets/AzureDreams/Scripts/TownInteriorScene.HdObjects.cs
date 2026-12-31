using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TownInteriorScene
    {
        internal event System.Action InteriorObjectStyleRefreshed;
        private static readonly Unity.Profiling.ProfilerMarker StreamedSurfaceMarker = new("Azure.Streaming.InteriorSurface");
        private readonly System.Collections.Generic.HashSet<string> _pendingInteriorSurfaces = new(System.StringComparer.Ordinal);
        private bool _holdInteriorFallback;

        internal bool HasPendingInteriorSurfaces
        {
            get
            {
                foreach (string path in _pendingInteriorSurfaces)
                    if (!StreamedTextures.HasTerminalFailure(path)) return true;
                return false;
            }
        }

        internal void FinishInteriorSurfaceTransition() => _holdInteriorFallback = _pendingInteriorSurfaces.Count > 0;

        private Texture2D[] _interiorObjectBaseTextures;
        private Shader[] _interiorObjectBaseShaders;
        private string[][] _interiorObjectBaseTexturePropertyNames;
        private Texture[][] _interiorObjectBaseTexturePropertyValues;
        private string _activeHomeWallpaperId;
        private static Shader _interiorObjectHdShader;

        private const string RestaurantChairWood = "page_149_clut_28672";

        // These UV islands cover the six restaurant chairs, including their legs and base.
        private bool TryGetRestaurantChairWood(int index, out Rect island)
        {
            island = default;
            if (interiorId != "Interior_0e_restaurant" || materials == null ||
                index >= materials.Length || !materials[index]) return false;
            switch (materials[index].name)
            {
                case "page_6_clut_29448": island = new Rect(64.5f, 32.5f, 31f, 31f); return true;
                case "page_6_clut_29450": island = new Rect(96.5f, 96.5f, 8f, 31f); return true;
                case "page_6_clut_29507": island = new Rect(192.5f, 103.5f, 31f, 24f); return true;
                case "page_6_clut_29508": island = new Rect(192.5f, 64.5f, 16f, 31f); return true;
                default: return false;
            }
        }

        /// <summary>Room whose HD sheets this one uses: the 9x9 hut is the 8x8 stretched (Tools/build_hut_9x9.py).</summary>
        internal static string ArtRoom(string room) => room == "Interior_2d_monster_hut_9x9" ? "Interior_29_monster_hut_8x8" : room;

        // A streamed object texture of this interior finished downloading: swap only the surfaces using it.
        private void OnStreamedTextureReady(string path)
        {
            if (_holdInteriorFallback || !AssetMode.IsReimagined || _runtimeMaterials == null || _interiorObjectBaseTextures == null ||
                string.IsNullOrEmpty(interiorId)) return;
            if (path == KohFurnitureWoodPath && (_kohFurnitureSurfaces != null || _wallCabinetMaterial))
            {
                if (_kohFurnitureSurfaces != null) ApplyKohFurnitureWood();
                if (_wallCabinetMaterial)
                {
                    var wood = AssetMode.LoadForOwner<Texture2D>(KohFurnitureWoodPath, this);
                    if (wood) _wallCabinetMaterial.SetTexture("_MainTex", wood);
                }
                InteriorObjectStyleRefreshed?.Invoke();
                return;
            }
            string prefix = $"Town/InteriorObjects/{ArtRoom(interiorId)}/";
            if (!path.StartsWith(prefix, System.StringComparison.Ordinal)) return;
            using var scope = StreamedSurfaceMarker.Auto();
            _pendingInteriorSurfaces.Remove(path);
            string textureName = path.Substring(prefix.Length);
            bool changed = false;
            for (int i = 0; i < _runtimeMaterials.Length && i < _interiorObjectBaseTextures.Length; i++)
            {
                if (!_interiorObjectBaseTextures[i]) continue;
                string sheet = TryGetRestaurantChairWood(i, out _) ? RestaurantChairWood : _interiorObjectBaseTextures[i].name;
                if (sheet != textureName) continue;
                ApplyInteriorObjectSurface(i);
                changed = true;
            }
            if (changed) ApplyKohFurnitureWood();
            // Wallpaper is an authored room choice and must keep overriding the base wall crops.
            if (changed && !string.IsNullOrEmpty(_activeHomeWallpaperId)) ApplyHomeWallpaper(_activeHomeWallpaperId);
            if (changed) InteriorObjectStyleRefreshed?.Invoke();
        }

        /// <summary>Returns the captured/base source for a runtime material, even while it displays streamed HD art.</summary>
        internal bool TryGetNativeSurfaceTexture(Material runtimeMaterial, out Texture2D native)
        {
            native = null;
            if (!runtimeMaterial || _runtimeMaterials == null || _interiorObjectBaseTextures == null) return false;
            for (int i = 0; i < _runtimeMaterials.Length && i < _interiorObjectBaseTextures.Length; i++)
            {
                if (_runtimeMaterials[i] != runtimeMaterial || !_interiorObjectBaseTextures[i]) continue;
                native = _interiorObjectBaseTextures[i];
                return true;
            }
            return false;
        }

        private void RefreshInteriorObjectStyle()
        {
            _holdInteriorFallback = false;
            _pendingInteriorSurfaces.Clear();
            if (_mesh && _restaurantTableUv != null)
                _mesh.uv = AssetMode.IsReimagined ? _restaurantTableUv : _restaurantOriginalUv;
            if (_mesh && _ghoshTableStoneUv != null)
                _mesh.uv = AssetMode.IsReimagined ? _ghoshTableStoneUv : _ghoshTableOriginalUv;
            if (_mesh && _genericFurnitureWoodUv != null)
                _mesh.uv = AssetMode.IsReimagined ? _genericFurnitureWoodUv : _genericFurnitureOriginalUv;
            if (_runtimeMaterials == null || _interiorObjectBaseTextures == null) return;
            for (int i = 0; i < _runtimeMaterials.Length; i++)
                ApplyInteriorObjectSurface(i);
            ApplyKohFurnitureWood();
            RefreshIndoorDetails();

            if (!AssetMode.IsReimagined) StreamedTextures.ReleaseOwner(this);

            // Wallpaper is an authored room choice and must continue to override the base wall crops.
            if (!string.IsNullOrEmpty(_activeHomeWallpaperId)) ApplyHomeWallpaper(_activeHomeWallpaperId);
            InteriorObjectStyleRefreshed?.Invoke();
        }

        private void CacheInteriorObjectTextureProperties(int index, Material material)
        {
            if (material == null || _interiorObjectBaseTexturePropertyNames == null ||
                index < 0 || index >= _interiorObjectBaseTexturePropertyNames.Length) return;
            var names = material.GetTexturePropertyNames();
            var values = new Texture[names.Length];
            for (int i = 0; i < names.Length; i++) values[i] = material.GetTexture(names[i]);
            _interiorObjectBaseTexturePropertyNames[index] = names;
            _interiorObjectBaseTexturePropertyValues[index] = values;
        }

        private void SetInteriorObjectNativeShader(int index)
        {
            if (_runtimeMaterials == null || _interiorObjectBaseShaders == null ||
                index < 0 || index >= _runtimeMaterials.Length) return;
            var material = _runtimeMaterials[index];
            var shader = _interiorObjectBaseShaders[index];
            if (material && shader && material.shader != shader) material.shader = shader;
            RestoreInteriorObjectTextureProperties(index, material);
        }

        private void RestoreInteriorObjectTextureProperties(int index, Material material)
        {
            if (!material || _interiorObjectBaseTexturePropertyNames == null ||
                _interiorObjectBaseTexturePropertyValues == null || index < 0 ||
                index >= _interiorObjectBaseTexturePropertyNames.Length) return;
            var names = _interiorObjectBaseTexturePropertyNames[index];
            var values = _interiorObjectBaseTexturePropertyValues[index];
            if (names == null || values == null) return;
            for (int i = 0; i < names.Length && i < values.Length; i++)
                if (material.HasProperty(names[i])) material.SetTexture(names[i], values[i]);
        }

        private void ApplyInteriorObjectSurface(int index)
        {
            if (_runtimeMaterials == null || _interiorObjectBaseTextures == null ||
                index < 0 || index >= _runtimeMaterials.Length || index >= _interiorObjectBaseTextures.Length) return;
            var material = _runtimeMaterials[index];
            var native = _interiorObjectBaseTextures[index];
            if (!material || !native) return;
            bool chair = TryGetRestaurantChairWood(index, out Rect island);
            string sheet = chair ? RestaurantChairWood : native.name;
            var selected = native;
            var crop = HdPageCrops.Whole;
            if (AssetMode.IsReimagined && !string.IsNullOrEmpty(interiorId))
            {
                string path = $"Town/InteriorObjects/{ArtRoom(interiorId)}/{sheet}";
                var replacement = AssetMode.LoadForOwner<Texture2D>(path, this);
                if (replacement && replacement != native && HdPageCrops.TryGet(path, replacement, out crop))
                {
                    selected = replacement;
                    _pendingInteriorSurfaces.Remove(path);
                }
                else if (StreamedTextures.Async && StreamedTextures.Handles(path))
                    _pendingInteriorSurfaces.Add(path);
            }
            bool hasHdReplacement = selected != native;
            Shader targetShader = _interiorObjectBaseShaders != null && index < _interiorObjectBaseShaders.Length
                ? _interiorObjectBaseShaders[index] : null;
            if (hasHdReplacement)
            {
                if (!_interiorObjectHdShader) _interiorObjectHdShader = AssetMode.Load<Shader>("Shaders/InteriorObjectSurface");
                if (_interiorObjectHdShader && _interiorObjectHdShader.isSupported) targetShader = _interiorObjectHdShader;
                else if (crop != HdPageCrops.Whole) // only that shader can read part of a page
                {
                    selected = native;
                    hasHdReplacement = false;
                }
            }
            if (targetShader && material.shader != targetShader) material.shader = targetShader;
            RestoreInteriorObjectTextureProperties(index, material);
            if (material.HasProperty("_MainTex"))
            {
                material.SetTexture("_MainTex", selected);
                if (chair)
                {
                    // Same clean timber as the table aprons. Keep retail UVs until the HD atlas arrives.
                    Vector2 scale = hasHdReplacement
                        ? new Vector2(30f / (4f * island.width), 34f / (4f * island.height)) : Vector2.one;
                    Vector2 offset = hasHdReplacement
                        ? new Vector2(149f, 791f) / 1024f - Vector2.Scale(island.position / 256f, scale)
                        : Vector2.zero;
                    material.SetTextureScale("_MainTex", scale);
                    material.SetTextureOffset("_MainTex", offset);
                }
            }
            else if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", selected);
            ApplyRedPlantSurface(material, native.name);
            ApplyClinicPlantSurface(index, material, native.name);
            if (material.HasProperty(HdPageCrops.Id)) material.SetVector(HdPageCrops.Id, crop); // last: the plant code may change the shader
        }
    }
}
