using UnityEngine;
using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    [DisallowMultipleComponent]
    public sealed class TownHouseDoor : MonoBehaviour
    {
        [SerializeField] private Transform _leaf;
        [SerializeField, Min(1f)] private float _degreesPerSecond = 337.5f;
        private Transform _hinge;
        private float _angle;
        public bool IsOpeningOrOpen { get; private set; }
        public bool IsPassable => IsOpeningOrOpen && _angle >= 75f;
        public Vector3 Threshold => _hinge ? transform.TransformPoint(_closedCenter) : transform.position;
        private Vector3 _closedCenter;
        private string _styleResourcePath;
        private MaterialPropertyBlock _styleProperties;
        // A property block alone does not keep a texture loaded (TowerGameController.AssetUnload.cs).
        private Texture2D _facadeTexture;
        private Renderer _styleRenderer;

        // Door centres with the page_8_clut_29957 arch in Monsbaiya.obj (entrance at z).
        internal static readonly Vector2Int[] StoneArches =
        {
            new(18,40), new(30,54), new(16,56), new(42,56), new(72,56), new(98,56),
            new(112,56), new(100,68), new(16,98), new(112,98)
        };
        internal static bool HasStoneArch(int x, int z) =>
            System.Array.IndexOf(StoneArches, new Vector2Int(x, z)) >= 0;

        internal bool HasArchedLeaf => _archedLeaf;
        private MeshFilter _archFilter;
        private Mesh _squareLeaf, _archedLeaf;

        internal static Mesh MakeArchedLeaf()
        {
            // Local coordinates relative to the 1 x 1.75 moving leaf. The stone jambs
            // sit slightly outside the collision opening. Keep the original hinge.
            var outline = new Vector2[] {
                new(-.56f,-.5f), new(.56f,-.5f), new(.56f,.34f), new(.5f,.385f), new(.4f,.44f),
                new(.25f,.49f), new(0,.52f), new(-.25f,.49f), new(-.4f,.44f), new(-.5f,.385f), new(-.56f,.34f)
            };
            int n = outline.Length;
            var vertices = new Vector3[n * 2];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[12 * (n - 1)];
            int t = 0;
            for (int i = 0; i < n; i++)
            {
                var p = outline[i];
                vertices[i] = new Vector3(p.x,p.y,.5f);
                vertices[i+n] = new Vector3(p.x,p.y,-.5f);
                uv[i] = uv[i+n] = new Vector2(p.x / 1.12f + .5f, (p.y + .5f) / 1.02f);
                int j = (i+1)%n;
                triangles[t++] = i; triangles[t++] = i+n; triangles[t++] = j;
                triangles[t++] = j; triangles[t++] = i+n; triangles[t++] = j+n;
                if (i == 0 || j == 0) continue;
                triangles[t++] = 0; triangles[t++] = i; triangles[t++] = j;
                triangles[t++] = n; triangles[t++] = j+n; triangles[t++] = i+n;
            }
            return new Mesh { name = "Arched residence leaf", vertices = vertices, uv = uv, triangles = triangles };
        }

        internal static TownHouseDoor CreateFacadeLeaf(Transform parent, Vector3 position, string label,
            float width, float height, Material material, Texture2D texture)
        {
            var root = new GameObject(label);
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            var leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
            leaf.name = "Door leaf";
            leaf.transform.SetParent(root.transform, false);
            leaf.transform.localPosition = Vector3.up * (height * 0.5f);
            leaf.transform.localScale = new Vector3(width, height, 0.04f);
            leaf.GetComponent<Collider>().enabled = false;
            var door = root.AddComponent<TownHouseDoor>();
            door._leaf = leaf.transform;
            door._degreesPerSecond = 90f * 30f / 16f;
            door.FitFacade(material, texture);
            door.InitializeHinge();
            return door;
        }

        internal void FitFacade(Material material, Texture2D texture)
        {
            if (!_leaf || !_leaf.TryGetComponent<Renderer>(out var renderer)) return;
            renderer.sharedMaterial = material;
            var properties = new MaterialPropertyBlock();
            _facadeTexture = texture;
            properties.SetTexture("_MainTex", texture);
            renderer.SetPropertyBlock(properties);
        }

        internal void BindFacadeArt(string resourcePath, Mesh archedLeaf = null)
        {
            _styleResourcePath = resourcePath;
            if (archedLeaf && _leaf.TryGetComponent(out _archFilter))
            {
                _squareLeaf = _archFilter.sharedMesh;
                _archedLeaf = archedLeaf;
            }
            if (_styleRenderer == null && _leaf) _leaf.TryGetComponent(out _styleRenderer);
            ApplyFacadeStyle();
        }

        private void OnEnable() => AssetMode.Changed += ApplyFacadeStyle;
        private void OnDisable() => AssetMode.Changed -= ApplyFacadeStyle;

        private void ApplyFacadeStyle()
        {
            if (string.IsNullOrEmpty(_styleResourcePath)) return;
            if (_styleRenderer == null && _leaf) _leaf.TryGetComponent(out _styleRenderer);
            if (!_styleRenderer) return;
            bool arch = _archedLeaf && AssetMode.IsReimagined;
            var texture = arch ? AssetMode.Load<Texture2D>("Town/Retail/Doors/ArchedResidence") : null;
            if (_archFilter) _archFilter.sharedMesh = texture ? _archedLeaf : _squareLeaf;
            if (!texture) texture = AssetMode.Load<Texture2D>(_styleResourcePath);
            if (!texture) return;
            _styleProperties ??= new MaterialPropertyBlock();
            _styleRenderer.GetPropertyBlock(_styleProperties);
            _facadeTexture = texture;
            _styleProperties.SetTexture("_MainTex", texture);
            _styleRenderer.SetPropertyBlock(_styleProperties);
        }

        internal Rect FacadeCollisionBounds
        {
            get
            {
                var threshold = Threshold;
                float halfWidth = Mathf.Max(0f, _leaf ? _leaf.localScale.x * .5f : .52f);
                return Rect.MinMaxRect(threshold.x - halfWidth, threshold.z - .022f,
                    threshold.x + halfWidth, threshold.z + .022f);
            }
        }

        internal bool BlocksFacade(Vector3 point, float radius)
        {
            if (IsPassable) return false;
            var threshold = Threshold;
            return Mathf.Abs(point.x - threshold.x) < (_leaf ? _leaf.localScale.x * 0.5f : 0.52f) + radius &&
                Mathf.Abs(point.z - threshold.z) < 0.022f + radius;
        }

        private void Awake() => InitializeHinge();

        private void InitializeHinge()
        {
            if (!_leaf || _hinge) return;
            _closedCenter = transform.InverseTransformPoint(_leaf.position);
            var parent = _leaf.parent;
            _hinge = new GameObject("Door hinge").transform;
            _hinge.SetParent(parent, false);
            _hinge.localPosition = _leaf.localPosition - Vector3.right * (_leaf.localScale.x * 0.5f);
            _leaf.SetParent(_hinge, true);
        }

        public bool Toggle()
        {
            if (!_hinge) return false;
            IsOpeningOrOpen = !IsOpeningOrOpen;
            enabled = true;
            return true;
        }

        internal void OpenImmediately()
        {
            InitializeHinge();
            IsOpeningOrOpen = true;
            _angle = 90f;
            if (_hinge) _hinge.localRotation = Quaternion.Euler(0f, -_angle, 0f);
            enabled = false;
        }

        private void Update()
        {
            if (!_hinge) { enabled = false; return; }
            float target = IsOpeningOrOpen ? 90f : 0f;
            float angle = Mathf.MoveTowards(_angle, target, _degreesPerSecond * Time.deltaTime);
            if (angle == _angle) { enabled = false; return; }
            _angle = angle;
            _hinge.localRotation = Quaternion.Euler(0f, -_angle, 0f);
            if (angle == target) enabled = false;
        }
    }
}
