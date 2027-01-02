using System.Collections.Generic;
using UnityEngine;
using AzureDreamsReimagined.Rendering;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // Shop item 17. Profile measurements follow the silver Venus in goods_17_Sculpture.
        // Sweep elliptical rings along the folds and the raised arms, in sheet pixel units.
        private static Mesh SilverVenus()
        {
            var points = new List<Vector3>();
            var tris = new List<int>();
            const int sides = 24;
            float depthOffset = 0;
            void Sweep(params (float x,float y,float radius,float depth)[] path)
            {
                for (int i=0;i<path.Length;i++)
                {
                    var p=path[i];
                    var a=path[Mathf.Max(i-1,0)];
                    var b=path[Mathf.Min(i+1,path.Length-1)];
                    var normal=new Vector3(b.y-a.y,a.x-b.x,0).normalized;
                    int start=points.Count;
                    for (int j=0;j<sides;j++)
                    {
                        float angle=j*2*Mathf.PI/sides;
                        var pos=new Vector3(p.x,p.y,0)+normal*(p.radius*Mathf.Cos(angle))+Vector3.forward*(depthOffset+p.depth*Mathf.Sin(angle));
                        points.Add(pos*(1.8f/190));
                        if(i==0) continue;
                        int u=start+j,v=start+(j+1)%sides;
                        tris.Add(u-sides); tris.Add(u); tris.Add(v);
                        tris.Add(u-sides); tris.Add(v); tris.Add(v-sides);
                    }
                }
            }
            Sweep((0,0,38,38),(0,2,41,41),(0,3,41,41),(0,4,40,40),(0,7,40,40),(0,8,41,41),(0,10,38,38),(0,11,35,35),(0,11,.01f,.01f));
            Sweep((0,10,15,13),(0,14,10,10),(0,23,6,6),(-2,48,7,7),(-1,64,9,9),
                (2,81,14,12),(5,92,19,13),(4,99,17,12),(-1,109,10,8),
                (-5,116,12,10),(-4,125,19,14),(-3,130,19,12),(0,134,7,6),(1,142,5,5),
                (2,145,10,9),(3,151,13,12),(4,158,11,10),(4,162,7,6),(4,164,.01f,.01f));
            Sweep((-12,125,6,6),(-27,130,7,7),(-33,137,8,8),(-31,144,7,7),(-24,155,4,4),
                (-19,170,5,5),(-11,179,6,6),(-2,182,6,6),(7,181,6,6),(18,174,6,6),
                (29,161,6,6),(34,146,7,7),(32,138,8,8),(24,132,7,7),(10,126,6,6));
            // Turned foot, lip and stepped plinth. Keep the footprint inside the original base.

            Sweep((0,9,39,39),(0,10,39,39),(0,12,36,36),(0,12,32,32),(0,11,31,31));
            Sweep((0,11,18,18),(0,13,17,17),(0,15,12,12),(0,15,9,9));
            // Fold curls echo the sweep of the arms on both sides of the figurine.
            for (int side=-1;side<=1;side+=2)
            {
                depthOffset=side*5.5f;
                Sweep((-5,51,.2f,.2f),(-4,65,2,2),(-2,76,3,4),(3,86,4,6),
                    (12,95,5,6),(19,99,4,4),(20,102,2,2),(17,104,.2f,.2f));
                depthOffset=side*7f;
                Sweep((-14,89,.2f,.2f),(-12,97,3,3),(-8,105,4,4),(-1,111,3,3),(4,118,.2f,.2f));
                depthOffset=side*4f;
                Sweep((-29,139,.3f,.3f),(-24,137,3,3),(-17,138,4,4),(-13,144,4,4),
                    (-12,153,3,3),(-6,162,4,4),(3,166,4,4),(11,163,3,3),(15,157,.3f,.3f));
            }
            var mesh=new Mesh { name="Venus in silver" };
            mesh.SetVertices(points);
            mesh.SetTriangles(tris,0);
            mesh.RecalculateNormals();
            var colors=new Color[points.Count];
            var normals=mesh.normals;
            for(int i=0;i<colors.Length;i++)
            {
                var n=normals[i];
                float reflection=.28f+.34f*Mathf.Abs(n.z)+.38f*Mathf.Pow(Mathf.Abs(n.x*.8f+n.z*.6f),8);
                colors[i]=new Color(reflection*.95f,reflection*.94f,reflection,1);
            }
            mesh.colors=colors;
            return mesh;
        }

        private void RefreshVenus(KohHomeGoodsView view)
        {
            if (AssetMode.IsReimagined && !view.Sculpture)
            {
                var silver = NewTownSurface("Venus silver", 0, Color.white, true);
                if (!silver) return;
                _constructionGeometry.Remove(silver);
                silver.SetFloat("_UsePaintedTexture", 1);
                silver.SetFloat("_PaintedVertexShade", 1);
                var statue = new GameObject("Silver Venus");
                statue.transform.SetParent(view.transform, false);
                view.Sculpture = statue.AddComponent<MeshFilter>();
                view.Sculpture.sharedMesh = SilverVenus();
                statue.AddComponent<MeshRenderer>().sharedMaterial = silver;
            }
            if (!view.Sculpture) return;
            bool hd = AssetMode.IsReimagined;
            view.Sculpture.gameObject.SetActive(hd);
            view.GetComponent<SpriteRenderer>().enabled = !hd;
            view.GetComponent<CameraFacingSprite>().enabled = !hd;
            if (hd) view.transform.rotation = Quaternion.identity;
        }
    }
}
