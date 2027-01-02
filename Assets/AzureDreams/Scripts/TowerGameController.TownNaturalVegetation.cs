using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private Material NewTownSurface(string label, int kind, Color tint, bool vertexColors = false)
        {
            var shader = AssetMode.Load<Shader>("Shaders/TownNaturalSurface");
            if (!shader) return null;
            var material = new Material(shader) { name = label };
            material.SetFloat("_SurfaceKind", kind);
            material.SetFloat("_UseVertexColor", vertexColors ? 1f : 0f);
            material.SetColor("_Tint", tint);
            _constructionGeometry.Add(material);
            return material;
        }

        // Static overhead projection. A single mesh covers every ordinary tree left after construction.
        private void BuildCanopyShadows(Transform parent, List<(Vector3 at, Vector3 extent)> crowns)
        {
            if (crowns.Count == 0 || SunAvailable) return; // the sun's own map has the trees, slanted like the houses
            var shader = AssetMode.Load<Shader>("Shaders/TownCanopyShadow");
            if (!shader) return;
            bool mobile = MobileProfile.Active;
            int sides = mobile ? 16 : 32;
            (float radius, byte opacity)[] rings = mobile
                ? new (float, byte)[] { (.22f, 110), (.81f, 65), (1.06f, 0) }
                : new (float, byte)[] { (.22f, 110), (.61f, 84), (.81f, 65), (.95f, 24), (1.06f, 0) };
            var vertices = new List<Vector3>(crowns.Count * (1 + sides * rings.Length));
            var colors = new List<Color32>(vertices.Capacity);
            var indices = new List<int>(crowns.Count * sides * (2 * rings.Length - 1) * 3);
            foreach (var (at, extent) in crowns)
            {
                var center = at + Vector3.up * .012f;
                int start = vertices.Count;
                vertices.Add(center);
                colors.Add(new Color32(0, 0, 0, 142));
                // Opposing radii match so the soft, lobed edge stays centred on the trunk.
                float phase = at.x * .71f + at.z * .37f;
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * (2f * Mathf.PI / sides);
                    var ray = new Vector3(Mathf.Cos(angle) * extent.x, 0, Mathf.Sin(angle) * extent.z);
                    float lobe = .052f * Mathf.Sin(6 * angle + phase);
                    if (!mobile) lobe += .032f * Mathf.Cos(10 * angle - phase);
                    int a = vertices.Count, b = start + 1 + (i + 1) % sides * rings.Length;
                    indices.Add(start); indices.Add(b); indices.Add(a);
                    for (int j = 0; j < rings.Length; j++)
                    {
                        var (radius, opacity) = rings[j];
                        vertices.Add(center + ray * (radius * (1f + lobe * radius)));
                        colors.Add(new Color32(0, 0, 0, opacity));
                        if (j == 0) continue;
                        indices.Add(a+j-1); indices.Add(b+j-1); indices.Add(b+j);
                        indices.Add(a+j-1); indices.Add(b+j); indices.Add(a+j);
                    }
                }
            }
            var mesh = new Mesh { name = "Overhead canopy shadows" };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            var material = new Material(shader) { name = mesh.name };
            _constructionGeometry.Add(mesh);
            _constructionGeometry.Add(material);
            var view = new GameObject(mesh.name);
            view.transform.SetParent(parent, false);
            view.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = view.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            ConfigureStaticMeshRenderer(renderer);
        }

        private void BuildNaturalTownVegetation(GameObject town)
        {
            TownStaticPreparationCache.SetStyle(AssetMode.IsReimagined);
            if (!AssetMode.IsReimagined) return;
            var data = AssetMode.Load<TextAsset>("Town/Vegetation/placements");
            var painted = AssetMode.Load<Texture2D>("Town/Vegetation/BushAndTiered");
            if (!data || !painted) return;
            var plants = TownStaticPreparationCache.GetPlacements(data, AssetMode.IsReimagined);
            if (plants == null) return;
            var bark = NewTownSurface("Natural town bark", 0, Color.white, true);
            var leaves = NewTownSurface("Natural town leaves", 1, Color.white, true);
            var tiered = NewTownSurface("Tiered town leaves", 1, Color.white, true);
            var treeLeaves = NewTownSurface("HD town tree leaves", 1, Color.white, true);
            if (!bark || !leaves || !tiered || !treeLeaves) return;
            leaves.mainTexture = tiered.mainTexture = painted;
            tiered.SetVector("_AtlasCell", new Vector4(.5f, 1f, .5f, 0f));
            treeLeaves.mainTexture = painted;
            var treeBarkArt = AssetMode.Load<Texture2D>("Town/Vegetation/TreeBark");
            var treeLeafArt = AssetMode.Load<Texture2D>("Town/Vegetation/TreeLeaves");
            if (treeBarkArt)
            {
                bark.mainTexture = treeBarkArt;
                bark.SetFloat("_UsePaintedTexture", 1f);
            }
            if (treeLeafArt)
            {
                treeLeaves.mainTexture = treeLeafArt;
                treeLeaves.SetFloat("_UsePaintedTexture", 1f);
                treeLeaves.SetFloat("_TreeProjection", 1f);
            }

            foreach (var filter in town.GetComponentsInChildren<MeshFilter>())
            {
                var renderer = filter.GetComponent<MeshRenderer>();
                var source = filter.sharedMesh;
                if (!renderer || !source) continue;
                var materials = renderer.sharedMaterials;
                Mesh replacement = null;
                List<Vector3> vertices = null;
                for (int sub = 0; sub < Mathf.Min(materials.Length, source.subMeshCount); sub++)
                {
                    string texture = materials[sub] && materials[sub].mainTexture ? materials[sub].mainTexture.name : "";
                    if (texture != "page_12_clut_32388" && texture != "page_12_clut_32389") continue;
                    if (!replacement) 
                    {
                        // The game's own copy is edited in place: a new one left the old 102,000 vertices behind.
                        replacement = IsTownMeshCopy(source) ? source : Instantiate(source);
                        replacement.name = source.name + " - natural vegetation";
                    }
                    if (texture == "page_12_clut_32388") replacement.SetTriangles(Array.Empty<int>(), sub, false);
                    else
                    {
                        var kept = new List<int>();
                        vertices ??= TownMeshScratch.Vertices(source);
                        var indices = TownMeshScratch.Triangles(source, sub);
                        for (int i = 0; i < indices.Count; i += 3)
                        {
                            var a = filter.transform.TransformPoint(vertices[indices[i]]);
                            var b = filter.transform.TransformPoint(vertices[indices[i+1]]);
                            var c = filter.transform.TransformPoint(vertices[indices[i+2]]);
                            var center = (Vector3.Min(a, Vector3.Min(b,c)) + Vector3.Max(a, Vector3.Max(b,c))) * .5f;
                            bool replace = false;
                            foreach (var plant in plants)
                                if (plant.kind == 0 && Mathf.Abs(center.x-plant.x)<.1f && Mathf.Abs(center.z-plant.z)<.1f)
                                { replace = true; break; }
                            if (replace) continue;
                            kept.Add(indices[i]); kept.Add(indices[i+1]); kept.Add(indices[i+2]);
                        }
                        replacement.SetTriangles(kept, sub, false);
                    }
                }
                if (replacement && replacement != source) { filter.sharedMesh = replacement; _constructionGeometry.Add(replacement); }
            }

            var root = new GameObject("Redesigned - natural trees, shrubs and layered plants");
            root.transform.SetParent(transform, false);
            _generated.Add(root);
            // One combined mesh per material and map block instead of one object per plant: two draws
            // for each of ~80 plants was most of the outdoor draw calls. Blocks keep off-screen
            // vegetation culled, and world positions (used by the wind and the painted colour) are unchanged.
            const float blockSize = 32f;
            var blocks = new Dictionary<(int x, int z, Material material), (List<CombineInstance> parts, ulong key)>();
            var shadows = new List<(Vector3 at, Vector3 extent)>();
            var transientPlantMeshes = new List<Mesh>(plants.Length);
            for (int i = 0; i < plants.Length; i++)
            {
                var plant = plants[i];
                if (IsBuiltLot(new Vector2(plant.x,plant.z))) continue;
                var mesh = TownStaticPreparationCache.GetOrBuildPlantMesh(data, AssetMode.IsReimagined,
                    plants, i, out bool cachedPlantMesh);
                if (!mesh) continue;
                if (!cachedPlantMesh) transientPlantMeshes.Add(mesh);
                var place = Matrix4x4.Translate(new Vector3(plant.x, 0f, plant.z));
                if (plant.kind == 0)
                    shadows.Add((new Vector3(plant.x, 0f, plant.z), mesh.GetSubMesh(1).bounds.extents));
                for (int sub = 0; sub < 2; sub++)
                {
                    if (mesh.GetIndexCount(sub) == 0) continue; // shrubs have no bark
                    var material = sub == 0 ? bark : plant.kind == 0 ? treeLeaves : plant.kind == 2 ? tiered : leaves;
                    var key = (Mathf.FloorToInt(plant.x / blockSize), Mathf.FloorToInt(plant.z / blockSize), material);
                    if (!blocks.TryGetValue(key, out var block)) block = (new List<CombineInstance>(), MeshKeyStart);
                    block.parts.Add(new CombineInstance { mesh = mesh, subMeshIndex = sub, transform = place });
                    // A plant's mesh only depends on its placement.
                    block.key = MeshKey(MeshKey(MeshKey(MeshKey(MeshKey(MeshKey(block.key, sub), plant.kind), plant.x.GetHashCode()),
                        plant.z.GetHashCode()), plant.height.GetHashCode()), plant.radius.GetHashCode());
                    blocks[key] = block;
                }
            }
            BuildCanopyShadows(root.transform, shadows);
            foreach (var block in blocks)
            {
                if (!KeptTownMesh(block.Value.key, out var combined))
                {
                    long vertexCount = 0;
                    foreach (var part in block.Value.parts) vertexCount += part.mesh.vertexCount;
                    combined = new Mesh
                    {
                        name = $"Town vegetation {block.Key.x},{block.Key.z} - {block.Key.material.name}",
                        indexFormat = vertexCount > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16
                    };
                    combined.CombineMeshes(block.Value.parts.ToArray(), true, true);
                    KeepTownMesh(block.Value.key, combined);
                }
                var view = new GameObject(combined.name);
                view.transform.SetParent(root.transform, false);
                view.AddComponent<MeshFilter>().sharedMesh = combined;
                var renderer = view.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = block.Key.material;
                ConfigureStaticMeshRenderer(renderer);
            }
            foreach (var piece in transientPlantMeshes)
                if (piece)
                {
                    if (Application.isPlaying) Destroy(piece);
                    else DestroyImmediate(piece);
                }
        }

    }
}
