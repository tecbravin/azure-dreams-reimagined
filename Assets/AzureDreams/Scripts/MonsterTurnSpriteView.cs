using System;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace AzureDreamsReimagined
{
    [DefaultExecutionOrder(10)]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed partial class MonsterTurnSpriteView : MonoBehaviour
    {
        internal float PlaybackSpeed { get; set; } = 1f;
        internal bool GroundedIdle { get; set; }
        private float AnimationTime => Time.time * PlaybackSpeed;
        private const int CellSize = 64;
        private const int IndexedCellSize = 96;
        private const int Rows = 5;
        private const int WalkStart = 2;
        private const int AttackStart = 7;
        private const int CastStart = 12;
        private const int SleepStart = 14;
        private const int IndexedSleepStart = 18;
        private const int IndexedHitColumn = 20;
        private const int CommunityFramesPerSecond = 8;
        private ActorLocomotionView _locomotion;
        [SerializeField] private Texture2D _atlas;
        // Sheet loaded by path when needed: a reference here keeps it in memory for the whole game (the scene holds the prefabs).
        [SerializeField] private string _atlasPath;
        [SerializeField] private int _indexedSpecies;
        [SerializeField, Min(0f)] private float _attackLunge;
        private Texture2D _frameAtlas;
        private bool _frameGrounded;
        private bool _usingCommunityAtlas;
        private SpriteRenderer _renderer;
        private Sprite[] _frames;
        private readonly Dictionary<string, Sprite[][]> _communityFrames = new(StringComparer.Ordinal);
        private bool _communityLoadStarted;
        private MonsterPaletteVariant _paletteVariant;
        private int _columns;
        private bool UsesRetailLayout => Sheet.Cell > 0;
        private static bool IsRetailAtlas(Texture2D atlas) => ShapeOf(atlas).Cell > 0;
        private int FrameSize => UsesRetailLayout ? Sheet.Cell : CellSize;
        private int SleepColumn => UsesRetailLayout ? IndexedSleepStart : SleepStart;
        private Vector2 _direction = Vector2.down;
        private bool _walking, _partyStrideActive;
        private float _gaitOffset;
        private bool _running;
        private bool _frogAtlas;
        private float _walkProgress;
        private float _baseLocalY;
        private bool _casting;
        private float _progress = 1f;
        private Vector3 _previousLunge;
        private bool _sleeping, _exhausted, _tinted, _defeated;
        private Color _awakeColor;
        private float _ghost = 1f;
        private bool _ghostApplied;
        // Stealth invisibility: translucent instead of hidden (retail fades the colour, +0xA6 flag).
        public void SetGhost(float alpha) => _ghost = Mathf.Clamp01(alpha);

        internal void SetGoldenPalette()
        {
            _awakeColor = new Color(1f, 0.84f, 0.3f, 1f);
            if (_renderer) _renderer.color = _awakeColor;
        }
        private float _sleepStartedAt;
        private float _defeatStartedAt;

        [Serializable]
        private sealed class CommunityManifest
        {
            public CommunityMonster[] monsters;
        }

        [Serializable]
        private sealed class CommunityMonster
        {
            public int species;
            public int cell_size;
            public CommunityAction[] actions;
        }

        [Serializable]
        private sealed class CommunityAction
        {
            public string name;
            public string file;
            public int columns;
            public int[] frame_counts;
        }

        private const string CommunityRoot = "Monsters/Community/";
        private const long AtlasBudget = 24L * 1024 * 1024;
        private sealed class CommunitySheet
        {
            public Task<Texture2D> Download;
            public int Users;
            public long LastUse, Bytes;
        }

        private static readonly Dictionary<string, CommunitySheet> CommunitySourceAtlases = new(StringComparer.Ordinal);
        private static Task<Dictionary<int, CommunityMonster>> _communityIndex;
        private static long _sheetClock, _sheetBytes;
        private readonly List<CommunitySheet> _sheetLeases = new();
        private int _communityGeneration;

        private void Awake()
        {
            // Independent phase for ambient gait. Party movement stays synchronized.
            _gaitOffset = (GetHashCode() & 1023) / 1024f;
            if (!_atlas && !string.IsNullOrEmpty(_atlasPath)) _atlas = AssetMode.Load<Texture2D>(_atlasPath);
            _frogAtlas = _atlas && string.Equals(_atlas.name, "FrogActions", StringComparison.Ordinal);
            int communitySpecies = _frogAtlas ? 0 : _indexedSpecies != 0 ? _indexedSpecies : SpeciesFromName(transform.root.name);
            if (communitySpecies == 22 && AssetMode.Load<Texture2D>("Tower/TrollUnarmedActions") is { } unarmed)
            {
                UseEquipmentAtlas(unarmed);
                return;
            }
            // Cyclone and Noise have captured sheets whose layout and artwork are
            // authoritative. The community dumps for them are incomplete (Cyclone's
            // body only; Noise drops its flute in most walk/attack cels), so never
            // replace those sheets with the generic fallback atlas.
            var retailAtlas = !_frogAtlas && communitySpecies > 0
                ? AssetMode.Load<Texture2D>($"Monsters/RetailActions/monster_{communitySpecies:x2}") : null;
            if (retailAtlas)
            {
                _atlas = retailAtlas;
                _indexedSpecies = communitySpecies;
                _usingCommunityAtlas = false;
            }
            // The authored Cyclone/Noise sheets are loaded by path (not referenced by the prefabs) so the main
            // scene does not keep them resident before either species is ever spawned.
            if (!retailAtlas && !_atlas && !_frogAtlas && AuthoredAtlasName(communitySpecies) is { } authored)
                _atlas = AssetMode.Load<Texture2D>("Monsters/Authored/" + authored); // in a web pack, not in Resources
            bool keepRetailCycloneAtlas = retailAtlas || (KeepsAuthoredAtlas(communitySpecies) && _atlas);
            if (communitySpecies > 0 && !keepRetailCycloneAtlas)
            {
                var communityAtlas = AssetMode.Load<Texture2D>($"Monsters/Community/monster_{communitySpecies:x2}");
                if (communityAtlas)
                {
                    _atlas = communityAtlas;
                    _indexedSpecies = communitySpecies;
                    _usingCommunityAtlas = true;
                }
            }
            if (!_atlas || !UsesRetailLayout && (_atlas.height != Rows * FrameSize || _atlas.width % FrameSize != 0)) return;
            _columns = UsesRetailLayout ? Sheet.Columns : _atlas.width / FrameSize;
            if (!UsesRetailLayout && _columns != CastStart && _columns != SleepStart && _columns != SleepStart + 2) return;
            _renderer = GetComponent<SpriteRenderer>();
            var position = transform.localPosition;
            position.y = -0.55f;
            transform.localPosition = position;
            _baseLocalY = position.y;
        }

        private const int CycloneSpecies = 29;
        private const int NoiseSpecies = 23;
        private static bool KeepsAuthoredAtlas(int species) => species is CycloneSpecies or NoiseSpecies or 34;

        private static string AuthoredAtlasName(int species) => species switch
        {
            CycloneSpecies => "CycloneActions",
            NoiseSpecies => "NoiseActions",
            _ => null
        };

        private static int SpeciesFromName(string name)
        {
            if (string.IsNullOrEmpty(name)) return 0;
            int clone = name.IndexOf('(');
            if (clone >= 0) name = name.Substring(0, clone).Trim();
            return name switch
            {
                "Hikewne" => 1, "Kewne" => 2, "Dragon" => 3, "Kid" => 4,
                "Ifrit" => 5, "Flame" => 6, "Grineut" => 7, "Griffon" => 8,
                "Saber" => 9, "Snowman" => 10, "Ashra" => 11, "Arachne" => 12,
                "Battnel" => 13, "Nyuel" => 14, "Death" => 15, "Clown" => 16,
                "Univern" => 17, "Unicorn" => 18, "Metal" => 19, "Block" => 20,
                "Pulunpa" => 21, "Troll" => 22, "Noise" => 23, "U_Boat" => 24,
                "Baloon" => 25, "Dreamin" => 26, "Blume" => 27, "Volcano" => 28,
                "Cyclone" => 29, "Manoeva" => 30, "Barong" => 31, "Picket" => 32,
                "Kraken" => 33, "Weadog" => 34, "Stealth" => 35, "Viper" => 36,
                "Naplass" => 37, "Zu" => 38, "Mandara" => 39, "Killer" => 40,
                "Garuda" => 41, "Glacier" => 42, "Tyrant" => 43, "Golem" => 44,
                "Maximum" => 45, "Bowder" => 58, "Howhoot" => 59, "Croakkel" => 60, "Madillon" => 61, "KingMadillon" => 62, "Louie" => 63, "Gonphanto" => 64, "Demoroid" => 65, "Missure" => 66, "Bloody" => 67, "Capran" => 68, "Gundagal" => 69, "Gecola" => 70, "Leostar" => 71, "Heelan" => 72, "Agoil" => 73, "Unigon" => 74, "Metalbee" => 75, "Holip" => 76, "Dynamon" => 77, "Hootkun" => 78, "TiWu" => 79, "Meturtle" => 80, "DoguraChaos" => 81, _ => 0
            };
        }

        internal void BindLocomotion(ActorLocomotionView view) => _locomotion = view;

        private void OnTransformParentChanged() => _locomotion = GetComponentInParent<ActorLocomotionView>(true);

        private void Start()
        {
            if (!_locomotion) _locomotion = GetComponentInParent<ActorLocomotionView>();
            if (IsCyclone && _renderer) PrepareCycloneWhirls();
            // SpawnActor can assign the indexed fallback before Start runs. Do
            // not let that temporary sheet prevent the full source sequences
            // from being loaded.
            if (_usingCommunityAtlas && !_communityLoadStarted)
                StartCommunityActionLoad();
            if (_frames != null) return;
            if (_indexedSpecies != 0)
            {
                SetPalette(_indexedSpecies, _paletteVariant);
            }
            else
            {
                _gpuPalette = false;
                BuildFrames(_atlas);
                ApplyPaletteProperties();
            }
        }

        internal void SetActionAtlas(Texture2D atlas)
        {
            if (atlas && atlas.name.StartsWith("Troll", StringComparison.Ordinal))
            { UseEquipmentAtlas(atlas); return; }
            if (!_usingCommunityAtlas && _atlas && atlas.width == _atlas.width && atlas.height == _atlas.height) _atlas = atlas;
        }

        internal void UseEquipmentAtlas(Texture2D atlas)
        {
            if (!atlas || atlas.height != 5 * 64 || atlas.width != 16 * 64) return;
            StopAllCoroutines();
            ReleaseCommunitySources();
            _communityLoadStarted = true;
            _usingCommunityAtlas = false;
            _indexedSpecies = 0;
            _atlas = atlas;
            _columns = 16;
            _renderer = GetComponent<SpriteRenderer>();
            _gpuPalette = false;
            BuildFrames(atlas);
            ApplyPaletteProperties();
            RefreshReimaginedPresentation(22);
        }

        /// <summary>Authored RGB sheet assigned at runtime instead of serialized on the prefab
        /// (so the scene no longer keeps it resident when it is only a fallback).</summary>
        internal void UseAuthoredAtlas(Texture2D atlas)
        {
            if (!atlas) return;
            // Same acceptance rules as Awake for a serialized sheet.
            var shape = ShapeOf(atlas);
            if (shape.Cell == 0 && (atlas.height != Rows * CellSize || atlas.width % CellSize != 0)) return;
            int columns = shape.Cell > 0 ? shape.Columns : atlas.width / CellSize;
            if (shape.Cell == 0 && columns != CastStart && columns != SleepStart && columns != SleepStart + 2) return;
            ReleaseCommunitySources();
            _atlas = atlas;
            _indexedSpecies = 0;
            _usingCommunityAtlas = false;
            _columns = columns;
            _renderer = GetComponent<SpriteRenderer>();
            var position = transform.localPosition;
            position.y = -0.55f;
            transform.localPosition = position;
            _baseLocalY = position.y;
            _gpuPalette = false;
            BuildFrames(atlas);
            ApplyPaletteProperties();
        }

        internal void UseRetailAtlas(int species, Texture2D atlas)
        {
            if (!IsRetailAtlas(atlas)) return;
            StopAllCoroutines();
            ReleaseCommunitySources();
            _usingCommunityAtlas = false;
            _atlas = atlas;
            _indexedSpecies = species;
            _columns = Sheet.Columns;
            _renderer = GetComponent<SpriteRenderer>();
            var position = transform.localPosition;
            position.y = -0.55f;
            transform.localPosition = position;
            _baseLocalY = position.y;
            SetPalette(species, MonsterPaletteVariant.Enemy);
        }

        internal void UseCommunityAtlas(int species, Texture2D atlas)
        {
            // Full ROM action banks take precedence over incomplete community exports.
            var retail = AssetMode.Load<Texture2D>($"Monsters/RetailActions/monster_{species:x2}");
            if (retail)
            {
                UseRetailAtlas(species, retail);
                return;
            }
            // Do not overwrite Cyclone's extracted retail action atlas. It is
            // deliberately separate from the partial community frame export.
            if (KeepsAuthoredAtlas(species) && _atlas &&
                ((_atlas.width == 16 * CellSize && _atlas.height == Rows * CellSize) ||
                 (species == 34 && _atlas.width == 20 * IndexedCellSize && _atlas.height == Rows * IndexedCellSize)))
            {
                ReleaseCommunitySources();
                _indexedSpecies = species == 34 ? species : 0;
                _usingCommunityAtlas = false;
                return;
            }
            if (!_usingCommunityAtlas || _indexedSpecies != species) ReleaseCommunitySources();
            _atlas = atlas;
            _indexedSpecies = species;
            _usingCommunityAtlas = true;
            _renderer = GetComponent<SpriteRenderer>();
            _columns = UsesRetailLayout ? Sheet.Columns : atlas.width / IndexedCellSize;
            var position = transform.localPosition;
            position.y = -0.55f;
            transform.localPosition = position;
            BuildFrames(PaletteAtlas(atlas, species, MonsterPaletteVariant.Enemy, true));
            ApplyPaletteProperties(MonsterPaletteVariant.Enemy);
            RefreshReimaginedPresentation(species);
            if (isActiveAndEnabled && !_communityLoadStarted) StartCommunityActionLoad();
        }

        internal void SetPalette(int species, MonsterPaletteVariant variant)
        {
            _paletteVariant = variant;
            RefreshReimaginedPresentation(species);
            if (_communityFrames.Count > 0)
            {
                BuildCommunityFrames(variant);
                return;
            }
            if (_atlas)
            {
                BuildFrames(PaletteAtlas(_atlas, _indexedSpecies == 0 ? species : _indexedSpecies, variant,
                    _indexedSpecies != 0));
                ApplyPaletteProperties();
            }
        }

        private void StartCommunityActionLoad()
        {
            if (_communityLoadStarted) return;
            // The Redesigned sheet covers every action: the Classic set (up to 10 MB per species) was
            // downloaded and never shown. OnMonsterArtStyleChanged asks again when the player switches style.
            if (AssetMode.IsReimagined && HdSpeciesName(_indexedSpecies) != null) return;
            _communityLoadStarted = true;
            LoadCommunityActions(_communityGeneration, _indexedSpecies);
        }

        // Share Tasks, not Unity Awaitables (single-consumer). Downloads outlive the first view.
        private static async Task<Dictionary<int, CommunityMonster>> LoadCommunityIndex()
        {
            using var request = UnityWebRequest.Get(StreamingUrl(CommunityRoot + "manifest.json"));
            request.timeout = 30;
            await request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success) throw new IOException(request.error);
            var manifest = JsonUtility.FromJson<CommunityManifest>(request.downloadHandler.text);
            if (manifest?.monsters == null) throw new InvalidDataException("Missing community monsters");
            var index = new Dictionary<int, CommunityMonster>();
            foreach (var entry in manifest.monsters)
                if (entry != null) index.TryAdd(entry.species, entry);
            return index;
        }

        private static async Task<Texture2D> DownloadSheet(string file, CommunitySheet sheet)
        {
            Texture2D texture = null;
            try
            {
                using var request = UnityWebRequestTexture.GetTexture(StreamingUrl(CommunityRoot + file), false);
                request.timeout = 30;
                await request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success) throw new IOException(request.error);
                texture = DownloadHandlerTexture.GetContent(request);
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.Apply(false, true);
                sheet.Bytes = 4L * texture.width * texture.height;
                _sheetBytes += sheet.Bytes;
                return texture;
            }
            catch (Exception error)
            {
                CommunitySourceAtlases.Remove(file);
                if (texture) Destroy(texture);
                Debug.LogWarning($"Could not load {file}: {error.Message}");
                return null;
            }
        }

        private CommunitySheet AcquireSheet(string file)
        {
            if (CommunitySourceAtlases.TryGetValue(file, out var sheet) &&
                sheet.Download.IsCompleted && !sheet.Download.Result)
            {
                _sheetBytes -= sheet.Bytes;
                CommunitySourceAtlases.Remove(file);
                sheet = null;
            }
            if (sheet == null)
            {
                CommunitySourceAtlases.Add(file, sheet = new CommunitySheet());
                sheet.Download = DownloadSheet(file, sheet);
            }
            sheet.Users++;
            _sheetLeases.Add(sheet);
            return sheet;
        }

        // Soft limit: live sprites and palette rebuilds always take precedence.
        private static void TrimCommunitySheets()
        {
            while (_sheetBytes > AtlasBudget)
            {
                string oldest = null;
                long stamp = long.MaxValue;
                foreach (var pair in CommunitySourceAtlases)
                {
                    var sheet = pair.Value;
                    if (sheet.Users != 0 || !sheet.Download.IsCompleted || sheet.LastUse >= stamp) continue;
                    oldest = pair.Key;
                    stamp = sheet.LastUse;
                }
                if (oldest == null) break;
                var victim = CommunitySourceAtlases[oldest];
                CommunitySourceAtlases.Remove(oldest);
                _sheetBytes -= victim.Bytes;
                var texture = victim.Download.Result;
                if (!texture) continue;
                if (Application.isPlaying) Destroy(texture); else DestroyImmediate(texture);
            }
        }

        private void ReleaseCommunitySources()
        {
            ++_communityGeneration;
            _communityLoadStarted = false;
            ClearCommunityFrames();
            _communitySourceActions.Clear();
            foreach (var sheet in _sheetLeases)
                if (--sheet.Users == 0) sheet.LastUse = ++_sheetClock;
            _sheetLeases.Clear();
            TrimCommunitySheets();
        }

        private async void LoadCommunityActions(int generation, int species)
        {
            try
            {
                if (_communityIndex == null || _communityIndex.IsFaulted || _communityIndex.IsCanceled)
                    _communityIndex = LoadCommunityIndex();
                var index = await _communityIndex;
                if (!this || generation != _communityGeneration) return;
                if (!index.TryGetValue(species, out var monster) || monster.actions == null ||
                    monster.cell_size != IndexedCellSize) return;

                foreach (var action in monster.actions)
                {
                    if (action == null || string.IsNullOrEmpty(action.name) || string.IsNullOrEmpty(action.file)) continue;
                    var texture = await AcquireSheet(action.file).Download;
                    TrimCommunitySheets();
                    if (!this || generation != _communityGeneration) return;
                    if (texture) _communitySourceActions[action.name] = (action, texture);
                }
                if (_communitySourceActions.Count > 0) BuildCommunityFrames(_paletteVariant);
                else ReleaseCommunitySources();
            }
            catch (Exception error)
            {
                if (!this || generation != _communityGeneration) return;
                ReleaseCommunitySources();
                Debug.LogWarning($"Community animation {species}: {error.Message}", this);
            }
        }

        private readonly Dictionary<string, (CommunityAction action, Texture2D texture)> _communitySourceActions = new(StringComparer.Ordinal);
        private readonly List<Texture2D> _communityColored = new();

        private static string StreamingUrl(string relativePath)
        {
            string root = Application.streamingAssetsPath.Replace('\\', '/').TrimEnd('/');
            if (root.Contains("://", StringComparison.Ordinal)) return root + "/" + relativePath;
            return new Uri(Path.Combine(root, relativePath)).AbsoluteUri;
        }

        private void BuildCommunityFrames(MonsterPaletteVariant variant)
        {
            ClearCommunityFrames();
            ClearFrames();
            foreach (var entry in _communitySourceActions)
            {
                CommunityAction action = entry.Value.action;
                Texture2D colored = PaletteAtlas(entry.Value.texture, _indexedSpecies, variant, true);
                MonsterPalettes.Retain(colored);
                _communityColored.Add(colored);
                int availableColumns = Mathf.Min(action.columns, colored.width / IndexedCellSize);
                if (availableColumns <= 0) continue;
                var rows = new Sprite[Rows][];
                for (int row = 0; row < Rows; row++)
                {
                    int count = action.frame_counts != null && row < action.frame_counts.Length
                        ? Mathf.Min(action.frame_counts[row], availableColumns)
                        : availableColumns;
                    if (count <= 0) continue;
                    rows[row] = new Sprite[count];
                    for (int column = 0; column < count; column++)
                        rows[row][column] = Sprite.Create(colored,
                            new Rect(column * IndexedCellSize, (Rows - 1 - row) * IndexedCellSize,
                                IndexedCellSize, IndexedCellSize),
                            new Vector2(0.5f, 0f), 64f, 0, SpriteMeshType.FullRect);
                }
                _communityFrames[action.name] = rows;
            }
            ApplyPaletteProperties();
            if (_communityFrames.TryGetValue("idle", out var idle))
            {
                var first = FirstCommunitySprite(idle);
                if (first) _renderer.sprite = first;
            }
        }

        private static Sprite FirstCommunitySprite(Sprite[][] rows)
        {
            foreach (var row in rows)
                if (row is { Length: > 0 }) return row[0];
            return null;
        }

        private void BuildFrames(Texture2D atlas)
        {
            // GroundedIdle is set by SpawnActor after the first build; with the shader palette the sheet
            // stays the same texture, so the grounded pivot must also trigger a rebuild.
            if (!_renderer || (_frameAtlas == atlas && _frameGrounded == GroundedIdle)) return;
            ClearFrames();
            _frameAtlas = atlas;
            _frameGrounded = GroundedIdle;
            MonsterPalettes.Retain(atlas);
            int size = FrameSize;
            // The indexed monster frames have opaque feet at the bottom edge.
            // A 12-pixel pivot buried them below the tower tile after actor scaling.
            int pivotPixels = UsesRetailLayout ? (size - IndexedCellSize) / 2 : 4;
            // Indexed sheets have no CPU copy (shader palette path); their alpha is read back once and cached.
            if (GroundedIdle) pivotPixels = GroundedIdlePivot(size, pivotPixels);
            float pivotY = (float)pivotPixels / size;
            var pack = Sheet.Pack; // a recoloured copy has the same shape as its source
            _frames = new Sprite[Rows * _columns];
            for (int row = 0; row < Rows; row++)
                for (int column = 0; column < _columns; column++)
                    _frames[row * _columns + column] = ResidentAtlasPack.Cut(atlas, pack, row * _columns + column,
                        new Rect(column * size, (Rows - 1 - row) * size, size, size), new Vector2(0.5f, pivotY), 64f);
            _renderer.sprite = _frames[0];
        }

        private int GroundedIdlePivot(int size, int pivotPixels)
        {
            // Read the source alpha, which is shared by all genus palettes.
            // One pivot for all idle poses preserves their relative bobbing.
            // The retail Nyuel frames carry 6-8 px of empty rows under the hooves (pivot 0 left them
            // floating about 0.2 units at actor scale), so its scan is not capped by the default pivot.
            int limit = _indexedSpecies == 14 && UsesRetailLayout ? size / 4 : pivotPixels;
            var key = (_atlas.name, size, limit);
            if (GroundedPivots.TryGetValue(key, out int cached)) return cached;
            if (Sheet.Pack is { } pack)
            {
                // The whole packed sheet is smaller than the strip below.
                var texels = MonsterPalettes.ReadPixels(_atlas);
                int lowest = limit;
                for (int row = 0; row < Rows; row++)
                    for (int column = 0; column < 2; column++)
                    {
                        int index = row * Sheet.Columns + column;
                        var rect = pack.Frames[index];
                        for (int y = 0; y < rect.height && (int)pack.Offsets[index].y + y < lowest; y++)
                            for (int x = 0; x < rect.width; x++)
                                if (texels[((int)rect.y + y) * _atlas.width + (int)rect.x + x].a > 0)
                                { lowest = (int)pack.Offsets[index].y + y; break; }
                    }
                return GroundedPivots[key] = lowest < limit ? lowest : pivotPixels;
            }
            // Only the two idle columns are scanned: read back just that strip (was the whole 2560x640 sheet,
            // 210 ms deep-profiled when the racetrack Nyuels spawned).
            int stripWidth = Mathf.Min(2 * size, _atlas.width);
            var pixels = MonsterPalettes.ReadPixels(_atlas, new RectInt(0, 0, stripWidth, _atlas.height));
            int width = stripWidth, result = pivotPixels;
            for (int y = 0; y < limit && result == pivotPixels; y++)
                for (int row = 0; row < Rows && result == pivotPixels; row++)
                    for (int x = 0; x < 2 * size; x++)
                        if (pixels[(row * size + y) * width + x].a > 0) { result = y; break; }
            GroundedPivots[key] = result;
            return result;
        }

        private static readonly Dictionary<(string, int, int), int> GroundedPivots = new();

        internal void PresentMovement(Vector3 direction, float progress, bool walking, bool running = false)
        {
            if (walking && _recoveringStrike) UpdateStrikeRecovery(Time.time, true);
            _walking = walking;
            _running = walking && running;
            _walkProgress = progress;
            if (walking && _progress >= 1f && direction.sqrMagnitude > 0.0001f)
                _direction = new Vector2(direction.x, direction.z);
        }

        internal void Face(Vector2Int direction) => _direction = direction;

        /// <summary>Turns in place to any heading (race horses, which also stand still while turning).</summary>
        internal void FaceDirection(Vector2 direction)
        {
            if (direction.sqrMagnitude > 0.0001f) _direction = direction;
        }

        internal void BeginAction(Vector2Int direction, bool casting)
        {
            EndKillerSpecial();
            EndCollarJack();
            if (_defeated) return;
            _direction = direction;
            _casting = casting;
            _recoveringStrike = false;
            _weightedStrike = !casting && _attackLunge > 0f && AssetMode.IsReimagined &&
                !IsCyclone && !_frogAtlas && _beldoSprites == null &&
                direction.sqrMagnitude is 1 or 2;
            _progress = 0f;
        }

        // Damage is presented at phase completion. Play the remaining cels during
        // recovery without keeping the turn busy or moving the logical actor.
        private const float StrikeContact = .66f;
        private const float StrikeRecoverySeconds = .085f;
        private bool _weightedStrike, _recoveringStrike;
        private float _strikeContactTime;

        internal void PresentAction(float progress)
        {
            if (!_weightedStrike || _killerSpecialActive)
            {
                _weightedStrike = false;
                _progress = progress;
                return;
            }
            if (_recoveringStrike) return;
            _progress = StrikeContact * Mathf.Clamp01(progress);
            if (progress < 1f) return;
            _recoveringStrike = true;
            _strikeContactTime = Time.time;
        }

        private void UpdateStrikeRecovery(float now, bool interrupted)
        {
            if (!_recoveringStrike) return;
            float t = interrupted ? 1f : Mathf.Clamp01((now - _strikeContactTime) / StrikeRecoveryDuration);
            _progress = Mathf.Lerp(StrikeContact, 1f, AssetMode.IsReimagined ? Mathf.SmoothStep(0f, 1f, t) : t);
            if (t >= 1f) _recoveringStrike = _weightedStrike = false;
        }

        private static float StrikeReach(float progress)
        {
            if (progress >= StrikeContact)
                return Mathf.SmoothStep(1.48f, 0f, (progress - StrikeContact) / (1f - StrikeContact));
            float t = progress / StrikeContact;
            return t < .22f ? Mathf.SmoothStep(0f, -.26f, t / .22f)
                : Mathf.SmoothStep(-.26f, 1.48f, (t - .22f) / .78f);
        }

        internal bool StrikeVisible => isActiveAndEnabled && _renderer && _renderer.enabled &&
            !_renderer.forceRenderingOff && !_sleeping && !_defeated && _renderer.color.a > 0f &&
            Rendering.ActorVisualBudget.IsVisible(_renderer, transform.position);

        internal Vector2 Facing => _direction;
        internal MonsterPaletteVariant PaletteVariant => _paletteVariant;
        /// <summary>Scales the walking hop (1 = original; the tower event NPCs use a calmer value).</summary>
        internal float HopScale = 1f;
        internal int DefeatSpecies
        {
            get
            {
                if (_indexedSpecies != 0) return _indexedSpecies;
                int species = transform.parent ? SpeciesFromName(transform.parent.name) : 0;
                return species != 0 ? species : SpeciesFromName(name);
            }
        }

        /// <summary>Plays the extracted defeat sequence before this view is retired.</summary>
        internal float BeginDefeat()
        {
            if (TryBeginReimaginedDefeat(out float duration)) return duration;
            if (!_communityFrames.TryGetValue("defeated", out var frames)) return 0f;
            int longest = 0;
            foreach (var row in frames)
                if (row != null) longest = Mathf.Max(longest, row.Length);
            if (longest == 0) return 0f;

            _defeated = true;
            _walking = false;
            _casting = false;
            _progress = 1f;
            StartDefeatClock();
            if (_indexedSpecies == ArachneSpecies) return ArachneDefeatSeconds;
            // Do not hold up a turn for unusually long source banks, while
            // still letting even a one-pose defeat read on screen.
            return Mathf.Clamp(longest / (float)CommunityFramesPerSecond, 0.18f, 0.55f);
        }

        internal bool PresentStatus(bool sleeping, bool exhausted, bool paralyzed)
        {
            bool hasCommunitySleep = _communityFrames.TryGetValue("sleep", out _);
            bool canPresent = _beldoSprites != null || (_frames != null && (!sleeping || _columns > SleepColumn + 1)) ||
                              (_communityFrames.Count > 0 && (!sleeping || hasCommunitySleep));
            _paralyzed = canPresent && paralyzed;
            if (!canPresent) return false;
            if (sleeping && !_sleeping) _sleepStartedAt = AnimationTime;
            _sleeping = sleeping;
            _exhausted = exhausted;
            return true;
        }

        private bool _paralyzed;
        private bool _reportedFrameMismatch;

        private void LateUpdate()
        {
            if (!_renderer || (_frames == null && _communityFrames.Count == 0 && _beldoSprites == null)) return;
            if (_recoveringStrike)
                UpdateStrikeRecovery(Time.time, _defeated || _sleeping || _progress >= 1f ||
                    (_locomotion && _locomotion.HitProgress < 1f));
            if (!Rendering.ActorVisualBudget.IsVisible(_renderer, transform.position)) return;
            var camera = Rendering.ActorVisualBudget.Camera;
            float targetAngle = Mathf.Atan2(_direction.x, _direction.y) * Mathf.Rad2Deg;
            float angle = SmoothDirectionalAngle(targetAngle, CycloneAttacking || _beldoSprites != null);
            if (camera) angle -= camera.transform.eulerAngles.y;
            int octant = Mathf.RoundToInt(angle / 45f) & 7;
            int row = Mathf.Abs(4 - octant);
            // Weadog stores its complete retail banks back-to-front.
            if (!_usingCommunityAtlas && _indexedSpecies == 34) row = 4 - row;
            bool flip = octant is >= 1 and <= 3;
            if (_renderer.flipX != flip) _renderer.flipX = flip;
            if (_locomotion && _locomotion.PartyWalking && !_defeated && !_sleeping && _progress >= 1f)
            {
                _walking = true;
                _walkProgress = _locomotion.PartyStride;
            }
            else if (_partyStrideActive)
                _walking = _locomotion && _locomotion.IsMoving;
            _partyStrideActive = _locomotion && _locomotion.PartyWalking;
            float sleepTime = AnimationTime - _sleepStartedAt;
            if ((_exhausted || _paralyzed) && !_tinted)
            {
                _awakeColor = _renderer.color;
                _tinted = true;
            }
            if (_paralyzed)
            {
                var targetColor = _awakeColor * TowerStatusColors.Paralysis;
                if (_renderer.color != targetColor) _renderer.color = targetColor;
            }
            else if (_exhausted)
                _renderer.color = Color.Lerp(_awakeColor, new Color(0.28f, 0.55f, 1f, _awakeColor.a),
                    0.48f + 0.45f * Mathf.Sin(sleepTime * 12f));
            else if (_tinted)
            {
                if (_renderer.color != _awakeColor) _renderer.color = _awakeColor;
                _tinted = false;
            }
            if (_renderer && (_ghost < 1f || _ghostApplied))
            {
                var ghostColor = _renderer.color; ghostColor.a = _ghost;
                if (_renderer.color != ghostColor) _renderer.color = ghostColor;
                _awakeColor.a = _ghost; _ghostApplied = _ghost < 1f;
            }
            if (_beldoSprites != null)
            {
                PresentRetailBeldo(octant);
                return;
            }
            if (_frogAtlas)
            {
                var localPosition = transform.localPosition;
                float hop = _walking && !_running ? Mathf.Sin(Mathf.Clamp01(_walkProgress) * Mathf.PI) * 0.16f * HopScale : 0f;
                float targetY = _baseLocalY + hop;
                if (localPosition.y != targetY)
                {
                    localPosition.y = targetY;
                    transform.localPosition = localPosition;
                }
            }
            bool hit = _locomotion && _locomotion.HitProgress < 1f;
            int presentationOctant = CycloneAttacking ? (octant + Mathf.FloorToInt(_progress * 16f)) & 7 : octant;
            bool resting = ShowsRest(hit);
            bool reimagined = PresentReimaginedFrame(presentationOctant, hit, sleepTime);
            if (!reimagined && _communityFrames.Count > 0)
            {
                string action = FallenFlame ? "sleep" : _defeated ? "defeated" : hit ? "hit" : _sleeping ? "sleep" :
                    _progress < 1f ? (_casting ? "magic" : "attack") : _walking ? "walk" : resting ? "rest" : "idle";
                Sprite[] frames = CommunityFrames(action, row) ?? CommunityFrames("idle", row);
                if (frames is { Length: > 0 })
                {
                    var nextSprite = frames[FallenFlame ? 0 : CommunityFrameIndex(action, frames.Length, sleepTime)];
                    if (_renderer.sprite != nextSprite) _renderer.sprite = nextSprite;
                }
            }
            else if (!reimagined)
            {
                int column = Mathf.FloorToInt(AnimationTime * 4f) & 1;
                if (FallenFlame && _columns > SleepColumn)
                    column = SleepColumn;
                else if (ShowsCurl && UsesRetailLayout)
                    column = IndexedSleepStart - 1; // last cel of the skill: the ball
                else if (hit && UsesRetailLayout && _columns > IndexedHitColumn)
                    column = IndexedHitColumn;
                else if (_sleeping && _indexedSpecies == 13 && UsesRetailLayout)
                    column = IndexedSleepStart + (sleepTime < 0.5f ? 0 : 1); // Battnel settles once.
                else if (_sleeping || resting)
                    column = SleepColumn + (Mathf.FloorToInt(sleepTime * 2f) & 1);
                else if (!hit && _progress < 1f)
                    column = _casting && _columns > CastStart
                        ? CastColumn()
                        : AttackStart + Mathf.Clamp((int)(_progress * 5f), 0, 4);
                else if (!hit && _indexedSpecies == MetalbeeSpecies && _columns >= WalkStart + 5)
                    column = WalkStart + Mathf.FloorToInt(AnimationTime * MetalbeeFlightFps) % 5;
                else if (!hit && BeatsWings(_indexedSpecies))
                    column = WingFallbackColumn();
                else if (!hit && _walking)
                    column = WalkStart + (_partyStrideActive ? Mathf.Clamp((int)(_walkProgress * 5f), 0, 4) :
                        Mathf.FloorToInt(Mathf.Repeat(_walkProgress + _gaitOffset, 1f) * 5f));
                else if (!hit && UsesNativeFidgetIdle)
                    column = WalkStart + (Mathf.FloorToInt(AnimationTime * CommunityFramesPerSecond) % 5);
                if (CycloneAttacking)
                {
                    // Retail Cyclone attack (advance_backward_forward_motion): it backs up, then
                    // dashes forward spinning; show the whirl by turning through all facings.
                    int spin = (Mathf.RoundToInt(angle / 45f) + Mathf.FloorToInt(_progress * 16f)) & 7;
                    row = Mathf.Abs(4 - spin);
                    _renderer.flipX = spin is >= 1 and <= 3;
                }
                int frame = row * _columns + column;
                if ((uint)frame >= (uint)_frames.Length)
                {
                    // The frame table was built for a different atlas layout than _columns describes.
                    // Hold the first frame instead of throwing every LateUpdate.
                    if (!_reportedFrameMismatch)
                    {
                        _reportedFrameMismatch = true;
                        Debug.LogWarning($"{name}: frame {frame} outside {_frames.Length} frames (columns {_columns}, atlas {(_atlas ? _atlas.name : "none")}).", this);
                    }
                    frame = 0;
                }
                // An empty frame table (atlas not loaded yet / failed) would still throw on frame 0.
                if (_frames.Length > 0) _renderer.sprite = _frames[frame];
            }
            PresentCycloneWhirl();

            float strikeScaleY = 1f;
            if (_attackLunge > 0f || UsesRetailLayout || IsCyclone)
            {
                bool activeStrike = !hit && !_sleeping && !_casting && _progress < 1f;
                float strikeArcY = 0f;
                float distance = !activeStrike ? 0f : _attackLunge *
                    (_weightedStrike || AssetMode.IsReimagined
                        ? EvaluateStrikeReach(_progress, out strikeArcY, out strikeScaleY)
                        : Mathf.Sin(_progress * Mathf.PI));
                if (CycloneAttacking) { distance = CycloneDashOffset(_progress); strikeArcY = 0f; strikeScaleY = 1f; }
                Vector3 worldOffset = new Vector3(_direction.x, 0f, _direction.y).normalized * distance;
                worldOffset.y += strikeArcY;
                // Some retail directions hold one pose. Keep the body alive during those holds.
                if (UsesRetailLayout)
                {
                    if (_sleeping) worldOffset.y = (1f - Mathf.Cos(sleepTime * 4f)) * 0.009f;
                    else if (_casting && _progress < 1f) worldOffset.y = Mathf.Sin(_progress * Mathf.PI) * 0.09f;
                    else if (!_walking && _progress >= 1f && _indexedSpecies == 28)
                        worldOffset.y = (1f - Mathf.Cos(AnimationTime * 4f)) * 0.012f;
                }
                if (BeatsWings(_indexedSpecies) && !_frogAtlas)
                    worldOffset.y += WingHeight(!_sleeping && !_defeated, !hit && _progress >= 1f);
                Vector3 localOffset = transform.parent.InverseTransformVector(worldOffset);
                transform.localPosition += localOffset - _previousLunge;
                _previousLunge = localOffset;
            }
            ApplySecondaryMotionScale(_hdIdleHeight, strikeScaleY, hit, _walking, _sleeping);
            if (!hit) PresentKillerSpecial(_progress);
            else EndKillerSpecial();
            if (!hit) PresentCollarJack(_progress, row, octant);
            else EndCollarJack();
        }

        internal bool CycloneView => IsCyclone;
        private int _viewSpecies = -1;
        private bool IsCyclone
        {
            get
            {
                if (_viewSpecies < 0) _viewSpecies = DefeatSpecies;
                return !_usingCommunityAtlas && _viewSpecies == CycloneSpecies;
            }
        }
        private bool CycloneAttacking => IsCyclone && !_casting && !_sleeping && !_defeated && _progress < 1f &&
            !(_locomotion && _locomotion.HitProgress < 1f);

        // Phase 0/1 back up for six ticks; the dash then covers twice that distance and returns.
        private static float CycloneDashOffset(float progress)
        {
            if (progress < 0.3f) return -0.18f * (progress / 0.3f);
            float dash = (progress - 0.3f) / 0.7f;
            return Mathf.Lerp(-0.18f, 0.42f, Mathf.Sin(Mathf.Min(1f, dash * 1.6f) * Mathf.PI * 0.5f)) * (1f - dash * dash);
        }

        private SpriteRenderer[] _whirls;
        private Sprite _whirlSprite;
        private Sprite _whirlSource;

        /// <summary>
        /// The two wind effects create_directional_effect / create_offset_directional_effect spawn at the
        /// dash (sprite entry 0x30): they ride the dash for six ticks and spin through eight palette rows
        /// before vanishing at tick eight.  Drawn as translucent, rapidly turning copies of the body.
        /// </summary>
        private void PresentCycloneWhirl()
        {
            bool active = CycloneAttacking && _progress >= 0.3f;
            if (!active)
            {
                if (_whirls != null) foreach (var whirl in _whirls) if (whirl) whirl.enabled = false;
                return;
            }
            if (_whirls == null) return;
            var source = _renderer.sprite;
            float t = (_progress - 0.3f) / 0.7f;
            float centre = source ? Rendering.SpriteCells.Of(source).center.y : 0.3f;
            for (int i = 0; i < _whirls.Length; i++)
            {
                var whirl = _whirls[i];
                whirl.enabled = true;
                whirl.sprite = source;
                whirl.flipX = _renderer.flipX;
                int step = (Mathf.FloorToInt(t * 8f) + i * 3) & 7;
                Color tint = step % 2 == 0 ? new Color(0.85f, 1f, 0.9f) : new Color(0.45f, 0.9f, 0.6f);
                tint.a = (t < 0.75f ? 0.55f : 0.55f * (1f - (t - 0.75f) / 0.25f)) * (i == 0 ? 1f : 0.7f);
                whirl.color = tint;
                float scale = 1.05f + 0.25f * t + 0.12f * i;
                whirl.transform.localScale = Vector3.one * scale;
                var rotation = Quaternion.Euler(0f, 0f, (i == 0 ? -1f : 1f) * t * 1080f + i * 45f);
                var bodyCentre = source ? Rendering.SpriteCells.Of(source).center : Vector3.zero;
                if (whirl.flipX) bodyCentre.x = -bodyCentre.x;
                whirl.transform.localPosition = new Vector3(0f, centre, -0.01f * (i + 1)) - rotation * (bodyCentre * scale);
                whirl.transform.localRotation = rotation;
            }
        }

        private void PrepareCycloneWhirls()
        {
            if (_whirls == null)
            {
                _whirls = new SpriteRenderer[2];
                for (int i = 0; i < _whirls.Length; i++)
                {
                    var child = new GameObject("Cyclone whirl " + (i + 1));
                    child.transform.SetParent(transform, false);
                    _whirls[i] = child.AddComponent<SpriteRenderer>();
                    _whirls[i].enabled = false;
                    _whirls[i].sharedMaterial = _renderer.sharedMaterial;
                    _whirls[i].sortingOrder = _renderer.sortingOrder + 1;
                }
            }
            /* No per-frame sprite creation: whirls share the selected source
               sprite and compensate its pivot with their local transform. */
        }

        private int CastColumn()
        {
            // Noise's authored sheet: the ability plays the flute (attack cels 9/10 hold it at the mouth).
            if (!UsesRetailLayout && DefeatSpecies == NoiseSpecies) return AttackStart + 2 + ((int)(_progress * 6f) & 1);
            if (!UsesRetailLayout) return CastStart + (_progress < 0.23f ? 0 : 1);
            int frames = IndexedSleepStart - CastStart;
            return CastStart + Mathf.Clamp((int)(_progress * frames), 0, frames - 1);
        }

        private Sprite[] CommunityFrames(string action, int row)
        {
            if (!_communityFrames.TryGetValue(action, out var rows)) return null;
            if (row >= 0 && row < rows.Length && rows[row] is { Length: > 0 }) return rows[row];
            foreach (var candidate in rows)
                if (candidate is { Length: > 0 }) return candidate;
            return null;
        }

        private int CommunityFrameIndex(string action, int frameCount, float sleepTime)
        {
            if (frameCount <= 1) return 0;
            if (action is "attack" or "magic")
                return Mathf.Clamp(Mathf.FloorToInt(_progress * frameCount), 0, frameCount - 1);
            if ((action is "idle" or "walk") && BeatsWings(_indexedSpecies))
                return Mathf.Min(WingCel(_indexedSpecies, AnimationTime), frameCount - 1);
            if (action == "walk")
            {
                float stride = _partyStrideActive ? _walkProgress : Mathf.Repeat(_walkProgress + _gaitOffset, 1f);
                return Mathf.Clamp(Mathf.FloorToInt(stride * frameCount), 0, frameCount - 1);
            }
            if (action == "rest") return Mathf.Min(GolemRestCel(RestTicks), frameCount - 1);
            if (action == "defeated" && _indexedSpecies == ArachneSpecies)
                return ArachneDefeatCel(AnimationTime - _defeatStartedAt, frameCount);
            if (action == "defeated")
                return Mathf.Min(Mathf.FloorToInt((AnimationTime - _defeatStartedAt) * CommunityFramesPerSecond),
                    frameCount - 1);
            float time = action == "sleep" ? sleepTime : AnimationTime;
            return Mathf.FloorToInt(time * CommunityFramesPerSecond) % frameCount;
        }

        private void OnDestroy()
        {
            AssetMode.Changed -= RefreshReimaginedPresentation;
            ReleaseReimaginedFrames();
            ReleaseRetailBeldo();
            if (_whirlSprite) ReleaseSprite(_whirlSprite);
            ClearFrames();
            ReleaseCommunitySources();
        }

        private void ClearFrames()
        {
            if (_frames == null) return;
            foreach (var sprite in _frames) ReleaseSprite(sprite);
            _frames = null;
            MonsterPalettes.Release(_frameAtlas);
            _frameAtlas = null;
        }

        private void ClearCommunityFrames()
        {
            foreach (var action in _communityFrames.Values)
                foreach (var row in action)
                    if (row != null)
                        foreach (var sprite in row)
                            if (sprite) ReleaseSprite(sprite);
            _communityFrames.Clear();
            foreach (var texture in _communityColored) MonsterPalettes.Release(texture);
            _communityColored.Clear();
        }

        private static void ReleaseSprite(Sprite sprite)
        {
            if (!sprite) return;
            Rendering.SpriteCells.Remove(sprite);
            if (Application.isPlaying) Destroy(sprite); else DestroyImmediate(sprite);
        }
    }
}
