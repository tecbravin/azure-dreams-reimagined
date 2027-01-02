using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Retail defeat presentations for tower monsters (dungeon overlay
    /// defeat-removal callbacks).  Most species use the shared
    /// update_actor_defeat_removal: the sprite switches to additive blending
    /// and its colour sinks from 0x80 to 0x20 over 16 ticks.  A few species
    /// install their own callback; those are reproduced here:
    ///  - Cyclone (fade_reshape_and_remove_entity): 12-tick additive fade
    ///    while the sprite narrows by 3/4 and stretches by 3/2 each tick.
    ///  - Mandara / Unicorn: a short flash (6 / 4 ticks) and then an additive
    ///    fade that drops 0x10 per tick.
    ///  - Kraken / Kid: a small hop, the defeat animation, then a five-step
    ///    fade (0x80 to 0x18 by 0x18).  Kid sinks while fading.
    ///  - Arachne, Battnel, Univern, Zu, Picket, Viper: play the defeat
    ///    animation to its end before fading (Battnel simply vanishes).
    ///  - Baloon (update_monster_staged_motion): pops, spins and loops across
    ///    the screen for 45 ticks, drops onto a nearby square from high up,
    ///    lies there for 40 ticks and is removed.
    /// One retail tick is a 30 Hz frame.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    internal sealed partial class MonsterDefeatPresenter : MonoBehaviour
    {
        private const float Tick = 1f / 30f;

        private enum Style { Fade, Stretch, FlashFade, Hop, AnimateFade, AnimateVanish, Baloon, Flame, Golem, Vortex, Melt, Ash, NyuelFall, DragonFall, MandaraFall, GarudaFall, PulunpaFall }
        private MonsterTurnSpriteView _flame;
        // Redesigned Cyclone: the same twelve steps, drawn continuously and slower. At 30 per second the sprite is too thin to see in 0.2 s.
        private const float SmoothStretchStep = 1f / 15f;
        private bool _smoothStretch;

        private static Material _additive;
        private SpriteRenderer _renderer;
        private Style _style;
        private int _species;
        private float _elapsed;
        private float _animation;
        private int _flashTicks;
        private Vector3 _forward;
        private Vector3 _offset;
        private Vector3 _baseScale;
        private Quaternion _spin = Quaternion.identity;
        private float _brightness = 1f;
        private bool _additiveOn;
        private Color _baseColor = Color.white;

        // Baloon state, in tiles (64 retail units = one square).
        private float _baloonAngle;
        private float _baloonFall;
        private float _baloonFallSpeed;
        private Vector3 _baloonLanding;

        /// <summary>Starts the presentation and returns how long the view must stay alive.</summary>
        internal static float Begin(MonsterTurnSpriteView monster, int species, Vector2 facing)
        {
            if (!monster) return 0f;
            var presenter = monster.gameObject.AddComponent<MonsterDefeatPresenter>();
            return presenter.Configure(monster, species, facing);
        }

        internal static bool UsesAlternateCue(int species) => species is 5 or 30; // Ifrit, Manoeva: SFX 0x806
        internal static bool IsBaloon(int species) => species == 25;

        private bool Redesigned => AssetMode.IsReimagined && _renderer && _renderer.sprite;

        private float Configure(MonsterTurnSpriteView monster, int species, Vector2 facing)
        {
            _renderer = GetComponent<SpriteRenderer>();
            _species = species;
            _baseScale = transform.localScale;
            _baseColor = _renderer ? _renderer.color : Color.white;
            _forward = new Vector3(facing.x, 0f, facing.y);
            if (_forward.sqrMagnitude > 0f) _forward.Normalize();
            _style = species switch
            {
                6 => Style.Flame,
                5 when AssetMode.IsReimagined && _renderer && _renderer.sprite => Style.Ash,
                10 or 30 when AssetMode.IsReimagined && _renderer && _renderer.sprite => Style.Melt,
                14 when AssetMode.IsReimagined && _renderer && monster.NyuelFallFrames != null => Style.NyuelFall,
                15 when AssetMode.IsReimagined && _renderer && _renderer.sprite => Style.Vortex,
                44 when AssetMode.IsReimagined && _renderer && _renderer.sprite => Style.Golem,
                3 when Redesigned && monster.DefeatFrames("Dragon", 102) != null => Style.DragonFall,
                21 when Redesigned && monster.BossDefeat && monster.DefeatFrames("Pulunpa", 52) != null => Style.PulunpaFall,
                39 when Redesigned && monster.DefeatFrames("Mandara", 86) != null => Style.MandaraFall,
                41 when Redesigned && monster.DefeatFrames("Garuda", 83) != null => Style.GarudaFall,
                29 => Style.Stretch,                         // Cyclone
                39 => Style.FlashFade,                       // Mandara
                18 => Style.FlashFade,                       // Unicorn
                33 or 4 => Style.Hop,                        // Kraken, Kid
                13 => Style.AnimateVanish,                   // Battnel
                12 or 17 or 38 or 32 or 36 => Style.AnimateFade, // Arachne, Univern, Zu, Picket, Viper
                25 => Style.Baloon,
                _ => Style.Fade
            };
            if (_style == Style.DragonFall) BeginFall(monster, "Dragon", 102);
            if (_style == Style.PulunpaFall) BeginFall(monster, "Pulunpa", 52);
            if (_style == Style.MandaraFall) BeginMandaraFall(monster);
            if (_style == Style.GarudaFall) BeginGarudaFall(monster);
            if (_style == Style.NyuelFall && !BeginNyuelFall(monster)) _style = Style.Fade;
            if (_style == Style.Ash && !BeginAsh()) _style = Style.Fade;
            if (_style == Style.Melt && !BeginMelt()) _style = Style.Fade;
            if (_style == Style.Vortex && !OpenVortex()) _style = Style.Fade;
            if (_style == Style.Golem) SplitGolem();
            _smoothStretch = _style == Style.Stretch && AssetMode.IsReimagined;
            if (_style == Style.Flame)
            {
                _flame = monster;
                monster.BeginFlameDefeat();
            }
            _flashTicks = species == 39 ? 6 : 4;
            if (_style is Style.Hop or Style.AnimateFade or Style.AnimateVanish or Style.Baloon)
                _animation = monster.BeginDefeat();
            if (_style == Style.Hop) _animation = Mathf.Max(_animation, 14 * Tick);
            return Duration;
        }

        private float Duration => _style switch
        {
            Style.DragonFall => DragonTime,
            Style.MandaraFall => MandaraTime,
            Style.GarudaFall => GarudaTime,
            Style.PulunpaFall => PulunpaTime,
            Style.NyuelFall => 1.14f,
            Style.Ash => 1.16f,
            Style.Melt => 1.18f,
            Style.Vortex => .96f,
            Style.Golem => .88f,
            Style.Flame => MonsterTurnSpriteView.FlameDim + MonsterTurnSpriteView.FlameFall + .42f,
            Style.Fade => 16 * Tick,
            Style.Stretch => 12 * (_smoothStretch ? SmoothStretchStep : Tick),
            Style.FlashFade => (_flashTicks + 8) * Tick,
            Style.Hop => _animation + 5 * Tick,
            Style.AnimateFade => _animation + 16 * Tick,
            Style.AnimateVanish => Mathf.Max(_animation, 4 * Tick),
            Style.Baloon => (46 + 30 + 10) * Tick + 0.6f,
            _ => 16 * Tick
        };

        private static readonly int PropFlash = Shader.PropertyToID("_Flash");
        private static readonly int PropMirror = Shader.PropertyToID("_Mirror");
        private static readonly int PropOpacity = Shader.PropertyToID("_Opacity");
        private static readonly int PropFrame = Shader.PropertyToID("_Frame");
        private static readonly int PropRegion = Shader.PropertyToID("_Region");
        private static readonly int PropBaseY = Shader.PropertyToID("_BaseY");
        private static readonly int PropTint = Shader.PropertyToID("_Tint");
        private static readonly int PropGround = Shader.PropertyToID("_Ground");
        private static readonly int PropPhase = Shader.PropertyToID("_Phase");
        private static readonly int PropWaterClip = Shader.PropertyToID("_WaterClip");
        private static readonly int PropSlime = Shader.PropertyToID("_Slime");
        private static readonly int PropSlimeLut = Shader.PropertyToID("_SlimeLut");
        private static readonly int PropHdVariantRecolor = Shader.PropertyToID("_HdVariantRecolor");
        private static readonly int PropHdVariantLut = Shader.PropertyToID("_HdVariantLut");

        private static Material _vortexMaterial;
        private static Sprite _effectQuad;
        private SpriteRenderer _defeatEffect, _defeatBody;
        private Vector3 _defeatEffectCenter, _defeatBodyCenter;
        private MaterialPropertyBlock _effectState;

        private SpriteRenderer Layer(string label, Sprite sprite, Material material, int order)
        {
            var child = new GameObject(label) { layer = gameObject.layer };
            child.transform.SetParent(transform, false);
            var sr = child.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sharedMaterial = material;
            sr.sortingLayerID = _renderer.sortingLayerID;
            sr.sortingOrder = _renderer.sortingOrder + order;
            return sr;
        }

        private void PrepareDefeatLayers(string effect, string actor, Material material)
        {
            if (!_effectQuad)
            {
                var white = Texture2D.whiteTexture;
                _effectQuad = Sprite.Create(white, new Rect(0, 0, white.width, white.height),
                    new Vector2(.5f, .5f), white.width, 0, SpriteMeshType.FullRect);
            }
            _defeatEffect = Layer(effect, _effectQuad, material, -1);
            _defeatBody = Layer(actor, _renderer.sprite, _renderer.sharedMaterial, 0);
            _defeatBody.flipX = _renderer.flipX;
            _effectState = new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_effectState);
            _effectState.SetFloat(PropFlash, 0f);
            _defeatBody.SetPropertyBlock(_effectState);
            _renderer.forceRenderingOff = true;
        }

        private static Material _tongueMaterial;
        private Sprite[] _nyuelFrames;

        private bool BeginNyuelFall(MonsterTurnSpriteView monster)
        {
            if (!_tongueMaterial)
            {
                var shader = AssetMode.Load<Shader>("Shaders/NyuelTongue");
                if (!shader || !shader.isSupported) return false;
                _tongueMaterial = new Material(shader) { name = "Nyuel tongue", renderQueue = 3100 };
            }
            _nyuelFrames = monster.NyuelFallFrames;
            PrepareDefeatLayers("Tongue", "Nyuel", _tongueMaterial);
            _defeatEffect.sortingOrder = _defeatBody.sortingOrder + 1;
            _effectState.Clear();
            PresentNyuelFall(0);
            return true;
        }

        private void PresentNyuelFall(float age)
        {
            // Nyuel.json, three-quarter view: hit, raised muzzle, bent neck, prone.
            bool down = age >= .41f;
            float side = _defeatBody.flipX ? -1f : 1f;
            float fall = Mathf.Clamp01((age - .24f) / .17f);
            float rebound = Mathf.Sin(Mathf.PI * Mathf.Clamp01((age - .41f) / .13f));
            float alpha = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.92f, Duration, age));
            _defeatBody.sprite = _nyuelFrames[down ? 29 : age < .13f ? 28 : age < .21f ? 26 : 25];
            float tilt = down ? 0 : side * 17f * fall * fall;
            float compression = down ? .11f * rebound : .35f * fall * fall;
            _defeatBody.transform.localRotation = Quaternion.Euler(0, 0, tilt);
            _defeatBody.transform.localScale = new Vector3(1 + .18f * compression, 1 - compression, 1);
            _defeatBody.transform.localPosition = Vector3.up * (.04f * fall * fall * (down ? 0 : 1));
            var tint = _baseColor;
            tint.a *= alpha;
            _defeatBody.color = tint;
            _defeatBody.enabled = alpha > 0;

            // Anchor to the lip in cel 29, following the mirrored head through the bounce.
            float length = Mathf.SmoothStep(0, .6f, (age - .41f) / .14f);
            _defeatEffect.enabled = length > 0 && alpha > 0;
            _defeatEffect.transform.localPosition = _defeatBody.transform.localPosition +
                Vector3.Scale(new Vector3(-.237f * side, .13f, -.12f), _defeatBody.transform.localScale)
                + new Vector3(-.06f * side, -.066f, 0) * length;
            _defeatEffect.transform.localScale = new Vector3(.18f * length, .19f * length, 1);
            _effectState.SetFloat(PropMirror, side);
            _effectState.SetFloat(PropOpacity, alpha);
            _defeatEffect.SetPropertyBlock(_effectState);
        }

        private static Material _ashMaterial;
        private MaterialPropertyBlock _ashBodyState;

        private bool BeginAsh()
        {
            if (!_ashMaterial)
            {
                var shader = AssetMode.Load<Shader>("Shaders/IfritAsh");
                if (!shader || !shader.isSupported) return false;
                _ashMaterial = new Material(shader) { name = "Ifrit ashes" };
            }
            PrepareDefeatLayers("Ash pile", "Ifrit", _ashMaterial);
            // Use a padded quad so drifting cinders can escape the source frame.
            var frame = _renderer.sprite;
            var rect = frame.rect;
            float w = frame.texture.width, h = frame.texture.height;
            _ashBodyState = _effectState;
            _ashBodyState.SetTexture(PropFrame, frame.texture);
            _ashBodyState.SetVector(PropRegion, new Vector4(rect.x / w, rect.y / h, rect.width / w, rect.height / h));
            _ashBodyState.SetFloat(PropMirror, _renderer.flipX ? -1 : 1);
            _ashBodyState.SetFloat(PropBaseY, frame.pivot.y / rect.height);
            _ashBodyState.SetColor(PropTint, _baseColor);
            _defeatBody.sharedMaterial = _ashMaterial;
            _defeatBody.sprite = _effectQuad;
            _defeatBody.flipX = false;
            Vector3 center = frame.bounds.center;
            if (_renderer.flipX) center.x *= -1;
            _defeatBody.transform.localPosition = center;
            _defeatBody.transform.localScale = new Vector3(frame.bounds.size.x * 1.6f, frame.bounds.size.y * 1.3f, 1);
            _effectState = new MaterialPropertyBlock();
            _effectState.SetFloat(PropGround, 1);
            PresentAsh(0);
            return true;
        }

        private void PresentAsh(float age)
        {
            float t = Mathf.Clamp01(age / Duration);
            _ashBodyState.SetFloat(PropPhase, t);
            _defeatBody.SetPropertyBlock(_ashBodyState);
            _defeatBody.enabled = t < .91f;
            float spread = Mathf.SmoothStep(0, 1, (t - .17f) / .52f);
            _defeatEffect.transform.SetPositionAndRotation(transform.position + Vector3.up * .018f, Quaternion.Euler(90, 0, 0));
            _defeatEffect.transform.localScale = new Vector3(.92f * spread, .68f * spread, 1);
            _defeatEffect.enabled = spread > 0 && t < 1;
            _effectState.SetFloat(PropPhase, t);
            _defeatEffect.SetPropertyBlock(_effectState);
        }

        private static Material _meltMaterial;

        private bool BeginMelt()
        {
            if (!_meltMaterial)
            {
                var shader = AssetMode.Load<Shader>("Shaders/SnowmanPuddle");
                if (!shader || !shader.isSupported) return false;
                _meltMaterial = new Material(shader) { name = "Defeat puddle" };
            }
            bool slime = _species == 30;
            PrepareDefeatLayers("Meltwater", slime ? "Manoeva" : "Snowman", _meltMaterial);
            var palette = slime && _effectState.GetFloat(PropHdVariantRecolor) > .5f
                ? _effectState.GetTexture(PropHdVariantLut) : null;
            _effectState.SetFloat(PropWaterClip, transform.position.y);
            _defeatBody.SetPropertyBlock(_effectState);
            _effectState.Clear();
            if (slime)
            {
                _effectState.SetFloat(PropSlime, palette ? 2f : 1f);
                if (palette) _effectState.SetTexture(PropSlimeLut, palette);
            }
            PresentMelt(0);
            return true;
        }

        private void PresentMelt(float age)
        {
            float t = Mathf.Clamp01(age / Duration);
            float melt = Mathf.SmoothStep(0, 1, t / .65f);
            // Sink through the actor shader's waterline while the body slumps.
            bool slime = _species == 30;
            float wobble = slime ? .08f * Mathf.Sin(24f * t) * (1 - melt) : 0;
            float height = 1f - (slime ? .73f : .48f) * melt - wobble;
            float sink = _defeatBody.sprite.bounds.max.y * height * melt;
            _defeatBody.transform.localPosition = Vector3.down * sink;
            _defeatBody.transform.localScale = new Vector3(1 + wobble + (slime ? .35f : .16f) * Mathf.Sin(melt * Mathf.PI), height, 1);
            _defeatBody.color = slime ? _baseColor : Color.Lerp(_baseColor, new Color(.62f, .88f, 1, _baseColor.a), melt);
            _defeatBody.enabled = melt < 1f;

            // Keep the water parallel to the tile as the billboard turns.
            float spread = Mathf.Sqrt(melt);
            _defeatEffect.transform.SetPositionAndRotation(transform.position + Vector3.up * .018f, Quaternion.Euler(90, 0, 0));
            _defeatEffect.transform.localScale = new Vector3((slime ? .8f : 1.1f) * (1f - Mathf.Pow(1f - spread, 3f)), (slime ? .62f : .85f) * spread, 1);
            _defeatEffect.enabled = t > 0 && t < 1;
            _effectState.SetFloat(PropPhase, t);
            _defeatEffect.SetPropertyBlock(_effectState);
        }

        private bool OpenVortex()
        {
            if (!_vortexMaterial)
            {
                var shader = AssetMode.Load<Shader>("Shaders/DeathVortex");
                if (!shader || !shader.isSupported) return false;
                _vortexMaterial = new Material(shader) { name = "Death vortex" };
            }
            PrepareDefeatLayers("Vortex", "Death", _vortexMaterial);
            _defeatBodyCenter = _defeatBody.sprite.bounds.center;
            if (_defeatBody.flipX) _defeatBodyCenter.x *= -1f;
            _defeatEffectCenter = _defeatBodyCenter + new Vector3(.12f, .03f, .025f);
            _defeatEffect.transform.localPosition = _defeatEffectCenter;
            _effectState.Clear();
            PresentVortex(0);
            return true;
        }

        private void PresentVortex(float age)
        {
            float t = Mathf.Clamp01(age / Duration);
            float open = Mathf.SmoothStep(0, 1, t / .27f) * (1 - Mathf.SmoothStep(0, 1, (t - .72f) / .28f));
            _defeatEffect.enabled = open > .001f;
            _defeatEffect.transform.localScale = Vector3.one * (1.32f * open);
            _effectState.SetFloat(PropPhase, t);
            _defeatEffect.SetPropertyBlock(_effectState);

            // Orbit the sprite's centre, not the pivot at its feet. Accelerate into the eye.
            float pull = Mathf.Clamp01((t - .08f) / .71f);
            float spin = pull * pull;
            float scale = 1 - Mathf.SmoothStep(0, 1, pull);
            var rotation = Quaternion.AngleAxis(-510f * spin, Vector3.forward);
            var orbit = Quaternion.AngleAxis(-640f * spin, Vector3.forward);
            Vector3 radius = (_defeatBodyCenter - _defeatEffectCenter) * (1 + 4 * pull);
            radius.z = 0;
            Vector3 center = _defeatEffectCenter + orbit * radius * scale;
            center.z = 0;
            _defeatBody.transform.localScale = Vector3.one * scale;
            _defeatBody.transform.SetLocalPositionAndRotation(center - rotation * (_defeatBodyCenter * scale), rotation);
            _defeatBody.color = Color.Lerp(_baseColor, new Color(.62f, .36f, 1, _baseColor.a), pull);
            _defeatBody.enabled = scale > .001f;
        }

        // Redesigned: split the last visible pose at the joints. Use the same atlas
        // and palette (including the boss LUT), without reading pixels back from the GPU.
        private struct Plate
        {
            internal SpriteRenderer Renderer;
            internal Sprite Sprite;
            internal Vector2 Start;
            internal float Drift, Spin, Delay, Fall;
        }
        private Plate[] _plates;

        private void SplitGolem()
        {
            var frame = _renderer.sprite;
            Rect rect = frame.rect;
            var properties = new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(properties);
            properties.SetFloat(PropFlash, 0f);
            _plates = new Plate[9];
            int index = 0;
            void Part(float left, float bottom, float right, float top, float drift, float spin, float delay)
            {
                var crop = Rect.MinMaxRect(Mathf.Round(rect.width * left), Mathf.Round(rect.height * bottom),
                    Mathf.Round(rect.width * right), Mathf.Round(rect.height * top));
                Vector2 center = (crop.center - frame.pivot) / frame.pixelsPerUnit;
                crop.position += rect.position;
                var piece = Sprite.Create(frame.texture, crop, new Vector2(.5f, .5f), frame.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                var child = new GameObject("Golem plate");
                child.transform.SetParent(transform, false);
                var part = child.AddComponent<SpriteRenderer>();
                part.sprite = piece;
                part.sharedMaterial = _renderer.sharedMaterial;
                part.sortingLayerID = _renderer.sortingLayerID;
                part.sortingOrder = _renderer.sortingOrder;
                part.flipX = _renderer.flipX;
                part.SetPropertyBlock(properties);
                float side = part.flipX ? -1f : 1f;
                center.x *= side;
                _plates[index++] = new Plate { Renderer = part, Sprite = piece, Start = center,
                    Drift = drift * side, Spin = spin * side, Delay = delay,
                    Fall = .21f + .25f * Mathf.Sqrt(Mathf.Max(0f, center.y)) };
            }

            // Feet, waist, gauntlets, shoulders, breastplate and helmet.
            Part(0, 0, .5f, .26f, -.12f, 64, 0);
            Part(.5f, 0, 1, .26f, .14f, -72, .02f);
            Part(.26f, .26f, .74f, .55f, -.05f, 22, .05f);
            Part(0, .26f, .26f, .57f, -.27f, 137, 0);
            Part(.74f, .26f, 1, .57f, .24f, -155, .025f);
            Part(0, .57f, .26f, 1, -.15f, 96, .04f);
            Part(.74f, .57f, 1, 1, .12f, -100, .065f);
            Part(.26f, .55f, .74f, .83f, .18f, -61, .09f);
            Part(.26f, .83f, .74f, 1, -.29f, 196, .115f);
            _renderer.forceRenderingOff = true;
            PresentGolem(0f);
        }

        private void PresentGolem(float age)
        {
            var color = _baseColor;
            color.a *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.68f, Duration, age));
            for (int i = 0; i < _plates.Length; i++)
            {
                ref Plate p = ref _plates[i];
                float t = Mathf.Max(0f, age - p.Delay) / p.Fall;
                float drop = Mathf.Min(t, 1f);
                float rebound = Mathf.Clamp01((t - 1f) * 3.5f);
                float bounce = 4f * rebound * (1f - rebound);
                float angle = p.Spin * (.9f * drop + .1f * rebound);
                var size = p.Sprite.bounds.extents;
                float rad = angle * Mathf.Deg2Rad;
                float floor = Mathf.Abs(size.x * Mathf.Sin(rad)) + Mathf.Abs(size.y * Mathf.Cos(rad));
                float y = Mathf.Lerp(p.Start.y, floor, drop * drop) + .32f * drop * (1f - drop) + .045f * bounce;
                float x = p.Start.x + p.Drift * (.88f * drop + .12f * rebound);
                p.Renderer.transform.SetLocalPositionAndRotation(new Vector3(x, y, -.001f * i), Quaternion.Euler(0, 0, angle));
                p.Renderer.color = color;
            }
        }

        private void OnDestroy()
        {
            if (_plates == null) return;
            foreach (var plate in _plates)
                if (plate.Sprite)
                {
                    if (Application.isPlaying) Destroy(plate.Sprite);
                    else DestroyImmediate(plate.Sprite);
                }
        }

        private void LateUpdate()
        {
            if (!_renderer) return;
            if (_style == Style.Flame && _flame)
            {
                PresentFallenArmor(_flame.FlameDefeatAge - MonsterTurnSpriteView.FlameDim);
                Apply();
                return;
            }
            float previous = _elapsed;
            _elapsed += Time.deltaTime;
            if (_style == Style.DragonFall) { PresentDragonFall(_elapsed); return; }
            if (_style == Style.MandaraFall) { PresentMandaraFall(_elapsed); return; }
            if (_style == Style.GarudaFall) { PresentGarudaFall(_elapsed); return; }
            if (_style == Style.PulunpaFall) { PresentPulunpaFall(_elapsed); return; }
            if (_style == Style.NyuelFall) { PresentNyuelFall(_elapsed); return; }
            if (_style == Style.Ash) { PresentAsh(_elapsed); return; }
            if (_style == Style.Melt) { PresentMelt(_elapsed); return; }
            if (_style == Style.Vortex) { PresentVortex(_elapsed); return; }
            if (_style == Style.Golem) { PresentGolem(_elapsed); return; }
            if (_smoothStretch)
            {
                PresentSmoothStretch(_elapsed / SmoothStretchStep);
                Apply();
                return;
            }
            if (AssetMode.IsReimagined && _style is Style.Fade or Style.FlashFade or Style.Hop or Style.AnimateFade)
            {
                PresentSmoothStandardDefeat(_elapsed);
                Apply();
                return;
            }
            int ticksBefore = Mathf.FloorToInt(previous / Tick);
            int ticks = Mathf.FloorToInt(_elapsed / Tick);
            for (int t = ticksBefore; t < ticks; t++) Step(t);
            Apply();
        }

        private void PresentSmoothStandardDefeat(float elapsed)
        {
            switch (_style)
            {
                case Style.Fade:
                    SetAdditive();
                    _brightness = Mathf.Lerp(1f, 0.25f, Mathf.Clamp01(elapsed / (16f * Tick)));
                    break;
                case Style.FlashFade:
                    SetAdditive();
                    _brightness = 1f - Mathf.Clamp01((elapsed - _flashTicks * Tick) / (8f * Tick));
                    break;
                case Style.Hop:
                {
                    float t = Mathf.Min(elapsed / Tick, 14f);
                    float height = (12f * t - 0.875f * t * t) / 64f;
                    _offset = _forward * (t / 64f) + Vector3.up * Mathf.Max(0f, height);
                    if (elapsed >= _animation)
                    {
                        float f = Mathf.Clamp01((elapsed - _animation) / (5f * Tick));
                        SetAdditive();
                        _brightness = Mathf.Max(0f, 1f - f * 0.9375f);
                        if (_species == 4) _offset += Vector3.down * (0.15f * f);
                    }
                    break;
                }
                case Style.AnimateFade:
                    if (elapsed >= _animation)
                    {
                        SetAdditive();
                        _brightness = Mathf.Lerp(1f, 0.25f, Mathf.Clamp01((elapsed - _animation) / (16f * Tick)));
                    }
                    break;
            }
        }

        private void PresentSmoothStretch(float step)
        {
            step = Mathf.Clamp(step, 0f, 12f);
            SetAdditive();
            _brightness = 1f - step / 12f;
            transform.localScale = new Vector3(_baseScale.x * Mathf.Pow(0.75f, step),
                _baseScale.y * Mathf.Min(Mathf.Pow(1.5f, step), 40f), _baseScale.z);
        }

        private void PresentFallenArmor(float time)
        {
            // Match the helmet height across the standing and collapsed poses, then let gravity take over.
            const float fall = MonsterTurnSpriteView.FlameFall;
            float t = Mathf.Clamp01(time / fall);
            float bounce = Mathf.Clamp01((time - fall) / .11f);
            float lift = time < 0f ? 0f : (AssetMode.IsReimagined ? .16f : .095f) * (1f - t * t);
            lift += .022f * 4f * bounce * (1f - bounce);
            _offset = Vector3.up * (lift * _baseScale.y);
            float lean = Mathf.Clamp01(1f + time / .12f) * (1f - t * t);
            _spin = Quaternion.Euler(0f, 0f, (_renderer.flipX ? -1f : 1f) * 8f * lean);
            _brightness = 1f - Mathf.SmoothStep(0f, 1f, (time - fall - .21f) / .21f);
        }

        private void Step(int tick)
        {
            switch (_style)
            {
                case Style.Fade:
                {
                    // color += (0x20 - color) / timer, timer 16..1
                    int timer = Mathf.Max(1, 16 - tick);
                    SetAdditive();
                    _brightness += (0.25f - _brightness) / timer;
                    break;
                }
                case Style.Stretch:
                {
                    int timer = Mathf.Max(1, 12 - tick);
                    SetAdditive();
                    _brightness -= _brightness / timer;
                    var scale = transform.localScale;
                    transform.localScale = new Vector3(scale.x * 0.75f, Mathf.Min(scale.y * 1.5f, _baseScale.y * 40f), scale.z);
                    break;
                }
                case Style.FlashFade:
                    // clut 0xFF80 (the white flash palette) for a few ticks,
                    // then additive with the colour dropping 0x10 per tick.
                    SetAdditive();
                    if (tick >= _flashTicks) _brightness = Mathf.Max(0f, _brightness - 0.125f);
                    break;
                case Style.Hop:
                {
                    // v_z = -0xC units, gravity +0x1C000 (1.75 units) per tick,
                    // drift of one unit per tick along the facing direction.
                    float t = tick + 1;
                    if (t <= 14)
                    {
                        float height = (12f * t - 0.875f * t * t) / 64f;
                        _offset = _forward * (t / 64f) + Vector3.up * Mathf.Max(0f, height);
                    }
                    if (_elapsed >= _animation)
                    {
                        SetAdditive();
                        _brightness = Mathf.Max(0f, _brightness - 0.1875f);
                        if (_species == 4) _offset += Vector3.down * 0.03f;
                    }
                    break;
                }
                case Style.AnimateFade:
                    if (_elapsed >= _animation)
                    {
                        int timer = Mathf.Max(1, 16 - Mathf.FloorToInt((_elapsed - _animation) / Tick));
                        SetAdditive();
                        _brightness += (0.25f - _brightness) / timer;
                    }
                    break;
                case Style.AnimateVanish:
                    if (_elapsed >= _animation) _brightness = 0f;
                    break;
                case Style.Baloon:
                    StepBaloon(tick);
                    break;
            }
        }

        private void StepBaloon(int tick)
        {
            if (tick < 46)
            {
                // Retail speed/spin schedule (action_timer 0..45).
                float speed; int spin;
                if (tick == 0) { speed = 0f; spin = 0; }
                else if (tick <= 2) { speed = 0x30; spin = 0x100; }
                else if (tick <= 8) { speed = 0x28; spin = 0x200; }
                else if (tick <= 10) { speed = 0x30; spin = 0x100; }
                else if (tick <= 14) { speed = 0x70; spin = 0x100; }
                else if (tick <= 17) { speed = 0x60; spin = 0x200; }
                else if (tick <= 21) { speed = 0x50; spin = 0x80; }
                else { speed = 0x30; spin = 0x20; }
                if (tick > 21) speed = 0x50 * Mathf.Max(0f, 1f - (tick - 21) / 24f) + 0x10;
                _baloonAngle = Mathf.Repeat(_baloonAngle + spin, 0x1000);
                float radians = (_baloonAngle - 0x400) / 0x1000 * Mathf.PI * 2f;
                var camera = Rendering.ActorVisualBudget.Camera ?? Camera.main;
                Vector3 across = camera ? Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized : Vector3.right;
                // speed is in retail units per tick; 64 units per square.
                _offset += (across * Mathf.Cos(radians) + Vector3.up * -Mathf.Sin(radians)) * (speed / 64f) * 0.5f;
                _offset.y = Mathf.Clamp(_offset.y, -0.2f, 4f);
                _spin = Quaternion.Euler(0f, 0f, -_baloonAngle / 0x1000 * 360f);
                if (tick == 45)
                {
                    // Lands on a free square near where it died, dropping from
                    // 0x12C units (about 4.7 squares) above it.
                    _spin = Quaternion.identity;
                    var rng = new System.Random(GetEntityId().GetHashCode());
                    _baloonLanding = new Vector3(rng.Next(-3, 4), 0f, rng.Next(-2, 4)) * 0.5f;
                    _baloonFall = 300f / 64f;
                    _baloonFallSpeed = 0f;
                    var scale = _baseScale; scale.x *= 0.75f; transform.localScale = scale;
                    _offset = _baloonLanding + Vector3.up * _baloonFall;
                }
            }
            else if (_baloonFall > 0f)
            {
                _baloonFallSpeed += 0.6f / 64f * 8f;
                _baloonFall = Mathf.Max(0f, _baloonFall - _baloonFallSpeed);
                _offset = _baloonLanding + Vector3.up * _baloonFall;
            }
            else if (tick >= 46 + 30)
            {
                SetAdditive();
                _brightness = Mathf.Max(0f, _brightness - 0.1f);
            }
        }

        private void SetAdditive()
        {
            if (_additiveOn || !_renderer) return;
            _additiveOn = true;
            if (!_additive)
            {
                var shader = Shader.Find("AzureDreams/FusionGlow");
                if (shader) _additive = new Material(shader) { name = "Monster defeat (additive)", renderQueue = 3100 };
            }
            if (_additive) _renderer.sharedMaterial = _additive;
        }

        private Vector3 _applied;
        private Quaternion _appliedSpin = Quaternion.identity;
        private Rendering.CameraFacingSprite _facing;
        private bool _facingLooked;

        private void Apply()
        {
            transform.localPosition += _offset - _applied;
            _applied = _offset;
            if (!_facingLooked) { _facing = GetComponent<Rendering.CameraFacingSprite>(); _facingLooked = true; }
            var view = Rendering.ActorVisualBudget.Camera;
            if (!view) view = Camera.main;
            Vector3 axis = view ? view.transform.forward : Vector3.forward;
            if (_facing)
            {
                // CameraFacingSprite rewrites the rotation every frame; add the spin on top.
                if (_spin != Quaternion.identity)
                    transform.rotation = Quaternion.AngleAxis(_spin.eulerAngles.z, axis) * transform.rotation;
            }
            else if (_spin != _appliedSpin)
            {
                transform.rotation = Quaternion.AngleAxis(_spin.eulerAngles.z, axis) *
                                     Quaternion.Inverse(Quaternion.AngleAxis(_appliedSpin.eulerAngles.z, axis)) *
                                     transform.rotation;
                _appliedSpin = _spin;
            }
            float b = Mathf.Max(0f, _brightness);
            var color = _baseColor;
            if (_additiveOn) _renderer.color = new Color(color.r * b, color.g * b, color.b * b, color.a);
            else _renderer.color = new Color(color.r, color.g, color.b, color.a * b);
        }
    }
}
