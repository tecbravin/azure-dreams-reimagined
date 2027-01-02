using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AzureDreamsReimagined
{
    // Captured geometry, not a guessed room layout. Navigation is a sampled floor mask.
    [ExecuteAlways]
    public sealed partial class TownInteriorScene : MonoBehaviour
    {
        private const string KohHouseLevelOneId = "Interior_01_koh_house_1";
        // The first captured house uses the PS1 coordinate frame, whose X axis
        // is opposite to the town/interior frame used by the player controller.
        // Keep the correction here so mesh, residents and collision footprints
        // share one authoritative conversion.
        private const float KohHouseLevelOneMirrorAxisX = 16f;
        [Serializable] public sealed class Surface { public int[] triangles; }
        [Serializable] public sealed class Geometry
        { public Vector3[] vertices; public Vector2[] uv; public Surface[] surfaces; }
        // Little-endian AZG1. The source JSON remains usable in the Editor and older packs.
        private const int GeometryMagic = 0x31475A41;

#if UNITY_EDITOR
        public static byte[] PackGeometry(string json)
        {
            var data = JsonUtility.FromJson<Geometry>(json);
            int count = data.vertices.Length;
            if (data.uv.Length != count) throw new InvalidDataException("Interior UV count mismatch");
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(GeometryMagic);
            writer.Write(count);
            writer.Write(data.surfaces.Length);
            foreach (var v in data.vertices) { writer.Write(v.x); writer.Write(v.y); writer.Write(v.z); }
            foreach (var uv in data.uv) { writer.Write(uv.x); writer.Write(uv.y); }
            foreach (var surface in data.surfaces)
            {
                writer.Write(surface.triangles.Length);
                foreach (int index in surface.triangles)
                {
                    if ((uint)index >= count) throw new InvalidDataException("Interior vertex index out of range");
                    if (count <= 65536) writer.Write((ushort)index);
                    else writer.Write(index);
                }
            }
            return stream.ToArray();
        }
#endif

        public static Geometry ReadGeometry(TextAsset asset)
        {
            var header = asset.GetData<byte>();
            if (header.Length < 4 || header[0] != 'A' || header[1] != 'Z' || header[2] != 'G')
                return JsonUtility.FromJson<Geometry>(asset.text);
            using var stream = new MemoryStream(asset.bytes, false);
            using var reader = new BinaryReader(stream);
            if (reader.ReadInt32() != GeometryMagic) throw new InvalidDataException("Unknown interior format");
            int count = reader.ReadInt32(), parts = reader.ReadInt32();
            if (count < 0 || parts < 0 || 20L * count + 4L * parts > stream.Length - stream.Position)
                throw new InvalidDataException("Invalid interior header");
            var data = new Geometry { vertices = new Vector3[count], uv = new Vector2[count], surfaces = new Surface[parts] };
            for (int i = 0; i < count; i++)
                data.vertices[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            for (int i = 0; i < count; i++)
                data.uv[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            for (int i = 0; i < parts; i++)
            {
                int length = reader.ReadInt32();
                if (length < 0 || length % 3 != 0 || length > (stream.Length - stream.Position) / (count <= 65536 ? 2 : 4))
                    throw new InvalidDataException("Invalid interior triangles");
                var indices = new int[length];
                for (int j = 0; j < length; j++)
                {
                    int index = count <= 65536 ? reader.ReadUInt16() : reader.ReadInt32();
                    if ((uint)index >= count) throw new InvalidDataException("Invalid interior index");
                    indices[j] = index;
                }
                data.surfaces[i] = new Surface { triangles = indices };
            }
            return data;
        }

        [Serializable] public struct FurnitureSurface
        {
            public Rect footprint;
            public float top;
        }
        public string interiorId;
        public string displayName;
        public TextAsset geometry;
        public TextAsset heights;
        public Material[] materials;
        [SerializeField] private Texture2D[] surfaceTextures;
        [SerializeField] private Shader surfaceShader;
        public Vector3 entryPosition;
        public bool useArrivalPosition;
        public Vector3 arrivalPosition;
        public GameObject[] residentPrefabs;
        [Tooltip("Optional floor cell for each resident prefab, in the same order.")]
        public Vector2Int[] residentCells;
        [Tooltip("Optional world-space offsets from the floor of each authored resident cell.")]
        public Vector3[] residentOffsets;
        [Tooltip("Solid furniture footprints in interior X/Z coordinates.")]
        public Rect[] furnitureFootprints;
        [Tooltip("Jumpable furniture footprints and their top Y coordinates.")]
        public FurnitureSurface[] furnitureSurfaces;
        private readonly List<FurnitureSurface> _capturedFurniture=new();
        // Non-allocating views for per-frame callers (ActorSpriteDepth): iterate both,
        // instead of the yield-based FurnitureSurfaces(), which allocates every call.
        internal FurnitureSurface[] AuthoredFurnitureSurfaces => furnitureSurfaces;
        internal List<FurnitureSurface> CapturedFurnitureSurfaces => _capturedFurniture;
        internal int FurnitureDepthVersion { get; private set; }
        internal void InvalidateFurnitureDepth() => FurnitureDepthVersion++;
        private void OnValidate() => InvalidateFurnitureDepth();
        internal IEnumerable<FurnitureSurface> FurnitureSurfaces()
        {
            if(furnitureSurfaces!=null) foreach(var surface in furnitureSurfaces) yield return surface;
            foreach(var surface in _capturedFurniture) yield return surface;
        }

        private void RecoverFurnitureSurfaces(Geometry data)
        {
            InvalidateFurnitureDepth();
            _capturedFurniture.Clear();
            _planterTiles.Clear();
            if(data?.vertices==null || data.surfaces==null || !heights) return;
            CachePlanterTiles(data);
            var ground=heights.bytes;
            if(ground.Length<128*128*2) return;
            // These dedicated cards overhang the pot tile. They are visual only.
            int leaves = IndoorLeafSurface;
            bool petals = interiorId != ClinicOneInteriorId && interiorId != KohHouseLevelOneId;
            for (int sub = 0; sub < data.surfaces.Length; sub++)
            {
                if (_planterTiles.Count > 0 && (sub == leaves || (petals && sub == leaves - 1))) continue;
                var triangles=data.surfaces[sub].triangles;
                if(triangles==null) continue;
                for(int i=0;i+2<triangles.Length;i+=3)
                {
                    var a=data.vertices[triangles[i]];var b=data.vertices[triangles[i+1]];var c=data.vertices[triangles[i+2]];
                    if(a.y<.2f || a.y>2.5f || Mathf.Abs(a.y-b.y)>.001f || Mathf.Abs(a.y-c.y)>.001f) continue;
                    float minX=Mathf.Min(a.x,b.x,c.x),maxX=Mathf.Max(a.x,b.x,c.x);
                    float minZ=Mathf.Min(a.z,b.z,c.z),maxZ=Mathf.Max(a.z,b.z,c.z);
                    if(maxX-minX<.02f || maxZ-minZ<.02f) continue;
                    int x=Mathf.FloorToInt((minX+maxX)*.5f),z=Mathf.FloorToInt((minZ+maxZ)*.5f);
                    if(x<0 || z<0 || x>=128 || z>=128) continue;
                    int index=(z*128+x)*2;float floor=unchecked((short)(ground[index]|ground[index+1]<<8))/256f;
                    // Keep the native walkable floor/stairs. Recover only raised
                    // horizontal furniture missing from the coarse navigation map.
                    if(floor<=-127f || a.y-floor<.2f) continue;
                    var bounds=Rect.MinMaxRect(minX,minZ,maxX,maxZ);
                    bool duplicate=false;
                    foreach(var existing in FurnitureSurfaces())
                        if(Mathf.Abs(existing.top-a.y)<.01f && existing.footprint.xMin<=minX+.001f && existing.footprint.xMax>=maxX-.001f &&
                            existing.footprint.yMin<=minZ+.001f && existing.footprint.yMax>=maxZ-.001f){duplicate=true;break;}
                    if(!duplicate) _capturedFurniture.Add(new FurnitureSurface{footprint=bounds,top=a.y});
                }
            }
        }

        private Mesh _mesh;
        private Vector2[] _restaurantOriginalUv, _restaurantTableUv;

        private void PrepareRestaurantTableUv(Geometry data)
        {
            if (interiorId != "Interior_0e_restaurant") return;
            _restaurantOriginalUv = data.uv;
            _restaurantTableUv = (Vector2[])data.uv.Clone();
            // The two dining tables share a captured atlas with the kitchen cabinets.
            // Sample the plain inset of the wood panel only on the tables' aprons and legs.
            for (int s = 0; s < data.surfaces.Length; s++)
            {
                if (!materials[s] || materials[s].name != "page_149_clut_28672") continue;
                foreach (int index in data.surfaces[s].triangles)
                {
                    Vector3 p = data.vertices[index];
                    Vector2 uv = data.uv[index] * 256f;
                    if (p.z < 13f || p.z > 16f || p.y > .751f ||
                        !(p.x >= 11f && p.x <= 17f || p.x >= 19f && p.x <= 25f) ||
                        uv.x < 32f || uv.x > 64f || uv.y < 192f || uv.y > 224f) continue;
                    _restaurantTableUv[index] = new Vector2(
                        Mathf.Lerp(149f, 179f, (uv.x - 32f) / 32f),
                        Mathf.Lerp(791f, 825f, (uv.y - 192f) / 32f)) / 1024f;
                }
            }
        }
        private int _fortuneGlowSurface = -1, _fortuneGlowSource = -1;

        internal static void StraightenFortuneBalcony(Geometry data)
        {
            if (data?.vertices == null || data.uv == null || data.surfaces == null || data.surfaces.Length <= 4) return;
            var surface = data.surfaces[4];
            var triangles = surface?.triangles;
            if (triangles == null || triangles.Length < 6) return;

            float frontZ = 12.249984f;
            for (int i = 0; i < data.vertices.Length; i++)
            {
                Vector3 v = data.vertices[i];
                if (Mathf.Abs(v.x - 14f) < .001f && v.y > 4.7f && v.y < 4.8f && v.z > 12.2f && v.z < 12.3f)
                {
                    frontZ = v.z;
                    break;
                }
            }

            var kept = new List<int>(triangles.Length);
            bool changed = false;
            for (int i = 0; i + 5 < triangles.Length; i += 6)
            {
                bool inOverhang = true;
                float minX = float.MaxValue, minY = float.MaxValue, maxY = float.MinValue, maxZ = float.MinValue;
                for (int j = 0; j < 6; j++)
                {
                    Vector3 p = data.vertices[triangles[i + j]];
                    if (p.x < 13.999f || p.x > 18.001f || p.y < 3.999f || p.y > 4.751f || p.z < 11.999f || p.z > 13.001f)
                    {
                        inOverhang = false;
                        break;
                    }
                    if (p.x < minX) minX = p.x;
                    if (p.y < minY) minY = p.y;
                    if (p.y > maxY) maxY = p.y;
                    if (p.z > maxZ) maxZ = p.z;
                }

                if (!inOverhang || maxZ <= 12.26f)
                {
                    for (int j = 0; j < 6; j++) kept.Add(triangles[i + j]);
                    continue;
                }

                changed = true;
                // Owner request: keep the upper balcony straight above Shiela (x14..18) instead of jutting to z13.
                if (maxY - minY < .001f && minY < 4.1f) continue;

                bool topFace = maxY - minY < .001f;
                bool frontFace = !topFace && maxZ > 12.87f;
                for (int j = 0; j < 6; j++)
                {
                    int idx = triangles[i + j];
                    kept.Add(idx);
                    bool seen = false;
                    for (int k = 0; k < j; k++)
                        if (triangles[i + k] == idx) { seen = true; break; }
                    if (seen) continue;

                    Vector3 p = data.vertices[idx];
                    if (topFace)
                    {
                        bool isFrontEdge = (p.x > 14.5f && p.x < 17.5f) ? p.z > 12.87f : p.z > 12.12f;
                        p.z = isFrontEdge ? frontZ : 12f;
                        data.vertices[idx] = p;
                        data.uv[idx] = new Vector2(
                            p.x < minX + .5f ? 64.5f / 256f : 95.5f / 256f,
                            isFrontEdge ? 40.5f / 256f : 47.5f / 256f);
                    }
                    else
                    {
                        p.z = frontFace ? frontZ : 12f;
                        data.vertices[idx] = p;
                    }
                }
            }

            if (changed)
            {
                for (int rem = (triangles.Length / 6) * 6; rem < triangles.Length; rem++)
                    kept.Add(triangles[rem]);
                surface.triangles = kept.ToArray();
            }
        }

        private void SeparateFortuneLampGlow(Geometry data)
        {
            _fortuneGlowSurface = _fortuneGlowSource = -1;
            if (interiorId != "Interior_17_fortune_house") return;
            for (int s = 0; s < data.surfaces.Length; s++)
            {
                if (materials == null || s >= materials.Length || !materials[s] || materials[s].name != "page_181_clut_28800") continue;
                // This captured material contains only the four orange glow cards
                // and the two slanted window-light covers (20 triangles total).
                // Keep the chandelier, window lattice and room structure in their
                // own opaque surfaces; the owner requested these cards removed.
                data.surfaces[s].triangles = Array.Empty<int>();
                return;
            }
        }
        private Material[] _runtimeMaterials;

        internal bool UsesMirroredCoordinateFrame => interiorId == KohHouseLevelOneId;

        internal Vector3 MapLayoutPosition(Vector3 position)
        {
            if (UsesMirroredCoordinateFrame) position.x = 2f * KohHouseLevelOneMirrorAxisX - position.x;
            return position;
        }

        internal Vector2Int MapLayoutCell(Vector2Int cell)
        {
            if (UsesMirroredCoordinateFrame) cell.x = Mathf.RoundToInt(2f * KohHouseLevelOneMirrorAxisX) - cell.x;
            return cell;
        }

        internal Rect MapLayoutFootprint(Rect footprint)
        {
            if (!UsesMirroredCoordinateFrame) return footprint;
            return Rect.MinMaxRect(
                2f * KohHouseLevelOneMirrorAxisX - footprint.xMax, footprint.yMin,
                2f * KohHouseLevelOneMirrorAxisX - footprint.xMin, footprint.yMax);
        }

        internal IEnumerable<Rect> CollisionFootprints()
        {
            if (furnitureFootprints == null) yield break;
            foreach (var footprint in furnitureFootprints) yield return MapLayoutFootprint(footprint);
        }

        private static Shader s_capturedFallbackShader, s_townWaterShader, s_fusionGlowShader;
        private static bool s_fallbackSearched, s_waterSearched, s_fusionSearched;

        private static Shader FindCapturedFallbackShader(Shader preferred)
        {
            // Captured interior surfaces use opaque, per-surface texture crops.
            // An alpha-test shader can discard the whole surface when an import
            // or platform alpha channel is absent, leaving the room white/empty.
            if (preferred && preferred.isSupported) return preferred;
            if (s_fallbackSearched && s_capturedFallbackShader) return s_capturedFallbackShader;
            s_fallbackSearched = true;

            var shader = Shader.Find("AzureDreams/TownInteriorUnlit");
            if (shader && shader.isSupported) return s_capturedFallbackShader = shader;

            shader = Shader.Find("Unlit/Texture");
            if (shader && shader.isSupported) return s_capturedFallbackShader = shader;

            shader = Shader.Find("AzureDreams/TownCaptured");
            return s_capturedFallbackShader = shader && shader.isSupported ? shader : null;
        }

        internal float FurnitureTop(Vector3 position, float radius)
        {
            position = MapLayoutPosition(position);
            float top = float.NegativeInfinity;
            foreach (var surface in FurnitureSurfaces())
            {
                var bounds = surface.footprint;
                if (position.x > bounds.xMin - radius && position.x < bounds.xMax + radius &&
                    position.z > bounds.yMin - radius && position.z < bounds.yMax + radius &&
                    !(surface.top <= 1.51f && IsPlanterPiece(bounds)))
                    top = Mathf.Max(top, surface.top);
            }
            return top;
        }

        /// <summary>
        /// General Store wallpapers. Like the original (scene_load_variant_texture_set) they swap the wall
        /// palettes of the first and third house; the original loads a single texture set for the second
        /// house, so its walls never change. Textures: Tools/extract_koh_home_goods.py.
        /// </summary>
        internal void ApplyHomeWallpaper(string wallpaperId)
        {
            if (_runtimeMaterials == null) return;
            _activeHomeWallpaperId = wallpaperId;
            string house = interiorId switch
            {
                KohHouseLevelOneId => "h1",
                "Interior_03_koh_house_3" => "h3",
                _ => null
            };
            if (house == null) return;
            int paper = wallpaperId switch { "wallpaper_1" => 1, "wallpaper_2" => 2, "wallpaper_3" => 3, _ => 0 };
            for (int i = 0; i < _runtimeMaterials.Length; i++)
            {
                var material = _runtimeMaterials[i];
                var source = materials != null && i < materials.Length ? materials[i] : null;
                if (!material || !source) continue;
                Texture texture = paper > 0 ? AssetMode.Load<Texture2D>($"Town/Home/Wallpaper/{house}_wp{paper}/{source.name}") : null;
                if (texture)
                {
                    SetInteriorObjectNativeShader(i);
                    if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
                    else if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
                }
                else ApplyInteriorObjectSurface(i);
            }
        }

        internal void RefreshActiveHomeWallpaper()
        {
            if (!string.IsNullOrEmpty(_activeHomeWallpaperId)) ApplyHomeWallpaper(_activeHomeWallpaperId);
        }

        private int[][] _capturedTriangles;
        private List<int[]> _lastHiddenGroups;

        private static List<int> FilterHiddenTriangles(int[] source, List<HashSet<int>> hidden)
        {
            var kept = new List<int>(source?.Length ?? 0);
            if (source == null) return kept;
            for (int t = 0; t + 2 < source.Length; t += 3)
            {
                bool replaced = false;
                foreach (var set in hidden)
                    if (set.Contains(source[t]) && set.Contains(source[t + 1]) && set.Contains(source[t + 2]))
                    { replaced = true; break; }
                if (replaced) continue;
                kept.Add(source[t]); kept.Add(source[t + 1]); kept.Add(source[t + 2]);
            }
            return kept;
        }

        private void RemoveKohHouseBathroomDoorBacking(Geometry data)
        {
            if (data?.surfaces == null || data.vertices == null || data.surfaces.Length <= 6) return;

            // In the captured level-one house, the bathroom door panel (surface 6,
            // page_149_clut_28800) is exactly coplanar with four wall triangles in
            // surface 3 (page_22_clut_29192). The wall triangles cover the same
            // 1x2-unit rectangle at x=23, z=13..14, y=0..2 in source coordinates.
            // Keep the door panel and remove only its hidden backing to prevent
            // camera-dependent z-fighting. Run before the house's X mirror below.
            if (data.surfaces[3].triangles == null || data.surfaces[6].triangles == null) return;
            if (materials == null || materials.Length <= 6 || !materials[3] || !materials[6] ||
                materials[3].name != "page_22_clut_29192" || materials[6].name != "page_149_clut_28800") return;

            var kept = new List<int>(data.surfaces[3].triangles.Length);
            int[] triangles = data.surfaces[3].triangles;
            for (int i = 0; i + 2 < triangles.Length; i += 3)
            {
                bool behindBathroomDoor = true;
                for (int corner = 0; corner < 3; corner++)
                {
                    Vector3 vertex = data.vertices[triangles[i + corner]];
                    if (Mathf.Abs(vertex.x - 23f) > .001f ||
                        vertex.y < -.001f || vertex.y > 2.001f ||
                        vertex.z < 12.999f || vertex.z > 14.001f)
                    {
                        behindBathroomDoor = false;
                        break;
                    }
                }

                if (behindBathroomDoor) continue;
                kept.Add(triangles[i]);
                kept.Add(triangles[i + 1]);
                kept.Add(triangles[i + 2]);
            }

            data.surfaces[3].triangles = kept.ToArray();
        }

        /// <summary>
        /// Hides room cells that a purchase replaces (beds and Carpet 3 are map cells in the original):
        /// every captured triangle whose three vertices belong to one of the groups.
        /// </summary>
        internal void HideCapturedVertices(List<int[]> groups)
        {
            _lastHiddenGroups = groups;
            if (!_mesh || groups == null) return;
            if (_capturedTriangles == null)
            {
                _capturedTriangles = new int[_mesh.subMeshCount][];
                for (int s = 0; s < _capturedTriangles.Length; s++)
                {
                    int[] orig = null;
                    foreach (var part in _indoorFaces) if (part.surface == s) { orig = part.original; break; }
                    _capturedTriangles[s] = orig ?? _mesh.GetTriangles(s);
                }
            }
            var hidden = new List<HashSet<int>>();
            foreach (var group in groups)
                if (group != null) hidden.Add(new HashSet<int>(group));
            for (int s = 0; s < _capturedTriangles.Length; s++)
            {
                int faceIndex = -1;
                for (int f = 0; f < _indoorFaces.Count; f++)
                    if (_indoorFaces[f].surface == s) { faceIndex = f; break; }
                if (faceIndex >= 0)
                {
                    var part = _indoorFaces[faceIndex];
                    _mesh.SetTriangles(FilterHiddenTriangles(_indoorHd ? part.trimmed : part.original, hidden), s, false);
                    continue;
                }
                _mesh.SetTriangles(FilterHiddenTriangles(_capturedTriangles[s], hidden), s, false);
            }
            SoftenRoom();
        }

        private const HideFlags GeneratedGeometryFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;

        internal static readonly int FaceSideId = Shader.PropertyToID("_FaceSide");

        /// <summary>Which way the normals of a captured mesh point: +1 to the side the PS1 drew, -1 away from it.
        /// The floors tell, they are only ever seen from above. See CapturedFaces.hlsl.</summary>
        internal static float CapturedFaceSide(Mesh mesh)
        {
            var normals = mesh.normals;
            var vertices = mesh.vertices;
            var triangles = mesh.triangles;
            int up = 0, down = 0, shared = 0;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                var a = vertices[triangles[i]];
                var face = Vector3.Cross(vertices[triangles[i + 1]] - a, vertices[triangles[i + 2]] - a);
                if (face.sqrMagnitude < 1e-8f) continue;
                face.Normalize();
                if (face.y > .95f) up++;
                else if (face.y < -.95f) down++;
                // Corners shared by faces of different directions carry a mixed normal and could push the wrong one.
                if (Vector3.Dot(normals[triangles[i]], face) < .3f || Vector3.Dot(normals[triangles[i + 1]], face) < .3f ||
                    Vector3.Dot(normals[triangles[i + 2]], face) < .3f) shared++;
            }
            return up == down || shared * 100 > triangles.Length / 3 ? 0f : up > down ? 1f : -1f;
        }

        private int[] _clinicOriginal, _clinicLit;
        private int _clinicSurface;

        // Copy the captured wall fixtures on page_21_clut_29134, retaining the atlas UVs.
        private void PrepareClinicLamps(Geometry data)
        {
            bool large = interiorId == "Interior_10_hospital_2";
            if (!large && interiorId != "Interior_0f_hospital") return;
            _clinicSurface = large ? 12 : 9;
            _clinicOriginal = data.surfaces[_clinicSurface].triangles;
            var indices = new List<int>(_clinicOriginal);
            var vertices = new List<Vector3>(data.vertices);
            var uv = new List<Vector2>(data.uv);
            for (int i = 0; i < _clinicOriginal.Length; i += 3)
            {
                bool left = data.vertices[_clinicOriginal[i]].x < 10f;
                bool InLamp(Vector3 v) => v.y >= (large ? 3.7f : 2.95f) && Mathf.Abs(v.z - 10.5f) < .3f &&
                    Mathf.Abs(v.x - (left ? 9f : large ? 30f : 18f)) < .8f;
                if (!InLamp(data.vertices[_clinicOriginal[i]]) || !InLamp(data.vertices[_clinicOriginal[i+1]]) ||
                    !InLamp(data.vertices[_clinicOriginal[i+2]])) continue;
                Copy(large ? 7f : 4f);
                if (large || !left) Copy(2f);

                void Copy(float dz)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        int source = _clinicOriginal[i+k];
                        indices.Add(vertices.Count);
                        vertices.Add(data.vertices[source] + Vector3.forward * dz);
                        uv.Add(data.uv[source]);
                    }
                }
            }
            data.vertices = vertices.ToArray();
            data.uv = uv.ToArray();
            _clinicLit = indices.ToArray();
            data.surfaces[_clinicSurface].triangles = _clinicLit;
        }

        private void OnEnable()
        {
            if (_mesh || !geometry) return;
            var data = TownInteriorScene.ReadGeometry(geometry);
            if (interiorId == "Interior_17_fortune_house") StraightenFortuneBalcony(data);
            RecoverFurnitureSurfaces(data);
            if (interiorId == KohHouseLevelOneId) RemoveKohHouseBathroomDoorBacking(data);
            if (UsesMirroredCoordinateFrame && data.vertices != null)
                for (int i = 0; i < data.vertices.Length; i++)
                    data.vertices[i] = MapLayoutPosition(data.vertices[i]);
            PrepareClinicLamps(data);
            PrepareRoundedParts(data);
            PreparePoolGeometry(data);
            SeparateFortuneLampGlow(data);
            PrepareRestaurantTableUv(data);
            PrepareGhoshTableStoneUv(data);
            PrepareGenericFurnitureUv(data);
            PrepareKohFurnitureUv(data);
            _mesh = new Mesh
            {
                name = displayName,
                indexFormat = UnityEngine.Rendering.IndexFormat.UInt32,
                hideFlags = GeneratedGeometryFlags
            };
            _mesh.vertices = data.vertices; _mesh.uv = data.uv;
            _mesh.subMeshCount = data.surfaces.Length;
            for (int i = 0; i < data.surfaces.Length; i++) _mesh.SetTriangles(data.surfaces[i].triangles, i, false);
            _mesh.RecalculateBounds(); _mesh.RecalculateNormals();
            float faceSide = CapturedFaceSide(_mesh);
            FinishRoundedParts();
            if (!TryGetComponent<MeshFilter>(out var filter))
            {
                filter = gameObject.AddComponent<MeshFilter>();
                filter.hideFlags = GeneratedGeometryFlags;
            }
            if (!TryGetComponent<MeshRenderer>(out var renderer))
            {
                renderer = gameObject.AddComponent<MeshRenderer>();
                renderer.hideFlags = GeneratedGeometryFlags;
            }
            filter.sharedMesh = _mesh;
            var assigned = new Material[_mesh.subMeshCount];
            _runtimeMaterials = new Material[assigned.Length];
            _interiorObjectBaseTextures = new Texture2D[assigned.Length];
            _interiorObjectBaseShaders = new Shader[assigned.Length];
            _interiorObjectBaseTexturePropertyNames = new string[assigned.Length][];
            _interiorObjectBaseTexturePropertyValues = new Texture[assigned.Length][];
            for (int i = 0; i < assigned.Length; i++)
            {
                int sourceIndex = i == _fortuneGlowSurface ? _fortuneGlowSource : i;
                var source = materials != null && sourceIndex < materials.Length ? materials[sourceIndex] : null;
                // Use an opaque unlit shader for the captured mesh. These
                // surface textures are already individual crops; alpha testing
                // can make them disappear on platforms that import no alpha.
                var shader = FindCapturedFallbackShader(surfaceShader);
                // Retail glow cards use additive black, not an opaque black backdrop.
                if (i == _fortuneGlowSurface)
                {
                    if (!s_fusionSearched) { s_fusionSearched = true; s_fusionGlowShader = Resources.Load<Shader>("Shaders/FusionGlow"); }
                    shader = s_fusionGlowShader;
                }
                if (!shader && source && source.shader && source.shader.isSupported) shader = source.shader;
                if (!shader && surfaceShader && surfaceShader.isSupported) shader = surfaceShader;
                if (IsPoolWaterSurface(i))
                {
                    if (!s_waterSearched) { s_waterSearched = true; s_townWaterShader = Shader.Find("AzureDreams/TownWater"); }
                    if (s_townWaterShader) shader = s_townWaterShader;
                }
                if (!shader) continue;

                var useSourceMaterial = source && source.shader == shader && source.shader.isSupported;
                var material = useSourceMaterial ? new Material(source) : new Material(shader);
                material.name = $"{displayName} surface {i}";
                material.hideFlags = GeneratedGeometryFlags;
                var texture = surfaceTextures != null && sourceIndex < surfaceTextures.Length
                    ? surfaceTextures[sourceIndex]
                    : null;
                if (!texture && source) texture = source.mainTexture as Texture2D;
                _interiorObjectBaseTextures[i] = texture;
                material.SetFloat(FaceSideId, faceSide); // kept when the Redesigned shader takes over
                if (texture && material.HasProperty("_MainTex"))
                    material.SetTexture("_MainTex", texture);
                else if (texture && material.HasProperty("_BaseMap"))
                    material.SetTexture("_BaseMap", texture);

                if (IsPoolWaterSurface(i) && material.HasProperty("_Opacity"))
                {
                    material.SetFloat("_Opacity", .58f);
                    material.SetFloat("_ZWrite", 0f);
                    material.SetFloat("_SurfaceDepthBias", -2f);
                    material.SetFloat("_SmoothFlow", 1f);
                    material.SetVector("_Flow", new Vector4(0f, 6f, 0f, 0f));
                    // Same living ripples as the town fountain (refraction, glints, splash rings), Reimagined only.
                    if (AssetMode.IsReimagined && material.HasProperty("_Crystal")) material.SetFloat("_Crystal", .6f);
                }
                assigned[i] = material;
                _runtimeMaterials[i] = material;
                _interiorObjectBaseShaders[i] = material.shader;
                CacheInteriorObjectTextureProperties(i, material);
            }
            renderer.sharedMaterials = assigned;
            renderer.enabled = true;
            PrepareIndoorPlants(data);
            BuildPoolBasin(data);
            AssetMode.Changed += RefreshInteriorObjectStyle;
            StreamedTextures.Ready += OnStreamedTextureReady;
            RefreshInteriorObjectStyle();
        }
        private void Start()
        {
            // Opening an interior directly in the Editor also creates the playable controller.
            if (Application.isPlaying && !FindAnyObjectByType<TowerGameController>())
                SceneManager.LoadSceneAsync("ReimaginedDemo", LoadSceneMode.Additive);
        }
        private void OnDisable()
        {
            // A disabled scene component must not keep rendering materials it is about
            // to destroy. OnEnable rebuilds them and enables the renderer again.
            if (TryGetComponent<MeshRenderer>(out var renderer)) renderer.enabled = false;
            AssetMode.Changed -= RefreshInteriorObjectStyle;
            StreamedTextures.Ready -= OnStreamedTextureReady;
            ClearIndoorDetails();
            ClearPoolBasin();
            InvalidateFurnitureDepth();
            _capturedFurniture.Clear();
            _activeHomeWallpaperId = null;
            if (_runtimeMaterials != null)
                foreach (var material in _runtimeMaterials)
                    if (material)
                    {
                        if (Application.isPlaying) Destroy(material); else DestroyImmediate(material);
                    }
            // Runtime materials have been detached/destroyed; no renderer needs their HD atlases.
            StreamedTextures.ReleaseOwner(this);
            _runtimeMaterials = null;
            _interiorObjectBaseTextures = null;
            _interiorObjectBaseShaders = null;
            _interiorObjectBaseTexturePropertyNames = null;
            _interiorObjectBaseTexturePropertyValues = null;
            _capturedTriangles = null;
            _lastHiddenGroups = null;
            ReleaseSoftRoom();
            if (!_mesh) return;
            if (Application.isPlaying) Destroy(_mesh); else DestroyImmediate(_mesh);
            _mesh = null;
        }
    }
}
