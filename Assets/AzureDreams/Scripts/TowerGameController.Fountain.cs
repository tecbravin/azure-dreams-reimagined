using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private GameObject _fountainCollisionRoot;
        private readonly Dictionary<Vector2Int, List<FountainFace>> _fountainFaces = new();
        // Water of the basin and the jet (page_44_clut_32390 / 32448) is not solid: inside the basin Koh
        // stands knee-deep (surface - FountainWadeDepth), so he can jump in over the rim and out again.
        private readonly Dictionary<Vector2Int, List<FountainFace>> _fountainWater = new();
        private readonly HashSet<Vector2Int> _fountainBeds = new();
        private const float FountainWadeDepth = 0.35f;
        // Measured on Construction/fountain.bytes: the basin rim rises from Y1 to Y1.5.
        private const float FountainRimHeight = 1.5f;
        private const float FountainRimStep = .5f;
        private struct FountainFace
        {
            public Vector3 A, B, C;
            public bool Height(Vector2 p, out float height)
            {
                float area = (B.x-A.x)*(C.z-A.z)-(B.z-A.z)*(C.x-A.x);
                if (Mathf.Abs(area)<.00001f) { height=0f; return false; }
                float u=((p.x-A.x)*(C.z-A.z)-(p.y-A.z)*(C.x-A.x))/area;
                float v=((B.x-A.x)*(p.y-A.z)-(B.z-A.z)*(p.x-A.x))/area;
                height=A.y+u*(B.y-A.y)+v*(C.y-A.y);
                return u>=-.0001f && v>=-.0001f && u+v<=1.0001f;
            }
        }

        private void SetupFountainCollision(GameObject root, Mesh mesh)
        {
            _fountainCollisionRoot=root;
            _fountainFaces.Clear();
            _fountainBeds.Clear();
            _fountainWater.Clear();
            var solidIndices = new List<int>();
            var vertices=mesh.vertices;
            var materials=root.TryGetComponent<MeshRenderer>(out var meshRenderer) ? meshRenderer.sharedMaterials : null;
            for(int sub=0;sub<mesh.subMeshCount;sub++)
            {
            var texture=materials!=null && sub<materials.Length && materials[sub] && materials[sub].mainTexture ? materials[sub].mainTexture.name : "";
            // Each lower leaf card spans one raised soil tile (Construction/fountain.bytes).
            // Keep its footprint, not the height of the foliage or overhanging petals.
            if (texture == "page_8_clut_29577")
            {
                var leaves = mesh.GetTriangles(sub);
                for (int i = 0; i < leaves.Length; i += 3)
                {
                    var center = root.transform.TransformPoint((vertices[leaves[i]] +
                        vertices[leaves[i+1]] + vertices[leaves[i+2]]) / 3f);
                    _fountainBeds.Add(new Vector2Int(Mathf.FloorToInt(center.x), Mathf.FloorToInt(center.z)));
                }
                continue;
            }
            if (TownFlowerVariant(texture) != 0 || TownPlantVariant(texture) != 0 || texture == "page_8_clut_29578") continue;
            bool water=texture is "page_44_clut_32390" or "page_44_clut_32448";
            bool jet=texture=="page_44_clut_32448";
            var indices=mesh.GetTriangles(sub);
            if (!water) solidIndices.AddRange(indices);
            for(int i=0;i<indices.Length;i+=3)
            {
                var face=new FountainFace { A=root.transform.TransformPoint(vertices[indices[i]]), B=root.transform.TransformPoint(vertices[indices[i+1]]), C=root.transform.TransformPoint(vertices[indices[i+2]]) };
                float area=(face.B.x-face.A.x)*(face.C.z-face.A.z)-(face.B.z-face.A.z)*(face.C.x-face.A.x);
                if(Mathf.Abs(area)<.00001f)continue;
                int x0=Mathf.FloorToInt(Mathf.Min(face.A.x,Mathf.Min(face.B.x,face.C.x))), x1=Mathf.FloorToInt(Mathf.Max(face.A.x,Mathf.Max(face.B.x,face.C.x)));
                int z0=Mathf.FloorToInt(Mathf.Min(face.A.z,Mathf.Min(face.B.z,face.C.z))), z1=Mathf.FloorToInt(Mathf.Max(face.A.z,Mathf.Max(face.B.z,face.C.z)));
                if(jet)continue; // the falling water is neither ground nor obstacle
                var table=water ? _fountainWater : _fountainFaces;
                for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
                {
                    var cell=new Vector2Int(x,z);
                    if(!table.TryGetValue(cell,out var faces))table[cell]=faces=new List<FountainFace>();
                    faces.Add(face);
                }
            }
            }

            var solidMesh = new Mesh { name = "Fountain stone collision", indexFormat = mesh.indexFormat };
            solidMesh.vertices = vertices;
            solidMesh.SetTriangles(solidIndices, 0);
            _constructionGeometry.Add(solidMesh);
            root.AddComponent<MeshCollider>().sharedMesh = solidMesh;
        }

        /// <summary>Surface height of the fountain's basin water at a point, or -infinity.</summary>
        private float FountainWaterSurface(Vector3 point)
        {
            if(_interior || !_fountainCollisionRoot)return float.NegativeInfinity;
            if(!_fountainWater.TryGetValue(new Vector2Int(Mathf.FloorToInt(point.x),Mathf.FloorToInt(point.z)),out var faces))return float.NegativeInfinity;
            float top=float.NegativeInfinity;
            foreach(var face in faces)
                if(face.Height(new Vector2(point.x,point.z),out float y))top=Mathf.Max(top,y);
            return top;
        }

        private float FountainSurface(Vector3 point, float ceiling=float.PositiveInfinity)
        {
            if(_interior || !_fountainCollisionRoot)return float.NegativeInfinity;
            _fountainFaces.TryGetValue(new Vector2Int(Mathf.FloorToInt(point.x),Mathf.FloorToInt(point.z)),out var faces);
            float top=float.NegativeInfinity;
            if(faces!=null)
            foreach(var face in faces)
                if(face.Height(new Vector2(point.x,point.z),out float y) && y<=ceiling+.001f)top=Mathf.Max(top,y);
            // Inside the basin the floor is the water, knee-deep.
            float water=FountainWaterSurface(point);
            if(!float.IsNegativeInfinity(water))top=Mathf.Max(top,water-FountainWadeDepth);
            return top;
        }

        private bool TouchesFountainBed(Vector3 point, float radius)
        {
            if (_interior || !_fountainCollisionRoot || _fountainBeds.Count == 0) return false;
            // Include the shared edge when a floor probe lands exactly on a tile boundary.
            radius += .0001f;
            int endX = Mathf.FloorToInt(point.x + radius), endZ = Mathf.FloorToInt(point.z + radius);
            for (int z = Mathf.FloorToInt(point.z - radius); z <= endZ; z++)
                for (int x = Mathf.FloorToInt(point.x - radius); x <= endX; x++)
                    if (_fountainBeds.Contains(new Vector2Int(x,z))) return true;
            return false;
        }

        private float FountainObstacleTop(Vector3 point,float radius)
        {
            float top=FountainSurface(point);
            if(radius<=0f) return top > 1.01f ? top : TouchesFountainBed(point, 0f) ? 1f : float.NegativeInfinity;
            for(int i=0;i<8;i++)
            {
                float angle=i*Mathf.PI*.25f;
                top=Mathf.Max(top,FountainSurface(point+new Vector3(Mathf.Cos(angle)*radius,0f,Mathf.Sin(angle)*radius)));
            }
            if (top > 1.01f) return top;
            return TouchesFountainBed(point, radius) ? 1f : float.NegativeInfinity;
        }

        private float FountainRimStepHeight(Vector3 destination, float feetHeight)
        {
            if (feetHeight < .9f - TownGroundTolerance || !_fountainCollisionRoot || _interior)
                return feetHeight;
            // Only the ring around the fountain basin is a step. The centre pedestal and
            // nearby raised planters continue to use their own solid triangles.
            Vector2 fromCentre = new(destination.x - 63.5f, destination.z - 71.5f);
            if (fromCentre.sqrMagnitude > 3.6f * 3.6f) return feetHeight;
            float rim = FountainObstacleTop(destination, TownActorRadius);
            return rim <= FountainRimHeight + TownGroundTolerance &&
                (rim <= feetHeight + FountainRimStep + TownGroundTolerance ||
                 feetHeight >= 1.25f - FountainWadeDepth - TownGroundTolerance &&
                 !float.IsNegativeInfinity(FountainWaterSurface(destination)))
                ? Mathf.Max(feetHeight, rim) : feetHeight;
        }

        private bool FountainWalkwayOpen(Vector3 point, float radius)
        {
            // At the bed edge the footprint straddles grass and stone. Let the
            // obstacle height handle clearance instead of rejecting the mixed floor.
            if (TouchesFountainBed(point, radius))
            {
                float floor = RetailTownGround(point);
                return floor >= -.75f && floor <= 1.01f;
            }
            float ground = FountainSurface(point, FountainRimHeight + TownGroundTolerance);
            if (float.IsNegativeInfinity(ground) || ground < -.75f) return false;
            for (int i = 0; i < 4; i++)
            {
                float angle = i * Mathf.PI * .5f;
                float side = FountainSurface(point + new Vector3(Mathf.Cos(angle) * radius, 0f,
                    Mathf.Sin(angle) * radius), FountainRimHeight + TownGroundTolerance);
                if (float.IsNegativeInfinity(side) || side < -.75f) return false;
            }
            return true;
        }
    }
}
