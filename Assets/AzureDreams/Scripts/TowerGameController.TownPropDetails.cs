using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private void ApplyWeatheredTownSign(GameObject sign)
        {
            if (!AssetMode.IsReimagined || !sign) return;
            var wood = NewTownSurface("Guild sign - old timber", 2, new Color(.30f,.19f,.09f));
            var panel = NewTownSurface("Guild sign - weathered panel", 3, new Color(.53f,.45f,.30f));
            if (!wood || !panel) return;
            foreach (var renderer in sign.GetComponentsInChildren<MeshRenderer>())
                renderer.sharedMaterial = renderer.name == "Sign Board" ? panel : wood;
        }

        private void BuildTownWindmillBlades()
        {
            if (!AssetMode.IsReimagined) return;
            var timber = NewTownSurface("Windmill sail frame", 2, new Color(.34f,.24f,.12f));
            var canvas = NewTownSurface("Windmill aged sailcloth", 3, new Color(.72f,.66f,.45f));
            if (!timber || !canvas) return;
            // These assets exist only in the Reimagined overlay; retain the procedural surface if either is absent.
            var timberTexture = AssetMode.Load<Texture2D>("Town/Details/WindmillTimber");
            var canvasTexture = AssetMode.Load<Texture2D>("Town/Details/WindmillCanvas");
            if (timberTexture) ApplyWindmillSurface(timber, timberTexture);
            if (canvasTexture) ApplyWindmillSurface(canvas, canvasTexture);
            if (!s_windmillSails) s_windmillSails = CreateTownWindmillRotorMesh(); // always the same: never destroyed
            var mesh = s_windmillSails;
            // Centers of the eight captured farm windmills (page_8_clut_29704/5).
            foreach (float x in new[] {44.5f,51.5f,78.5f,85.5f})
            foreach (float z in new[] {90.5f,96.5f})
            {
                var rotor = new GameObject("Windmill - clockwise wooden sails");
                rotor.transform.SetParent(transform, false);
                rotor.transform.localPosition = new Vector3(x,2.65f,z+.46f);
                rotor.transform.localScale = Vector3.one*.85f;
                rotor.transform.localRotation = Quaternion.Euler(0f,0f,(x+z)*7f);
                rotor.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = rotor.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = new[] {timber,canvas};
                ConfigureStaticMeshRenderer(renderer);
                rotor.AddComponent<TownWindmillRotor>().Initialize(WindmillQuestCompleteFlag);
                _generated.Add(rotor);
            }
        }

        private static void ApplyWindmillSurface(Material material, Texture2D texture)
        {
            material.mainTexture = texture;
            material.SetColor("_Tint", Color.white);
            material.SetVector("_AtlasCell", new Vector4(1f, 1f, 0f, 0f));
            material.SetFloat("_UsePaintedTexture", 1f);
        }

        private static Mesh s_windmillSails;

        private static Mesh CreateTownWindmillRotorMesh()
        {
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var frame = new List<int>();
            var cloth = new List<int>();
            void Box(Vector3 center, Vector3 size, Quaternion rotation, List<int> triangles)
            {
                Vector3[] corners = {
                    new(-1,-1,-1),new(1,-1,-1),new(1,1,-1),new(-1,1,-1),
                    new(-1,-1,1),new(1,-1,1),new(1,1,1),new(-1,1,1)
                };
                int[] faces = {0,3,2,1, 4,5,6,7, 0,4,7,3, 1,2,6,5, 0,1,5,4, 3,7,6,2};
                for (int face=0; face<6; face++)
                {
                    int start=vertices.Count;
                    for (int i=0;i<4;i++)
                    {
                        vertices.Add(rotation*(center+Vector3.Scale(corners[faces[face*4+i]],size*.5f)));
                        uv.Add(i==0?Vector2.zero:i==1?Vector2.right:i==2?Vector2.one:Vector2.up);
                    }
                    triangles.Add(start);triangles.Add(start+1);triangles.Add(start+2);
                    triangles.Add(start);triangles.Add(start+2);triangles.Add(start+3);
                }
            }
            for (int blade=0;blade<4;blade++)
            {
                var rotation=Quaternion.Euler(0f,0f,blade*90f);
                Box(new Vector3(0,.83f,0),new Vector3(.09f,1.66f,.10f),rotation,frame);
                Box(new Vector3(.23f,1.04f,.012f),new Vector3(.40f,.92f,.035f),rotation,cloth);
                Box(new Vector3(.46f,1.04f,.02f),new Vector3(.06f,1.02f,.07f),rotation,frame);
                for (int slat=0;slat<5;slat++)
                    Box(new Vector3(.23f,.57f+slat*.235f,.05f),new Vector3(.50f,.045f,.055f),rotation,frame);
            }
            Box(Vector3.zero,new Vector3(.28f,.28f,.22f),Quaternion.identity,frame);
            var mesh=new Mesh {name="Four framed wooden windmill sails",subMeshCount=2};
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(frame,0);mesh.SetTriangles(cloth,1);
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
