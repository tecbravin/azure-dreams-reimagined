using UnityEngine;
namespace AzureDreamsReimagined
{
    /// <summary>Reimagined polished, smooth living bowling ball; physics/root and Classic presentation stay authored.</summary>
    public sealed class BowlingBallHdView : MonoBehaviour
    {
        private static Shader s_litShader;
        private static readonly int PropColor = Shader.PropertyToID("_Color");
        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int PropBaseMap = Shader.PropertyToID("_BaseMap");
        private static readonly int PropSmoothness = Shader.PropertyToID("_Smoothness");
        private static readonly int PropGlossiness = Shader.PropertyToID("_Glossiness");
        private static readonly int PropMetallic = Shader.PropertyToID("_Metallic");
        private Renderer _body;private MeshFilter _filter;private Material _classic,_hd;private Mesh _classicMesh,_hdMesh;private MaterialPropertyBlock _classicProperties,_hdProperties;private bool _subscribed;
        public void Configure(Renderer body)
        {
            if(_body)return;_body=body;if(!_body)return;_filter=body.GetComponent<MeshFilter>();_classic=body.sharedMaterial;_classicMesh=_filter?_filter.sharedMesh:null;
            _classicProperties=new MaterialPropertyBlock();body.GetPropertyBlock(_classicProperties);_hdProperties=new MaterialPropertyBlock();_hdProperties.SetColor(PropColor,Color.white);_hdProperties.SetColor(PropBaseColor,Color.white);
            if(!s_litShader)s_litShader=Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard");
            if(s_litShader){_hd=new Material(s_litShader){name="Polished living bowling ball HD"};_hd.SetFloat(PropSmoothness,.72f);_hd.SetFloat(PropGlossiness,.72f);_hd.SetFloat(PropMetallic,.12f);_hdMesh=SmoothSphere();}Refresh();
        }
        private void OnEnable(){if(_subscribed)return;AssetMode.Changed+=Refresh;StreamedTextures.Ready+=Ready;_subscribed=true;}
        private void OnDisable(){AssetMode.Changed-=Refresh;StreamedTextures.Ready-=Ready;_subscribed=false;}
        private void Ready(string path){if(path=="Town/Minigames/BowlingBallBody")Refresh();}
        private void Refresh()
        {
            if(!_body)return;var texture=AssetMode.IsReimagined?AssetMode.Load<Texture2D>("Town/Minigames/BowlingBallBody"):null;bool hd=_hd&&texture;
            if(hd){_hd.mainTexture=texture;if(_hd.HasProperty(PropBaseMap))_hd.SetTexture(PropBaseMap,texture);}
            _body.sharedMaterial=hd?_hd:_classic;_body.SetPropertyBlock(hd?_hdProperties:_classicProperties);if(_filter)_filter.sharedMesh=hd?_hdMesh:_classicMesh;
        }
        private static Mesh SmoothSphere()
        {
            const int rings=32,segments=64;var v=new Vector3[(rings+1)*(segments+1)];var n=new Vector3[v.Length];var uv=new Vector2[v.Length];var indices=new int[rings*segments*6];
            for(int y=0;y<=rings;y++)for(int x=0;x<=segments;x++){int i=y*(segments+1)+x;float phi=Mathf.PI*y/rings,theta=2*Mathf.PI*x/segments;n[i]=new Vector3(Mathf.Sin(phi)*Mathf.Cos(theta),Mathf.Cos(phi),Mathf.Sin(phi)*Mathf.Sin(theta));v[i]=n[i]*.5f;uv[i]=new Vector2((float)x/segments,1f-(float)y/rings);}
            int t=0;for(int y=0;y<rings;y++)for(int x=0;x<segments;x++){int i=y*(segments+1)+x;indices[t++]=i;indices[t++]=i+1;indices[t++]=i+segments+1;indices[t++]=i+1;indices[t++]=i+segments+2;indices[t++]=i+segments+1;}
            var mesh=new Mesh{name="HD bowling sphere64x32",vertices=v,normals=n,uv=uv,triangles=indices};mesh.RecalculateBounds();return mesh;
        }
        private void OnDestroy(){OnDisable();if(_body){_body.sharedMaterial=_classic;_body.SetPropertyBlock(_classicProperties);if(_filter)_filter.sharedMesh=_classicMesh;}Release(_hd);Release(_hdMesh);}
        private static void Release(Object item){if(!item)return;if(Application.isPlaying)Destroy(item);else DestroyImmediate(item);}
    }
}
