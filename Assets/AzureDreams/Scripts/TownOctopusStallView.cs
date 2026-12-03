using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>Shin's kiosk reconstructed from the supplied retail screenshot, in both art modes.</summary>
    public sealed class TownOctopusStallView : MonoBehaviour
    {
        private const string Folder="Town/Retail/OctopusStall/";
        private static readonly string[] Textures={"CounterFront","CounterTimber","Fascia","Wall","Timber","Food"};
        private Material[] _materials;
        private readonly List<Mesh> _meshes=new();
        private bool _subscribed;
        private void OnEnable(){if(!_subscribed){AssetMode.Changed+=Refresh;StreamedTextures.Ready+=Ready;_subscribed=true;}if(_materials!=null)Refresh();}
        private void OnDisable(){AssetMode.Changed-=Refresh;StreamedTextures.Ready-=Ready;_subscribed=false;}
        private void Ready(string path){if(path.StartsWith(Folder,System.StringComparison.Ordinal))Refresh();}
        public void Configure()
        {
            if(_materials==null)
            {
                var shader=Shader.Find("AzureDreams/TownCaptured");if(!shader)return;
                _materials=new Material[Textures.Length];for(int i=0;i<Textures.Length;i++)_materials[i]=new Material(shader){name="Shin kiosk "+Textures[i]};
                Part("Counter",TownSouvenirStallView.CounterMesh(),new[]{_materials[0],_materials[1]});
                Part("Kiosk",KioskMesh(),new[]{_materials[2],_materials[3],_materials[4]});
                Part("Three octopus dumpling trays",FoodMesh(),new[]{_materials[5]});
            }
            Refresh();
        }
        private void Part(string label,Mesh mesh,Material[] materials)
        {
            _meshes.Add(mesh);var go=new GameObject(label);go.transform.SetParent(transform,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterials=materials;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        private void Refresh(){if(_materials==null)return;for(int i=0;i<_materials.Length;i++)_materials[i].mainTexture=AssetMode.Load<Texture2D>(Folder+Textures[i]);}
        private static Mesh KioskMesh()
        {
            var v=new List<Vector3>();var uv=new List<Vector2>();var groups=new[]{new List<int>(),new List<int>(),new List<int>()};
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int group)
            {
                int n=v.Count;v.Add(a);v.Add(b);v.Add(c);v.Add(d);uv.Add(new(0,0));uv.Add(new(1,0));uv.Add(new(1,1));uv.Add(new(0,1));groups[group].AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
            }
            // Screenshot-derived facade, rather than an invented awning. Doorway remains recessed behind Shin.
            Quad(new(-2.05f,1.75f,-.35f),new(2.05f,1.75f,-.35f),new(2.05f,2.8f,-.35f),new(-2.05f,2.8f,-.35f),0);
            Quad(new(-2.05f,0,-.35f),new(-.58f,0,-.35f),new(-.58f,1.75f,-.35f),new(-2.05f,1.75f,-.35f),1);
            Quad(new(.58f,0,-.35f),new(2.05f,0,-.35f),new(2.05f,1.75f,-.35f),new(.58f,1.75f,-.35f),1);
            Quad(new(-2.05f,0,-2.2f),new(-2.05f,0,-.35f),new(-2.05f,2.8f,-.35f),new(-2.05f,2.8f,-2.2f),2);
            Quad(new(2.05f,0,-.35f),new(2.05f,0,-2.2f),new(2.05f,2.8f,-2.2f),new(2.05f,2.8f,-.35f),2);
            Quad(new(2.05f,0,-2.2f),new(-2.05f,0,-2.2f),new(-2.05f,2.8f,-2.2f),new(2.05f,2.8f,-2.2f),2);
            Quad(new(-2.05f,2.8f,-.35f),new(2.05f,2.8f,-.35f),new(2.05f,2.8f,-2.2f),new(-2.05f,2.8f,-2.2f),2);
            // Dark recess uses a tiny source texture region rather than a new shader/material.
            // Keep the backdrop well behind the tilted resident sprite; a shallow plane cuts off Shin's head.
            int start=v.Count;Quad(new(-.58f,0,-2.1f),new(.58f,0,-2.1f),new(.58f,1.75f,-2.1f),new(-.58f,1.75f,-2.1f),1);
            for(int i=start;i<uv.Count;i++)uv[i]=new Vector2(.5f,.85f);
            var mesh=new Mesh{name="Reference-backed Shin storefront"};mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.subMeshCount=3;for(int i=0;i<3;i++)mesh.SetTriangles(groups[i],i);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        private static Mesh FoodMesh()
        {
            var v=new Vector3[12];var uv=new Vector2[12];var indices=new int[18];
            for(int n=0;n<3;n++)
            {
                float x=(n-1)*.70f;int i=n*4,t=n*6;
                v[i]=new(x-.31f,.825f,.87f);v[i+1]=new(x+.31f,.825f,.87f);v[i+2]=new(x+.31f,1.34f,.64f);v[i+3]=new(x-.31f,1.34f,.64f);
                uv[i]=new(0,0);uv[i+1]=new(1,0);uv[i+2]=new(1,1);uv[i+3]=new(0,1);indices[t]=i;indices[t+1]=i+1;indices[t+2]=i+2;indices[t+3]=i;indices[t+4]=i+2;indices[t+5]=i+3;
            }
            var mesh=new Mesh{name="Three displayed takoyaki trays",vertices=v,uv=uv,triangles=indices};mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        private void OnDestroy(){OnDisable();if(_materials!=null)foreach(var m in _materials)Release(m);foreach(var mesh in _meshes)Release(mesh);}
        private static void Release(Object value){if(!value)return;if(Application.isPlaying)Destroy(value);else DestroyImmediate(value);}
    }
}
