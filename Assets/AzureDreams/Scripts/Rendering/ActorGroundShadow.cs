using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined.Rendering
{
    /// <summary>
    /// Ground shadow for an actor (added by ActorSpriteDepth and NPCController, so every actor, resident
    /// and familiar has one).
    /// Classic: the retail round shadow. render_active_sprite_parts_and_shadows draws a flat quad
    /// under each dungeon sprite and shrinks it as the sprite rises above the ground:
    /// scale = 1 + (height difference x 32) / 4096, i.e. gone two world units up. The retail code only
    /// does this in the dungeon, so Classic shows it in the tower only (<see cref="ClassicShadowsAllowed"/>).
    /// Reimagined: a soft contact shadow at the feet plus the silhouette of the current sprite frame laid
    /// flat on the floor, so it follows the animation.
    /// Local lights bend the default world projection (<see cref="LightCast"/>); the silhouette starts at the drawn feet.
    /// Actors drawn with a mesh quad instead of a SpriteRenderer (Wreath, Weedy, the hunters) and seated
    /// actors get the round/contact shadow only.
    /// The shadow objects are siblings of the actor (not children) so ActorSpriteDepth's child scan and
    /// depth anchor never see them; they are destroyed with the actor.
    /// </summary>
    [DefaultExecutionOrder(10010), DisallowMultipleComponent]
    public sealed class ActorGroundShadow : MonoBehaviour
    {
        /// <summary>Optional terrain height at a world position (tower tiles, town ground); null = use the feet.</summary>
        public static Func<Vector3, float?> GroundSampler;

        /// <summary>The retail game draws actor shadows in the dungeon only (set by the game controller).</summary>
        public static Func<bool> ClassicShadowsAllowed;

        /// <summary>
        /// Horizontal direction the shadows fall in (world space, fixed light). With the default camera
        /// (looking along +Z) it falls back and to the right of the actor, never in front of it.
        /// </summary>
        public static readonly Vector3 LightCast = new Vector3(0.74f, 0f, -0.67f).normalized;
        private static readonly Quaternion FlatRotation = Quaternion.LookRotation(Vector3.down, LightCast);

        private const float ClassicStrength = 0.5f;
        private const float ContactStrength = 0.38f;
        private const float SilhouetteStrength = 0.3f;
        private const float SilhouetteLength = 0.55f; // shadow length / sprite height (light elevation)
        // The silhouette keeps at least this angle (sine) to the row of feet: seen edge-on it would shrink to a line.
        private const float SilhouetteMinSine = 0.57f;
        // Length left when the shadow falls towards the viewer: at full length it lay in front of the feet, away from
        // them, and the monster seemed to float (Koh keeps his own).
        private const float SilhouetteTowardViewer = 0.1f;
        private const float WideFrom = 1f, WideFull = 1.5f; // world widths between which the contact follows the body
        private const int RescanInterval = 20;
        private const int StableRescanInterval = 90;

        private static Material s_material;
        private static Sprite s_hardBlob, s_softBlob;
        private static readonly int ColorKeyId = Shader.PropertyToID("_ColorKey");
        private static readonly int RedCoverageId = Shader.PropertyToID("_RedCoverage");
        private static readonly int BaselineId = Shader.PropertyToID("_Baseline");

        private readonly List<SpriteRenderer> _spriteCandidates = new();
        private readonly List<MeshRenderer> _meshCandidates = new();
        private SpriteRenderer _sprite;  // SpriteRenderer source (silhouette possible)
        private Renderer _source;        // the visible body: _sprite or a mesh quad
        private SpriteRenderer _blob, _silhouette;
        private MaterialPropertyBlock _properties;
        private ActorSpriteDepth _depth;
        private int _rescan;
        private Vector3 _sampledRoot;
        private float? _sampledGround;
        private Vector3 _push, _lastCast;
        private int _groundAge;
        // Last values written to the shadow renderers: most actors stand still, so almost every frame
        // would otherwise re-set identical transforms, colours, sprites and property blocks.
        private Vector3 _blobPos = new(float.NaN, 0f, 0f), _blobScale, _silPos = new(float.NaN, 0f, 0f), _silScale;
        private Quaternion _blobRotation;
        private Color _blobColor = new(float.NaN, 0f, 0f, 0f), _silColor = new(float.NaN, 0f, 0f, 0f);
        private Texture _silTexture;
        private float _silColorKey = float.NaN, _bodyWidth, _bodyCentre;
        private Vector4 _silBaseline;
        private bool _silFlipX, _silFlipY;
        internal bool ContactOverride { get; set; }
        internal bool SoftContactOnly { get; set; }
        private KohSpriteView _kohContact;
        internal void ConfigureKohContact(KohSpriteView koh)
        {
            _kohContact = koh;
            _rescan = 0;
        }

        private void OnDisable()
        {
            _groundAge = 0; _push = Vector3.zero;
            SetVisible(false, false);
        }

        private void OnDestroy()
        {
            if (_blob) Destroy(_blob.gameObject);
            if (_silhouette) Destroy(_silhouette.gameObject);
        }

        private bool SourceVisible => _source && _source.enabled && !_source.forceRenderingOff && _source.gameObject.activeInHierarchy &&
            (!_sprite || _sprite.sprite);

        private void LateUpdate()
        {
            bool reimagined = AssetMode.IsReimagined;
            if (ContactOverride || (!reimagined && !(ClassicShadowsAllowed?.Invoke() ?? true)))
            { SetVisible(false, false); return; }
            var root = transform.position;
            bool visible = (_depth && _depth.VisibleFrame == Time.frameCount) ||
                ActorVisualBudget.IsVisible(new Bounds(root, Vector3.one * 6f));
            if (!visible)
            { SetVisible(false, false); return; }
            // Equipment can have a larger projected cell than the front/back body.
            // Reclaim the body immediately when it returns from a transformed pose.
            var body = _kohContact ? _kohContact.GroundContactSprite : null;
            if (--_rescan <= 0 || !SourceVisible || (_kohContact && body != _sprite && KohBodyVisible(body))) FindSource();
            if (!_source || (_depth && _depth.OnFacade))
            {
                SetVisible(false, false);
                return;
            }
            if (!_blob) EnsureBlob();
            // Feet: a SpriteRenderer's pivot (the Koh/resident banks put it on the lowest foot pixel; the
            // frame's bounding box also holds the transparent margin under the feet). A mesh quad has its
            // feet on the bottom edge.
            // Sprites with a centred pivot (some monster sheets) use the bottom of the frame instead.
            var bounds = SpriteCells.World(_source);
            var frame = _sprite ? _sprite.sprite : null;
            bool footPivot = frame && (SoftContactOnly || FootPivot(frame));
            float feet = footPivot ? _sprite.transform.position.y : bounds.min.y;
            // Ground: the terrain under the actor (works for both spawn conventions: Koh/familiars stand
            // 0.55 above their root, residents have the root on the ground, and it stays on the floor while
            // jumping). Only when the terrain is clearly above the actor (walking under a bridge) the feet win.
            float ground = feet;
            // The floor under an actor that has not moved is asked again only every few frames: most
            // townspeople stand still, and the lookup walks the collision surfaces.
            if (--_groundAge <= 0 || root != _sampledRoot)
            {
                _sampledRoot = root;
                _sampledGround = GroundSampler?.Invoke(root);
                _groundAge = RescanInterval;
            }
            if (_sampledGround is float sampled && sampled <= feet + 0.6f) ground = sampled;
            float elevation = Mathf.Max(0f, feet - ground);
            float rise = Mathf.Clamp01(1f - elevation * 0.5f); // retail: (dz * 32 + 4096) / 4096
            float fade = _sprite ? _sprite.color.a : 1f;
            float width = Mathf.Clamp(bounds.size.x, 0.4f, 1.6f);
            var floor = new Vector3(root.x, ground + 0.015f, root.z);
            // Fixed light: nothing depends on the camera. Blobs are world-space circles; the camera pitch
            // already draws them as the flat retail ellipse on screen.
            var flat = FlatRotation;

            if (!reimagined)
            {
                float size = width * 0.85f * rise;
                if (_blob.sprite != s_hardBlob) _blob.sprite = s_hardBlob;
                PlaceBlob(floor, flat, new Vector3(size, size, 1f));
                SetBlobColor(new Color(0f, 0f, 0f, ClassicStrength * fade));
                SetVisible(rise > 0.01f, false);
                return;
            }

            var target = TowerGameController.LocalShadowPush(floor);
            if (_push != target)
                _push = Vector3.Lerp(_push, target, 1f - Mathf.Exp(-18f * Time.deltaTime));
            else _push = target;
            float influence = _push.magnitude;
            // Retain a sun component so opposing lights cannot reverse the silhouette in one frame.
            var direction = influence > .0001f ? (LightCast + _push * (.84f / (.3f + influence))).normalized : LightCast;
            if (influence > .0001f) flat = Quaternion.LookRotation(Vector3.down, direction);
            // Contact shadow: slightly stretched along the light and nudged towards it.
            float contact = width * 0.6f * rise;
            if (_blob.sprite != s_softBlob) _blob.sprite = s_softBlob;
            bool boots = _kohContact && _kohContact.HasBootContact && _sprite == _kohContact.GroundContactSprite &&
                !(_depth && _depth.IsSeated);
            if (boots)
            {
                // A compact, darker contact directly below Koh's soles makes the load-bearing foot
                // read against the floor. Keep the long cast silhouette and all other actors unchanged.
                var camera = _kohContact.GroundContactCamera;
                var contactFloor = floor;
                var rotation = flat;
                if (camera && camera.transform.forward.y < -.05f)
                {
                    Vector3 foot = _sprite.transform.position;
                    var ray = camera.ScreenPointToRay(camera.WorldToScreenPoint(foot));
                    contactFloor = AuraBikeGroundContact.ProjectToFloor(ray.origin, ray.direction, floor.y);
                    rotation = Quaternion.Euler(90f, camera.transform.eulerAngles.y, 0f);
                }
                float pressure = Mathf.Clamp01(1f - elevation * 3f);
                contact = width * .48f;
                PlaceBlob(contactFloor, rotation, new Vector3(contact, contact * .7f, 1f));
                SetBlobColor(new Color(0f, 0f, 0f, .68f * fade * pressure));
            }
            else
            {
                var place = floor + direction * (contact * 0.12f);
                var turn = flat;
                var size = new Vector3(contact, contact * 1.15f, 1f);
                var along = Vector3.right;
                float wide = _sprite && !SoftContactOnly ? WideBody(out along) : 0f;
                if (wide > 0f)
                {
                    // A long body (two tiles and more) stands on feet far from its cell: one ellipse under all of them.
                    // It lies behind the row of feet: shade in front of them reads as a gap under the body.
                    float length = _bodyWidth * 0.8f * rise, depth = length * 0.38f;
                    var behind = Vector3.Cross(along, Vector3.up);
                    turn = Quaternion.LookRotation(Vector3.down, behind);
                    place = Vector3.Lerp(place, floor + along * _bodyCentre + behind * (depth * 0.32f), wide);
                    size = Vector3.Lerp(size, new Vector3(length, depth, 1f), wide);
                }
                PlaceBlob(place, turn, size);
                SetBlobColor(new Color(0f, 0f, 0f, ContactStrength * fade * rise * (1f + .16f * influence)));
            }

            // Mobile keeps Koh's cast shadow. Other actors retain the animated foot contact,
            // including the wide ellipse for long bodies, without drawing a second atlas sprite.
            bool silhouette = _sprite && !SoftContactOnly && (_kohContact || !MobileProfile.Active)
                && !(_depth && _depth.IsSeated) && SupportsSilhouette(_sprite);
            if (silhouette)
            {
                if (!_silhouette) EnsureSilhouette();
                var scale = _sprite.transform.lossyScale;
                float sx = Mathf.Abs(scale.x), sy = Mathf.Abs(scale.y) * SilhouetteLength;
                // The sprite pivot is on the feet, so the flat copy is anchored at the same point.
                var silPos = floor + Vector3.up * 0.002f;
                // The drawn feet lie along the billboard's own right, not across the light: a long body's
                // shadow used to leave its front and rear paws.
                var feetRow = _sprite.transform.right; feetRow.y = 0f;
                feetRow = feetRow.sqrMagnitude > 0.0001f ? feetRow.normalized : Vector3.right;
                // Blend from the already constrained solar projection. Crossing the billboard
                // baseline must not flip a stationary shadow as a projectile passes.
                var solar = SilhouetteCast(feetRow);
                var cast = (solar + direction - LightCast).normalized;
                float edgeFade = Mathf.SmoothStep(0f, 1f, Mathf.Abs(Vector3.Dot(cast,
                    Vector3.Cross(feetRow, Vector3.up))) / SilhouetteMinSine);
                sy *= 1f + .25f * influence;
                var silTurn = Quaternion.LookRotation(Vector3.down, cast);
                if (!_kohContact) sy *= Mathf.Lerp(1f, SilhouetteTowardViewer, Vector3.Dot(cast, Vector3.Cross(Vector3.up, feetRow)) * 2f);
                var silScale = new Vector3(sx, sy, 1f);
                var baseline = new Vector4(feetRow.x * sx, 0f, feetRow.z * sx, 1f);
                if (cast != _lastCast || silPos != _silPos || silScale != _silScale || baseline != _silBaseline)
                {
                    _silhouette.transform.SetPositionAndRotation(silPos, silTurn);
                    _silhouette.transform.localScale = silScale;
                    _lastCast = cast; _silPos = silPos; _silScale = silScale;
                }
                if (_silhouette.sprite != frame) _silhouette.sprite = frame;
                bool flipX = _sprite.flipX ^ (scale.x < 0f);
                if (_silhouette.flipX != flipX) _silhouette.flipX = flipX;
                if (_silhouette.flipY != _sprite.flipY) _silhouette.flipY = _sprite.flipY;
                // The silhouette thins out as the actor leaves the ground.
                var silColor = new Color(0f, 0f, 0f, SilhouetteStrength * edgeFade * fade * rise * (1f + .35f * influence));
                if (silColor != _silColor) { _silhouette.color = silColor; _silColor = silColor; }
                var sourceMaterial = _sprite.sharedMaterial;
                float colorKey = sourceMaterial && sourceMaterial.HasProperty(ColorKeyId) ? sourceMaterial.GetFloat(ColorKeyId) : 0f;
                Texture silTexture = frame.texture;
                // The property block only changes with the sprite's atlas or colour key, not every frame.
                if (silTexture != _silTexture || colorKey != _silColorKey || baseline != _silBaseline)
                {
                    _properties ??= new MaterialPropertyBlock();
                    _silhouette.GetPropertyBlock(_properties);
                    _properties.SetFloat(ColorKeyId, colorKey);
                    _properties.SetFloat(RedCoverageId, MonsterPalettes.IsSingleChannel(silTexture) ? 1f : 0f);
                    _properties.SetVector(BaselineId, baseline);
                    ActorSpriteDepth.SetExternalPropertyBlock(_silhouette, _properties);
                    _silTexture = silTexture; _silColorKey = colorKey; _silBaseline = baseline;
                }
            }
            SetVisible(rise > 0.01f, silhouette && rise > 0.01f);
        }

        /// <summary>Direction the silhouette falls in: the fixed light, turned only when it would run along the feet.</summary>
        internal static Vector3 SilhouetteCast(Vector3 feetRow)
        {
            float along = Vector3.Dot(LightCast, feetRow);
            var across = LightCast - feetRow * along;
            if (across.magnitude >= SilhouetteMinSine) return LightCast;
            across = across.sqrMagnitude > 0.0001f ? across.normalized : Vector3.Cross(feetRow, Vector3.up);
            return across * SilhouetteMinSine + feetRow * (Mathf.Sign(along) * Mathf.Sqrt(1f - SilhouetteMinSine * SilhouetteMinSine));
        }

        // How much the contact shadow follows a long body (0 = the usual disc), with its width and centre eased between frames.
        private float WideBody(out Vector3 along)
        {
            along = _sprite.transform.right; along.y = 0f;
            along = along.sqrMagnitude > 0.0001f ? along.normalized : Vector3.right;
            var bounds = SpriteCells.Of(_sprite.sprite);
            float scale = Mathf.Abs(_sprite.transform.lossyScale.x);
            float width = bounds.size.x * scale, centre = bounds.center.x * scale * (_sprite.flipX ? -1f : 1f);
            float ease = _bodyWidth <= 0f ? 1f : 1f - Mathf.Exp(-10f * Time.deltaTime);
            _bodyWidth = Mathf.Lerp(_bodyWidth, width, ease);
            _bodyCentre = Mathf.Lerp(_bodyCentre, centre, ease);
            return Mathf.InverseLerp(WideFrom, WideFull, _bodyWidth);
        }

        // Indexed-palette sprites (PsxIndexed) keep transparency in the palette, not in the texture
        // alpha, so their silhouette would be a solid rectangle: those get the contact shadow only.
        // Cached per shader: Object.name allocates a new string on every read, and this runs per actor, per frame.
        private static readonly Dictionary<Shader, bool> SilhouetteShaders = new();

        private static bool SupportsSilhouette(SpriteRenderer source)
        {
            var material = source.sharedMaterial;
            var shader = material ? material.shader : null;
            if (!shader) return true;
            if (!SilhouetteShaders.TryGetValue(shader, out bool supported))
                SilhouetteShaders[shader] = supported = shader.name.IndexOf("Indexed", StringComparison.OrdinalIgnoreCase) < 0;
            return supported;
        }

        private static bool FootPivot(Sprite frame)
        {
            var cell = SpriteCells.Of(frame);
            return -cell.min.y <= cell.size.y * 0.3f;
        }

        private void PlaceBlob(Vector3 position, Quaternion rotation, Vector3 scale)
        {
            if (position == _blobPos && scale == _blobScale && rotation == _blobRotation) return;
            _blob.transform.SetPositionAndRotation(position, rotation);
            _blob.transform.localScale = scale;
            _blobPos = position; _blobScale = scale; _blobRotation = rotation;
        }

        private void SetBlobColor(Color color)
        {
            if (color == _blobColor) return;
            _blob.color = color;
            _blobColor = color;
        }

        private void FindSource()
        {
            ScanSource();
            // With a valid body the children rarely change (a lost or hidden source forces an immediate rescan
            // in LateUpdate), so look again much less often than while the actor has no visible sprite yet.
            _rescan = _source ? StableRescanInterval : RescanInterval;
        }

        private static bool KohBodyVisible(SpriteRenderer body) =>
            body && body.enabled && body.sprite && !body.forceRenderingOff && body.gameObject.activeInHierarchy;

        private void ScanSource()
        {
            _rescan = RescanInterval;
            if (!_depth) TryGetComponent(out _depth); // may be added after this component (NPCController first)
            var body = _kohContact ? _kohContact.GroundContactSprite : null;
            if (KohBodyVisible(body))
            {
                _source = _sprite = body;
                return;
            }
            _sprite = null;
            _source = null;
            float best = 0f;
            GetComponentsInChildren(false, _spriteCandidates);
            foreach (var candidate in _spriteCandidates)
            {
                if (!candidate.enabled || !candidate.sprite || candidate.forceRenderingOff) continue; // frog and Manoeva forms
                var size = SpriteCells.World(candidate).size;
                float area = size.x * size.y;
                if (area > best) { best = area; _sprite = candidate; }
            }
            if (_sprite) { _source = _sprite; return; }
            // Mesh-quad actors (prefab billboards driven by PsxSpriteRenderer/TownCharacterSpriteView).
            GetComponentsInChildren(false, _meshCandidates);
            foreach (var candidate in _meshCandidates)
            {
                if (!candidate.enabled || candidate.forceRenderingOff) continue;
                var size = SpriteCells.World(candidate).size;
                float area = size.x * size.y;
                if (area > best) { best = area; _source = candidate; }
            }
        }

        private void EnsureBlob()
        {
            EnsureShared();
            _blob = CreateRenderer("Ground Shadow", -2);
            _blobPos = new Vector3(float.NaN, 0f, 0f); _blobColor = new Color(float.NaN, 0f, 0f, 0f);
        }

        private void EnsureSilhouette()
        {
            _silhouette = CreateRenderer("Ground Shadow Silhouette", -1);
            _silPos = new Vector3(float.NaN, 0f, 0f); _silColor = new Color(float.NaN, 0f, 0f, 0f);
            _silTexture = null; _silColorKey = float.NaN;
        }

        private SpriteRenderer CreateRenderer(string objectName, int order)
        {
            var go = new GameObject(objectName + " (" + name + ")");
            go.layer = gameObject.layer;
            go.transform.SetParent(transform.parent, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sharedMaterial = s_material;
            renderer.sortingOrder = order;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            go.SetActive(false);
            return renderer;
        }

        private void SetVisible(bool blob, bool silhouette)
        {
            if (_blob && _blob.gameObject.activeSelf != blob) _blob.gameObject.SetActive(blob);
            if (_silhouette && _silhouette.gameObject.activeSelf != silhouette) _silhouette.gameObject.SetActive(silhouette);
        }

        private static void EnsureShared()
        {
            if (!s_material)
            {
                var shader = Resources.Load<Shader>("Shaders/ActorGroundShadow");
                if (!shader) shader = Shader.Find("AzureDreams/ActorGroundShadow");
                s_material = new Material(shader) { name = "Actor Ground Shadow", hideFlags = HideFlags.HideAndDontSave };
                s_material.SetFloat("_Strength", 1f);
            }
            s_hardBlob ??= CreateBlob(32, hard: true);
            s_softBlob ??= CreateBlob(64, hard: false);
        }

        // One world unit wide disc. Hard: flat with a one-texel edge (point filtered, like the
        // retail shadow texture). Soft: smooth radial falloff for the Reimagined contact shadow.
        private static Sprite CreateBlob(int size, bool hard)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = hard ? "Shadow Blob (hard)" : "Shadow Blob (soft)",
                filterMode = hard ? FilterMode.Point : FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var pixels = new Color32[size * size];
            float radius = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - radius) / radius, dy = (y + 0.5f - radius) / radius;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = hard ? Mathf.Clamp01((1f - d) * radius) : Mathf.Pow(Mathf.Clamp01(1f - d), 1.6f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}
