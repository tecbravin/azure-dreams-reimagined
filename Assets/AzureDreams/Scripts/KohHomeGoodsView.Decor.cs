using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class KohHomeGoodsView
    {
        internal int Decoration;
        internal Vector3 WallNormal;
        Mesh _relief;
        MeshFilter _creature;
        Material _skin;
        Mesh[] _poses;
        Texture _atlas;

        internal void ShowRelief(bool hd)
        {
            if (!_filter) return;
            if (hd && !_relief) _relief=HomeModel.Relief(_meshes[0],Decoration,WallNormal);
            _filter.sharedMesh=hd ? _relief : _meshes[0];
        }

        internal void ShowCreature(bool hd)
        {
            if (hd && !_creature)
            {
                var shader=Shader.Find("AzureDreams/TownCaptured");
                if (!shader) return;
                var child=new GameObject("Something relief");
                child.transform.SetParent(transform,false);
                _creature=child.AddComponent<MeshFilter>();
                _skin=new Material(shader);
                child.AddComponent<MeshRenderer>().sharedMaterial=_skin;
            }
            if (!_creature) return;
            _renderer.enabled=!hd;
            _creature.gameObject.SetActive(hd);
            if(hd) SyncCreature();
        }

        void SyncCreature()
        {
            if (!_creature || !_creature.gameObject.activeSelf || !_renderer.sprite) return;
            var texture=_renderer.sprite.texture;
            if (!_atlas || _atlas!=texture)
            {
                ReleasePoses();
                _skin.mainTexture=_atlas=texture;
                _poses=new Mesh[_frames.Length];
                // FullRect cels may be trimmed independently by ResidentAtlasPack.
                var quad=new Mesh { name="Something" };
                for(int i=0;i<_frames.Length;i++)
                {
                    var sprite=_frames[i];
                    var r=sprite.rect;
                    float u=r.xMin/texture.width,v=r.yMin/texture.height;
                    float w=r.xMax/texture.width,h=r.yMax/texture.height;
                    var min=sprite.bounds.min;
                    var max=sprite.bounds.max;
                    quad.vertices=new[]{new Vector3(min.x,min.y),new Vector3(max.x,min.y),
                        new Vector3(min.x,max.y),new Vector3(max.x,max.y)};
                    quad.uv=new[]{new Vector2(u,v),new Vector2(w,v),new Vector2(u,h),new Vector2(w,h)};
                    quad.RecalculateBounds();
                    _poses[i]=HomeModel.Relief(quad,18,Vector3.zero);
                }
                ReleaseDetail(quad);
            }
            _creature.sharedMesh=_poses[_clips[_clip].frames[_frame]];
        }

        static void ReleaseDetail(Object part)
        {
            if (!part) return;
            if (Application.isPlaying) Destroy(part);
            else DestroyImmediate(part);
        }

        void ReleasePoses()
        {
            if (_poses==null) return;
            foreach(var pose in _poses) ReleaseDetail(pose);
            _poses=null;
        }
    }
}
