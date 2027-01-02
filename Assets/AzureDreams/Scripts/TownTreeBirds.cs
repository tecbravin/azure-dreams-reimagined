using System;
using System.Collections.Generic;
using UnityEngine;
using AzureDreamsReimagined.Rendering;
using Random = UnityEngine.Random;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Birds perched in the town's trees (art: Resources/Town/Critters/CatBird.png, the original "Cat &amp; Bird" sheet).
    /// They fly off, away from Koh, when he comes too close, and settle back in their tree a while after he has left.
    /// Presentation only: no colliders, not saved. Created by TowerGameController.CreateTreeCatAndBirds.
    /// </summary>
    public sealed class TownTreeBirds : MonoBehaviour
    {
        private const string Texture = "Town/Critters/CatBird";
        // The extracted atlas is 147x150. Reimagined replaces it with a uniformly 8x sheet.
        private const int NativeAtlasWidth = 147;
        private const int NativeAtlasHeight = 150;
        private const float StartleDistance = 3.6f;
        private const float ActiveDistance = 40f;
        // (x0, y0, x1, y1) in the PNG, top-left origin, inclusive; frames face left.
        private static readonly int[][] Boxes =
        {
            new[] { 77, 7, 91, 17 }, new[] { 94, 6, 106, 16 }, new[] { 113, 6, 122, 16 }, new[] { 128, 6, 138, 16 },     // 0..3 perched
            new[] { 80, 24, 91, 32 }, new[] { 95, 22, 106, 33 }, new[] { 110, 21, 124, 33 }, new[] { 128, 21, 138, 33 }, // 4..7 flying
        };

        private enum BirdState { Perched, Fleeing, Away }

        private sealed class Perch
        {
            public Transform root; public SpriteRenderer renderer; public CameraFacingSprite facing;
            public Vector3 seat; public BirdState state = BirdState.Perched;
            public Vector3 flight; public float until, nextShuffle;
        }

        private readonly List<Perch> _perches = new();
        private Sprite[] _frames;
        private Transform _player;

        private void OnEnable()
        {
            AssetMode.Changed += RefreshFrames;
            if (_frames != null) RefreshFrames();
        }

        private void OnDisable() => AssetMode.Changed -= RefreshFrames;

        public static TownTreeBirds Create(Transform parent, IEnumerable<Vector3> seats, Transform player)
        {
            var go = new GameObject("Town tree birds");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<TownTreeBirds>();
            view._player = player;
            if (!view.Build(seats)) { Destroy(go); return null; }
            return view;
        }

        private bool Build(IEnumerable<Vector3> seats)
        {
            var texture = AssetMode.Load<Texture2D>(Texture);
            if (!texture) return false;
            _frames = CreateFrames(texture);
            foreach (var seat in seats)
            {
                var go = new GameObject("Tree bird");
                go.transform.SetParent(transform, false);
                var perch = new Perch
                {
                    root = go.transform, renderer = go.AddComponent<SpriteRenderer>(),
                    facing = go.AddComponent<CameraFacingSprite>(), seat = seat, nextShuffle = Time.time + Random.Range(.5f, 3f)
                };
                go.AddComponent<ActorSpriteDepth>();
                go.transform.position = seat;
                perch.renderer.sprite = _frames[Random.Range(0, 4)];
                perch.facing.FaceMonster(new Vector3(Random.value < .5f ? -1f : 1f, 0f, 0f));
                _perches.Add(perch);
            }
            return _perches.Count > 0;
        }

        private static Sprite[] CreateFrames(Texture2D texture)
        {
            // A packed sheet (Tools/pack_sheets.py: the 5 cat boxes, then the 8 birds) keeps its scale in the cell field.
            var pack = ResidentAtlasPack.Load(Texture, texture);
            float scaleX = pack != null ? pack.Cell : (float)texture.width / NativeAtlasWidth;
            float scaleY = pack != null ? pack.Cell : (float)texture.height / NativeAtlasHeight;
            float scale = (scaleX + scaleY) * 0.5f;
            float ppu = RetailTownResidentSpriteView.TownPixelsPerUnit * scale;
            return Array.ConvertAll(Boxes, box =>
            {
                var rect = new Rect(
                    box[0] * scaleX,
                    (NativeAtlasHeight - 1 - box[3]) * scaleY,
                    (box[2] - box[0] + 1) * scaleX,
                    (box[3] - box[1] + 1) * scaleY);
                return ResidentAtlasPack.Cut(texture, pack, 5 + Array.IndexOf(Boxes, box), rect, new Vector2(0.5f, 0.1f), ppu);
            });
        }

        private static int FrameIndex(Sprite[] frames, Sprite sprite)
        {
            if (frames == null || !sprite) return 0;
            for (int i = 0; i < frames.Length; i++) if (frames[i] == sprite) return i;
            return 0;
        }

        private void RefreshFrames()
        {
            if (!this || !isActiveAndEnabled || _perches.Count == 0) return;
            var texture = AssetMode.Load<Texture2D>(Texture);
            if (!texture) return;

            var oldFrames = _frames;
            var newFrames = CreateFrames(texture);
            _frames = newFrames;
            foreach (var perch in _perches)
                perch.renderer.sprite = _frames[FrameIndex(oldFrames, perch.renderer.sprite)];
            DestroyFrames(oldFrames);
        }

        private static void DestroyFrames(Sprite[] frames)
        {
            if (frames == null) return;
            foreach (var frame in frames)
            {
                if (!frame) continue;
                Rendering.SpriteCells.Remove(frame);
                if (Application.isPlaying) Destroy(frame);
                else DestroyImmediate(frame);
            }
        }

        private void OnDestroy()
        {
            AssetMode.Changed -= RefreshFrames;
            DestroyFrames(_frames);
        }

        /// <summary>One of the birds sitting within range, for its call.</summary>
        internal bool TryPerched(Vector3 from, float range, int pick, out Vector3 at)
        {
            at = default;
            for (int i = 0; i < _perches.Count; i++)
            {
                var perch = _perches[(i + pick) % _perches.Count];
                if (perch.state != BirdState.Perched || Flat(from - perch.seat).sqrMagnitude > range * range) continue;
                at = perch.seat;
                return true;
            }
            return false;
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        private void Update()
        {
            if (!_player) return;
            float now = Time.time;
            var koh = _player.position;
            float activeSq = ActiveDistance * ActiveDistance;
            float startleSq = StartleDistance * StartleDistance;
            float returnSq = (StartleDistance * 2f) * (StartleDistance * 2f);
            for (int i = 0; i < _perches.Count; i++)
            {
                var perch = _perches[i];
                float distSq = Flat(koh - perch.seat).sqrMagnitude;
                switch (perch.state)
                {
                    case BirdState.Perched:
                        if (distSq > activeSq) break; // far away: nothing to animate
                        if (distSq < startleSq)
                        {
                            var away = Flat(perch.seat - koh);
                            if (away.sqrMagnitude < .01f) away = new Vector3(Random.value - .5f, 0f, Random.value - .5f);
                            away.Normalize();
                            perch.flight = (away + new Vector3(Random.Range(-.35f, .35f), 0f, Random.Range(-.35f, .35f))).normalized;
                            perch.state = BirdState.Fleeing;
                            perch.until = now + Random.Range(2.6f, 3.6f);
                            perch.facing.FaceMonster(perch.flight);
                            break;
                        }
                        if (now >= perch.nextShuffle)
                        {
                            perch.nextShuffle = now + Random.Range(.7f, 2.4f);
                            perch.renderer.sprite = _frames[Random.Range(0, 4)];
                            if (Random.value < .25f) perch.facing.FaceMonster(new Vector3(Random.value < .5f ? -1f : 1f, 0f, 0f));
                        }
                        break;
                    case BirdState.Fleeing:
                        perch.renderer.sprite = _frames[4 + (int)(now * 15f) % 4];
                        var step = perch.flight * 5f + Vector3.up * 1.6f;
                        perch.root.position += step * Time.deltaTime;
                        if (now >= perch.until)
                        {
                            perch.state = BirdState.Away;
                            perch.root.gameObject.SetActive(false);
                            perch.until = now + Random.Range(25f, 40f);
                        }
                        break;
                    case BirdState.Away:
                        // Comes back once the time has passed and Koh is not standing under the tree.
                        if (now >= perch.until && distSq > returnSq)
                        {
                            perch.state = BirdState.Perched;
                            perch.root.position = perch.seat;
                            perch.root.gameObject.SetActive(true);
                            perch.renderer.sprite = _frames[Random.Range(0, 4)];
                        }
                        break;
                }
            }
        }
    }
}
