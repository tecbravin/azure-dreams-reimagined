using UnityEngine;
using AzureDreamsReimagined.Rendering;

namespace AzureDreamsReimagined
{
    internal sealed class SalamanderSpriteView : MonoBehaviour
    {
        private const string Art = "Monsters/Salamander/";
        private SpriteRenderer _body, _otherHalf, _fire, _attack;
        private Sprite[] _poses, _flames, _hits, _sleep;
        internal bool Sleeping { get; set; }
        private float _attackTime = float.NegativeInfinity;
        private Vector3 _impact;
        private Vector2Int _direction = Vector2Int.down;
        private bool _hd;

        internal bool Initialize()
        {
            if (!LoadFrames()) return false;
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
                renderer.enabled = false;

            var visual = new GameObject("Salamander sprite").transform;
            visual.SetParent(transform, false);
            visual.localPosition = Vector3.down * 0.5f;
            visual.gameObject.AddComponent<CameraFacingSprite>();
            visual.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
            _fire = AddLayer(visual, "Flames", 0);
            _body = AddLayer(visual, "Body", 1);
            _otherHalf = AddLayer(visual, "Reflected half", 1);
            _otherHalf.flipX = true;
            _attack = AddLayer(transform, "Attack", 2);
            _attack.gameObject.AddComponent<CameraFacingSprite>();
            AssetMode.Changed += Refresh;
            LateUpdate();
            return true;
        }

        private void Refresh()
        {
            Release();
            if (LoadFrames()) LateUpdate();
        }

        private static SpriteRenderer AddLayer(Transform parent, string label, int order)
        {
            var layer = new GameObject(label);
            layer.transform.SetParent(parent, false);
            var renderer = layer.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = order;
            return renderer;
        }

        // Source coordinates measured from the upper left of each unscaled sheet.
        private static Sprite Cut(Texture2D t, int x, int y, int w, int h, float ppu, float pivot = .5f) =>
            Sprite.Create(t, new Rect(x, t.height - y - h, w, h), new Vector2(pivot, 0), ppu, 0, SpriteMeshType.FullRect);

        private bool LoadFrames()
        {
            var hd = AssetMode.IsReimagined ? AssetMode.Load<Texture2D>(Art + "Atlas") : null;
            _hd = hd;
            var sleep = AssetMode.Load<Texture2D>(Art + "Sleep");
            if (sleep)
            {
                int size = sleep.height;
                _sleep = new Sprite[5];
                for (int i = 0; i < 5; i++)
                    _sleep[i] = Cut(sleep, i * size, 0, size, size, size == 32 ? 24 : 164);
            }
            if (hd)
            {
                _poses = new[] {
                    Cut(hd, 47, 55, 344, 274, 312), Cut(hd, 470, 55, 310, 277, 312),
                    Cut(hd, 845, 55, 319, 280, 312), Cut(hd, 65, 420, 315, 288, 312),
                    Cut(hd, 457, 420, 338, 288, 312), Cut(hd, 858, 410, 340, 298, 312)
                };
                _flames = new[] { Cut(hd, 80, 790, 302, 398, 335), Cut(hd, 480, 790, 290, 398, 335),
                    Cut(hd, 883, 790, 300, 398, 335) };
                _hits = _flames;
                return true;
            }

            var body = AssetMode.Load<Texture2D>(Art + "Body");
            var fire = AssetMode.Load<Texture2D>(Art + "Fire");
            var attack = AssetMode.Load<Texture2D>(Art + "Attack");
            if (!body || !fire || !attack) return false;
            // Body is a parts page, not a strip. Front and rear are stored as left halves.
            _poses = new[] {
                Cut(body, 0, 2, 14, 20, 24, 1), Cut(body, 40, 3, 23, 20, 24),
                Cut(body, 17, 25, 30, 21, 24), Cut(body, 64, 1, 24, 22, 24),
                Cut(body, 49, 27, 13, 19, 24, 1)
            };
            _flames = new Sprite[8];
            for (int i = 0; i < 8; i++) _flames[i] = Cut(fire, i % 4 * 16, i / 4 * 32, 16, 32, 24);
            _hits = new Sprite[10];
            for (int i = 0; i < 10; i++) _hits[i] = Cut(attack, i % 5 * 24, 64 + i / 5 * 32, 24, 32, 24);
            return true;
        }

        internal void Face(Vector2Int direction)
        {
            if (direction != Vector2Int.zero) _direction = direction;
        }

        internal void PresentAttack(Vector2Int direction)
        {
            Face(direction);
            _attackTime = Time.time;
            _impact = transform.position + new Vector3(direction.x, -0.5f, direction.y);
        }

        private void LateUpdate()
        {
            if (!_body || _poses == null) return;
            var camera = ActorVisualBudget.Camera;
            float yaw = camera ? camera.transform.eulerAngles.y : 0f;
            int octant = Mathf.RoundToInt((Mathf.Atan2(_direction.x, _direction.y) * Mathf.Rad2Deg - yaw) / 45f) & 7;
            int row = Mathf.Abs(4 - octant);
            _fire.enabled = !Sleeping || _sleep == null;
            if (Sleeping && _sleep != null)
            {
                _attackTime = float.NegativeInfinity;
                _otherHalf.enabled = _attack.enabled = false;
                _body.sprite = _sleep[row];
                _body.flipX = octant is >= 1 and <= 3;
                _body.transform.localPosition = Vector3.zero;
                return;
            }
            float now = Time.time;
            float elapsed = now - _attackTime;
            _attack.enabled = elapsed >= 0 && elapsed < 10f / 14f;
            int frame = _attack.enabled ? (int)(elapsed * 14f) : 0;
            _body.sprite = _poses[_hd && row == 0 && _attack.enabled && frame < 5 ? 5 : row];
            _body.flipX = octant is >= 1 and <= 3;
            _otherHalf.enabled = !_hd && (row == 0 || row == 4);
            _otherHalf.sprite = _otherHalf.enabled ? _body.sprite : null;
            _otherHalf.transform.localPosition = _body.transform.localPosition =
                Vector3.up * (.16f + .035f * Mathf.Sin(now * 6f));
            _fire.sprite = _flames[(int)(now * 10f) % _flames.Length];
            if (_attack.enabled)
            {
                _attack.transform.position = _impact;
                _attack.sprite = _hits[frame % _hits.Length];
                _attack.transform.localScale = Vector3.one * (_hd ? .55f + .95f * Mathf.Sin(frame * Mathf.PI / 10f) : 1f);
            }
        }

        private static void ReleaseFrames(Sprite[] frames)
        {
            if (frames == null) return;
            foreach (var frame in frames)
                if (frame)
                {
                    if (Application.isPlaying) Destroy(frame);
                    else DestroyImmediate(frame);
                }
        }

        private void Release()
        {
            ReleaseFrames(_sleep);
            _sleep = null;
            ReleaseFrames(_poses);
            if (_hits != _flames) ReleaseFrames(_hits);
            ReleaseFrames(_flames);
            _poses = _hits = _flames = null;
        }

        private void OnDestroy()
        {
            AssetMode.Changed -= Refresh;
            Release();
        }
    }
}
