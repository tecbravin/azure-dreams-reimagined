using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class MonsterTurnSpriteView
    {
        [Serializable] private sealed class HdSequence
        {
            public int[] frames, ticks;
            [NonSerialized] public int totalTicks;
        }
        [Serializable] private sealed class HdAction
        {
            public string name;
            public HdSequence[] directions;
        }
        [Serializable] private sealed class HdLayout
        {
            public int cellSize, columns, rows, ticksPerSecond;
            public float pivotX, pivotY, pixelsPerUnit;
            public bool[] flipX;
            public HdFrameRect[] frameRects;
            public float[] frameScales;
            public Vector4[] propellerFrames;
            public HdAction[] actions;
            [NonSerialized] public bool packed; // rects already moved to the packed sheet
        }
        [Serializable] private sealed class HdFrameRect
        {
            public int x, y, width, height;
            public float pivotX, pivotY;
        }

        private static readonly string[] HdActionNames = { "idle", "walk", "attack", "magic", "sleep", "hit", "defeated" };
        private static readonly int UBoatPropellerTimeId = Shader.PropertyToID("_UBoatPropellerTime");
        private static readonly int UBoatPropellerId = Shader.PropertyToID("_UBoatPropeller");
        private static readonly int MetalbeeRectId = Shader.PropertyToID("_MetalbeeRect");
        private const int MetalbeeSpecies = (int)AzureDreams.Core.MonsterSpecies.METALBEE;
        private const float MetalbeeFlightFps = 24f;
        private int _metalbeeFrame = -1;
        private static readonly int HdSpriteId = Shader.PropertyToID("_HdSprite");
        private static readonly int HdBodyHueId = Shader.PropertyToID("_HdBodyHueShift");
        private static readonly int HdVariantRecolorId = Shader.PropertyToID("_HdVariantRecolor");
        private static readonly int HdVariantMaskId = Shader.PropertyToID("_HdVariantMask");
        private static readonly int HdVariantLutId = Shader.PropertyToID("_HdVariantLut");
        private static readonly Dictionary<string, Texture2D> HdVariantTextures = new();

        // Exact genus colours: Resources/Reimagined/Monsters/HD/<Name>_VariantMask + <Name>_Lut_<variant>
        // (Tools/build_monster_hd_variants.py). Missing files fall back to the old hue shift.
        /// <summary>
        /// Drops the static mask/LUT references (an HD mask is as large as its atlas) so
        /// Resources.UnloadUnusedAssets can free them after an area or floor change.
        /// </summary>
        internal static void ReleaseHdVariantTextures() => HdVariantTextures.Clear();

        private static Texture2D HdVariantTexture(string path)
        {
            if (!HdVariantTextures.TryGetValue(path, out var texture) || !texture)
            {
                texture = AssetMode.Load<Texture2D>(path);
                if (texture) HdVariantTextures[path] = texture; // a streamed texture still downloading is not cached
            }
            return texture;
        }
        private Sprite[] _hdFrames;

        // Bare Nyuel only. Use the three-quarter row so the muzzle stays visible on landing.
        internal Sprite[] NyuelFallFrames => _hdAssetName == "Nyuel" && _hdFrames?.Length >= 30 ? _hdFrames : null;

        /// <summary>The painted cels, when this species is showing them and the sheet has the defeat row.</summary>
        internal Sprite[] DefeatFrames(string name, int count) => _hdAssetName == name && _hdFrames?.Length >= count ? _hdFrames : null;

        /// <summary>Set on second tower bosses; the Pulunpa boss has its own defeat.</summary>
        internal bool BossDefeat;

        internal bool SeenFromBehind
        {
            get
            {
                float angle = Mathf.Atan2(_direction.x, _direction.y) * Mathf.Rad2Deg;
                var camera = Rendering.ActorVisualBudget.Camera;
                if (camera) angle -= camera.transform.eulerAngles.y;
                return Mathf.Abs(4 - (Mathf.RoundToInt(angle / 45f) & 7)) >= 3;
            }
        }
        private Texture2D _hdAtlas;
        private HdLayout _hdLayout;
        private HdAction[] _hdActions;
        private MaterialPropertyBlock _hdProperties;
        private int _hdSpecies;
        private int _propellerFrame = -1;
        private string _hdAssetName;

        private void OnEnable()
        {
            AssetMode.Changed += OnMonsterArtStyleChanged;
            StreamedTextures.Ready += OnStreamedTextureReady;
            RefreshReimaginedPresentation();
        }

        private void OnDisable()
        {
            EndKillerSpecial();
            ReleaseKillerNativeFrames();
            ReleaseCollarJackFrames();
            AssetMode.Changed -= OnMonsterArtStyleChanged;
            StreamedTextures.Ready -= OnStreamedTextureReady;
            HideFlameFire();
            ResetHdIdleBreathing();
        }

        private bool _holdCurrentStreamedArt;

        internal void KeepCurrentArtUntilStyleChanges() => _holdCurrentStreamedArt = true;

        private void OnMonsterArtStyleChanged()
        {
            if (AssetMode.IsClassic && _usingCommunityAtlas && isActiveAndEnabled) StartCommunityActionLoad();
            _holdCurrentStreamedArt = false;
            RefreshReimaginedPresentation();
        }

        private string _requestedHdAtlasPath;
        private string _requestedHdMaskPath;

        // A completed atlas only invalidates actors that can actually use it.
        private void OnStreamedTextureReady(string path)
        {
            if (_holdCurrentStreamedArt) return;
            if (path == _requestedHdAtlasPath || path == _requestedHdMaskPath ||
                (_beldoSprites != null && path == "Tower/Retail/Beldo/BossHD"))
                RefreshReimaginedPresentation();
        }

        /// <summary>In town (never in the Tower): not drawn until the redesigned sheet is ready.</summary>
        internal void HideUntilRedesigned()
        {
            if (_requestedHdAtlasPath != null)
            {
                var bounds = new Bounds(transform.position, Vector3.one * 4f);
                StreamedTextures.RegisterLocation(_requestedHdAtlasPath, bounds);
                StreamedTextures.RegisterLocation(_requestedHdMaskPath, bounds);
            }
            StreamedArtWait.Begin(this, _renderer, RedesignedArtMissing);
        }

        private bool RedesignedArtMissing() => _hdFrames == null && !_holdCurrentStreamedArt &&
            StreamedTextures.Handles(_requestedHdAtlasPath) && !StreamedTextures.HasTerminalFailure(_requestedHdAtlasPath) &&
            !(StreamedTextures.Handles(_requestedHdMaskPath) && StreamedTextures.HasTerminalFailure(_requestedHdMaskPath));

        // RGB story actors such as Beldo have no genus palette entry. Initialize
        // only the overlay here; an inactive prefab may not have run Awake yet.
        internal void InitializeReimaginedPresentation(int species) => RefreshReimaginedPresentation(species);

        private void RefreshReimaginedPresentation() =>
            RefreshReimaginedPresentation(_hdSpecies != 0 ? _hdSpecies : DefeatSpecies);

        private static string HdSpeciesName(int species) => species switch
        {
            1 => "Hikewne", // Native species1 / bank0x1360000; four identical source CLUTs.
            3 => "Dragon",
            4 => "Kid",
            5 => "Ifrit", // Native species5 / bank0x13b6000.
            6 => "Flame",
            7 => "Grineut",
            8 => "Griffon",
            9 => "Saber", // Native species9 / bank0x140c000.
            10 => "Snowman", // Native species10 / bank0x1421800.
            11 => "Ashra", // Native species11 / bank0x1437000.
            12 => "Arachne",
            13 => "Battnel", // ROM species13 / bank0x1462000.
            14 => "Nyuel", // Tower uses the bare form; native bank0x1477000 frames5..9.
            15 => "Death",
            16 => "Clown",
            17 => "Univern",
            18 => "Unicorn",
            19 => "Metal",
            20 => "Block",
            21 => "Pulunpa",
            22 => "TrollUnarmed",
            23 => "Noise",
            24 => "UBoat", // Native species24 / bank0x154e800.
            25 => "Baloon",
            26 => "Dreamin", // Native species26 bank0x1579800.
            27 => "Blume",
            28 => "Volcano", // Native species28 / bank0x15a4800.
            29 => "Cyclone",
            30 => "Manoeva",
            31 => "Barong",
            32 => "Picket",
            33 => "Kraken", // Native species33 / bank0x1610000.
            34 => "Weadog", // Native species34 / bank0x1625800.
            35 => "Stealth", // Native species35 / bank0x163b000.
            36 => "Viper",
            37 => "Naplass", // Native species37 / bank0x1666000.
            38 => "Zu",
            39 => "Mandara",
            40 => "Killer",
            41 => "Garuda",
            42 => "Glacier",
            43 => "Tyrant",
            44 => "Golem", // Native species44 / bank0x16fc800.
            45 => "Maximum", // Native species45 / bank0x1712000.
            46 => "Frog", // Native special RGB bank0x1727800.
            58 => "Bowder", // Guests from Tao's Adventure (DS): Tools/build_taos_sprites.py.
            59 => "Howhoot",
            60 => "Croakkel",
            61 => "Madillon",
            62 => "KingMadillon",
            63 => "Louie",
            64 => "Gonphanto",
            65 => "Demoroid",
            66 => "Missure",
            67 => "Bloody",
            68 => "Capran",
            69 => "Gundagal",
            70 => "Gecola",
            71 => "Leostar",
            72 => "Heelan",
            73 => "Agoil",
            74 => "Unigon",
            75 => "Metalbee",
            76 => "Holip",
            77 => "Dynamon",
            78 => "Hootkun",
            79 => "TiWu",
            80 => "Meturtle",
            81 => "DoguraChaos",
            56 => "Beldo", // Final-event RGB sprite bank0x904800; SpawnActor passes species56.
            _ => null
        };

        private bool IsFrogPresentation => _frogAtlas && _atlas && _atlas.name == "FrogActions";

        private void RefreshReimaginedPresentation(int species)
        {
            // Floor 40 also loads the human HD bank; PresentRetailBeldo retains the special forms.
            if (_beldoSprites != null) species = 56;
            if (IsFrogPresentation) species = 46;
            string speciesName = HdPresentationName(species);
            if (_hdSpecies != species || _hdAssetName != speciesName) ReleaseReimaginedFrames();
            _hdSpecies = species;
            if (speciesName == null)
            {
                _requestedHdAtlasPath = null;
                _requestedHdMaskPath = null;
            }
            else if (_requestedHdAtlasPath == null ||
                     !string.Equals(_requestedHdAtlasPath, "Monsters/HD/" + speciesName, StringComparison.Ordinal))
            {
                _requestedHdAtlasPath = "Monsters/HD/" + speciesName;
                _requestedHdMaskPath = _requestedHdAtlasPath + "_VariantMask";
            }
            if (!_renderer) _renderer = GetComponent<SpriteRenderer>();
            // Locomotion may be attached by SpawnActor after this view's Awake.
            _locomotion = GetComponentInParent<ActorLocomotionView>();
            if (!_renderer) return;
            if (_beldoSprites != null && AssetMode.IsReimagined) TryLoadBeldoHdBank();
            if (speciesName == null || (_frogAtlas && !IsFrogPresentation) || !AssetMode.IsReimagined)
            {
                bool wasHd = _hdFrames != null;
                ReleaseReimaginedFrames();
                SetHdPaletteProperties(false);
                ResolveDeferredClassicPalette();
                if (_beldoSprites != null)
                {
                    SetBeldoHdPresentation(false);
                    PresentRetailBeldo(CurrentBeldoOctant());
                    return;
                }
                if (wasHd)
                {
                    var idle = CommunityFrames("idle", 0);
                    _renderer.sprite = idle is { Length: > 0 } ? idle[0] :
                        _frames is { Length: > 0 } ? _frames[0] : null;
                }
                return;
            }
            if (_hdFrames == null)
            {
                var texture = AssetMode.Load<Texture2D>("Monsters/HD/" + speciesName);
                var json = AssetMode.Load<TextAsset>("Monsters/HD/" + speciesName);
                if (!texture || !json) return; // Existing presentation remains the fallback.
                // The genus mask streams too: wait for it so the monster never flashes the wrong colours.
                string maskPath = "Monsters/HD/" + speciesName + "_VariantMask";
                if (StreamedTextures.Handles(maskPath) && !HdVariantTexture(maskPath)) return;
                var shared = SharedHdPresentation(speciesName, texture, json);
                if (shared == null)
                {
                    Debug.LogWarning(speciesName + " HD atlas/layout mismatch; keeping original presentation.", this);
                    return;
                }
                _hdLayout = shared.Layout;
                _hdAssetName = speciesName;
                _hdAtlas = texture;
                _hdActions = shared.Actions;
                _hdFrames = shared.Frames;
            }
            if (_hdAssetName == "Flame" && !_flameFire)
            {
                CreateFlameFire();
                var sleep = AssetMode.Load<Texture2D>("Monsters/FlameSleep");
                if (sleep)
                {
                    _flameSleepMask = AssetMode.Load<Texture2D>("Monsters/FlameSleepMask");
                    _flameSleepFrames = new Sprite[5];
                    int size = sleep.height;
                    for (int i = 0; i < 5; ++i)
                        _flameSleepFrames[i] = Sprite.Create(sleep, new Rect(i * size, 0, size, size),
                            new Vector2(.5f, 0), _hdLayout.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                }
            }
            SetHdPaletteProperties(true);
            if (_beldoSprites != null)
            {
                _beldoShowingHd = true;
                if (_beldoForm != BeldoForm.Human || _beldoAction != null)
                {
                    // Re-evaluate the current fused form/action as soon as either HD bank arrives.
                    // If BossHD is incomplete or missing, PresentRetailBeldo keeps the retail bank.
                    PresentRetailBeldo(CurrentBeldoOctant());
                    return;
                }
            }
            int frame = _hdActions[0].directions[4].frames[0];
            _renderer.sprite = _hdFrames[frame];
            PresentUBoatPropeller(frame);
        }

        // Parsed layout and sprites per species atlas, shared by every view of that species: each spawn
        // used to parse the JSON and Sprite.Create every frame again (1-8 ms per monster, profiler 2026-12-09).
        // An entry is rebuilt when its atlas instance changes (style switch, streamed reload) or was destroyed.
        private sealed class HdShared { public Texture2D Atlas; public HdLayout Layout; public HdAction[] Actions; public Sprite[] Frames; }
        private static readonly Dictionary<string, HdShared> SharedHd = new(StringComparer.Ordinal);

        private static HdShared SharedHdPresentation(string speciesName, Texture2D texture, TextAsset json)
        {
            if (SharedHd.TryGetValue(speciesName, out var entry) && entry.Atlas == texture && texture &&
                entry.Frames is { Length: > 0 } && entry.Frames[0]) return entry;
            if (entry != null) DestroySharedHd(entry);
            SharedHd.Remove(speciesName);
            var layout = JsonUtility.FromJson<HdLayout>(json.text);
            ApplyHdPack(speciesName, layout, texture);
            if (!ValidateHdLayout(layout, texture)) return null;
            entry = new HdShared { Atlas = texture, Layout = layout, Actions = new HdAction[HdActionNames.Length],
                Frames = new Sprite[layout.columns * layout.rows] };
            foreach (var action in layout.actions)
                entry.Actions[Array.IndexOf(HdActionNames, action.name)] = action;
            for (int index = 0; index < entry.Frames.Length; index++)
            {
                var rect = layout.frameRects[index];
                // Optional HD cel calibration, applied once at creation. Unlisted actions retain their pose.
                float scale = layout.frameScales != null && index < layout.frameScales.Length &&
                    layout.frameScales[index] > 0f ? layout.frameScales[index] : 1f;
                entry.Frames[index] = Sprite.Create(texture, new Rect(rect.x, rect.y, rect.width, rect.height),
                    new Vector2(rect.pivotX, rect.pivotY), layout.pixelsPerUnit / scale, 0, SpriteMeshType.FullRect);
                entry.Frames[index].name = speciesName + " HD " + index;
            }
            SharedHd[speciesName] = entry;
            return entry;
        }

        private static void DestroySharedHd(HdShared entry)
        {
            foreach (var sprite in entry.Frames)
                if (sprite) { if (Application.isPlaying) Destroy(sprite); else DestroyImmediate(sprite); }
        }

        /// <summary>
        /// Loads (or, on the web, starts streaming) a species' HD atlas, variant mask and shared sprites ahead of
        /// its first spawn, so floor reinforcements do not pay the decode/parse at a bad moment.
        /// </summary>
        internal static void PreloadHdPresentation(int species)
        {
            if (!AssetMode.IsReimagined) return;
            if (species == 22)
            {
                // Troll HD follows its equipment atlas (HdPresentationName): warm every variant.
                foreach (var troll in new[] { "TrollUnarmed", "TrollSword", "TrollHammer", "TrollBow" }) PreloadHdNamed(troll);
                return;
            }
            string name = HdSpeciesName(species);
            if (name != null) PreloadHdNamed(name);
        }

        internal static void CollectStreamedHdPresentation(int species, List<string> paths)
        {
            if (species == 22)
            {
                Add("TrollUnarmed");
                Add("TrollSword");
                Add("TrollHammer");
                Add("TrollBow");
            }
            else if (HdSpeciesName(species) is { } name) Add(name);

            void Add(string name)
            {
                string atlas = "Monsters/HD/" + name;
                if (StreamedTextures.Handles(atlas)) paths.Add(atlas);
                string mask = atlas + "_VariantMask";
                if (StreamedTextures.Handles(mask)) paths.Add(mask);
            }
        }

        private static void PreloadHdNamed(string name)
        {
            string path = "Monsters/HD/" + name;
            var texture = AssetMode.Load<Texture2D>(path);
            string maskPath = path + "_VariantMask";
            if (StreamedTextures.Handles(maskPath)) HdVariantTexture(maskPath);
            var json = texture ? AssetMode.Load<TextAsset>(path) : null;
            if (texture && json) SharedHdPresentation(name, texture, json);
        }

        /// <summary>Drops shared HD sprites whose atlas no longer exists (area changes, streamed eviction).</summary>
        internal static void TrimSharedHdPresentations()
        {
            List<string> stale = null;
            foreach (var pair in SharedHd)
                if (!pair.Value.Atlas) (stale ??= new List<string>()).Add(pair.Key);
            if (stale == null) return;
            foreach (var key in stale) { DestroySharedHd(SharedHd[key]); SharedHd.Remove(key); }
        }

        /// <summary>Moves the grid rects (and the U-Boat propeller, kept in sheet UVs) to a packed sheet (HdAtlasPack).</summary>
        private static void ApplyHdPack(string name, HdLayout layout, Texture2D texture)
        {
            if (layout?.frameRects == null || layout.packed) return;
            float width = layout.columns * layout.cellSize, height = layout.rows * layout.cellSize;
            if (texture.width == width && texture.height == height) return;
            var corners = HdAtlasPack.Load(name, texture, layout.frameRects.Length);
            if (corners == null) return;
            for (int i = 0; i < corners.Length; i++)
            {
                var rect = layout.frameRects[i];
                if (layout.propellerFrames != null && i < layout.propellerFrames.Length)
                {
                    var p = layout.propellerFrames[i];
                    layout.propellerFrames[i] = new Vector4((p.x * width - rect.x + corners[i].x) / texture.width,
                        (p.y * height - rect.y + corners[i].y) / texture.height, p.z * width / texture.width, p.w * height / texture.height);
                }
                rect.x = corners[i].x;
                rect.y = corners[i].y;
            }
            layout.packed = true;
        }

        private static bool ValidateHdLayout(HdLayout layout, Texture2D texture)
        {
            if (layout == null || layout.rows <= 0 || layout.columns <= 0 || layout.rows * layout.columns > 4096 || layout.cellSize <= 0 ||
                layout.pixelsPerUnit <= 0 || layout.ticksPerSecond <= 0 ||
                !layout.packed && (texture.width != layout.columns * layout.cellSize || texture.height != layout.rows * layout.cellSize) ||
                layout.flipX == null || layout.flipX.Length != 8 ||
                layout.frameRects == null || layout.frameRects.Length != layout.rows * layout.columns ||
                layout.actions == null || layout.actions.Length != HdActionNames.Length) return false;
            foreach (var rect in layout.frameRects)
                if (rect == null || rect.x < 0 || rect.y < 0 || rect.width <= 0 || rect.height <= 0 ||
                    rect.x + rect.width > texture.width || rect.y + rect.height > texture.height ||
                    rect.pivotX < 0f || rect.pivotX > 1f || rect.pivotY < -0.5f || rect.pivotY > 1f) return false;
            int names = 0;
            foreach (var action in layout.actions)
            {
                int index = action == null ? -1 : Array.IndexOf(HdActionNames, action.name);
                if (index < 0 || (names & (1 << index)) != 0 || action.directions == null || action.directions.Length != 8)
                    return false;
                names |= 1 << index;
                for (int row = 0; row < 8; row++)
                {
                    var sequence = action.directions[row];
                    if (sequence?.frames == null || sequence.frames.Length == 0 || sequence.ticks == null ||
                        sequence.frames.Length != sequence.ticks.Length) return false;
                    sequence.totalTicks = 0;
                    for (int i = 0; i < sequence.frames.Length; i++)
                    {
                        int frame = sequence.frames[i];
                        if (frame < 0 || frame >= layout.rows * layout.columns || sequence.ticks[i] <= 0)
                            return false;
                        sequence.totalTicks += sequence.ticks[i];
                    }
                }
            }
            return names == (1 << HdActionNames.Length) - 1;
        }

        private string _hdVariantOverride;
        /// <summary>Uses Monsters/HD/&lt;Name&gt;_Lut_&lt;variant&gt; instead of the genus table (bosses).</summary>
        internal void SetHdVariant(string variant)
        {
            _hdVariantOverride = variant;
            if (_hdFrames != null && _renderer) SetHdPaletteProperties(true);
        }

        private static readonly int CostumeId = Shader.PropertyToID("_ResidentCostume");
        /// <summary>Blue see-through ghost, in both styles (mode 3 of AzureResidentCostume, AzureHdBodyHue.hlsl).</summary>
        internal void SetSpectral()
        {
            if (!_renderer) _renderer = GetComponent<SpriteRenderer>();
            var block = new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(block);
            block.SetVector(CostumeId, new Vector4(3f, 0f, 0f, 0f));
            AzureDreamsReimagined.Rendering.ActorSpriteDepth.SetExternalPropertyBlock(_renderer, block);
            SetGhost(.62f);
        }

        private void SetHdPaletteProperties(bool active)
        {
            if (!active && _hdProperties == null) return;
            _hdProperties ??= new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_hdProperties);
            _hdProperties.SetFloat(HdSpriteId, active ? 1f : 0f);
            // Painted HD frames must not go through the Classic sheet's palette lookup.
            if (active) _hdProperties.SetFloat(MonsterPalettes.IndexedId, 0f);
            // Genus colors follow the original Pulunpa palette families: pink,
            // blue/violet, amber. Hue only changes the green body, not ivory horns.
            float hue = !active || _hdSpecies != 21 ? 0f : _paletteVariant switch
            {
                MonsterPaletteVariant.Fire => -130f / 360f,
                MonsterPaletteVariant.Water => 130f / 360f,
                MonsterPaletteVariant.Wind => -85f / 360f,
                _ => 0f
            };
            if (_collarJackPainted && hue != 0f) hue -= 60f / 360f; // that sheet is painted in the darker, bluer green
            string variant = _hdVariantOverride ?? _paletteVariant switch
            {
                MonsterPaletteVariant.Fire => "fire",
                MonsterPaletteVariant.Water => "water",
                MonsterPaletteVariant.Wind => "wind",
                _ => "enemy"
            };
            string speciesName = _hdAssetName;
            var mask = !active ? null : _showingFlameSleep ? _flameSleepMask : _collarJackPainted ? null :
                HdVariantTexture("Monsters/HD/" + speciesName + "_VariantMask");
            var lut = active ? HdVariantTexture("Monsters/HD/" + speciesName + "_Lut_" + variant) : null;
            bool recolor = mask && lut;
            if (recolor)
            {
                _hdProperties.SetTexture(HdVariantMaskId, mask);
                _hdProperties.SetTexture(HdVariantLutId, lut);
            }
            _hdProperties.SetFloat(HdVariantRecolorId, recolor ? 1f : 0f);
            _hdProperties.SetFloat(HdBodyHueId, recolor ? 0f : hue);
            if (_metalbeeFrame >= 0 && (!active || _hdSpecies != MetalbeeSpecies))
            {
                _hdProperties.SetVector(MetalbeeRectId, Vector4.zero);
                _metalbeeFrame = -1;
            }
            AzureDreamsReimagined.Rendering.ActorSpriteDepth.SetExternalPropertyBlock(_renderer, _hdProperties);
            if (!active) ApplyPaletteProperties(_paletteRowOverride); // back to the Classic sheet: restore its palette lookup
        }

        internal bool CastingHdDragon => _casting && _hdSpecies == 3 && _hdFrames != null &&
            !_defeated && !_sleeping && !_frogAtlas && AssetMode.IsReimagined;

        internal Vector3 DragonMouth()
        {
            var camera = Rendering.ActorVisualBudget.Camera;
            float yaw = camera ? camera.transform.eulerAngles.y : 0f;
            int octant = Mathf.RoundToInt((Mathf.Atan2(_direction.x, _direction.y) * Mathf.Rad2Deg - yaw) / 45f) & 7;
            var sequence = _hdActions[3].directions[octant];
            var bounds = _hdFrames[HdFrameAt(sequence, .5f, false)].bounds;
            // Jaw in the trimmed open-mouth cels, measured from lower left.
            // Rear views use the projected snout, hidden behind the head.
            Vector2 uv = Mathf.Abs(4 - octant) switch
            {
                0 => new Vector2(.5f, .58f),
                1 => new Vector2(.22f, .65f),
                2 => new Vector2(.075f, .66f),
                3 => new Vector2(.18f, .78f),
                _ => new Vector2(.5f, .86f)
            };
            var point = bounds.min + Vector3.Scale(bounds.size, new Vector3(uv.x, uv.y, .5f));
            if (_hdLayout.flipX[octant]) point.x = -point.x;
            return transform.TransformPoint(point);
        }

        private static int HdFrameAt(HdSequence sequence, float normalized, bool loop)
        {
            float ticks = (loop ? Mathf.Repeat(normalized, 1f) : Mathf.Clamp01(normalized)) * sequence.totalTicks;
            for (int i = 0; i < sequence.frames.Length; i++)
            {
                ticks -= sequence.ticks[i];
                if (ticks < 0f) return sequence.frames[i];
            }
            return sequence.frames[sequence.frames.Length - 1];
        }

        private Sprite[] _flameSleepFrames;
        private Texture2D _flameSleepMask;
        private bool _showingFlameSleep;

        private bool PresentReimaginedFrame(int octant, bool hit, float sleepTime)
        {
            if (_hdFrames == null || !AssetMode.IsReimagined) { UpdateHypnosisWatch(false, 0f, 0); return false; }
            int action = _defeated ? 6 : hit ? 5 : _sleeping ? 4 :
                _progress < 1f ? (_casting ? 3 : 2) : _walking ? 1 : 0;
            // The resting Golem bows as in its sleep once the drop has begun.
            bool resting = ShowsRest(hit);
            if (resting && RestTicks >= 6f) action = 4;
            bool curled = ShowsCurl;
            if (curled) action = 3;
            var sequence = _hdActions[action].directions[octant & 7];
            // Pulunpa's original groups25..29 lower the body; group30..34
            // holds the last lying pose. Do not repeat the fall while asleep.
            // Noise (23) has the same 25/30/35 structure: settle into the eyes-closed flute pose and hold it.
            // Battnel's three sleep frames end with its head resting on its gloves.
            bool loop = action is 0 or 4 && !(action == 4 && _hdSpecies is 13 or 21 or 23);
            // The turn controls walk/attack/hit duration. Preserve source tick
            // weights within that duration; idle/sleep retain the old 8-cel/s pace.
            float progress = action switch
            {
                1 => _walkProgress,
                2 or 3 => _progress,
                5 => _locomotion ? _locomotion.HitProgress : 0f,
                6 => _hdSpecies == ArachneSpecies ? (AnimationTime - _defeatStartedAt) / ArachneDefeatSeconds :
                    (AnimationTime - _defeatStartedAt) * CommunityFramesPerSecond / sequence.frames.Length,
                4 => sleepTime * CommunityFramesPerSecond / sequence.frames.Length,
                _ => AnimationTime * CommunityFramesPerSecond / sequence.frames.Length
            };
            // Ambient walking loops can start on different beats. Keep the party's
            // shared stride and all attack, hit and defeat timing unchanged.
            if (action == 1 && !_partyStrideActive)
            {
                loop = true;
                progress += _gaitOffset;
            }
            // Human Beldo: play the complete idle/walk cycle using the sheet's own tick clock.
            // A fast turn must not squeeze a whole walking cycle into a single short tile step.
            // Univern and Kid keep beating their wings at the original pace, standing or moving.
            if ((_hdSpecies is 5 or 56 || BeatsWings(_hdSpecies)) && action is 0 or 1)
            {
                loop = true;
                progress = AnimationTime * _hdLayout.ticksPerSecond / Mathf.Max(1, sequence.totalTicks) + _gaitOffset;
            }
            if (_hdSpecies == MetalbeeSpecies && action is 0 or 1)
            {
                loop = true;
                progress = AnimationTime * MetalbeeFlightFps / sequence.frames.Length;
            }
            if (curled) progress = 1f; // the ball
            int frame = HdFrameAt(sequence, progress, loop);
            if (resting) PresentHdIdleHeight(GolemRestHeight(RestTicks));
            // Ifrit, DUNGEON.BIN 0x13B6000 groups 5..9: one pixel up/down
            // over a ~50px body, with the rear view one beat behind. Keep feet planted.
            else if (_hdSpecies == 5 && action == 0)
            {
                int beat = Mathf.FloorToInt(Mathf.Repeat(progress, 1f) * 4f);
                if ((octant & 7) == 0) beat = (beat + 3) & 3;
                PresentHdIdleHeight(beat == 0 ? 1.02f : beat == 2 ? .98f : 1f);
            }
            else PresentHdIdleBreathing(action == 0, AnimationTime);
            // Keep the standing helmet until the fire has faded, then rest on the ground.
            bool lying = _flameSleepFrames != null && (FallenFlame || action == 4 && sleepTime >= FlameFireDimSeconds);
            if (lying != _showingFlameSleep)
            {
                _showingFlameSleep = lying;
                SetHdPaletteProperties(true);
            }
            _renderer.sprite = lying ? _flameSleepFrames[Mathf.Abs(4 - (octant & 7))] : _hdFrames[frame];
            _renderer.flipX = _hdLayout.flipX[octant & 7];
            UpdateHypnosisWatch(action == 3, _progress, octant);
            if (lying) HideFlameFire();
            else PresentFlameFire(frame);
            PresentUBoatPropeller(frame);
            if (_hdSpecies == MetalbeeSpecies && _metalbeeFrame != frame)
            {
                _metalbeeFrame = frame;
                var rect = _hdLayout.frameRects[frame];
                _hdProperties ??= new MaterialPropertyBlock();
                _renderer.GetPropertyBlock(_hdProperties);
                // Signed width keeps the chrome active on stationary poses without wing blur.
                _hdProperties.SetVector(MetalbeeRectId, new Vector4(rect.x, rect.y,
                    action is 0 or 1 ? rect.width : -rect.width, rect.height));
                AzureDreamsReimagined.Rendering.ActorSpriteDepth.SetExternalPropertyBlock(_renderer, _hdProperties);
            }
            return true;
        }

        private void PresentUBoatPropeller(int frame)
        {
            if (_hdLayout?.propellerFrames is not { } anchors || anchors.Length != _hdFrames.Length ||
                !_renderer) return;

            var anchor = anchors[frame];
            if (anchor.z <= 0f && _propellerFrame == frame) return;
            _propellerFrame = frame;
            _hdProperties ??= new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_hdProperties);
            _hdProperties.SetVector(UBoatPropellerId, anchor);
            if (!_defeated) _hdProperties.SetFloat(UBoatPropellerTimeId, AnimationTime);
            AzureDreamsReimagined.Rendering.ActorSpriteDepth.SetExternalPropertyBlock(_renderer, _hdProperties);
        }

        private bool TryBeginReimaginedDefeat(out float duration)
        {
            duration = 0f;
            if (_hdFrames == null || !AssetMode.IsReimagined) return false;
            _defeated = true;
            _walking = _casting = false;
            _progress = 1f;
            StartDefeatClock();
            int longest = 0;
            foreach (var sequence in _hdActions[6].directions) longest = Mathf.Max(longest, sequence.frames.Length);
            duration = _hdSpecies == ArachneSpecies ? ArachneDefeatSeconds
                : Mathf.Clamp(longest / (float)CommunityFramesPerSecond, .18f, .55f);
            return true;
        }

        private void ReleaseReimaginedFrames()
        {
            ResetHdIdleBreathing();
            ReleaseHypnosisWatch();
            ReleaseFlameFire();
            if (_flameSleepFrames != null)
                foreach (var sprite in _flameSleepFrames) ReleaseSprite(sprite);
            _flameSleepFrames = null;
            _flameSleepMask = null;
            _showingFlameSleep = false;
            // HD frames are shared per species (SharedHdPresentation): never destroyed by one view.
            if (_propellerFrame >= 0 && _renderer)
            {
                // A script reload during Play keeps _propellerFrame but not the (unserialized) block.
                _hdProperties ??= new MaterialPropertyBlock();
                _renderer.GetPropertyBlock(_hdProperties);
                _hdProperties.SetVector(UBoatPropellerId, Vector4.zero);
                AzureDreamsReimagined.Rendering.ActorSpriteDepth.SetExternalPropertyBlock(_renderer, _hdProperties);
            }
            _propellerFrame = -1;
            _hdFrames = null;
            _hdAtlas = null;
            _hdLayout = null;
            _hdActions = null;
            _hdAssetName = null;
        }

        /// <summary>Race rivals show the mounted Nyuel (jockey included) instead of the bare one.</summary>
        internal bool RacingJockey { get; set; }

        private string HdPresentationName(int species)
        {
            if (RacingJockey && species == 14) return "NyuelMounted";
            if (IsFrogPresentation) return "Frog";
            if (species != 22) return HdSpeciesName(species);
            // The same native equipment atlas is selected at enemy spawn and
            // familiar equipment changes; keep it as Classic's authoritative
            // source and use its identity to select the matching HD overlay.
            return _atlas ? _atlas.name switch
            {
                "TrollSwordActions" => "TrollSword",
                "TrollHammerActions" => "TrollHammer",
                "TrollBowActions" => "TrollBow",
                _ => "TrollUnarmed"
            } : "TrollUnarmed";
        }
    }
}
