using UnityEngine;

namespace AzureDreamsReimagined.Rendering
{
    /// <summary>Soft floor contacts projected from the HD trike's visible tire patches.</summary>
    [DefaultExecutionOrder(10020)]
    public sealed class AuraBikeGroundContact : MonoBehaviour
    {
        private SpriteRenderer _source;
        private Camera _camera;
        private ActorGroundShadow _generic;
        private SpriteRenderer[] _contacts;
        private Sprite _blob;
        private Texture2D _texture;
        private Material _material;
        private float[] _points;
        private TowerGameController _owner;
        private bool TownContactAllowed => !_owner || _owner.AllowsAuraBikeGroundContact;

        internal void Initialize(SpriteRenderer source, Camera camera, ActorGroundShadow generic)
        {
            _source = source;
            _camera = camera;
            _generic = generic;
            _owner = GetComponentInParent<TowerGameController>();
            // Contacts are town-only, including during same-frame scene transitions.
            if (!TownContactAllowed) return;
            if (_contacts != null) return;
            var shader = AssetMode.Load<Shader>("Shaders/ActorGroundShadow");
            if (!shader) return;
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _material.SetFloat("_Strength", 1f);
            const int size = 64;
            _texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                float dx = (x + .5f - size / 2f) / (size / 2f);
                float dy = (y + .5f - size / 2f) / (size / 2f);
                float alpha = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)), 1.3f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
            }
            _texture.SetPixels32(pixels);
            _texture.Apply(false, true);
            _blob = Sprite.Create(_texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), size);
            _contacts = new SpriteRenderer[3];
            for (int i = 0; i < _contacts.Length; i++)
            {
                var go = new GameObject("Aura Bike tire contact " + i);
                go.layer = gameObject.layer;
                // Siblings stay outside ActorSpriteDepth's sprite/anchor scan.
                go.transform.SetParent(transform.parent, false);
                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = _blob;
                renderer.sharedMaterial = _material;
                renderer.sortingOrder = -2;
                renderer.enabled = false;
                _contacts[i] = renderer;
            }
        }

        internal void SetContacts(float[] points)
        {
            _points = points;
            if (_generic) _generic.ContactOverride = TownContactAllowed && _contacts != null &&
                points is { Length: >= 4 } && AssetMode.IsReimagined;
        }

        private void LateUpdate()
        {
            bool active = TownContactAllowed && AssetMode.IsReimagined && _points is { Length: >= 4 } && _camera &&
                _source && _source.enabled && _source.gameObject.activeInHierarchy;
            if (_generic) _generic.ContactOverride = active && _contacts != null;
            if (_contacts == null) return;
            var direction = _camera ? _camera.transform.forward : Vector3.down;
            if (direction.y > -.05f) active = false;
            float rootFloor = ActorGroundShadow.GroundSampler?.Invoke(transform.position) ?? transform.position.y - .04f;
            float elevation = Mathf.Max(0f, transform.position.y - rootFloor - .04f);
            float strength = Mathf.Clamp01(1f - elevation * 2f);
            for (int i = 0; i < _contacts.Length; i++)
            {
                var renderer = _contacts[i];
                if (i == 2)
                {
                    // Soft body shadow under the whole trike: centred between the two tire contacts.
                    renderer.enabled = active && _points.Length >= 4 && strength > .01f;
                    if (!renderer.enabled) continue;
                    var middle = _source.transform.TransformPoint(new Vector3(
                        (_points[0] + _points[2]) * .5f, (_points[1] + _points[3]) * .5f, 0f));
                    var bodyRay = _camera.ScreenPointToRay(_camera.WorldToScreenPoint(middle));
                    var bodyPosition = ProjectToFloor(bodyRay.origin, bodyRay.direction, rootFloor + .010f);
                    float bodyFloor = ActorGroundShadow.GroundSampler?.Invoke(bodyPosition) ?? rootFloor;
                    bodyPosition = ProjectToFloor(bodyRay.origin, bodyRay.direction, bodyFloor + .010f);
                    renderer.sortingOrder = -3;
                    renderer.transform.SetPositionAndRotation(bodyPosition, Quaternion.Euler(90f, _camera.transform.eulerAngles.y, 0f));
                    renderer.transform.localScale = new Vector3(1.05f, .55f, 1f) * (1f + elevation * .2f);
                    renderer.color = new Color(0f, 0f, 0f, .42f * strength * _source.color.a);
                    continue;
                }
                renderer.enabled = active && i * 2 + 1 < (_points?.Length ?? 0) && strength > .01f;
                if (!renderer.enabled) continue;
                // The bike is a camera-facing card: cast through the tire pixel
                // onto the floor, so each contact stays directly beneath its tire
                // on screen even while the camera turns or its pitch changes.
                var pixel = _source.transform.TransformPoint(new Vector3(_points[i * 2], _points[i * 2 + 1], 0f));
                var ray = _camera.ScreenPointToRay(_camera.WorldToScreenPoint(pixel));
                var position = ProjectToFloor(ray.origin, ray.direction, rootFloor + .012f);
                float floor = ActorGroundShadow.GroundSampler?.Invoke(position) ?? rootFloor;
                position = ProjectToFloor(ray.origin, ray.direction, floor + .012f);
                renderer.transform.SetPositionAndRotation(position, Quaternion.Euler(90f, _camera.transform.eulerAngles.y, 0f));
                renderer.transform.localScale = new Vector3(.32f, .22f, 1f) * (1f + elevation * .2f);
                renderer.color = new Color(0f, 0f, 0f, .68f * strength * _source.color.a);
            }
        }

        internal static Vector3 ProjectToFloor(Vector3 pixel, Vector3 ray, float floor) =>
            pixel + ray * ((floor - pixel.y) / ray.y);

        private void OnDisable()
        {
            if (_generic) _generic.ContactOverride = false;
            if (_contacts != null) foreach (var contact in _contacts) if (contact) contact.enabled = false;
        }

        private static void Release(Object obj)
        {
            if (!obj) return;
            if (Application.isPlaying) Destroy(obj); else DestroyImmediate(obj);
        }

        private void OnDestroy()
        {
            OnDisable();
            if (_contacts != null) foreach (var contact in _contacts) if (contact) Release(contact.gameObject);
            Release(_blob);
            Release(_texture);
            Release(_material);
        }
    }
}
