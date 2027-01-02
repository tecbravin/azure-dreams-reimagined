using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        void RefreshFurniture(KohHomeGoodsView view,int type)
        {
            if(type==18) { view.ShowCreature(AssetMode.IsReimagined); return; }
            if(view.Decoration is 6 or 7 or 8 or 9 or 15 or 16)
            {
                view.ShowRelief(AssetMode.IsReimagined);
                if(type==9) return;
            }
            if(type is not (1 or 2 or 3 or 4 or 5 or 6 or 7 or 8 or 9 or 10 or 15 or 16 or 14 or 19 or 20 or 21 or 22 or 23 or 30 or 31)) return;
            bool hd=AssetMode.IsReimagined;
            if(hd && !view.Sculpture)
            {
                var material=NewTownSurface("Home furniture",0,Color.white,true);
                if(!material) return;
                _constructionGeometry.Remove(material);
                material.SetFloat("_UsePaintedTexture",1);
                material.SetFloat("_PaintedVertexShade",1);
                view.InstallModel(type,material);
            }
            if(!view.Sculpture) return;
            view.Sculpture.gameObject.SetActive(hd);
            if(view.TryGetComponent<SpriteRenderer>(out var sprite))
            {
                sprite.enabled=!hd;
                view.GetComponent<Rendering.CameraFacingSprite>().enabled=!hd;
                if(hd) view.transform.rotation=Quaternion.identity;
            }
        }
    }
}

