using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TownInteriorScene
    {
        private List<(Rect Bounds, float Top)> _lowObstacles;

        /// <summary>
        /// Highest captured triangle (any orientation: table tops, legs, aprons, cabinets, walls) between
        /// 0.2 and 1.3 above the floor that overlaps a disc. Used to stage actors where no furniture is in the
        /// way; the walkable navigation map ignores pieces such as table legs. Parsed once, in remake frame.
        /// </summary>
        internal float LowObstacleTop(Vector3 position, float radius)
        {
            if (_lowObstacles == null)
            {
                _lowObstacles = new List<(Rect, float)>();
                var data = geometry ? JsonUtility.FromJson<Geometry>(geometry.text) : null;
                if (data?.vertices != null && data.surfaces != null)
                    foreach (var surface in data.surfaces)
                    {
                        var triangles = surface.triangles;
                        if (triangles == null) continue;
                        for (int i = 0; i + 2 < triangles.Length; i += 3)
                        {
                            Vector3 a = data.vertices[triangles[i]], b = data.vertices[triangles[i + 1]], c = data.vertices[triangles[i + 2]];
                            float minY = Mathf.Min(a.y, b.y, c.y), maxY = Mathf.Max(a.y, b.y, c.y);
                            if (maxY < .2f || minY > 1.3f) continue;
                            _lowObstacles.Add((Rect.MinMaxRect(Mathf.Min(a.x, b.x, c.x), Mathf.Min(a.z, b.z, c.z),
                                Mathf.Max(a.x, b.x, c.x), Mathf.Max(a.z, b.z, c.z)), maxY));
                        }
                    }
            }
            position = MapLayoutPosition(position);
            float top = float.NegativeInfinity;
            foreach (var (bounds, height) in _lowObstacles)
                if (position.x > bounds.xMin - radius && position.x < bounds.xMax + radius &&
                    position.z > bounds.yMin - radius && position.z < bounds.yMax + radius)
                    top = Mathf.Max(top, height);
            return top;
        }
    }
}
