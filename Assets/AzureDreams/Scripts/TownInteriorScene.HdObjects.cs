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

        private static readonly int RoomGroundDetailId = Shader.PropertyToID("_TownGroundDetail");
        private static readonly int RoomGrassId = Shader.PropertyToID("_TownGrass");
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

        /// <summary>
        /// Rooms whose floor is one continuous painting (InteriorObjectSurface.shader, RoomFloor): the page it comes from,
        /// its cell and kind, the brightness at the back and the front row (square root of the captured green, measured in
        /// Validation/Art70/floorcells.py) and the cell with a painted pool of light, drawn as plain floor.
        /// </summary>
        private bool TryGetRoomFloor(out string page, out Vector4 cell, out Vector4 light, out Vector4 spot)
        {
            spot = Vector4.zero;
            switch (interiorId)
            {
                case "Interior_0f_hospital":
                    page = "page_22_clut_29379"; cell = new Vector4(0, 96, 2, 0);
                    light = new Vector4(9.5f, .32f, 16.5f, .39f); spot = new Vector4(0, 64, 1, 0);
                    return true;
                case "Interior_20_bar":
                    // One shared floor sample across the ten baked palettes. Room lamps supply local contrast.
                    page = "page_22_clut_29316"; cell = new Vector4(32, 0, 2, 0);
                    light = new Vector4(9.5f, .31f, 18.5f, .34f); spot = new Vector4(64, 0, 1, 0);
                    return true;
                case "Interior_0e_restaurant":
                    page = "page_6_clut_29377"; cell = new Vector4(160, 128, 3, 0);
                    light = new Vector4(9.5f, .23f, 17.5f, .63f); spot = new Vector4(224, 128, 1, 0);
                    return true;
                case "Interior_16_general_store":
                    page = "page_22_clut_29579"; cell = new Vector4(160, 96, 2, 0);
                    light = new Vector4(9.5f, .29f, 15.5f, .49f);
                    return true;
                case "Interior_21_rhodes_house":
                    page = "page_22_clut_29443"; cell = new Vector4(64, 0, 4, 0);
                    light = new Vector4(9.5f, .30f, 18.5f, .80f); spot = new Vector4(64, 32, 1, 0);
                    return true;
                case "Interior_24_dr_hal_house":
                    page = "page_22_clut_29380"; cell = new Vector4(160, 128, 2, 0);
                    light = new Vector4(9.5f, .51f, 14.5f, .84f); spot = new Vector4(192, 128, 1, 0);
                    return true;
                case "Interior_18_cherrl_house" or "Interior_19_generic_building" or "Interior_1a_generic_building" or "Interior_1b_generic_building" or
                    "Interior_1c_generic_building" or "Interior_1d_generic_building" or "Interior_22_nico_house" or "Interior_23_generic_house" or
                    "Interior_2c_silver_house":
                    page = "page_22_clut_29380"; cell = new Vector4(160, 128, 2, 0);
                    light = new Vector4(9.5f, .51f, 16.5f, .92f); spot = new Vector4(192, 128, 1, 0);
                    return true;
                case "Interior_07_library":
                    page = "page_22_clut_29064"; cell = new Vector4(32, 160, 2, 0);
                    light = new Vector4(9.5f, .09f, 18.5f, .34f); spot = new Vector4(96, 128, 1, 0);
                    return true;
                case "Interior_13_carpenter":
                    page = "page_22_clut_29450"; cell = new Vector4(32, 0, 5, 0);
                    light = new Vector4(9.5f, .45f, 15.5f, .90f); spot = new Vector4(64, 0, 1, 0);
                    return true;
                case "Interior_11_temple": // spot.w: the lit aisle from the altar to the door, two squares wide
                    page = "page_22_clut_29062"; cell = new Vector4(32, 96, 5, 0);
                    light = new Vector4(9.5f, .13f, 18.5f, .49f); spot = new Vector4(32, 0, 1, 17);
                    return true;
                default:
                    page = null; cell = light = Vector4.zero;
                    return false;
            }
        }

        /// <summary>The same for the pool, where only some pages are ground; cell.w is its height.</summary>
        private bool TryGetPoolGround(string native, out string page, out Vector4 cell, out Vector4 light)
        {
            page = native; cell = light = Vector4.zero;
            if (interiorId is not ("Interior_0d_pool_quest_done" or "Interior_0d_pool_quest_not_done")) return false;
            switch (native)
            {
                case "page_22_clut_28943": // the white paving
                    cell = new Vector4(160, 192, 2, 1f); light = new Vector4(12f, .95f, 32f, .95f);
                    return true;
                case "page_44_clut_32390" when interiorId == "Interior_0d_pool_quest_not_done": // the stagnant water
                    cell = new Vector4(160, 96, 2, .75f); light = new Vector4(18f, .42f, 30f, .42f);
                    return true;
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
                if (_kohFurnitureSurfaces != null) RefreshKohFurnitureWood();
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
                if (sheet != textureName && !(TryGetRoomFloor(out string floorPage, out _, out _, out _) && floorPage == textureName)) continue;
                ApplyInteriorObjectSurface(i);
                changed = true;
            }
            if (changed) RefreshKohFurnitureWood();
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
            _softHeld = true; // once, at the end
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
            ApplyRoundedParts();
            if (_mesh && _clinicLit != null)
                _mesh.SetTriangles(AssetMode.IsReimagined ? _clinicLit : _clinicOriginal, _clinicSurface, false);
            RefreshBarCarpet();
            _softHeld = false;
            SoftenRoom();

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
            if (IsPoolWaterSurface(index))
            {
                // Water, not a painted sheet: it keeps its own shader in both styles.
                if (material.HasProperty("_Crystal")) material.SetFloat("_Crystal", AssetMode.IsReimagined ? .6f : 0f);
                if (_poolBasinMaterial) _poolBasinMaterial.SetFloat("_Mosaic", AssetMode.IsReimagined ? 1f : 0f);
                return;
            }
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
            if (material.HasProperty(RoomGroundDetailId)) // lawn and paving around the room: the town's painted ground
            {
                float ground = AssetMode.IsReimagined && !hasHdReplacement ? TowerGameController.TownGroundLight(native.name) : 0f;
                var meadow = ground > 0f && ground < 15f ? AssetMode.Load<Texture2D>("Town/Vegetation/Meadow") : null;
                if (meadow) material.SetTexture(RoomGrassId, meadow);
                material.SetFloat(RoomGroundDetailId, meadow ? ground : 0f);
            }
            ApplyRedPlantSurface(material, native.name);
            ApplyClinicPlantSurface(index, material, native.name);
            if (material.HasProperty("_FloorPatch"))
            {
                // Lower-left corner of the plain floor on the uncropped 256px page.
                Vector4 patch = interiorId switch
                {
                    "Interior_0f_hospital" => new Vector4(0, 96, 1, 0),
                    "Interior_15_blacksmith" => new Vector4(96, 128, 1, .065f),
                    "Interior_20_bar" => new Vector4(32, 0, 1, .10f),
                    _ => Vector4.zero
                };
                Vector4 tone = Vector4.zero, glow = Vector4.zero, floorCrop = HdPageCrops.Whole;
                if (hasHdReplacement && (TryGetRoomFloor(out string page, out Vector4 cell, out Vector4 light, out Vector4 spot) || TryGetPoolGround(native.name, out page, out cell, out light))
                    && material.GetFloat("_PlantKind") < .5f)
                {
                    string path = $"Town/InteriorObjects/{interiorId}/{page}";
                    var floor = AssetMode.LoadForOwner<Texture2D>(path, this);
                    if (floor && HdPageCrops.TryGet(path, floor, out floorCrop))
                    {
                        material.SetTexture("_PlantAtlas", floor);
                        patch = cell; tone = light; glow = spot;
                    }
                }
                material.SetVector("_FloorPatch", hasHdReplacement ? patch : Vector4.zero);
                material.SetVector("_FloorTone", tone);
                material.SetVector("_FloorGlow", glow);
                material.SetVector("_FloorCrop", floorCrop);
            }
            if (material.HasProperty("_HutFloor"))
                material.SetFloat("_HutFloor", hasHdReplacement && interiorId.Contains("monster_hut") ? 1f : 0f);
            if (material.HasProperty(HdPageCrops.Id)) material.SetVector(HdPageCrops.Id, crop); // last: the plant code may change the shader
        }
    }
}
