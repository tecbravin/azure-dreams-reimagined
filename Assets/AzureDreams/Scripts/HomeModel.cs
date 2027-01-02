using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    internal sealed partial class HomeModel
    {
        readonly List<Vector3> vertices = new();
        readonly List<Color32> colors = new();
        readonly List<int> indices = new();
        bool active;
        int phase;

        internal Mesh Build(int type, Bounds bounds, int state)
        {
            active = state > 0;
            phase = state;
            if (type is 1 or 2 or 14) Trim(type, bounds);
            else if (type >= 19 && type <= 22) Appliances(type);
            else if(type is 9 or 10) Head(type);
            else if(type is 6 or 7 or 8) Rug(type,bounds);
            else if(type is 15 or 16) Paper(type,bounds);
            else Props(type);
            if (vertices.Count == 0) return null;
            var mesh = new Mesh { name = "House furnishing " + type };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int rgb)
        {
            var n = Vector3.Cross(b-a,c-a).normalized;
            float shade = .81f + .19f * Vector3.Dot(n,new Vector3(-.36f,.8f,-.48f));
            var color = new Color32((byte)((rgb>>16)*shade),(byte)(((rgb>>8)&255)*shade),(byte)((rgb&255)*shade),255);
            int i = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            for(int k=0;k<4;k++) colors.Add(color);
            indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            if(d != c && d != a) { indices.Add(i); indices.Add(i+2); indices.Add(i+3); }
        }

        void Box(Vector3 center, Vector3 size, int rgb)
        {
            var x=Vector3.right*size.x*.5f;
            var y=Vector3.up*size.y*.5f;
            var z=Vector3.forward*size.z*.5f;
            void Side(Vector3 p,Vector3 u,Vector3 v)
            {
                Face(p-u-v,p+u-v,p+u+v,p-u+v,rgb);
            }
            Side(center+x,y,z); Side(center-x,z,y);
            Side(center+y,z,x); Side(center-y,x,z);
            Side(center+z,x,y); Side(center-z,y,x);
        }

        void Rod(Vector3 from, Vector3 to, float radiusA, float radiusB, int rgb)
        {
            var axis=(to-from).normalized;
            if(axis==Vector3.zero) return;
            var u=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f ? Vector3.right : Vector3.up).normalized;
            var v=Vector3.Cross(axis,u);
            Vector3 prev=u;
            for(int i=1;i<=12;i++)
            {
                float t=i*Mathf.PI/6;
                var next=u*Mathf.Cos(t)+v*Mathf.Sin(t);
                var a=from+prev*radiusA; var b=from+next*radiusA;
                var c=to+next*radiusB; var d=to+prev*radiusB;
                if(radiusA>0) { Face(a,b,c,d,rgb); Face(from,b,a,a,rgb); }
                else Face(a,c,d,d,rgb);
                if(radiusB>0) Face(to,d,c,c,rgb);
                prev=next;
            }
        }

        void Ball(Vector3 center, Vector3 size, int rgb)
        {
            Vector3 Point(int i,int j)
            {
                float a=i*Mathf.PI/6, b=j*Mathf.PI/8;
                return center+Vector3.Scale(size,new Vector3(Mathf.Cos(a)*Mathf.Cos(b),Mathf.Sin(b),Mathf.Sin(a)*Mathf.Cos(b)))*.5f;
            }
            for(int j=-4;j<4;j++)
            for(int i=0;i<12;i++)
            {
                var a=Point(i,j); var b=Point(i,j+1);
                var c=Point(i+1,j+1); var d=Point(i+1,j);
                if(j==3) Face(a,b,d,d,rgb);
                else Face(a,b,c,j==-4 ? c : d,rgb);
            }
        }
    }
}
