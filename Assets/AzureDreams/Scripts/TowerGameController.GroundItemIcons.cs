using System.Collections;
using System.Collections.Generic;
using AzureDreamsReimagined.Rendering;
using UnityEngine;
using UnityEngine.Networking;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private sealed class GroundItemIcon
        {
            public string Path;
            public Sprite Sprite;
            public bool Queued;
            public readonly List<GroundItemIconView> Views = new();
        }

        private readonly struct GroundItemIconView
        {
            public readonly SpriteRenderer Renderer;
            public readonly Sprite OriginalSprite;
            public readonly MeshRenderer Placeholder;

            private readonly float _redesignedScale;

            public GroundItemIconView(SpriteRenderer renderer, MeshRenderer placeholder, float redesignedScale)
            {
                _redesignedScale = redesignedScale;
                Renderer = renderer;
                OriginalSprite = renderer.sprite;
                Placeholder = placeholder;
            }

            public void Show(Sprite icon)
            {
                if (!Renderer) return;
                var sprite = icon ? icon : OriginalSprite;
                if (sprite && Renderer.sprite && sprite != Renderer.sprite)
                    Renderer.transform.localScale *= SpriteSize(Renderer.sprite) / SpriteSize(sprite) *
                        (icon ? _redesignedScale : 1f / _redesignedScale);
                Renderer.sprite = sprite;
                if (Placeholder) Placeholder.enabled = !sprite;
            }

            private static float SpriteSize(Sprite sprite) => Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
        }

        private readonly Dictionary<string, GroundItemIcon> _groundItemIcons = new();
        private readonly Queue<GroundItemIcon> _groundItemIconsToLoad = new();
        private Coroutine _groundItemIconLoader;
        private UnityWebRequest _groundItemIconRequest;
        private readonly Dictionary<string, byte[]> _prefetchedGroundItemImages = new(System.StringComparer.Ordinal);
        private string _prefetchingGroundItemImage;

        private IEnumerator PrefetchGroundItemIcons()
        {
            foreach (string path in AssetMode.MediaOverlayFiles("GroundItems/"))
            {
                string resolved = AssetMode.OverlayFolder + "/" + path;
                string file = null;
                while (FirstFloorPreloadCanContinue && AssetMode.IsReimagined &&
                       (FirstFloorForegroundBusy || NearbyRoomNeedsPreload || StreamedTextures.IsBusy || !TryResolvePlainImage(resolved, out file)))
                    yield return null;
                if (!FirstFloorPreloadCanContinue || !AssetMode.IsReimagined) yield break;
                if (_prefetchedGroundItemImages.ContainsKey(file)) continue;

                using var request = UnityWebRequest.Get(StreamedMediaUrl(file));
                request.timeout = 15;
                _prefetchingGroundItemImage = file;
                try
                {
                    var operation = request.SendWebRequest();
                    operation.priority = -1;
                    yield return operation;
                    if (request.result == UnityWebRequest.Result.Success)
                        _prefetchedGroundItemImages[file] = request.downloadHandler.data;
                }
                finally { _prefetchingGroundItemImage = null; }
                yield return null;
            }
        }

        internal const int GroundItemSortingOrder = -1; // actors draw at 0
        private void BindGroundItemIcon(GameObject view, string iconName, float fallbackSize = 0f)
        {
            iconName = iconName switch
            {
                "gift_box" => "gift",
                "koh_head" => "koh_icon",
                "meat" => "mea",
                _ => iconName
            };
            if (string.IsNullOrEmpty(iconName)) return;
            // Items on the floor get the same ground shadow as the actors (Rendering/ActorGroundShadow.cs).
            if (!view.TryGetComponent<ActorGroundShadow>(out _)) view.AddComponent<ActorGroundShadow>();
            // An item and a monster standing on it share the cell centre: the item is drawn first, so the monster covers it.
            foreach (var sprite in view.GetComponentsInChildren<SpriteRenderer>(true)) sprite.sortingOrder = GroundItemSortingOrder;
            if (!_groundItemIcons.TryGetValue(iconName, out var icon))
            {
                string path = "GroundItems/" + iconName + ".png";
                if (!AssetMode.HasMediaOverlay(path)) return;
                _groundItemIcons.Add(iconName, icon = new GroundItemIcon { Path = AssetMode.OverlayFolder + "/" + path });
            }

            var renderer = view.GetComponent<SpriteRenderer>();
            MeshRenderer placeholder = null;
            if (!renderer)
            {
                placeholder = view.GetComponent<MeshRenderer>();
                var visual = new GameObject("Ground item icon");
                visual.transform.SetParent(view.transform, false);
                visual.transform.localScale = Vector3.one * (fallbackSize / view.transform.lossyScale.x);
                visual.AddComponent<CameraFacingSprite>();
                renderer = visual.AddComponent<SpriteRenderer>();
                renderer.sortingOrder = GroundItemSortingOrder;
            }
            // Thin and dark, hard to spot on the floor: larger in Redesigned only (rim: Tools/outline_ground_icons.py).
            var binding = new GroundItemIconView(renderer, placeholder, iconName is "sword" or "troll_sword" or "wand" ? 1.25f : 1f);
            icon.Views.RemoveAll(existing => !existing.Renderer);
            icon.Views.Add(binding);
            if (!AssetMode.IsReimagined) return;
            if (icon.Sprite) binding.Show(icon.Sprite);
            else QueueGroundItemIcon(icon);
        }

        private void QueueGroundItemIcon(GroundItemIcon icon)
        {
            if (icon.Queued || icon.Sprite || icon.Views.Count == 0 || !isActiveAndEnabled) return;
            icon.Queued = true;
            _groundItemIconsToLoad.Enqueue(icon);
            _groundItemIconLoader ??= StartCoroutine(LoadGroundItemIcons());
        }

        private IEnumerator LoadGroundItemIcons()
        {
            // A cached icon can finish synchronously. Let the caller store the
            // coroutine handle before this loader can consume the whole queue.
            yield return null;
            while (_groundItemIconsToLoad.Count > 0)
            {
                var icon = _groundItemIconsToLoad.Dequeue();
                // Plain bytes + LoadImage into a mip-mapped texture: UnityWebRequestTexture never builds
                // mipmaps, and these icons are drawn a few dozen pixels tall in the world, so without a
                // mip chain they aliased and shimmered as the camera moved.
                string file;
                while (!TryResolvePlainImage(icon.Path, out file)) yield return null;
                // If this exact canonical file is already in flight, consume its bytes as
                // soon as it finishes. An unrelated icon can still start immediately.
                while (_prefetchingGroundItemImage == file) yield return null;
                string error = null;
                if (!_prefetchedGroundItemImages.TryGetValue(file, out byte[] bytes))
                {
                    _groundItemIconRequest = UnityWebRequest.Get(StreamedMediaUrl(file));
                    _groundItemIconRequest.timeout = 15;
                    yield return _groundItemIconRequest.SendWebRequest();
                    if (_groundItemIconRequest.result == UnityWebRequest.Result.Success)
                    {
                        bytes = _groundItemIconRequest.downloadHandler.data;
                        if (FirstFloorPreloadCanContinue && _firstFloorPreloadedAssets != null)
                            _prefetchedGroundItemImages[file] = bytes;
                    }
                    else error = _groundItemIconRequest.error;
                    _groundItemIconRequest.Dispose();
                    _groundItemIconRequest = null;
                }
                var texture = bytes != null
                    ? new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = icon.Path }
                    : null;
                if (texture && !texture.LoadImage(bytes, markNonReadable: true))
                {
                    Destroy(texture);
                    texture = null;
                    error = "invalid PNG";
                }
                if (texture)
                {
                    texture.filterMode = FilterMode.Trilinear;
                    texture.wrapMode = TextureWrapMode.Clamp;
                    icon.Sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                        Vector2.one * 0.5f, Mathf.Max(texture.width, texture.height), 0, SpriteMeshType.FullRect);
                    foreach (var view in icon.Views) view.Show(icon.Sprite);
                }
                else
                    Debug.LogWarning($"Ground item icon '{icon.Path}' could not load: {error}", this);
                icon.Queued = false;
                // Cached PNGs can all be ready at the same time. Spread their
                // decoding and texture uploads across frames.
                if (_groundItemIconsToLoad.Count > 0) yield return null;
            }
            _groundItemIconLoader = null;
        }

        private void RefreshGroundItemIconStyle()
        {
            if (!AssetMode.IsReimagined)
            {
                ReleaseGroundItemIcons(keepViews: true);
                return;
            }
            foreach (var icon in _groundItemIcons.Values)
            {
                icon.Views.RemoveAll(view => !view.Renderer);
                QueueGroundItemIcon(icon);
            }
        }

        private void ReleaseGroundItemIcons(bool keepViews = false)
        {
            if (_groundItemIconLoader != null) StopCoroutine(_groundItemIconLoader);
            _groundItemIconLoader = null;
            _groundItemIconRequest?.Dispose();
            _groundItemIconRequest = null;
            _groundItemIconsToLoad.Clear();
            foreach (var icon in _groundItemIcons.Values)
            {
                if (keepViews)
                    foreach (var view in icon.Views) view.Show(null);
                if (icon.Sprite)
                {
                    Destroy(icon.Sprite.texture);
                    Destroy(icon.Sprite);
                    icon.Sprite = null;
                }
                icon.Queued = false;
            }
            if (!keepViews) _groundItemIcons.Clear();
        }
    }
}
