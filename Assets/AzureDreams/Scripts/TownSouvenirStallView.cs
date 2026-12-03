using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>Souvenir counter reconstructed from the original-game screenshot; native shirt chain 0x800F8F08.</summary>
    public sealed class TownSouvenirStallView : MonoBehaviour
    {
        private const string Resource = "Town/Retail/TshirtStall/";
        private Material _front, _timber, _shirt;
        private Mesh _counterMesh, _shirtMesh;
        private bool _built;
        private bool _subscribed;

        private void OnEnable() { if (!_subscribed) { AssetMode.Changed += Refresh; StreamedTextures.Ready += TextureReady; _subscribed=true; } if (_built) Refresh(); }
        private void OnDisable() { AssetMode.Changed -= Refresh; StreamedTextures.Ready -= TextureReady; _subscribed=false; }
        private void TextureReady(string path) { if (path.StartsWith(Resource, System.StringComparison.Ordinal)) Refresh(); }

        public void Configure()
        {
            if (!_built)
            {
                var shader = Shader.Find("AzureDreams/TownCaptured");
                if (!shader) return;
                _front = new Material(shader) { name = "Souvenir counter front" };
                _timber = new Material(shader) { name = "Souvenir counter timber" };
                _shirt = new Material(shader) { name = "Souvenir Koh T-shirt" };
                _counterMesh = CounterMesh(); _shirtMesh = ShirtMesh();
                AddPart("Counter", _counterMesh, new[] { _front, _timber });
                AddPart("Shirts", _shirtMesh, new[] { _shirt });
                _built = true;
            }
            Refresh();
        }

        private void AddPart(string label, Mesh mesh, Material[] materials)
        {
            var child = new GameObject(label); child.transform.SetParent(transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = child.AddComponent<MeshRenderer>(); renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void Refresh()
        {
            if (!_built) return;
            _front.mainTexture = AssetMode.Load<Texture2D>(Resource + "CounterFront");
            _timber.mainTexture = AssetMode.Load<Texture2D>(Resource + "CounterTimber");
            _shirt.mainTexture = AssetMode.Load<Texture2D>(Resource + "Shirt");
        }

        public bool Blocks(Vector3 world, float radius)
        {
            var local = transform.InverseTransformPoint(world);
            return local.x >= -1.2f-radius && local.x <= 1.2f+radius && local.z >= .4f-radius && local.z <= 1.1f+radius;
        }

        internal static Mesh CounterMesh()
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>();
            var front = new List<int>(); var wood = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, List<int> indices)
            {
                int start = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                uv.Add(new(0,0)); uv.Add(new(1,0)); uv.Add(new(1,1)); uv.Add(new(0,1));
                indices.AddRange(new[] {start,start+1,start+2,start,start+2,start+3});
            }
            void Box(float left,float right,float bottom,float top,float back,float ahead,bool fascia)
            {
                Quad(new(left,bottom,ahead),new(right,bottom,ahead),new(right,top,ahead),new(left,top,ahead),fascia?front:wood);
                Quad(new(right,bottom,back),new(left,bottom,back),new(left,top,back),new(right,top,back),wood);
                Quad(new(left,bottom,back),new(left,bottom,ahead),new(left,top,ahead),new(left,top,back),wood);
                Quad(new(right,bottom,ahead),new(right,bottom,back),new(right,top,back),new(right,top,ahead),wood);
                Quad(new(left,top,ahead),new(right,top,ahead),new(right,top,back),new(left,top,back),wood);
                Quad(new(left,bottom,back),new(right,bottom,back),new(right,bottom,ahead),new(left,bottom,ahead),wood);
            }
            Box(-1.1f,1.1f,0,.72f,.45f,1.05f,true);
            Box(-1.2f,1.2f,.72f,.82f,.4f,1.1f,false);
            var mesh=new Mesh{name="Souvenir counter reconstructed mesh"};mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.subMeshCount=2;mesh.SetTriangles(front,0);mesh.SetTriangles(wood,1);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }

        private static Mesh ShirtMesh()
        {
            var v=new Vector3[8];var uv=new Vector2[8];var triangles=new int[12];
            for(int n=0;n<2;n++)
            {
                float x=n==0?-.61f:.61f;int i=n*4,t=n*6;
                v[i]=new(x-.38f,.82f,.84f);v[i+1]=new(x+.38f,.82f,.84f);v[i+2]=new(x+.38f,1.58f,.84f);v[i+3]=new(x-.38f,1.58f,.84f);
                uv[i]=new(0,0);uv[i+1]=new(1,0);uv[i+2]=new(1,1);uv[i+3]=new(0,1);
                triangles[t]=i;triangles[t+1]=i+1;triangles[t+2]=i+2;triangles[t+3]=i;triangles[t+4]=i+2;triangles[t+5]=i+3;
            }
            var mesh=new Mesh{name="Two native souvenir shirt display planes",vertices=v,uv=uv,triangles=triangles};mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }

        private void OnDestroy()
        {
            OnDisable();
            Release(_front);Release(_timber);Release(_shirt);Release(_counterMesh);Release(_shirtMesh);
        }
        private static void Release(Object value) { if (!value) return; if (Application.isPlaying) Destroy(value); else DestroyImmediate(value); }
    }
}
