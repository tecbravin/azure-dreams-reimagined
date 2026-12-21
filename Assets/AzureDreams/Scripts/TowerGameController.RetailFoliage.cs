using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private Vector2Int? _plantToCut;
        private Mesh _naturalLeafMesh;
        private readonly List<int> _naturalPlantCells = new();
        private int _indicesPerPlant;
        private ushort[] _emptyPlant16;
        private int[] _emptyPlant32;

        private bool CanCutPlant(Vector2Int cell)
        {
            var retail = _towerFloorLayout?.Retail;
            if (retail == null || !InsideMap(cell)) return false;
            int index = retail.Index(cell.x, cell.y);
            if (!retail.HasPlant(index) || !CanStrikeAtHeight(_playerCell, cell, retail.Value[index])) return false;
            var weapon = CarriedInventory?.EquippedItem(PlayerEquipped, false);
            // Troll hammer and bow share the sword equipment category.
            return weapon?.Kind == AzureDreams.Core.ItemSystem.Kind.Sword && weapon.Subtype is not (14 or 15);
        }

        private void ResolvePlantCut(Vector2Int cell)
        {
            _plantToCut = null;
            if (!_towerFloorLayout.CutPlant(cell)) return;
            if (_towerFloorLayout.IsWalkable(cell.x, cell.y)) RemoveTowerWall(cell);
            // Each HD plant has identical topology. Degenerate only its triangles in
            // the combined mesh so a cut doesn't rebuild the floor, water or braziers.
            int slot = _naturalPlantCells.IndexOf(_towerFloorLayout.Retail.Index(cell.x, cell.y));
            if (!_naturalLeafMesh || slot < 0)
            {
                // Classic leaf cards are baked into the collidable floor mesh.
                BuildRetailFloorMeshes(includeBackdrop: false);
                return;
            }
            int start = slot * _indicesPerPlant;
            if (_naturalLeafMesh.indexFormat == UnityEngine.Rendering.IndexFormat.UInt16)
                _naturalLeafMesh.SetIndexBufferData(_emptyPlant16 ??= new ushort[_indicesPerPlant], 0, start, _indicesPerPlant);
            else
                _naturalLeafMesh.SetIndexBufferData(_emptyPlant32 ??= new int[_indicesPerPlant], 0, start, _indicesPerPlant);
        }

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
            _naturalLeafMesh = null;
            _naturalPlantCells.Clear();
            if (!material) return;
            var origins = new List<Vector3>();
            for (int y = 0; y < retail.SideLength; y++)
            for (int x = 0; x < retail.SideLength; x++)
            {
                int index = retail.Index(x,y);
                if (!retail.HasPlant(index)) continue;
                _naturalPlantCells.Add(index);
                origins.Add(new Vector3(x, retail.Value[index] * RetailUnit, y));
            }
            if (origins.Count == 0) return;
            var mesh = TowerNaturalFoliageMesh.Build(origins);
            _naturalLeafMesh = mesh;
            _indicesPerPlant = (int)mesh.GetIndexCount(0) / origins.Count;
            _ownedManagedFloorMeshes.Add(mesh);
            var root = new GameObject("Redesigned tower foliage");
            root.transform.SetParent(transform, true);
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            root.AddComponent<MeshRenderer>().sharedMaterial = material;
            _generated.Add(root); _retailSurfaces.Add(root);
        }
    }
}
