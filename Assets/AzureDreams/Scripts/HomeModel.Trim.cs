using UnityEngine;

namespace AzureDreamsReimagined
{
    internal sealed partial class HomeModel
    {
        void Trim(int type, Bounds b)
        {
            const int walnut=0x733B21, brass=0xE1AC52;
            if(type==14)
            {
                // The canvas has zero depth and can face either wall axis.
                bool alongX=b.size.x>b.size.z;
                var axis=alongX ? Vector3.right : Vector3.forward;
                float half=Mathf.Max(b.extents.x,b.extents.z);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var horizontal=b.center+Vector3.up*(sign*b.extents.y);
                    var vertical=b.center+axis*(sign*half);
                    Box(horizontal,axis*(2*half)+Vector3.one*.085f,walnut);
                    Box(vertical,Vector3.up*b.size.y+Vector3.one*.085f,walnut);
                    for(int side=-1;side<=1;side+=2)
                        Ball(horizontal+axis*(side*half),Vector3.one*.134f,brass);
                    var p=horizontal-Vector3.up*(sign*.056f);
                    Rod(p-axis*half,p+axis*half,.019f,.019f,brass);
                    p=vertical-axis*(sign*.056f);
                    Rod(p-Vector3.up*b.extents.y,p+Vector3.up*b.extents.y,.019f,.019f,brass);
                }
                return;
            }

            // koh_goods.json includes the wall. The mattress top is at 0.5.
            foreach(float z in new[]{b.min.z,b.max.z})
            {
                Box(new Vector3(b.center.x,.23f,z),new Vector3(b.size.x,.19f,.054f),walnut);
                for(int i=0;i<2;i++)
                {
                    var p=new Vector3(i==0?b.min.x:b.max.x,0,z);
                    float height=type==2 ? b.max.y-.26f : .55f;
                    Rod(p,p+Vector3.up*height,.061f,.045f,walnut);
                    foreach(float h in new[]{.09f,.36f,height-.06f})
                        Rod(p+Vector3.up*h,p+Vector3.up*(h+.04f),.066f,.066f,brass);
                    Ball(p+Vector3.up*height,Vector3.one*.13f,brass);
                    if(type==2)
                        Rod(p+Vector3.up*height,new Vector3(b.center.x,b.max.y,z),.036f,.036f,brass);
                }
            }
        }
    }
}
