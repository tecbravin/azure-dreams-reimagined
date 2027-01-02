using UnityEngine;

namespace AzureDreamsReimagined
{
    internal sealed partial class HomeModel
    {
        // Preserve each atlas island. Displacement uses object coordinates across tile seams.
        internal static Mesh Relief(Mesh source,int type,Vector3 outward)
        {
            var b=source.bounds;
            var v=source.vertices;
            var uv=source.uv;
            int steps=type==18 ? 12 : type>=15 ? 8 : 4;
            int stride=steps+1;
            var points=new Vector3[v.Length/4*stride*stride];
            var coords=new Vector2[points.Length];
            var triangles=new int[v.Length/4*steps*steps*6];
            int n=0,k=0;
            for(int q=0;q<v.Length;q+=4)
            for(int j=0;j<=steps;j++)
            for(int i=0;i<=steps;i++)
            {
                float x=i/(float)steps,y=j/(float)steps;
                var p=Vector3.Lerp(Vector3.Lerp(v[q],v[q+1],x),Vector3.Lerp(v[q+2],v[q+3],x),y);
                coords[n]=Vector2.Lerp(Vector2.Lerp(uv[q],uv[q+1],x),Vector2.Lerp(uv[q+2],uv[q+3],x),y);
                var d=p-b.center;
                if(type==18)
                    p.z-=.22f*Mathf.Max(0,1-d.x*d.x/1.3f-d.y*d.y/.54f);
                else if(type>=15)
                {
                    float u=Mathf.Max(Mathf.Abs(d.x),Mathf.Abs(d.z)), h=Mathf.Abs(d.y);
                    p+=outward*(type==15 ? .045f*(1-h*h) : .012f+.078f*Mathf.Pow(u*h,6));
                }
                else if(type==9)
                    p.y+=.012f+.085f*Mathf.Exp(-d.x*d.x*.65f)+.012f*Mathf.Sin(5*d.x+2*d.z);
                else
                {
                    float edge=Mathf.Min(b.extents.x-Mathf.Abs(d.x),b.extents.z-Mathf.Abs(d.z));
                    p.y+=.022f+Mathf.Clamp01(edge*4)*(type==7 ? .036f+.009f*Mathf.Sin(8*d.x)*Mathf.Cos(8*d.z) : .009f);
                }
                points[n]=p;
                if(i<steps && j<steps)
                {
                    triangles[k++]=n; triangles[k++]=n+1; triangles[k++]=n+stride;
                    triangles[k++]=n+stride; triangles[k++]=n+1; triangles[k++]=n+stride+1;
                }
                n++;
            }
            var result=new Mesh {name=source.name+" relief",vertices=points,uv=coords,triangles=triangles};
            result.RecalculateNormals();
            return result;
        }

        void Paper(int type,Bounds b)
        {
            var axis=b.size.x>b.size.z ? Vector3.right : Vector3.forward;
            foreach(int sign in new[]{-1,1})
            {
                var p=b.center+Vector3.up*(b.extents.y*sign);
                if(type==15)
                {
                    Rod(p-axis*1.07f,p+axis*1.07f,.047f,.047f,0x713722);
                    foreach(int side in new[]{-1,1})
                        Ball(p+axis*(side*1.07f),Vector3.one*.12f,0xDFAC54);
                }
                else
                    foreach(int side in new[]{-1,1})
                        Ball(p-Vector3.up*(sign*.12f)+axis*(side*.88f),Vector3.one*.075f,0xD69C4A);
            }
        }
    }
}
