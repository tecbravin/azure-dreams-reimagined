using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private readonly HashSet<Vector2Int> _sprungGoUpTraps = new();

        private static float GoUpSpringHeight(float progress)
        {
            float t = Mathf.Clamp01(progress);
            if (t < .18f) return Mathf.Lerp(.25f, .07f, t / .18f);
            if (t < .44f) return Mathf.Lerp(.07f, 1.15f, Mathf.Sin((t - .18f) / .26f * Mathf.PI * .5f));
            float settle = (t - .44f) / .56f;
            return Mathf.Max(.12f, .3f + .85f * Mathf.Cos(settle * Mathf.PI * 3f) * (1f - settle) * (1f - settle));
        }

        private Material _trapLineMaterial;

        private IEnumerator PresentGoUpSpring(Vector2Int cell)
        {
            var root = new GameObject("Go Up trap - compressing spring");
            root.transform.SetParent(transform, false);
            _generated.Add(root);
            var line = root.AddComponent<LineRenderer>();
            // One shared material: a new one per trigger was never destroyed.
            if (!_trapLineMaterial) _trapLineMaterial = new Material(Shader.Find("Sprites/Default")) { name = "Trap spring line (runtime)" };
            line.sharedMaterial = _trapLineMaterial;
            line.useWorldSpace = true; line.positionCount = 73;
            line.startWidth = line.endWidth = .045f * TrapVisualScale;
            line.startColor = new Color(.42f,.34f,.20f); line.endColor = new Color(.95f,.94f,.75f);
            line.numCornerVertices = 2; line.numCapVertices = 2;
            var points = new Vector3[line.positionCount];
            var origin = new Vector3(cell.x, TowerGroundY(cell) + .045f, cell.y);
            try
            {
                for (float elapsed = 0f; elapsed < .65f; elapsed += Time.deltaTime * TowerAnimationSpeed * .7f)
                {
                    if (!line) yield break;
                    float height = GoUpSpringHeight(elapsed / .65f);
                    for (int i = 0; i < points.Length; i++)
                    {
                        float t = i / (float)(points.Length - 1), angle = t * Mathf.PI * 12f;
                        points[i] = origin + TrapVisualScale *
                            new Vector3(Mathf.Cos(angle) * .19f, t * height, Mathf.Sin(angle) * .19f);
                    }
                    line.SetPositions(points);
                    yield return null;
                }
            }
            finally
            {
                if (root) RemoveGenerated(root);
            }
        }

        private static Color BlastTrapColor(float progress)
        {
            float t = Mathf.Clamp01(progress);
            var color = t < .16f ? Color.Lerp(new Color(1f,1f,.88f),new Color(1f,.65f,.06f),t/.16f)
                : t < .48f ? Color.Lerp(new Color(1f,.65f,.06f),new Color(.85f,.16f,.025f),(t-.16f)/.32f)
                : Color.Lerp(new Color(.40f,.28f,.20f),new Color(.18f,.18f,.18f),(t-.48f)/.52f);
            color.a = 1f - Mathf.InverseLerp(.45f,1f,t);
            return color;
        }

        private IEnumerator PresentBlastTrap(Vector2Int center)
        {
            // With Particles off the orbs below draw the blast: it shows which tiles were hit.
            var fire = AssetMode.IsReimagined && ParticlesEnabled ? AssetMode.Load<GameObject>("FX/FX_Fire") : null;
            if (fire)
            {
                // Remake: a particle explosion (fire and smoke) on each tile of the cross. As in the original, the arms
                // run outwards one tile per tick (30 per second).
                var tiles = new List<(int Ring, Vector3 Position)>(4 * BombArmLength + 1);
                foreach (var (cell, _) in BombTrapCells(center))
                    if (InsideMap(cell) && !_walls.Contains(cell))
                        tiles.Add((Mathf.Abs(cell.x - center.x) + Mathf.Abs(cell.y - center.y), CellPosition(cell)));
                tiles.Sort((a, b) => a.Ring.CompareTo(b.Ring));
                ReserveBlastFx(tiles.Count);
                var layout = _towerFloorLayout;
                int next = 0;
                for (float elapsed = 0f; next < tiles.Count; elapsed += Time.deltaTime * TrapAnimationSpeed)
                {
                    if (_area != Area.Tower || _towerFloorLayout != layout) yield break;
                    for (; next < tiles.Count && tiles[next].Ring <= elapsed * 30f; next++)
                        SpawnFx(fire, tiles[next].Position, TrapAnimationSpeed);
                    yield return null;
                }
                yield break;
            }
            var puffs = _blastBuffers.Count > 0 ? _blastBuffers.Pop() : new List<(SpriteRenderer View, Vector3 Origin, float Angle)>(32);
            foreach (var (cell, centre) in BombTrapCells(center))
            {
                if (!InsideMap(cell) || _walls.Contains(cell)) continue;
                for (int i = 0; i < (centre ? 6 : 3); i++)
                {
                    var puff = RentOrb(Color.white, CellPosition(cell));
                    puff.sortingOrder = 8;
                    puffs.Add((puff, CellPosition(cell) - Vector3.up*.3f, centre && i == 5 ? float.NaN : i*Mathf.PI*2f/(centre ? 5f : 3f)));
                }
            }
            try
            {
                for (float elapsed = 0f; elapsed < .7f; elapsed += Time.deltaTime * TrapAnimationSpeed)
                {
                    if (puffs.Count == 0 || !puffs[0].View) yield break;
                    float t = elapsed/.7f;
                    var right = _gameCamera ? _gameCamera.transform.right : Vector3.right;
                    var up = _gameCamera ? _gameCamera.transform.up : Vector3.up;
                    foreach (var puff in puffs)
                    {
                        if (!puff.View) continue;
                        bool core = float.IsNaN(puff.Angle);
                        float angle = core ? 0f : puff.Angle;
                        float spread = core ? 0f : Mathf.Lerp(.025f,.48f,Mathf.Sqrt(t));
                        puff.View.transform.position = puff.Origin + right*(Mathf.Cos(angle)*spread) +
                            up*(Mathf.Sin(angle)*spread + t*.5f);
                        puff.View.transform.localScale = Vector3.one * Mathf.Lerp(.30f,.85f,t);
                        var color = BlastTrapColor(core ? t * .65f : t);
                        color.a = 1f - Mathf.InverseLerp(.45f, 1f, t);
                        puff.View.color = color;
                    }
                    yield return null;
                }
            }
            finally
            {
                foreach (var puff in puffs) if (puff.View) ReturnOrb(puff.View);
                puffs.Clear();
                if (_blastBuffers.Count < 4) _blastBuffers.Push(puffs);
            }
        }

        private readonly Stack<List<(SpriteRenderer View, Vector3 Origin, float Angle)>> _blastBuffers = new(4);
    }
}
