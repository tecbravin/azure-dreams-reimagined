using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Reimagined: while a U-Boat is dived underground it leaves a black puddle on its tile with its periscope sticking up.
    /// Built from primitives (no art needed), parented to the monster view so it is destroyed with it; the periscope
    /// slowly sweeps left and right and the puddle ripples.
    /// </summary>
    internal sealed class UBoatPuddleView : MonoBehaviour
    {
        internal const string ObjectName = "U-Boat puddle";
        private static Sprite s_blob;
        private static Material s_spriteMaterial;
        private Transform _periscope, _puddle;
        private Vector3 _puddleScale;
        private float _phase;

        /// <summary>Creates the puddle at <paramref name="floor"/> as a child of <paramref name="owner"/> (scale and rotation neutralised).</summary>
        internal static void Create(Transform owner, Vector3 floor)
        {
            if (!owner || owner.Find(ObjectName)) return;
            var root = new GameObject(ObjectName);
            root.transform.SetParent(owner, false);
            root.transform.position = floor;
            root.transform.rotation = Quaternion.identity;
            var lossy = owner.lossyScale;
            root.transform.localScale = new Vector3(SafeInverse(lossy.x), SafeInverse(lossy.y), SafeInverse(lossy.z));
            root.AddComponent<UBoatPuddleView>().Build();
        }

        internal static void Remove(Transform owner)
        {
            var found = owner ? owner.Find(ObjectName) : null;
            if (found) Destroy(found.gameObject);
        }

        private static float SafeInverse(float value) => Mathf.Abs(value) > 0.0001f ? 1f / value : 1f;

        private void Build()
        {
            _phase = Random.value * 6.28f;
            // Black puddle: soft-edged disc lying flat just above the floor.
            var puddle = new GameObject("Puddle");
            puddle.transform.SetParent(transform, false);
            puddle.transform.localPosition = Vector3.up * 0.03f;
            puddle.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            _puddleScale = new Vector3(0.78f, 0.78f, 1f);
            puddle.transform.localScale = _puddleScale;
            var renderer = puddle.AddComponent<SpriteRenderer>();
            renderer.sprite = Blob();
            renderer.sharedMaterial = SpriteMaterial();
            renderer.color = new Color(0.02f, 0.02f, 0.03f, 0.92f);
            renderer.sortingOrder = -1;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _puddle = puddle.transform;

            // Periscope: thin pole with an elbow and a lens head that sweeps around.
            var dark = new Color(0.16f, 0.17f, 0.2f, 1f);
            var pivot = new GameObject("Periscope").transform;
            pivot.SetParent(transform, false);
            pivot.localPosition = Vector3.zero;
            _periscope = pivot;
            Part(pivot, PrimitiveType.Cylinder, new Vector3(0f, 0.2f, 0f), new Vector3(0.05f, 0.2f, 0.05f), Quaternion.identity, dark);
            Part(pivot, PrimitiveType.Cylinder, new Vector3(0f, 0.41f, 0.045f), new Vector3(0.05f, 0.06f, 0.05f), Quaternion.Euler(90f, 0f, 0f), dark);
            Part(pivot, PrimitiveType.Cube, new Vector3(0f, 0.41f, 0.115f), new Vector3(0.06f, 0.06f, 0.025f), Quaternion.identity, new Color(0.55f, 0.75f, 0.85f, 1f));
        }

        private static void Part(Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Quaternion rotation, Color color)
        {
            var part = GameObject.CreatePrimitive(type);
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localRotation = rotation;
            part.transform.localScale = scale;
            var renderer = part.GetComponent<Renderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var material = new Material(shader) { color = color };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            renderer.sharedMaterial = material;
        }

        private void Update()
        {
            float t = Time.time + _phase;
            if (_periscope) _periscope.localRotation = Quaternion.Euler(0f, Mathf.Sin(t * 0.7f) * 50f, 0f);
            if (_puddle) _puddle.localScale = _puddleScale * (1f + Mathf.Sin(t * 1.6f) * 0.03f);
        }

        private static Material SpriteMaterial()
        {
            if (!s_spriteMaterial) s_spriteMaterial = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.HideAndDontSave };
            return s_spriteMaterial;
        }

        private static Sprite Blob()
        {
            if (s_blob) return s_blob;
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - size / 2f) / (size / 2f), dy = (y + 0.5f - size / 2f) / (size / 2f);
                // Slightly irregular edge so it reads as a liquid pool, not a perfect disc.
                float angle = Mathf.Atan2(dy, dx);
                float edge = 0.86f + 0.07f * Mathf.Sin(angle * 3f + 1f) + 0.04f * Mathf.Sin(angle * 5f);
                float a = Mathf.Clamp01((edge - Mathf.Sqrt(dx * dx + dy * dy)) * 9f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            s_blob = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            s_blob.hideFlags = HideFlags.HideAndDontSave;
            return s_blob;
        }
    }
}
