using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        [Serializable] private sealed class TownVegetationCatalog { public TownVegetationPlacement[] plants; }
        [Serializable] private struct TownVegetationPlacement { public float x, z, height, radius; public int kind; }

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

        private void BuildNaturalTownVegetation(GameObject town)
        {
            if (!AssetMode.IsReimagined) return;
            var data = AssetMode.Load<TextAsset>("Town/Vegetation/placements");
            var painted = AssetMode.Load<Texture2D>("Town/Vegetation/BushAndTiered");
            if (!data || !painted) return;
            var catalog = JsonUtility.FromJson<TownVegetationCatalog>(data.text);
            if (catalog?.plants == null) return;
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
                var vertices = source.vertices;
                for (int sub = 0; sub < Mathf.Min(materials.Length, source.subMeshCount); sub++)
                {
                    string texture = materials[sub] && materials[sub].mainTexture ? materials[sub].mainTexture.name : "";
                    if (texture != "page_12_clut_32388" && texture != "page_12_clut_32389") continue;
                    if (!replacement) { replacement = Instantiate(source); replacement.name = source.name + " - natural vegetation"; }
                    if (texture == "page_12_clut_32388") replacement.SetTriangles(Array.Empty<int>(), sub, false);
                    else
                    {
                        var kept = new List<int>();
                        var indices = source.GetTriangles(sub);
                        for (int i = 0; i < indices.Length; i += 3)
                        {
                            var a = filter.transform.TransformPoint(vertices[indices[i]]);
                            var b = filter.transform.TransformPoint(vertices[indices[i+1]]);
                            var c = filter.transform.TransformPoint(vertices[indices[i+2]]);
                            var center = (Vector3.Min(a, Vector3.Min(b,c)) + Vector3.Max(a, Vector3.Max(b,c))) * .5f;
                            bool replace = false;
                            foreach (var plant in catalog.plants)
                                if (plant.kind == 0 && Mathf.Abs(center.x-plant.x)<.1f && Mathf.Abs(center.z-plant.z)<.1f)
                                { replace = true; break; }
                            if (replace) continue;
                            kept.Add(indices[i]); kept.Add(indices[i+1]); kept.Add(indices[i+2]);
                        }
                        replacement.SetTriangles(kept, sub, false);
                    }
                }
                if (replacement) { filter.sharedMesh = replacement; _constructionGeometry.Add(replacement); }
            }

            var root = new GameObject("Redesigned - natural trees, shrubs and layered plants");
            root.transform.SetParent(transform, false);
            _generated.Add(root);
            // One combined mesh per material and map block instead of one object per plant: two draws
            // for each of ~80 plants was most of the outdoor draw calls. Blocks keep off-screen
            // vegetation culled, and world positions (used by the wind and the painted colour) are unchanged.
            const float blockSize = 32f;
            var blocks = new Dictionary<(int x, int z, Material material), List<CombineInstance>>();
            var pieces = new List<Mesh>();
            foreach (var plant in catalog.plants)
            {
                if (IsBuiltLot(new Vector2(plant.x,plant.z))) continue;
                int seed = Mathf.RoundToInt(plant.x)*173 + Mathf.RoundToInt(plant.z)*997;
                var mesh = plant.kind == 0 ? TownNaturalTreeMesh.Build(plant.height,plant.radius,seed) :
                    TownNaturalTreeMesh.BuildShrub(plant.height,plant.radius,seed,plant.kind == 2);
                pieces.Add(mesh);
                var place = Matrix4x4.Translate(new Vector3(plant.x, 0f, plant.z));
                for (int sub = 0; sub < 2; sub++)
                {
                    if (mesh.GetIndexCount(sub) == 0) continue; // shrubs have no bark
                    var material = sub == 0 ? bark : plant.kind == 0 ? treeLeaves : plant.kind == 2 ? tiered : leaves;
                    var key = (Mathf.FloorToInt(plant.x / blockSize), Mathf.FloorToInt(plant.z / blockSize), material);
                    if (!blocks.TryGetValue(key, out var parts)) blocks[key] = parts = new List<CombineInstance>();
                    parts.Add(new CombineInstance { mesh = mesh, subMeshIndex = sub, transform = place });
                }
            }
            foreach (var block in blocks)
            {
                long vertexCount = 0;
                foreach (var part in block.Value) vertexCount += part.mesh.vertexCount;
                var combined = new Mesh
                {
                    name = $"Town vegetation {block.Key.x},{block.Key.z} - {block.Key.material.name}",
                    indexFormat = vertexCount > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16
                };
                combined.CombineMeshes(block.Value.ToArray(), true, true);
                _constructionGeometry.Add(combined);
                var view = new GameObject(combined.name);
                view.transform.SetParent(root.transform, false);
                view.AddComponent<MeshFilter>().sharedMesh = combined;
                view.AddComponent<MeshRenderer>().sharedMaterial = block.Key.material;
            }
            foreach (var piece in pieces)
                if (Application.isPlaying) Destroy(piece);
                else DestroyImmediate(piece);
        }
    }
}
