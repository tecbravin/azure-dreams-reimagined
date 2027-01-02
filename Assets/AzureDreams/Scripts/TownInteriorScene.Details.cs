using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Redesigned bar: its rug is a 3x3 block (y 0 .. 0.5, x 16 .. 19, z 13 .. 16) with a ramp at the front, drawn on the PS1
    /// page with a handful of texels. The painted rug (Tools/build_town_details_atlas.py) lies over it; Classic keeps the page.
    /// </summary>
    public sealed partial class TownInteriorScene
    {
        private GameObject _barCarpet;
        private Texture2D _barCarpetArt;

        private void RefreshBarCarpet()
        {
            if (interiorId != "Interior_20_bar") return;
            if (AssetMode.IsReimagined && !_barCarpet) BuildBarCarpet();
            if (_barCarpet) _barCarpet.SetActive(AssetMode.IsReimagined);
        }

        private void BuildBarCarpet()
        {
            var shader = AssetMode.Load<Shader>("Shaders/TownDetail");
            _barCarpetArt = AssetMode.Load<Texture2D>("Town/Details/BarDetails");
            var cells = TowerGameController.TownDetailCells("BarDetails");
            if (!shader || !_barCarpetArt || cells == null) return;
            var builder = new TownDetailBuilder(cells, Matrix4x4.identity);
            builder.Carpet(new Vector3(16f, .5f, 13f), new Vector3(19f, .5f, 16f), 17f, 18f, 17f);
            var mesh = builder.Finish("HD bar carpet");
            var material = new Material(shader) { name = "HD bar carpet", mainTexture = _barCarpetArt };
            material.SetFloat("_Cutoff", .3f);
            _barCarpet = new GameObject("HD bar carpet");
            _barCarpet.transform.SetParent(transform, false);
            _barCarpet.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = _barCarpet.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _indoorAssets.Add(_barCarpet); // destroyed with the room's other details
            _indoorAssets.Add(mesh);
            _indoorAssets.Add(material);
        }
    }
}
