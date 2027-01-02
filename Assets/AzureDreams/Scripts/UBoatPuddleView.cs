using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Reimagined: while a U-Boat is dived underground it leaves a black puddle on its tile with its periscope sticking up.
    /// Parented to the monster view so it is destroyed with it; the periscope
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
        private static Mesh s_scope, s_water;
        private static Material s_scopeMetal, s_waterSurface;
        private bool _hd;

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
            if (found) { if (Application.isPlaying) Destroy(found.gameObject); else DestroyImmediate(found.gameObject); }
        }

        private static float SafeInverse(float value) => Mathf.Abs(value) > 0.0001f ? 1f / value : 1f;

        private void Build()
        {
            _phase = Random.value * 6.28f;
            if (AssetMode.IsReimagined && BuildHd()) return;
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

        private bool BuildHd()
        {
            if (!s_scopeMetal || !s_waterSurface)
            {
                var shader = AssetMode.Load<Shader>("Shaders/UBoatSubmerged");
                if (!shader || !shader.isSupported) return false;
                s_scopeMetal = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, renderQueue = 2000 };
                s_waterSurface = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, renderQueue = 2990 };
                s_waterSurface.SetFloat("_Water", 1);
                s_waterSurface.SetFloat("_Write", 0);
            }
            if (!s_scope) s_scope = MakeScope();
            if (!s_water)
            {
                s_water = new Mesh { name = "U-Boat water", hideFlags = HideFlags.HideAndDontSave };
                s_water.vertices = new[] { new Vector3(-.5f,0,-.5f), new Vector3(-.5f,0,.5f),
                    new Vector3(.5f,0,.5f), new Vector3(.5f,0,-.5f) };
                s_water.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
                s_water.triangles = new[] { 0,1,2, 0,2,3 };
                s_water.UploadMeshData(true);
            }
            _periscope = Attach("Periscope", s_scope, s_scopeMetal);
            _puddle = Attach("Puddle", s_water, s_waterSurface);
            _puddle.localPosition = Vector3.up * .03f;
            _puddleScale = _puddle.localScale = new Vector3(.96f, 1f, .96f);
            _hd = true;
            return true;
        }

        private Transform Attach(string label, Mesh shape, Material finish)
        {
            var part = new GameObject(label);
            part.transform.SetParent(transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = shape;
            var view = part.AddComponent<MeshRenderer>();
            view.sharedMaterial = finish;
            view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            view.receiveShadows = false;
            return part.transform;
        }

        // Sweep the blue tube along a quarter circle, then turn the lip in around the convex lens.
        private static Mesh MakeScope()
        {
            const int sides = 24;
            var points = new System.Collections.Generic.List<Vector3>();
            var uv = new System.Collections.Generic.List<Vector2>();
            var triangles = new System.Collections.Generic.List<int>();
            void Ring(float y, float z, float bend, float radius, float glass = 0f)
            {
                int start = points.Count;
                var across = new Vector3(0, Mathf.Sin(bend), -Mathf.Cos(bend));
                for (int i = 0; i < sides; i++)
                {
                    float a = i * (2f * Mathf.PI / sides);
                    var dir = Vector3.right * Mathf.Cos(a) + across * Mathf.Sin(a);
                    points.Add(new Vector3(0,y,z) + radius * dir);
                    uv.Add(new Vector2(glass, radius));
                    if (start == 0) continue;
                    int j = start + i, k = start + (i + 1) % sides;
                    triangles.Add(j-sides); triangles.Add(k-sides); triangles.Add(j);
                    triangles.Add(j); triangles.Add(k-sides); triangles.Add(k);
                }
            }
            const float turn = Mathf.PI * .5f;
            Ring(0,0,0,.065f);
            Ring(.06f,0,0,.065f);
            Ring(.08f,0,0,.05f);
            for (int i = 0; i <= 10; i++)
            {
                float a = turn * i / 10;
                Ring(.31f + .10f * Mathf.Sin(a), .10f * (1 - Mathf.Cos(a)), a, .05f);
            }
            Ring(.41f,.18f,turn,.05f);
            Ring(.41f,.19f,turn,.067f);
            Ring(.41f,.222f,turn,.067f);
            Ring(.41f,.232f,turn,.055f);
            Ring(.41f,.232f,turn,.043f);
            Ring(.41f,.227f,turn,.041f,1);
            Ring(.41f,.238f,turn,.03f,1);
            Ring(.41f,.242f,turn,0f,1);
            var mesh = new Mesh { name = "U-Boat scope", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(points);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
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
            if (!s_unlitShader) s_unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var material = new Material(s_unlitShader) { color = color };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            renderer.sharedMaterial = material;
        }

        private void Update()
        {
            if (!Rendering.ActorVisualBudget.IsVisible(new Bounds(transform.position, Vector3.one * 5f))) return;
            float t = Time.time + _phase;
            if (_hd) _periscope.localPosition = Vector3.up * (.013f * Mathf.Sin(t * 2.7f));
            if (_periscope)
            {
                float sweep = _hd ? t * 36f + 32f * Mathf.Sin(t * 1.3f) : Mathf.Sin(t * .7f) * 50f;
                _periscope.localRotation = Quaternion.Euler(0f, sweep, 0f);
            }
            if (_puddle) _puddle.localScale = _puddleScale * (1f + Mathf.Sin(t * 1.6f) * 0.03f);
        }

        private static Shader s_unlitShader, s_spriteShader;

        private static Material SpriteMaterial()
        {
            if (!s_spriteMaterial)
            {
                if (!s_spriteShader) s_spriteShader = Shader.Find("Sprites/Default");
                s_spriteMaterial = new Material(s_spriteShader) { hideFlags = HideFlags.HideAndDontSave };
            }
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
