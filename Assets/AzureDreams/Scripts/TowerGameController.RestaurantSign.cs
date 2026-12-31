using System;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // The post and its stone base are already part of the captured Town mesh
        // (x 88..89, z 78..79, top of the post at y 2.5625). The original spawns the
        // head as a separate rotating object; the mesh starts exactly at that height.
        private static readonly Vector3 RestaurantSignGround = new(88.5f, 0f, 78.5f);

        [Serializable]
        private sealed class RestaurantSignGeometry
        {
            public float[] vertices;
            public float[] uvs;
            public int[] triangles;
        }

        private void BuildRestaurantPigSign()
        {
            var source = AssetMode.Load<TextAsset>("Town/Retail/RestaurantSign/geometry");
            var texture = AssetMode.Load<Texture2D>("Town/Retail/RestaurantSign/pig_head");
            var template = RestaurantSignMaterialTemplate();
            if (!source || !texture || !template) return;
            var data = JsonUtility.FromJson<RestaurantSignGeometry>(source.text);
            if (data?.vertices == null || data.uvs == null || data.triangles == null) return;

            var vertices = new Vector3[data.vertices.Length / 3];
            var uv = new Vector2[vertices.Length];
            if (data.uvs.Length != uv.Length * 2) return;
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i] = new Vector3(data.vertices[i * 3], data.vertices[i * 3 + 1], data.vertices[i * 3 + 2]);
                uv[i] = new Vector2(data.uvs[i * 2], data.uvs[i * 2 + 1]);
            }
            var mesh = new Mesh { name = "Restaurant pig head (Town geometry 0, list 30)" };
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = data.triangles;
            mesh.RecalculateBounds();

            var material = new Material(template) { name = "Restaurant pig head", mainTexture = texture };
            foreach (string property in new[] {"_FaceSide", "_KeySheetBackground", "_TownGroundDetail", "_TownFlowerVariant", "_TownPlantVariant"})
                if (material.HasProperty(property)) material.SetFloat(property, 0f);
            _constructionGeometry.Add(mesh);
            _constructionGeometry.Add(material);

            var sign = new GameObject("Restaurant - rotating pig sign");
            sign.transform.SetParent(transform, false);
            sign.transform.localPosition = RestaurantSignGround;
            sign.AddComponent<MeshFilter>().sharedMesh = mesh;
            sign.AddComponent<MeshRenderer>().sharedMaterial = material;
            sign.AddComponent<TownRestaurantPigSign>();
            _generated.Add(sign);
        }

        // Same unlit cut-out shader as the rest of the captured Town (Koh wall fade, light pools).
        private Material RestaurantSignMaterialTemplate()
        {
            if (_retailTownMaterials == null) return null;
            foreach (var material in _retailTownMaterials)
                if (material && material.name == "page_13_clut_32256") return material;
            return null;
        }
    }
}
