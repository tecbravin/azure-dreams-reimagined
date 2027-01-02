using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace AzureDreamsReimagined
{
    // Reimagined: the sun's shadows over the open town and the soft shade of corners, pits and wall feet in the tower,
    // the rooms and the town (Shaders/AzureSun.hlsl). The scenery does not move, so each map is drawn once when a place
    // is built (or its floor changes) and only read afterwards.
    public sealed partial class TowerGameController
    {
        private enum SceneryPlace { None, Town, Room, Tower }

        private const float SunCastLength = 0.9f; // length of a shadow for one unit of height
        private const float DepthTexel = 0.25f, DepthMargin = 3f;
        private const float SunLowest = -8f, SunHighest = 24f;

        private static readonly int SunId = Shader.PropertyToID("_AzureSun");
        private static readonly int SunShadeId = Shader.PropertyToID("_AzureSunShade");
        private static readonly int SunMatrixId = Shader.PropertyToID("_AzureSunMatrix");
        private static readonly int SunTexelId = Shader.PropertyToID("_AzureSunTexel");
        private static readonly int SunMapId = Shader.PropertyToID("_AzureSunMap");
        private static readonly int DepthMapId = Shader.PropertyToID("_AzureDepthMap");
        private static readonly int DepthAreaId = Shader.PropertyToID("_AzureDepthArea");
        private static readonly int AirFocusId = Shader.PropertyToID("_AzureAirFocus");
        private static readonly int AirTintId = Shader.PropertyToID("_AzureAirTint");
        private static readonly int DepthShadeId = Shader.PropertyToID("_AzureDepthShade");
        private static readonly int SceneryTexId = Shader.PropertyToID("_MainTex");
        private static readonly int SceneryCropId = Shader.PropertyToID("_PageCrop");
        private static readonly int HeightCapId = Shader.PropertyToID("_HeightCap");
        private static readonly int BlurStepId = Shader.PropertyToID("_BlurStep");
        private static readonly int BlurSourceId = Shader.PropertyToID("_AzureBlurSource");
        private static readonly int SceneryRawId = Shader.PropertyToID("_AzureSceneryRaw");
        private static readonly int SceneryHalfId = Shader.PropertyToID("_AzureSceneryHalf");

        private RenderTexture _sunMap, _depthMap;
        private Material _sceneryMapMaterial;
        private readonly List<(MeshRenderer renderer, Mesh mesh)> _sceneryCasters = new();
        private readonly List<MeshRenderer> _sceneryScratch = new();
        private SceneryPlace _sceneryPlace;
        private int _sceneryStaleFrame = -1;

        /// <summary>Towards the sun: the same slant for buildings, trees and characters.</summary>
        internal static Vector3 SunDirection => (Vector3.up - Rendering.ActorGroundShadow.LightCast * SunCastLength).normalized;

        /// <summary>The town's sun draws the trees' shadows; without it they keep the soft disc under the crown.</summary>
        private static bool SunAvailable => AssetMode.IsReimagined && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.Shadowmap);

        /// <summary>The scenery changed. Drawn on the next frame, when what was destroyed with the old place is gone.</summary>
        private void MarkSceneryMapsStale() => _sceneryStaleFrame = Time.frameCount;

        private void UpdateSunAndDepth(float dusk)
        {
            var place = !AssetMode.IsReimagined ? SceneryPlace.None : _interior ? SceneryPlace.Room
                : _area == Area.Town ? SceneryPlace.Town : _area == Area.Tower ? SceneryPlace.Tower : SceneryPlace.None;
            if (place != SceneryPlace.None)
            {
                bool entered = place != _sceneryPlace, lost = _depthMap && !_depthMap.IsCreated() || _sunMap && !_sunMap.IsCreated();
                bool changed = _sceneryStaleFrame >= 0 && Time.frameCount > _sceneryStaleFrame;
                if (entered || lost || changed)
                {
                    // On entering, once more on the next frame: the old place is only gone at the end of this one.
                    _sceneryStaleFrame = entered ? Time.frameCount : -1;
                    DrawSceneryMaps(place);
                }
            }
            _sceneryPlace = place;

            bool sun = place == SceneryPlace.Town && _sunMap;
            Vector4 towards = SunDirection;
            towards.w = sun ? 1f : 0f;
            Shader.SetGlobalVector(SunId, towards);
            if (sun)
            {
                var shade = Vector4.Lerp(new Vector4(.60f, .65f, .78f), new Vector4(.60f, .55f, .70f), dusk);
                shade.w = MobileProfile.Active ? 0f : 1f;
                Shader.SetGlobalVector(SunShadeId, shade);
            }
            float strength = !_depthMap ? 0f : place switch
            {
                SceneryPlace.Town => .3f, SceneryPlace.Room => .34f, SceneryPlace.Tower => .46f, _ => 0f
            };
            // Warm/cool and green/magenta balance. Keep Classic and menus neutral.
            Vector2 balance = place switch
            {
                SceneryPlace.Town => new Vector2(.045f + dusk * .055f, .012f),
                SceneryPlace.Room => new Vector2(.055f, -.008f),
                SceneryPlace.Tower when InVolcanicFloor => new Vector2(.115f, -.024f),
                SceneryPlace.Tower when InCrystalFloor => new Vector2(-.105f, .025f),
                SceneryPlace.Tower when InDeepForestFloor => new Vector2(-.028f, .075f),
                SceneryPlace.Tower => new Vector2(-.047f, -.012f),
                _ => Vector2.zero
            };
            // xyz = scattering colour, w = maximum fraction of distant contrast lost.
            Vector4 air = place switch
            {
                SceneryPlace.Town => Vector4.Lerp(new Vector4(.43f,.57f,.70f,.22f), new Vector4(.74f,.42f,.25f,.24f), dusk),
                SceneryPlace.Tower when InVolcanicFloor => new Vector4(.52f,.15f,.065f,.21f),
                SceneryPlace.Tower when InCrystalFloor => new Vector4(.26f,.55f,.72f,.22f),
                SceneryPlace.Tower when InDeepForestFloor => new Vector4(.11f,.32f,.23f,.25f),
                SceneryPlace.Tower => new Vector4(.21f,.25f,.39f,.19f),
                _ => Vector4.zero
            };
            if (_player && air.w > 0f)
            {
                var focus = _player.transform.position;
                Shader.SetGlobalVector(AirFocusId, new Vector4(focus.x, focus.z, place == SceneryPlace.Town ? 3f : 2f,
                    place == SceneryPlace.Town ? 1f / 11f : 1f / 8f));
            }
            else air = Vector4.zero;
            Shader.SetGlobalVector(AirTintId, air);
            Shader.SetGlobalVector(DepthShadeId, new Vector4(strength, place == SceneryPlace.Tower ? 1.4f : 1.2f, balance.x, balance.y));
        }

        private void DrawSceneryMaps(SceneryPlace place)
        {
            if (!_sceneryMapMaterial)
            {
                var shader = AssetMode.LoadLocal<Shader>("Shaders/SceneryMaps");
                if (!shader || !shader.isSupported) return;
                _sceneryMapMaterial = new Material(shader) { name = "Scenery maps" };
            }
            using var commands = new CommandBuffer { name = "Azure scenery maps" };

            if (place == SceneryPlace.Town && SunAvailable)
            {
                CollectSceneryCasters(place, vegetation: true);
                if (!_sunMap)
                {
                    int size = MobileProfile.Active ? 1024 : 2048;
                    _sunMap = new RenderTexture(size, size, 16, RenderTextureFormat.Shadowmap)
                        { name = "Town sun", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                }
                if (!_sunMap.IsCreated()) _sunMap.Create();
                var cast = Rendering.ActorGroundShadow.LightCast * SunCastLength;
                var projection = OverheadProjection(0f, 0f, RetailTownSize, RetailTownSize, SunLowest, SunHighest, cast.x, cast.z);
                commands.SetRenderTarget(_sunMap);
                commands.ClearRenderTarget(true, false, Color.clear);
                commands.SetViewProjectionMatrices(Matrix4x4.identity, projection);
                DrawSceneryCasters(commands, 0);
                Shader.SetGlobalMatrix(SunMatrixId, MapMatrix(projection));
                Shader.SetGlobalVector(SunTexelId, new Vector4(1f / _sunMap.width, 1f / _sunMap.height, 0f, 0f));
                Shader.SetGlobalTexture(SunMapId, _sunMap);
            }
            else if (place != SceneryPlace.Town) ReleaseSceneryMap(ref _sunMap);

            CollectSceneryCasters(place, vegetation: false);
            if (_sceneryCasters.Count == 0) ReleaseSceneryMap(ref _depthMap);
            else DrawDepthMap(commands, place);
            Graphics.ExecuteCommandBuffer(commands);
            _sceneryCasters.Clear();
        }

        private void DrawDepthMap(CommandBuffer commands, SceneryPlace place)
        {
            var whole = _sceneryCasters[0].renderer.bounds;
            foreach (var caster in _sceneryCasters) whole.Encapsulate(caster.renderer.bounds);
            float lowest = whole.min.y - 1f, highest = whole.max.y + 1f;
            if (place == SceneryPlace.Town) // without the desert outside the walls
                whole = new Bounds(new Vector3(RetailTownSize * .5f, 0f, RetailTownSize * .5f), new Vector3(RetailTownSize, 0f, RetailTownSize));
            float x = whole.min.x - DepthMargin, z = whole.min.z - DepthMargin;
            int width = Mathf.Clamp(Mathf.CeilToInt((whole.size.x + 2f * DepthMargin) / DepthTexel), 16, 1024);
            int height = Mathf.Clamp(Mathf.CeilToInt((whole.size.z + 2f * DepthMargin) / DepthTexel), 16, 1024);
            float spanX = width * DepthTexel, spanZ = height * DepthTexel;
            const GraphicsFormatUsage usage = GraphicsFormatUsage.Render | GraphicsFormatUsage.Linear;
            var format = SystemInfo.IsFormatSupported(GraphicsFormat.R16_SFloat, usage) ? GraphicsFormat.R16_SFloat : GraphicsFormat.R16G16B16A16_SFloat;
            // Keep the double-resolution capture single channel. Only filtered maps need contact.
            var filtered = !MobileProfile.Active && SystemInfo.IsFormatSupported(GraphicsFormat.R16G16_SFloat, usage)
                ? GraphicsFormat.R16G16_SFloat : format;
            if (_depthMap && (_depthMap.width != width || _depthMap.height != height || _depthMap.graphicsFormat != filtered)) ReleaseSceneryMap(ref _depthMap);
            if (!_depthMap)
                _depthMap = new RenderTexture(width, height, 0, filtered) { name = "Scenery depth", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            if (!_depthMap.IsCreated()) _depthMap.Create();

            // Outside a room there is wall, whose drawn planes have no top; round the tower there is nothing.
            float outside = place == SceneryPlace.Room ? 2.5f : place == SceneryPlace.Tower ? lowest : 0f;
            _sceneryMapMaterial.SetFloat(HeightCapId, place == SceneryPlace.Tower ? 1000f : 2.5f);
            commands.GetTemporaryRT(SceneryRawId, new RenderTextureDescriptor(width * 2, height * 2, format, 24), FilterMode.Bilinear);
            commands.GetTemporaryRT(SceneryHalfId, new RenderTextureDescriptor(width, height, filtered, 0), FilterMode.Bilinear);
            commands.SetRenderTarget(SceneryRawId);
            commands.ClearRenderTarget(true, true, new Color(outside, outside, outside, outside));
            commands.SetViewProjectionMatrices(Matrix4x4.identity, OverheadProjection(x, z, spanX, spanZ, lowest, highest, 0f, 0f));
            DrawSceneryCasters(commands, 1);
            BlurSceneryMap(commands, SceneryRawId, SceneryHalfId, new Vector4(1.25f / width, 0f, 1f, filtered == GraphicsFormat.R16_SFloat ? 1f : 0f));
            BlurSceneryMap(commands, SceneryHalfId, _depthMap, new Vector4(0f, 1.25f / height, 0f, filtered == GraphicsFormat.R16_SFloat ? 1f : 0f));
            commands.ReleaseTemporaryRT(SceneryRawId);
            commands.ReleaseTemporaryRT(SceneryHalfId);
            Shader.SetGlobalVector(DepthAreaId, new Vector4(1f / spanX, 1f / spanZ, -x / spanX, -z / spanZ));
            Shader.SetGlobalFloat("_AzureContactWeight", filtered == GraphicsFormat.R16_SFloat ? 0f : .34f);
            Shader.SetGlobalTexture(DepthMapId, _depthMap);
        }

        private void BlurSceneryMap(CommandBuffer commands, RenderTargetIdentifier from, RenderTargetIdentifier to, Vector4 step)
        {
            commands.SetGlobalVector(BlurStepId, step);
            commands.SetGlobalTexture(BlurSourceId, from);
            commands.SetRenderTarget(to);
            commands.DrawProcedural(Matrix4x4.identity, _sceneryMapMaterial, 2, MeshTopology.Triangles, 3);
        }

        // Straight down over x, z; a point is pushed sideways by its height, so everything on one sun ray falls together.
        private static Matrix4x4 OverheadProjection(float x, float z, float spanX, float spanZ, float lowest, float highest, float castX, float castZ)
        {
            var m = Matrix4x4.zero;
            m.m00 = 2f / spanX; m.m01 = 2f * castX / spanX; m.m03 = -2f * x / spanX - 1f;
            m.m12 = 2f / spanZ; m.m11 = 2f * castZ / spanZ; m.m13 = -2f * z / spanZ - 1f;
            m.m21 = -2f / (highest - lowest); m.m23 = (highest + lowest) / (highest - lowest); // the highest is the nearest
            m.m33 = 1f;
            return m;
        }

        private static Matrix4x4 MapMatrix(Matrix4x4 projection)
        {
            if (SystemInfo.usesReversedZBuffer) projection.SetRow(2, -projection.GetRow(2));
            var half = Matrix4x4.identity;
            half.m00 = half.m11 = half.m22 = half.m03 = half.m13 = half.m23 = .5f;
            return half * projection;
        }

        // Still scenery only: what turns, opens or can be carried keeps its own contact shadow.
        private void CollectSceneryCasters(SceneryPlace place, bool vegetation)
        {
            _sceneryCasters.Clear();
            _sceneryScratch.Clear();
            if (place == SceneryPlace.Tower)
            {
                if (_managedFloorMesh) _managedFloorMesh.GetComponentsInChildren(_sceneryScratch);
            }
            else if (place == SceneryPlace.Room) _interior.GetComponentsInChildren(_sceneryScratch);
            else GetComponentsInChildren(_sceneryScratch);
            foreach (var renderer in _sceneryScratch)
            {
                if (!renderer.enabled || !renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
                var material = renderer.sharedMaterial;
                string shader = material && material.shader ? material.shader.name : "";
                if (shader is "AzureDreams/TownNaturalSurface" or "AzureDreams/TownDetail")
                {
                    if (!vegetation || material.name == "HD meadow") continue; // grass blades cast nothing worth the texels
                }
                else if (shader is not ("AzureDreams/TownCaptured" or "AzureDreams/RetailTowerTile" or "AzureDreams/InteriorObjectSurface"
                    or "AzureDreams/TownWater")) continue;
                if (renderer.GetComponentInParent<TownWindmillRotor>() || renderer.GetComponentInParent<TownPotView>() ||
                    renderer.GetComponentInParent<TownHouseDoor>() || filter.sharedMesh.name.StartsWith("Restaurant pig")) continue;
                _sceneryCasters.Add((renderer, filter.sharedMesh));
            }
            _sceneryScratch.Clear();
        }

        private void DrawSceneryCasters(CommandBuffer commands, int pass)
        {
            var given = new MaterialPropertyBlock();
            var own = new MaterialPropertyBlock();
            var materials = new List<Material>();
            foreach (var (renderer, mesh) in _sceneryCasters)
            {
                renderer.GetSharedMaterials(materials);
                var matrix = renderer.localToWorldMatrix;
                bool blocks = renderer.HasPropertyBlock();
                for (int sub = 0; sub < Mathf.Min(materials.Count, mesh.subMeshCount); sub++)
                {
                    var material = materials[sub];
                    if (!material || material.renderQueue > (int)RenderQueue.GeometryLast || mesh.GetIndexCount(sub) == 0) continue;
                    if (material.HasProperty("_KeySheetBackground") && material.GetFloat("_KeySheetBackground") > .5f) continue;
                    var texture = material.HasProperty(SceneryTexId) ? material.GetTexture(SceneryTexId) : null;
                    var crop = material.HasProperty(SceneryCropId) ? material.GetVector(SceneryCropId) : new Vector4(1f, 1f, 0f, 0f);
                    if (blocks)
                    {
                        renderer.GetPropertyBlock(own, sub);
                        if (own.isEmpty) renderer.GetPropertyBlock(own);
                        if (own.HasTexture(SceneryTexId) && own.GetTexture(SceneryTexId)) texture = own.GetTexture(SceneryTexId);
                        if (own.HasVector(SceneryCropId)) crop = own.GetVector(SceneryCropId);
                    }
                    given.SetTexture(SceneryTexId, texture ? texture : Texture2D.whiteTexture);
                    given.SetVector(SceneryCropId, crop);
                    commands.DrawMesh(mesh, matrix, _sceneryMapMaterial, sub, pass, given);
                }
            }
        }

        private static void ReleaseSceneryMap(ref RenderTexture map)
        {
            if (!map) return;
            map.Release();
            if (Application.isPlaying) Destroy(map); else DestroyImmediate(map);
            map = null;
        }

        private void ReleaseSunAndDepth()
        {
            Shader.SetGlobalVector(SunId, Vector4.zero);
            Shader.SetGlobalVector(AirTintId, Vector4.zero);
            Shader.SetGlobalVector(DepthShadeId, Vector4.zero);
            ReleaseSceneryMap(ref _sunMap);
            ReleaseSceneryMap(ref _depthMap);
            _sceneryPlace = SceneryPlace.None;
            if (!_sceneryMapMaterial) return;
            if (Application.isPlaying) Destroy(_sceneryMapMaterial); else DestroyImmediate(_sceneryMapMaterial);
            _sceneryMapMaterial = null;
        }
    }
}
