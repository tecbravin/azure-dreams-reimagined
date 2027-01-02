using UnityEngine;

namespace AzureDreamsReimagined
{
    internal sealed partial class TownDetailBuilder
    {
        // Relief fitted to Art67 town built. Preserve the underlying captures and collision.
        private void Coping(Vector3 a, Vector3 b, float height, float depth, float light)
        {
            var rise = Vector3.up * height;
            var back = Vector3.back * depth;
            var cell = _cells["WellWall"];
            Face(a, b, b + rise, a + rise, Vector3.forward, cell, light, .1f,.76f,.86f,.98f);
            Face(b+back, a+back, a+back+rise, b+back+rise, Vector3.back, cell, light, .1f,.76f,.86f,.98f);
            Face(a+rise,b+rise,b+rise+back,a+rise+back,Vector3.Cross(b-a,back).normalized,cell,1f,.1f,.7f,.9f,.95f);
            Face(a+back,a,a+rise,a+rise+back,Vector3.left,cell,.75f);
            Face(b,b+back,b+back+rise,b+rise,Vector3.right,cell,.75f);
        }

        internal void BridgeCaps(float z)
        {
            // Each sloped parapet has four spans mirrored about x=58.5.
            for (int side = -1; side <= 1; side += 2)
            {
                float front = z + side * 1.75f + .30f;
                Vector3 Edge(int i) => new(55+i, Mathf.Min(i,7-i) switch
                {
                    0 => 0f, 1 => 1.25f, 2 => 2f, _ => 2.25f
                }, front);
                for (int i=0;i<7;i++)
                {
                    var a = Edge(i);
                    var b = Edge(i+1);
                    var gap = (b-a)*.008f;
                    Coping(a+gap-Vector3.up*.018f,b-gap-Vector3.up*.018f,.085f,.60f,.86f);
                }
            }
        }

        internal void Temple(Vector2 offset)
        {
            for (int side=-1;side<=1;side+=2)
            {
                var center = new Vector3(74+offset.x+side*1.28f,0,38.55f+offset.y);
                Tube(center,.32f,1f,1.29f,"WellWall",20,2,.74f,1f);
                Tube(center,.24f,1.29f,3.78f,"WellWall",20,2,.88f,1f);
                Tube(center,.32f,3.78f,4.02f,"WellWall",20,2,.74f,1f);
                foreach (float h in new[]{1.29f,3.78f})
                {
                    var ledge = center+new Vector3(0,h-.04f,.35f);
                    Coping(ledge-Vector3.right*.35f,ledge+Vector3.right*.35f,.09f,.7f,1f);
                }
            }
        }

        internal void StonePortal(Vector2 at)
        {
            // Keep clear of the moving leaf, including its top at 1.785.
            var origin = new Vector3(at.x,1.46f,at.y+.088f);
            var cell = _cells["WellWall"];
            Vector3 Arc(float t,float r) => origin + new Vector3(Mathf.Cos(t)*r,Mathf.Sin(t)*r*.64f,0);
            for (int i=0;i<15;i++)
            {
                float left = (i+.025f)*Mathf.PI/15, right = (i+.975f)*Mathf.PI/15;
                float outer = i==7 ? .84f : .78f;
                var a=Arc(left,.61f);
                var b=Arc(left,outer);
                var c=Arc(right,outer);
                var d=Arc(right,.61f);
                var back=Vector3.back*.105f;
                Face(a,b,c,d,Vector3.forward,cell,i==7 ? 1f : .91f,.1f,.74f,.32f,.98f);
                var n=((b+c)*.5f-origin).normalized;
                Face(b,b+back,c+back,c,n,cell,.89f);
                Face(d,d+back,a+back,a,-n,cell,.63f);
            }
        }
    }
}
