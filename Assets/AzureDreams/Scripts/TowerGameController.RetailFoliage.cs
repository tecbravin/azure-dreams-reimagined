using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private Material RetailNaturalFoliageMaterial(string set)
        {
            if (!AssetMode.IsReimagined || set != "tiles_t2") return null;
            const string key = "#natural tower foliage";
            if (_retailTileMaterials.TryGetValue(key, out var material) && material) return material;
            var shader = Resources.Load<Shader>("Shaders/TowerNaturalFoliage");
            if (!shader) return null;
            material = new Material(shader) { name = "Redesigned tower foliage" };
            _retailTileMaterials[key] = material;
            return material;
        }

        private void BuildRetailNaturalFoliage(RetailTowerFloor retail, Material material)
        {
            if (!material) return;
            var origins = new List<Vector3>();
            for (int y = 0; y < retail.SideLength; y++)
            for (int x = 0; x < retail.SideLength; x++)
            {
                int index = retail.Index(x,y);
                if (retail.Kind[index] == 115) origins.Add(new Vector3(x, retail.Value[index] * RetailUnit, y));
            }
            if (origins.Count == 0) return;
            var mesh = TowerNaturalFoliageMesh.Build(origins);
            _ownedManagedFloorMeshes.Add(mesh);
            var root = new GameObject("Redesigned tower foliage");
            root.transform.SetParent(transform, true);
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            root.AddComponent<MeshRenderer>().sharedMaterial = material;
            _generated.Add(root); _retailSurfaces.Add(root);
        }
    }
}
