using System;
using System.Collections.Generic;
using System.IO;
#if !UNITY_WEBGL || UNITY_EDITOR
using System.IO.Compression;
#endif
using UnityEngine;
using UnityEngine.Networking;
using Unity.Profiling;
using Object = UnityEngine.Object;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Large Reimagined textures (HD monster atlases + variant masks, interior objects, building
    /// exteriors) live in StreamingAssets/HdArt as gzip-compressed DXT5 mip chains instead of in
    /// Resources, so the WebGL build does not have to download and unpack ~1 GB before the game starts.
    /// Tools/build_streamed_hd_art.py writes the blobs and Resources/Reimagined/hd_streamed.txt, the
    /// manifest of every streamed path (path, width, height, mips, filter, wrap, linear).
    ///
    /// <see cref="AssetMode.Load{T}"/> routes manifest paths here. On WebGL (or with the PlayerPrefs
    /// int "ad_stream_async" = 1) a miss returns null and starts a background download; the caller keeps
    /// its Classic/native art until <see cref="Ready"/> fires. Elsewhere the blob is read from disk
    /// synchronously. <see cref="Prefetch(string)"/> downloads blobs ahead of time and keeps the
    /// compressed bytes, so a later Get can decode without another download.
    ///
    /// Over budget, unleased owner-scoped textures may be reclaimed within an area.
    /// Legacy Get preserves the previous current/previous-generation grace period; explicit
    /// owner leases protect live consumers across generations. Resources.UnloadUnusedAssets
    /// must not be relied on: textures bound only through
    /// MaterialPropertyBlocks are not counted as referenced.
    /// </summary>
    public static class StreamedTextures
    {
        public const string Folder = "HdArt";
        public const string AliasFile = "aliases.txt";
        public const string AliasHeader = "# HdArt aliases v1";
        private const string Extension = ".dxt5z";
        private const string ManifestResource = "Reimagined/hd_streamed";
        // On Unity Play every file, however small, waits ~0.5 s for a redirect: two at a time made a room take many seconds.
        private const int MaxDownloads = 6, MaxPhoneDownloads = 3;
        private static int Downloads => MobileProfile.Active ? MaxPhoneDownloads : MaxDownloads;
        // Compressed player resources: decoded on demand with the same leases and budgets.
        private static readonly HashSet<string> BaseGameBlobKeys = new(StringComparer.Ordinal)
        {
            // Native town min/max tree atlases and the town-max water atlas are embedded.
            "Town/BuildingExteriors/51bda6bf25c3754661bb8ed9c944d2b932f97a2eab34248f31b61c741769e138",
            "Town/BuildingExteriors/0cf30dbe4c4e22b299f4da644dd176c4884c476854b3858ca2155f1dcac5e447",
            "Town/BuildingExteriors/ee3293c9884bbe13ecd8a7290cd11fc3eb478b39d692e81167a38c0a5324a308",
            "Town/BuildingExteriors/d46f587ffd5b04e69f39799323b210b3b17c2a980ecbb8c754fdd3c5ace56a56",
            "Town/BuildingExteriors/987dc8c228c39dc90fbeaba4fd47c60ee789b7516b0c8a460d7eaf4d26c41e22",
            // Block road and the outside of the temple, restaurant, Rhodes house, blacksmith and generic houses.
            "Town/BuildingExteriors/005e4c22f9b4e3bfed907d523dfa00415df8186e98bf553afdec94ae4aace6b4",
            "Town/BuildingExteriors/0d8348f21e24bde33c6d116f66543ff372afccfdca8dab1cfe8e4ffffbc9f989",
            "Town/BuildingExteriors/0dfcfd08743e05dba1b24633b6e73c0c074d51a70ada13fc704c9cf419b9b482",
            "Town/BuildingExteriors/10d67deaf067910edc9f76d61c6836a62f9d1979e3d490a75167e86ebb4d050d",
            "Town/BuildingExteriors/1507a15e6bf768833a479e9361dc90ff45601ab3fdf9073b59bb8ff0b124187a",
            "Town/BuildingExteriors/21b25dba7b83a40dec02307d68c9f4ce7bff93b48dfb842f4a19d63a0132b397",
            "Town/BuildingExteriors/236880b46595b2d550ca661064fceaae9f45f9830dae1478240306503ecefa01",
            "Town/BuildingExteriors/266c1ec9655a9ef3337045da123a059b7a9109e096bcc1197259c5566a32f08d",
            "Town/BuildingExteriors/29782e67fb0f3072a2f436b976e21d438415ce07a3a6eac2fa8cc12ae6e7d9ef",
            "Town/BuildingExteriors/3556457c15a07118ffaa3df5dc86cf567b478cef386a92f2970c713ccad58e0b",
            "Town/BuildingExteriors/3962e4e8e0116dc3d7c469dfe027ab185469378305e7a0b3e8eb8f10e56b1cde",
            "Town/BuildingExteriors/3c144d23a0a3400c52a7db8de745af8302602cbf00dbc49292fe77df49dd2bdf",
            "Town/BuildingExteriors/40b3665bbfa7b3f75ebccdea948ea4d61f7486a37ba01cdf741b6435bf0bca36",
            "Town/BuildingExteriors/522d06ac4544f5f0bf83d3ed20e2896bffa727aeee5cf37cfd04f2d9eabbd0d3",
            "Town/BuildingExteriors/58280637689dc2fdd6d836da1ae0b1fe84cef9675cf75ad2035dcffe4376b40b",
            "Town/BuildingExteriors/5eac36eebfae52efcc75481cf48e1d828d02b59e9ab493d824837f501ab9904e",
            "Town/BuildingExteriors/66cf6b28344ce9f04137963651210c698b1c1790189abdc0a451deec999d2268",
            "Town/BuildingExteriors/673b1b21acb3c1c8a26782d1b70360d03b2559383ff33fa01a52b2167c89dfe2",
            "Town/BuildingExteriors/67f07224c3f1b2406e70a58e36db55981202736d31dde9da8e6cebfa95335f29",
            "Town/BuildingExteriors/6cee9300bbf4462ccb4400b9e4de4ec83814cc76c9e12cae0e240d77e1ec43fd",
            "Town/BuildingExteriors/6db8a82cb375a274a84d63bcaa5428ec7f5fbd4843efef34c0548c18109b15dc",
            "Town/BuildingExteriors/73657a8a90c0fa8be2eaf7a1277132df578b4728e5b845854402c3f423e84025",
            "Town/BuildingExteriors/79cf76042abf6ba3f0b5a0183e950f5aaa388e5b6eed5efcb49fd0fa6ee00feb",
            "Town/BuildingExteriors/7e43be5d514a305c02eb62d2e96b184ac6b9fb3e859fad8e94bac733347fabc5",
            "Town/BuildingExteriors/879272dbab82e20c47dd577bad002d816613ed75293f304e35e9dfb88d20082e",
            "Town/BuildingExteriors/88c6d869ebbee587cf1355e8c1afa59ec33f00cb935466ade5236989f65fd328",
            "Town/BuildingExteriors/8a635397dfa16a914575967c531f970a61c9479c89850f9421a14b2689ade326",
            "Town/BuildingExteriors/9202fde4bafdfd71bc1bda649d53dbd175172037ffa6733be0023a878b0aa557",
            "Town/BuildingExteriors/9ef8c348392ea13f8003da3b13391cfb20eab4e49448c6686b1d57389d563e9d",
            "Town/BuildingExteriors/a80ebad9e762962d6502031223f64b2ab67b3b53d014efea2ea29dea6dbbe952",
            "Town/BuildingExteriors/b0feda84e51f2d544d7e3f8ee6b7801f0a52269616b44ca9a16b29bad98294d2",
            "Town/BuildingExteriors/b6437ec195af1104f8a04ce6525806f6f5c8ea0091728e7d01c0955e1e1f2a2f",
            "Town/BuildingExteriors/c68e255f29b0fe50fc36dbb150700754849414e2afdbecb0599e720dab88fe97",
            "Town/BuildingExteriors/cdd3828c2147815b4c7f32d808f988a866eba14aec93da6e5231e4e6f551435a",
            "Town/BuildingExteriors/d412fe1d1a0bc29895c89780288288ec0ac4f4a3fa6479a3737ad62c0608db17",
            "Town/BuildingExteriors/d5945d638e742b8f156cf6252815d4c8d56267ffffa060de5fc9105100fd2c35",
            "Town/BuildingExteriors/e185b96cd45e2c2fc97cc048465e832bce5e4f547eee477f2b0394bcfff33b40",
            "Town/BuildingExteriors/e93080716f624312fae526bb1134c6d63dba557eaf28ddb6ba43de5083d253a0",
            "Town/BuildingExteriors/f1e30eb347e2f064cbadef74b3448113e11f5fda37b349c532397ef2e02ff71b",
            "Town/BuildingExteriors/f758c5b6e91679a90814c99df3cfe7b82d51cab4ed4dc9c49c92829b88ca74ce",
            "Town/BuildingExteriors/fa6c238c9dbba7acffabe52603de3916b9888424a8841c464c062cc4c1c35b2f",
            "Town/BuildingExteriors/fc01af224ab2adc657c56b21ff7aca977c53b2a89599d669c21365db9f57e924",
            "Town/BuildingExteriors/ffcde472c3afbf35794a2b4eda4b039c88ca8b52b025593466eab3df19202039",
            "Media/Reimagined/Portraits/Dialogue/Jorda_variant0_frame0",
            "Media/Reimagined/Portraits/Dialogue/Jorda_variant0_frame1",
            "Media/Reimagined/Portraits/Dialogue/Jorda_variant0_frame2",
            "Media/Reimagined/Portraits/Dialogue/Jorda_variant0_frame3",
            "Media/Reimagined/Portraits/Dialogue/Jorda_variant0_frame4",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant0_frame0",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant0_frame1",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant0_frame2",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant1_frame0",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant1_frame1",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant1_frame2",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant1_frame3",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant2_frame0",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant2_frame1",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant2_frame2",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant2_frame3",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant3_frame0",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant3_frame1",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant3_frame2",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant3_frame3",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant4_frame0",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant4_frame1",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant4_frame2",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant4_frame3",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant5_frame0",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant5_frame1",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant5_frame2",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant5_frame3",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant6_frame0",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant6_frame1",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant6_frame2",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant7_frame0",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant7_frame1",
            "Media/Reimagined/Portraits/Dialogue/Nico_variant7_frame2",
            "Media/Reimagined/Portraits/Dialogue/Weedy_variant0_frame0",
            "Media/Reimagined/Portraits/Dialogue/Weedy_variant1_frame0",
            "Media/Reimagined/Portraits/Dialogue/Weedy_variant1_frame1",
            "Media/Reimagined/Portraits/Dialogue/Weedy_variant1_frame2",
            "Media/Reimagined/Portraits/Dialogue/WreathBrokenAmulet",
            "Media/Reimagined/Portraits/Dialogue/Wreath_variant0_frame0",
            "Media/Reimagined/Portraits/Dialogue/Wreath_variant0_frame1",
            "Media/Reimagined/Portraits/Dialogue/Wreath_variant0_frame2",
            "Media/Reimagined/Portraits/Dialogue/Wreath_variant1_frame0",
            "Media/Reimagined/Portraits/Dialogue/Wreath_variant2_frame0",
            "Media/Reimagined/Portraits/Dialogue/Wreath_variant3_frame0",
            "Monsters/HD/Kewne",
            "Town/BuildingExteriors/15447c767f70c4076c78f9e3564ed8b38012f117243f5ac7454b08479d7ea8e0",
            "Town/BuildingExteriors/34c3a7d432f10c360c2a1806f290b9f89c4239a38a5dd63d78e595b942ea1ecb",
            "Town/BuildingExteriors/3602e3172360b3b7cc50aced6df4d31f36c2cd5ac22c223f64c8ce91eefc18e1",
            "Town/BuildingExteriors/411e676b0b59b09f1d5a8b62cc99884ea6f2195708b828e1b5be684859948d68",
            "Town/BuildingExteriors/41643a3ec3a59b37939c675d824699c2a706038d92630853054ed5c7a098d731",
            "Town/BuildingExteriors/54a5b2fda7dc6ba786fc4e63a9f9e67b141562effbbe522b5df05fd94c3fbcd6",
            "Town/BuildingExteriors/6a85a098fdcd6516c0bd47be447e22c167dc044a9363a66dbe3e3985f610a454",
            "Town/BuildingExteriors/7e57d14967a80a667017198345045ca5ca3ecaf791f3138569010893f98a0942",
            "Town/BuildingExteriors/93f50f5ce76890cea7575fdf864cc692b70142a458c99d3d8b9cad045ff17186",
            "Town/BuildingExteriors/97832cbc2f833d065bd8c7c23183832b523d120daa8c1102c3b4905e01dbf722",
            "Town/BuildingExteriors/9fa964c1a83fcccbb2cde86689ed4c292462632a4599de13089e84208f23593b",
            "Town/BuildingExteriors/b1ce0e5acb812dd6c863c6775d5a15fd9d9a664b8b6e20e4b28e845d0c2842d5",
            "Town/BuildingExteriors/b5ff559778786d59faa1672554d9a1fe4506b9031d2192ace30813812df61284",
            "Town/BuildingExteriors/eac3e0ffa9083961ebda2ef2cb6bebbbb64955a3d0d051e8f0d0206bdfd8e8ec",
            "Town/BuildingExteriors/f1ae74a0fa087b97d06060cdb8c0572a42a475ae207930751ab45fd0f026678f",
            "Town/BuildingExteriors/f3f80e4fa4a99a36f23b180ad67fb8fba9bf69252f5ae11e2f06cf7b5856678e",
            "Town/BuildingExteriors/f4ac9c973e296f280f29a1aeaefe7c815f6a6da9bf9f68ccb8311cf9fabb83d0",
            "Town/BuildingExteriors/f5220e357ee350d35285ca89febcdb2c21b4e3b2faed147aabe687c467f2c577",
            "Town/InteriorObjects/Interior_01_koh_house_1/page_149_clut_28672",
            "Town/InteriorObjects/Interior_01_koh_house_1/page_149_clut_28736",
            "Town/InteriorObjects/Interior_01_koh_house_1/page_149_clut_28800",
            "Town/InteriorObjects/Interior_01_koh_house_1/page_149_clut_28864",
            "Town/InteriorObjects/Interior_01_koh_house_1/page_149_clut_28928",
            "Town/InteriorObjects/Interior_01_koh_house_1/page_149_clut_28992",
            "Town/InteriorObjects/Interior_01_koh_house_1/page_22_clut_29056",
            "Town/InteriorObjects/Interior_01_koh_house_1/page_22_clut_29062",
            "Town/InteriorObjects/Interior_01_koh_house_1/page_22_clut_29064",
            "Town/InteriorObjects/Interior_01_koh_house_1/page_22_clut_29065",
            "Town/InteriorObjects/Interior_01_koh_house_1/page_22_clut_29131",
            "Town/InteriorObjects/Interior_01_koh_house_1/page_22_clut_29190",
            "Town/InteriorObjects/Interior_01_koh_house_1/page_22_clut_29191",
            "Town/InteriorObjects/Interior_01_koh_house_1/page_22_clut_29192",
            "Town/InteriorObjects/Interior_01_koh_house_1/page_22_clut_29193",
            "Town/InteriorObjects/Interior_01_koh_house_1/page_22_clut_29194",
            "Town/InteriorObjects/Interior_01_koh_house_1/page_22_clut_29195",
            "Town/InteriorObjects/Interior_01_koh_house_1/page_22_clut_29249",
            "Town/InteriorObjects/Interior_01_koh_house_1/page_22_clut_29327",
            "Town/InteriorObjects/Interior_01_koh_house_1/page_22_clut_29388",
            "Town/InteriorObjects/Interior_01_koh_house_1/page_44_clut_32390",
            "Town/Residents/ArcadeBoy",
            "Town/Residents/ArcadeGirl",
            "Town/Residents/ArcadeVisitor",
            "Town/Residents/CasinoBroke",
            "Town/Residents/CasinoGambler",
            "Town/Residents/CasinoLoser",
            "Town/Residents/CasinoOldMan",
            "Town/Residents/CasinoWoman",
            "Town/Residents/KimBig",
            "Town/Residents/KimLittle",
            "Town/Residents/Prologue/YoungKoh",
            "Town/Residents/Prologue/YoungNico",
            "Town/Residents/Retail/Chappy",
            "Town/Residents/Retail/aniki",
            "Town/Residents/Retail/ayasii",
            "Town/Residents/Retail/baba",
            "Town/Residents/Retail/bary",
            "Town/Residents/Retail/bet",
            "Town/Residents/Retail/brten",
            "Town/Residents/Retail/cheril",
            "Town/Residents/Retail/cheril_bed",
            "Town/Residents/Retail/cheril_recovery",
            "Town/Residents/Retail/cheril_window",
            "Town/Residents/Retail/dai",
            "Town/Residents/Retail/der",
            "Town/Residents/Retail/ethrk",
            "Town/Residents/Retail/ett",
            "Town/Residents/Retail/far",
            "Town/Residents/Retail/fon",
            "Town/Residents/Retail/gigi",
            "Town/Residents/Retail/gosh",
            "Town/Residents/Retail/gy",
            "Town/Residents/Retail/gy_kneel",
            "Town/Residents/Retail/hal",
            "Town/Residents/Retail/hunter1",
            "Town/Residents/Retail/hunter2",
            "Town/Residents/Retail/hunter3",
            "Town/Residents/Retail/hunter4",
            "Town/Residents/Retail/hunter5",
            "Town/Residents/Retail/hush",
            "Town/Residents/Retail/kei",
            "Town/Residents/Retail/kicca",
            "Town/Residents/Retail/kiku",
            "Town/Residents/Retail/kimani",
            "Town/Residents/Retail/kimotouto",
            "Town/Residents/Retail/koppe",
            "Town/Residents/Retail/kyaku",
            "Town/Residents/Retail/mamonoya",
            "Town/Residents/Retail/mia",
            "Town/Residents/Retail/mie",
            "Town/Residents/Retail/min",
            "Town/Residents/Retail/miru",
            "Town/Residents/Retail/nako",
            "Town/Residents/Retail/narder",
            "Town/Residents/Retail/neko",
            "Town/Residents/Retail/nerdia",
            "Town/Residents/Retail/niko",
            "Town/Residents/Retail/nikotiti",
            "Town/Residents/Retail/nouhuko",
            "Town/Residents/Retail/obasan",
            "Town/Residents/Retail/obasan2",
            "Town/Residents/Retail/odori1",
            "Town/Residents/Retail/odori2",
            "Town/Residents/Retail/odori3",
            "Town/Residents/Retail/odori4",
            "Town/Residents/Retail/okami",
            "Town/Residents/Retail/otouto",
            "Town/Residents/Retail/oyaji",
            "Town/Residents/Retail/ozisan",
            "Town/Residents/Retail/paty",
            "Town/Residents/Retail/pen",
            "Town/Residents/Retail/pool_aniki",
            "Town/Residents/Retail/pool_baba",
            "Town/Residents/Retail/pool_bary",
            "Town/Residents/Retail/pool_cheril",
            "Town/Residents/Retail/pool_far",
            "Town/Residents/Retail/pool_gigi",
            "Town/Residents/Retail/pool_gosh",
            "Town/Residents/Retail/pool_hunter1",
            "Town/Residents/Retail/pool_kiku",
            "Town/Residents/Retail/pool_kimani",
            "Town/Residents/Retail/pool_kimotouto",
            "Town/Residents/Retail/pool_mia",
            "Town/Residents/Retail/pool_miru",
            "Town/Residents/Retail/pool_narder",
            "Town/Residents/Retail/pool_niko",
            "Town/Residents/Retail/pool_obasan",
            "Town/Residents/Retail/pool_otouto",
            "Town/Residents/Retail/pool_oyaji",
            "Town/Residents/Retail/pool_paty",
            "Town/Residents/Retail/pool_selfy",
            "Town/Residents/Retail/pool_slot83",
            "Town/Residents/Retail/pool_slot84",
            "Town/Residents/Retail/pool_vivian",
            "Town/Residents/Retail/ran",
            "Town/Residents/Retail/rees",
            "Town/Residents/Retail/romi",
            "Town/Residents/Retail/roost",
            "Town/Residents/Retail/selfy",
            "Town/Residents/Retail/selfy_equipped",
            "Town/Residents/Retail/serohiki",
            "Town/Residents/Retail/setumeiin",
            "Town/Residents/Retail/silver",
            "Town/Residents/Retail/sinn",
            "Town/Residents/Retail/slot79",
            "Town/Residents/Retail/slot80",
            "Town/Residents/Retail/slot81",
            "Town/Residents/Retail/slot82",
            "Town/Residents/Retail/sun",
            "Town/Residents/Retail/tonka",
            "Town/Residents/Retail/vivian",
            "Town/Residents/Retail/wata",
            "Town/Residents/Retail/wedy",
            "Town/Residents/Retail/yoda",
            "Town/Residents/RouletteAttendant",
            "Town/Residents/SlotAttendant",
        };
        private const long PrefetchByteBudget = 32L << 20;
        private const float RetryDelay = 20f;

        private sealed class Info
        {
            internal int width, height, levels;
            internal FilterMode filter;
            internal TextureWrapMode wrap;
            internal bool mips, linear, dxt1; // dxt1: fully opaque texture stored as DXT1 (8 bytes/block), manifest column 8 = "1"
            internal long rawBytes;
        }

        private sealed class Entry
        {
            internal Texture2D texture;
            internal long bytes;
            internal int generation;
            internal bool legacyPinned;
            internal readonly HashSet<Object> owners = new();
        }

        private sealed class Runner : MonoBehaviour
        {
            private void Update() => Pump();
        }

        private static Dictionary<string, Info> _manifest;
        private static readonly Dictionary<string, Entry> Loaded = new(StringComparer.Ordinal);
        private static readonly Dictionary<string, byte[]> Prefetched = new(StringComparer.Ordinal);
        private static readonly LinkedList<string> PrefetchOrder = new();
        private static readonly List<string> Pending = new();
        private static string _backgroundPending;
        // One admitted local load at a time. Copying TextAsset.bytes gets its own frame,
        // just like copying a completed HTTP handler, and never shares a frame with upload.
        private static AsyncOperation _localRequest;
        private static string _localPath;
        private static bool _localBackground;
        private static int _localStartedFrame = -1, _localCopiedFrame = -1;
        private static readonly ProfilerMarker DownloadCopyMarker = new("Azure.Streaming.DownloadCopy");
        private static readonly ProfilerMarker LocalLoadMarker = new("Azure.Streaming.LocalLoad");
        private static readonly ProfilerMarker LocalCopyMarker = new("Azure.Streaming.LocalCopy");
        private static readonly ProfilerMarker UploadMarker = new("Azure.Streaming.Upload");
        private static readonly ProfilerMarker DecodeMarker = new("Azure.Streaming.DecodeStep");
        internal static long LocalCopiedBytes { get; private set; }
        internal static int LocalCopies { get; private set; }
        internal static int CancelledQueuedDecodes { get; private set; }
        // Value snapshot for an opt-in profiler capture; no per-frame logging or allocations.
        internal static (long textures, long compressed, long reserved, int queued, int localLoads) MemorySnapshot =>
            (_loadedBytes, _prefetchedBytes, _reservedWorkBytes, DecodeQueue.Count, _localPath == null ? 0 : 1);
        // Queue and cache keys identify the texture instance. Waiters keep the logical paths
        // used by rooms, portraits and other Ready subscribers.
        private static readonly Dictionary<string, HashSet<string>> Wanted = new(StringComparer.Ordinal);
        private static readonly Dictionary<string, UnityWebRequest> Inflight = new(StringComparer.Ordinal);
        private static readonly Dictionary<string, float> RetryAfter = new(StringComparer.Ordinal);
        // Only failures that still have a live, wanted consumer are exposed to the in-game retry UI.
        private static readonly HashSet<string> Failed = new(StringComparer.Ordinal);
        private static readonly HashSet<string> Retrying = new(StringComparer.Ordinal);
        private static readonly List<(string path, byte[] blob)> DecodeQueue = new();
        private static readonly List<string> Scratch = new();
        private static readonly List<Object> OwnerScratch = new();
        private static readonly HashSet<string> Decoding = new(StringComparer.Ordinal);
        private static readonly Dictionary<string, long> WorkReservations = new(StringComparer.Ordinal);
        private static readonly HashSet<string> LegacyWaiters = new(StringComparer.Ordinal);
        private static readonly Dictionary<string, HashSet<Object>> OwnerWaiters = new(StringComparer.Ordinal);
        private static readonly Dictionary<Object, HashSet<string>> OwnerKeys = new();
        private static long _reservedWorkBytes;
#if UNITY_WEBGL && !UNITY_EDITOR
        private static string _brotliPath;
        private static float _brotliDeadline;

        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void AzureHdBrotliStart(string url, byte[] input, int length, int expected);
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern int AzureHdBrotliStatus();
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern int AzureHdBrotliTake([System.Runtime.InteropServices.Out] byte[] output, int length);
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void AzureHdBrotliCancel();
#endif
        private static long _loadedBytes, _prefetchedBytes;
        private static int _imageWorkFrame = -1;
        private static readonly Dictionary<Object, long> PlainImageFootprints = new();
        private static long _plainImageBytes;
        internal static long PlainImageResidentBytes => _plainImageBytes;
        private static long ResidentImageBytes => _loadedBytes + _plainImageBytes;

        internal static void SetPlainImageFootprint(Object owner, long bytes)
        {
            if (!owner) return;
            if (PlainImageFootprints.Remove(owner, out long previous)) _plainImageBytes -= previous;
            if (bytes > 0) { PlainImageFootprints[owner] = bytes; _plainImageBytes += bytes; }
        }

        internal static bool TryClaimPlainImageWork(long expectedBytes)
        {
            if (LoadingWorkBudget.Covered && LoadingWorkBudget.RemainingMilliseconds < .5d) return false;
            if (_imageWorkFrame == Time.frameCount || _localStartedFrame == Time.frameCount || _localCopiedFrame == Time.frameCount) return false;
            EvictUnprotectedUntil(expectedBytes);
            if (ResidentImageBytes + _reservedWorkBytes + expectedBytes > Budget && _reservedWorkBytes > 0) return false;
            // One urgent image may exceed the budget when all live images are protected;
            // otherwise a visible dialogue could deadlock behind its own pinned art.
            _imageWorkFrame = Time.frameCount;
            return true;
        }
        private static Vector3 _focus;
        private static bool _hasFocus, _moving;
        private static float _focusUpdated, _nextUploadAt, _uploadDeferredAt = -1f;
        private static readonly Dictionary<string, Bounds> Locations = new(StringComparer.Ordinal);
        private static readonly HashSet<string> PriorityRoomKeys = new(StringComparer.Ordinal);

        // Updated by the controller; speculative downloads never create GPU textures.
        internal static void SetFocus(Vector3 position, bool moving, bool outdoors)
        {
            _focus = position; _moving = moving; _hasFocus = outdoors;
            _focusUpdated = Time.unscaledTime;
        }

        internal static bool NearFocus(Bounds bounds, float radius) =>
            _hasFocus && Time.unscaledTime - _focusUpdated < 2f && bounds.SqrDistance(_focus) <= radius * radius;

        internal static bool HasOutdoorFocus => _hasFocus && Time.unscaledTime - _focusUpdated < 2f;

        internal static void RegisterLocation(string path, Bounds bounds)
        {
            if (!Handles(path)) return;
            string key = CacheKey(path);
            if (Locations.TryGetValue(key, out var existing)) { existing.Encapsulate(bounds); bounds = existing; }
            Locations[key] = bounds;
        }

        internal static bool IsSlowStreamingFrame(float delta, int targetFps) => delta > (targetFps == 30 ? .05f : .025f);

        private static bool MovementActive => _moving && Time.unscaledTime - _focusUpdated < 2f;

        // Someone the player can see (or is about to) is still waiting for the redesigned art.
        private static bool ActorArtUrgent => StreamedArtWait.Pending(_focus, _hasFocus ? 24f : 1000f);

        private static bool ShouldDeferSpeculation =>
            MovementActive && IsSlowStreamingFrame(Time.unscaledDeltaTime, Application.targetFrameRate);
        private static int _generation;
        private static Runner _runner;
        private static bool? _supported;
        private static Dictionary<string, string> _aliases;
        private static Dictionary<string, string> _sharedKeys;
        private static UnityWebRequest _aliasRequest;
        private static float _aliasRetryAt;
        private static bool _aliasFailed;

        /// <summary>Raised on the main thread after a requested texture finished decoding.</summary>
        public static event Action<string> Ready;

        // Paths whose consumers re-read their art through AssetMode.ArtChanged once a blob has arrived (async mode only).
        private const string ResidentPrefix = "Town/Residents/", MonsterPrefix = "Monsters/HD/";
        private static readonly string[] ArtRefreshPrefixes =
            { ResidentPrefix, "Town/Minigames/", "Town/AuraBike/", "Town/Restaurant/", "Town/InteriorProps/" };
        public static bool IsArtRefreshPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            foreach (string prefix in ArtRefreshPrefixes) if (path.StartsWith(prefix, StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>True while anything is queued, downloading or waiting to be decoded.</summary>
        /// <summary>Something asked for now is still on its way (IsBusy also counts what is only being fetched ahead).</summary>
        internal static bool ForegroundBusy
        {
            get
            {
                if (Pending.Count > 0 || Decoding.Count > 0 || _localPath != null) return true;
                foreach (string key in Inflight.Keys) if (Wanted.ContainsKey(key)) return true;
                return false;
            }
        }

        // Fetching ahead leaves two places free for what the player is about to need.
        private static bool SpeculationHasRoom => !ForegroundBusy && Inflight.Count < Mathf.Max(1, Downloads - 2);

        public static bool IsBusy => Pending.Count > 0 || Inflight.Count > 0 || Decoding.Count > 0 || _localPath != null;

        /// <summary>True when a wanted texture failed and can be retried by the player.</summary>
        public static bool HasFailures => Failed.Count > 0 || _aliasFailed && Wanted.Count > 0;

        /// <summary>Retry wanted failures once. No automatic retry loop is started.</summary>
        public static void RetryFailedWanted()
        {
            bool retryAliases = _aliasFailed && Wanted.Count > 0;
            if (Failed.Count == 0 && !retryAliases) return;
            if (retryAliases)
            {
                _aliasFailed = false;
                _aliasRetryAt = 0f;
                EnsureRunner();
            }
            Scratch.Clear();
            foreach (string key in Failed)
                if (Wanted.TryGetValue(key, out var paths) && paths.Count > 0) Scratch.Add(key);
            foreach (string key in Scratch)
            {
                Failed.Remove(key);
                Retrying.Add(key);
                RetryAfter.Remove(key);
                if (!Inflight.ContainsKey(key) && !Decoding.Contains(key) && !Pending.Contains(key))
                {
                    string logicalPath = null;
                    if (Wanted.TryGetValue(key, out var paths))
                        foreach (string path in paths) { logicalPath = path; break; }
                    if (logicalPath != null) Request(logicalPath, urgent: true);
                }
            }
            Scratch.Clear();
        }

        public static bool Async => MobileProfile.Active || Application.platform == RuntimePlatform.WebGLPlayer || AsyncTest;

        // Read once per run: asking PlayerPrefs is a registry call on Windows, and every streamed surface asks.
        private static bool? s_asyncTest;
        private static bool AsyncTest => Application.isPlaying
            ? s_asyncTest ??= PlayerPrefs.GetInt("ad_stream_async", 0) == 1
            : PlayerPrefs.GetInt("ad_stream_async", 0) == 1;

        // In the tower the browser keeps less of the town's art: it stayed in memory for the whole climb. Whatever is on
        // screen is owned and never evicted. Computers with the installed game keep everything (no reload on return).
        internal static bool InTower { get; set; }
        private static long Budget => MobileProfile.Active ? (InTower ? 160L : 256L) << 20 :
            Application.platform == RuntimePlatform.WebGLPlayer ? (InTower ? 160L : 320L) << 20 : 3072L << 20;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState()
        {
            s_asyncTest = null;
            RetireLocalRequest();
            _releaseTrimPending = false; _lastOwnerPruneFrame = _lastReleaseTrimFrame = -1;
            OwnerPrunePasses = ReleaseTrimPasses = 0;
            PlainImageFootprints.Clear(); _plainImageBytes = 0; _imageWorkFrame = -1;
            _localStartedFrame = _localCopiedFrame = -1;
            LocalCopiedBytes = 0; LocalCopies = CancelledQueuedDecodes = 0;
            _manifest = null;
            Loaded.Clear();
            Prefetched.Clear();
            PrefetchOrder.Clear();
            Pending.Clear();
            _backgroundPending = null;
            Wanted.Clear();
            WorkReservations.Clear();
            LegacyWaiters.Clear();
            OwnerWaiters.Clear();
            OwnerKeys.Clear();
            OwnerScratch.Clear();
            _reservedWorkBytes = 0;
            foreach (var request in Inflight.Values) request.Dispose();
            Inflight.Clear();
            RetryAfter.Clear();
            Failed.Clear();
            Retrying.Clear();
            DecodeQueue.Clear();
            Decoding.Clear();
#if UNITY_WEBGL && !UNITY_EDITOR
            if (_brotliPath != null) AzureHdBrotliCancel();
            _brotliPath = null;
#endif
            _loadedBytes = _prefetchedBytes = 0;
            _generation = 0;
            Locations.Clear();
            PriorityRoomKeys.Clear();
            _hasFocus = _moving = false;
            _nextUploadAt = 0f;
            _uploadDeferredAt = -1f;
            _runner = null;
            _supported = null;
            _aliases = null;
            _sharedKeys = null;
            _aliasRequest?.Dispose();
            _aliasRequest = null;
            _aliasRetryAt = 0;
            _aliasFailed = false;
            _softJob = null;
            _softJobPath = null;
            _decodeBuffer = null;
            Ready = null;
        }

        // GPUs without S3TC (most phones in a browser) get the same blobs decoded in software
        // (DxtSoftwareDecoder), so the Redesigned art no longer falls back to Classic there.
        private static bool Supported => _supported ??= true;

        private static void EnsureManifest()
        {
            if (_manifest != null) return;
            _manifest = new Dictionary<string, Info>(StringComparer.Ordinal);
            var asset = Resources.Load<TextAsset>(ManifestResource);
            if (!asset) return;
            foreach (string raw in asset.text.Split('\n'))
            {
                string[] f = raw.TrimEnd('\r').Split('\t');
                if (f.Length < 7) continue;
                var info = new Info
                {
                    width = int.Parse(f[1]), height = int.Parse(f[2]), mips = f[3] == "1",
                    filter = (FilterMode)int.Parse(f[4]),
                    wrap = f[5] == "0" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                    linear = f[6] == "1",
                    dxt1 = f.Length > 7 && f[7] == "1"
                };
                SetMipLayout(info);
                _manifest[f[0]] = info;
            }
            Resources.UnloadAsset(asset);
        }

        private static void SetMipLayout(Info info)
        {
            info.rawBytes = 0;
            info.levels = info.mips ? Mathf.FloorToInt(Mathf.Log(Mathf.Max(info.width, info.height), 2f) + 1e-4f) + 1 : 1;
            for (int level = 0; level < info.levels; level++)
            {
                int w = Mathf.Max(1, info.width >> level), h = Mathf.Max(1, info.height >> level);
                info.rawBytes += (long)((w + 3) / 4) * ((h + 3) / 4) * (info.dxt1 ? 8 : 16);
            }
        }

        /// <summary>True when the path (relative to Resources/Reimagined, no extension) is streamed.</summary>
        public static bool Handles(string path)
        {
            if (string.IsNullOrEmpty(path) || !Supported) return false;
            EnsureManifest();
            return _manifest.ContainsKey(path);
        }

        public static bool IsLoaded(string path) => path != null && Loaded.TryGetValue(CacheKey(path), out var e) && e.texture;

        internal static bool HasTerminalFailure(string path)
        {
            string key = CacheKey(path);
            return Failed.Contains(key) && !Retrying.Contains(key) || _aliasFailed && !BaseGameBlobKeys.Contains(key);
        }

        internal static bool CanEvict(bool legacyPinned, int ownerCount) => !legacyPinned && ownerCount == 0;

        internal static bool ShouldExposeFailure(bool hasWantedConsumer) => hasWantedConsumer;

        internal static float StreamingRank(bool wanted, bool hasFocus, bool hasLocation, float distanceSquared)
        {
            float rank = wanted ? 0f : 1000000000f;
            if (hasFocus) rank += hasLocation ? Mathf.Min(99999999f, distanceSquared) : 99999999f;
            return rank;
        }

        private static float RequestRank(string key)
        {
            bool wanted = Wanted.ContainsKey(key);
            bool located = Locations.TryGetValue(key, out var bounds);
            float rank = StreamingRank(wanted, _hasFocus, located, bounds.SqrDistance(_focus));
            if (PriorityRoomKeys.Contains(key)) rank -= wanted ? 100000000f : 10000000f;
            // People and monsters are noticed before furniture and walls: first inside a room, and at half the distance outside.
            if (wanted && (key.StartsWith(ResidentPrefix, StringComparison.Ordinal) || key.StartsWith(MonsterPrefix, StringComparison.Ordinal)))
                rank = _hasFocus ? rank * .25f : rank - 150000000f;
            return rank;
        }

        internal static bool CanAdmitWork(long budget, long loaded, long reserved, long requested, long evictable, bool urgent)
        {
            if (requested <= 0) return false;
            long remaining = Math.Max(0, loaded - Math.Max(0, evictable));
            return remaining + reserved + requested <= budget || reserved == 0 && urgent;
        }

        /// <summary>The decoded texture, or null while it is still downloading (a request is started).</summary>
        public static Texture2D Get(string path) => GetInternal(path, owner: null, legacy: true);

        /// <summary>Gets a streamed texture leased to a Unity owner until ReleaseOwner is called.</summary>
        public static Texture2D GetForOwner(string path, Object owner)
        {
            if (!owner) return Get(path);
            if (path != null && path.StartsWith(ResidentPrefix, StringComparison.Ordinal) && owner is Component actor)
                RegisterLocation(path, new Bounds(actor.transform.position, Vector3.one * 4f));
            return GetInternal(path, owner, legacy: false);
        }

        private static Texture2D GetInternal(string path, Object owner, bool legacy)
        {
            if (!Handles(path)) return null;
#if UNITY_EDITOR
            // The build opens every scene, and the room previews (ExecuteAlways) would ask for art whose embedded
            // copies are staged away at that moment. Previews are never saved, so the captured art is enough.
            if (UnityEditor.BuildPipeline.isBuildingPlayer) return null;
#endif
            string key = CacheKey(path);
            if (Failed.Contains(key) && !Retrying.Contains(key))
            {
                if (legacy) LegacyWaiters.Add(key); else AddOwnerWaiter(key, owner);
                AddWaiter(key, path);
                return null;
            }
            if (Loaded.TryGetValue(key, out var entry))
            {
                if (entry.texture)
                {
                    entry.generation = _generation;
                    if (legacy) entry.legacyPinned = true;
                    else AcquireOwner(key, entry, owner);
                    return entry.texture;
                }
                _loadedBytes -= entry.bytes;
                Loaded.Remove(key);
            }
            if (legacy) LegacyWaiters.Add(key);
            else AddOwnerWaiter(key, owner);
            if (Decoding.Contains(key))
            {
                AddWaiter(key, path);
                return null;
            }
            if (!Async && BaseGameBlobKeys.Contains(key) && !Prefetched.ContainsKey(key))
            {
                byte[] embedded = ReadBaseGameBlob(key);
                if (embedded != null) StorePrefetched(key, embedded);
            }
            byte[] blob;
            if (Prefetched.TryGetValue(key, out blob))
            {
                if (Async) AddWaiter(key, path);
                if (Async && !TryReserveWork(key)) return null;
                DropPrefetched(key);
#if !UNITY_WEBGL || UNITY_EDITOR
                if (!Async && !NeedsWorker(blob))
                {
                    Texture2D decoded = DecodeTexture(key, blob);
                    if (decoded && Loaded.TryGetValue(key, out var synchronousEntry))
                    {
                        if (legacy) synchronousEntry.legacyPinned = true;
                    }
                    return decoded;
                }
#endif
                AddWaiter(key, path);
                EnqueueDecode(key, blob);
                return null;
            }
            if (RetryAfter.TryGetValue(key, out float retry) && Time.unscaledTime < retry) return null;
            if (!Async)
            {
                try { blob = File.ReadAllBytes(FilePath(BlobPath(key))); }
                catch (Exception exception)
                {
                    RetryAfter[key] = Time.unscaledTime + RetryDelay;
                    Debug.LogWarning($"Streamed texture '{path}' could not be read: {exception.Message}");
                    return null;
                }
                Texture2D decoded = DecodeTexture(key, blob);
                if (decoded && Loaded.TryGetValue(key, out var synchronousEntry))
                {
                    if (legacy) synchronousEntry.legacyPinned = true;
                }
                return decoded;
            }
            Request(path, urgent: true);
            return null;
        }

        /// <summary>Downloads a blob in the background (WebGL / async mode only) so a later Get is instant.</summary>
        public static void Prefetch(string path)
        {
            if (!Async || !Handles(path)) return;
            string key = CacheKey(path);
            if (Loaded.ContainsKey(key) || Prefetched.ContainsKey(key)) return;
            Request(path, urgent: false);
        }

        /// <summary>Admits one speculative download when ordinary streaming is idle.</summary>
        public static bool TryPrefetchInBackground(string path) => TryPrefetchInBackground(path, nearby: false);

        internal static bool TryPrefetchNearbyInBackground(string path) => TryPrefetchInBackground(path, nearby: true);

        private static bool TryPrefetchInBackground(string path, bool nearby)
        {
            // General speculation stays disabled on phones; the controller may anticipate the focused building.
            if (!Async || !Handles(path) || MobileProfile.Active && !nearby) return true;
            // Mobile anticipates only the focused building, retaining compressed bytes, not GPU textures.
            if (MobileProfile.Active && _manifest.TryGetValue(path, out var nearbyInfo) && nearbyInfo.rawBytes > (8L << 20)) return true;
            string key = CacheKey(path);
            if (HasRequestOrBlob(key)) return true;
            if (MobileProfile.Active && _prefetchedBytes >= (8L << 20)) return true;
            if (!SpeculationHasRoom || _backgroundPending != null || ShouldDeferSpeculation) return false;
            _backgroundPending = path;
            EnsureRunner();
            return true;
        }

        private static bool HasRequestOrBlob(string key) =>
            Loaded.ContainsKey(key) || Prefetched.ContainsKey(key) ||
            Inflight.ContainsKey(key) || Decoding.Contains(key) || Pending.Contains(key) || _localPath == key ||
            (RetryAfter.TryGetValue(key, out float retry) && Time.unscaledTime < retry);

        /// <summary>Move the destination's pending blobs ahead of any previous room's requests.</summary>
        public static void PrioritizeRoom(string roomPrefix, string activityPrefix)
        {
            if (!Async || !Supported) return;
            EnsureManifest();
            PriorityRoomKeys.Clear();
            // Drop only the queued speculation. In-flight work keeps its reservation and may have live consumers.
            if (_backgroundPending != null && !_backgroundPending.StartsWith(roomPrefix, StringComparison.Ordinal) &&
                (activityPrefix == null || !_backgroundPending.StartsWith(activityPrefix, StringComparison.Ordinal)))
                _backgroundPending = null;
            foreach (string path in _manifest.Keys)
            {
                if (!path.StartsWith(roomPrefix, StringComparison.Ordinal) &&
                    (activityPrefix == null || !path.StartsWith(activityPrefix, StringComparison.Ordinal))) continue;
                PriorityRoomKeys.Add(CacheKey(path));
            }
            var promoted = Pending.FindAll(PriorityRoomKeys.Contains);
            Pending.RemoveAll(PriorityRoomKeys.Contains);
            Pending.InsertRange(0, promoted);
        }

        /// <summary>Appends every streamed path that starts with the prefix (for throttled background prefetching).</summary>
        public static void CollectPaths(string prefix, List<string> into)
        {
            if (!Async || !Supported) return;
            EnsureManifest();
            foreach (string path in _manifest.Keys)
                if (path.StartsWith(prefix, StringComparison.Ordinal)) into.Add(path);
        }

        /// <summary>Called when an area is torn down; frees textures not used in the area that just ended.</summary>
        public static void BeginGeneration()
        {
            _generation++;
            Locations.Clear();
            PriorityRoomKeys.Clear();
            TrimLoadedToBudget();
        }

        private static bool _releaseTrimPending;
        private static int _lastOwnerPruneFrame = -1, _lastReleaseTrimFrame = -1;
        internal static int OwnerPrunePasses { get; private set; }
        internal static int ReleaseTrimPasses { get; private set; }

        private static void ScheduleReleaseTrim()
        {
            _releaseTrimPending = true;
            // Runner may not exist in an inactive fixture or after reset. Actual
            // runtime acquisitions create it; no hidden allocation on release.
        }

        private static void TrimLoadedToBudget(string preserveKey = null)
        {
            PruneDestroyedOwners(force: ResidentImageBytes > Budget);
            if (ResidentImageBytes <= Budget) return;
            Scratch.Clear();
            foreach (var pair in Loaded)
                if (pair.Key != preserveKey && !IsProtected(pair.Value)) Scratch.Add(pair.Key);
            Scratch.Sort((a, b) => Loaded[a].generation.CompareTo(Loaded[b].generation));
            foreach (string path in Scratch)
            {
                if (ResidentImageBytes <= Budget) break;
                if (!Loaded.TryGetValue(path, out var entry) || IsProtected(entry)) continue;
                if (entry.texture) Object.Destroy(entry.texture);
                _loadedBytes -= entry.bytes;
                Loaded.Remove(path);
            }
            Scratch.Clear();
        }

        private static void PruneDestroyedOwners(bool force = false)
        {
            // A forced pass accompanies memory admission/eviction, so objects
            // destroyed later in this same frame cannot keep a stale protection.
            if (!force && _lastOwnerPruneFrame == Time.frameCount) return;
            _lastOwnerPruneFrame = Time.frameCount;
            OwnerPrunePasses++;
            foreach (var pair in Loaded) pair.Value.owners.RemoveWhere(owner => !owner);
            Scratch.Clear();
            foreach (var pair in OwnerWaiters)
            {
                pair.Value.RemoveWhere(owner => !owner);
                if (pair.Value.Count == 0) Scratch.Add(pair.Key);
            }
            foreach (string key in Scratch) OwnerWaiters.Remove(key);
            Scratch.Clear();
            OwnerScratch.Clear();
            foreach (Object owner in OwnerKeys.Keys)
                if (!owner) OwnerScratch.Add(owner);
            foreach (Object owner in OwnerScratch)
                if (!owner) OwnerKeys.Remove(owner);
            OwnerScratch.Clear();
        }

        // These keys are owned by a cutscene. A shared decoded texture is retained for its other callers.
        // pinnedToo: also when it was asked for without an owner (preloads); the caller knows nobody draws it any more.
        internal static void ReleaseExclusive(string path, bool pinnedToo = false)
        {
            if (!Handles(path)) return;
            string key = CacheKey(path);
            if (key != path || (_sharedKeys != null && _sharedKeys.ContainsValue(key))) return;
            if (Loaded.TryGetValue(key, out var entry) &&
                (!IsProtected(entry) || pinnedToo && entry.owners.Count == 0) && Loaded.Remove(key))
            {
                _loadedBytes -= entry.bytes;
                if (entry.texture) Object.Destroy(entry.texture);
            }
            DropPrefetched(key);
            if (_backgroundPending == path) _backgroundPending = null;
            Pending.Remove(key);
            Wanted.Remove(key);
            Failed.Remove(key);
            Retrying.Remove(key);
            LegacyWaiters.Remove(key);
            OwnerWaiters.Remove(key);
            RetryAfter.Remove(key);
            if (Inflight.Remove(key, out var request))
            {
                request.Abort();
                request.Dispose();
            }
            bool wasDecoding = Decoding.Remove(key);
            if (_localPath == key) _localBackground = false;
            else ReleaseWork(key);
            if (!wasDecoding) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            if (_brotliPath == key)
            {
                AzureHdBrotliCancel();
                _brotliPath = null;
            }
#endif
            for (int i = DecodeQueue.Count - 1; i >= 0; i--)
                if (DecodeQueue[i].path == key) DecodeQueue.RemoveAt(i);
        }

        private static string FilePath(string path) =>
            Path.Combine(Application.streamingAssetsPath, Folder, path + Extension);

        private static string BlobPath(string path) =>
            _aliases != null && _aliases.TryGetValue(path, out string canonical) ? canonical : path;

        private static string CacheKey(string path) =>
            !BaseGameBlobKeys.Contains(path) && _sharedKeys != null && _sharedKeys.TryGetValue(path, out string canonical) ? canonical : path;

        private static bool CanShareTexture(string path, string canonical, Info info, Info target)
        {
            if (info.width != target.width || info.height != target.height || info.mips != target.mips ||
                info.dxt1 != target.dxt1 || info.linear != target.linear || info.filter != target.filter ||
                info.wrap != target.wrap || path.StartsWith("Monsters/", StringComparison.Ordinal) !=
                canonical.StartsWith("Monsters/", StringComparison.Ordinal)) return false;

            // Resident sprite views use the texture name to select their animation bank on a style change.
            bool resident = path.StartsWith(ResidentPrefix, StringComparison.Ordinal);
            return resident == canonical.StartsWith(ResidentPrefix, StringComparison.Ordinal) &&
                (!resident || path.AsSpan(path.LastIndexOf('/') + 1).SequenceEqual(
                    canonical.AsSpan(canonical.LastIndexOf('/') + 1)));
        }

        private static string Url(string file)
        {
            string root = Application.streamingAssetsPath.TrimEnd('/');
            string relative = Folder + "/" + file;
            return root.Contains("://") ? root + "/" + relative : new Uri(Path.Combine(root, relative)).AbsoluteUri;
        }

        private static bool EnsureAliases()
        {
            if (Application.platform != RuntimePlatform.WebGLPlayer || _aliases != null) return true;
            if (_aliasFailed) return false;
            if (_aliasRequest == null)
            {
                if (Time.unscaledTime < _aliasRetryAt) return false;
                _aliasRequest = UnityWebRequest.Get(Url(AliasFile));
                _aliasRequest.timeout = 20;
                _aliasRequest.SendWebRequest();
                return false;
            }
            if (!_aliasRequest.isDone) return false;

            using var request = _aliasRequest;
            _aliasRequest = null;
            if (request.result == UnityWebRequest.Result.Success && TryReadAliases(request.downloadHandler.text))
                return true;

            Debug.LogWarning($"HD texture aliases could not load: {request.error ?? "invalid table"}");
            _aliasFailed = true;
            return false;
        }

        private static bool TryReadAliases(string text)
        {
            string[] lines = text.Split('\n');
            if (lines[0].TrimEnd('\r') != AliasHeader) return false;
            var aliases = new Dictionary<string, string>(StringComparer.Ordinal);
            var reduced = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i].TrimEnd('\r');
                if (line.Length == 0) continue;
                string[] fields = line.Split('\t');
                if (fields.Length == 3 && fields[1] == "@size" && fields[2] == "512")
                {
                    if (!_manifest.TryGetValue(fields[0], out var info) || !CanReduce(info) ||
                        !reduced.Add(fields[0])) return false;
                    continue;
                }
                if (fields.Length != 2 || !_manifest.ContainsKey(fields[0]) ||
                    !_manifest.ContainsKey(fields[1]) || !aliases.TryAdd(fields[0], fields[1]))
                    return false;
            }
            foreach (var alias in aliases)
            {
                if (aliases.ContainsKey(alias.Value) || reduced.Contains(alias.Key)) return false;
                if (reduced.Contains(alias.Value) && !CanReduce(_manifest[alias.Key])) return false;
            }

            foreach (string path in reduced) Reduce(_manifest[path]);
            foreach (var alias in aliases)
                if (reduced.Contains(alias.Value)) Reduce(_manifest[alias.Key]);

            _aliases = aliases;
            _sharedKeys = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (path, canonical) in aliases)
                if (CanShareTexture(path, canonical, _manifest[path], _manifest[canonical]))
                    _sharedKeys.Add(path, canonical);

            // Requests can arrive while the WebGL alias table is downloading. Keep their
            // existing priority order while merging requests that now share an instance.
            var pending = Pending.ToArray();
            var waiters = new List<KeyValuePair<string, HashSet<string>>>(Wanted);
            var legacyWaiters = new List<string>(LegacyWaiters);
            var ownerWaiters = new List<KeyValuePair<string, HashSet<Object>>>(OwnerWaiters);
            Pending.Clear();
            Wanted.Clear();
            LegacyWaiters.Clear();
            OwnerWaiters.Clear();
            OwnerKeys.Clear();
            var queued = new HashSet<string>(StringComparer.Ordinal);
            foreach (string path in pending)
            {
                string key = CacheKey(path);
                if (queued.Add(key)) Pending.Add(key);
            }
            foreach (var waiter in waiters)
                foreach (string path in waiter.Value) AddWaiter(CacheKey(path), path);
            foreach (string key in legacyWaiters) LegacyWaiters.Add(CacheKey(key));
            foreach (var waiter in ownerWaiters)
                foreach (Object owner in waiter.Value) AddOwnerWaiter(CacheKey(waiter.Key), owner);
            var roomKeys = new List<string>(PriorityRoomKeys);
            PriorityRoomKeys.Clear();
            foreach (string key in roomKeys) PriorityRoomKeys.Add(CacheKey(key));
            return true;
        }

        private static bool CanReduce(Info info) =>
            info.width == 1024 && info.height == 1024 && info.mips && info.dxt1 &&
            info.filter == FilterMode.Trilinear;

        private static void Reduce(Info info)
        {
            info.width = info.height = 512;
            SetMipLayout(info);
        }

        private static void AddWaiter(string key, string path)
        {
            if (!Wanted.TryGetValue(key, out var paths))
                Wanted.Add(key, paths = new HashSet<string>(StringComparer.Ordinal));
            paths.Add(path);
        }

        private static void AddOwnerWaiter(string key, Object owner)
        {
            if (!owner) return;
            if (!OwnerWaiters.TryGetValue(key, out var owners)) OwnerWaiters.Add(key, owners = new HashSet<Object>());
            owners.Add(owner);
            if (!OwnerKeys.TryGetValue(owner, out var keys)) OwnerKeys.Add(owner, keys = new HashSet<string>(StringComparer.Ordinal));
            keys.Add(key);
        }

        private static void AcquireOwner(string key, Entry entry, Object owner)
        {
            if (!owner) return;
            AddOwnerWaiter(key, owner);
            entry.owners.Add(owner);
        }

        /// <summary>Releases all cache leases acquired with GetForOwner for this object.</summary>
        public static void ReleaseOwner(Object owner)
        {
            if (!owner) return;
            if (OwnerKeys.TryGetValue(owner, out var keys))
            {
                foreach (string key in keys)
                {
                    if (Loaded.TryGetValue(key, out var entry)) entry.owners.Remove(owner);
                    if (OwnerWaiters.TryGetValue(key, out var waiting))
                    {
                        waiting.Remove(owner);
                        if (waiting.Count == 0) OwnerWaiters.Remove(key);
                    }
                    CancelUnownedWait(key);
                }
                OwnerKeys.Remove(owner);
            }
            ScheduleReleaseTrim();
        }

        /// <summary>Releases one streamed texture lease after its renderer/material has detached it.</summary>
        public static void ReleaseOwnerPath(string path, Object owner)
        {
            if (!owner || string.IsNullOrEmpty(path) || !Handles(path)) return;
            string key = CacheKey(path);
            if (Loaded.TryGetValue(key, out var entry)) entry.owners.Remove(owner);
            if (OwnerWaiters.TryGetValue(key, out var waiting))
            {
                waiting.Remove(owner);
                if (waiting.Count == 0) OwnerWaiters.Remove(key);
            }
            if (OwnerKeys.TryGetValue(owner, out var keys))
            {
                keys.Remove(key);
                if (keys.Count == 0) OwnerKeys.Remove(owner);
            }
            CancelUnownedWait(key);
            ScheduleReleaseTrim();
        }

        private static void CancelUnownedWait(string key)
        {
            if (LegacyWaiters.Contains(key) || OwnerWaiters.TryGetValue(key, out var owners) && owners.Count > 0) return;
            Wanted.Remove(key);
            Failed.Remove(key);
            Retrying.Remove(key);
            Pending.Remove(key);
            // An already active worker keeps its reservation until it finishes. Queued
            // work has no worker/Texture2D yet and can be discarded immediately.
            for (int i = DecodeQueue.Count - 1; i >= 0; i--)
                if (DecodeQueue[i].path == key)
                {
                    DecodeQueue.RemoveAt(i);
                    Decoding.Remove(key);
                    ReleaseWork(key);
                    CancelledQueuedDecodes++;
                }
            if (_localPath == key) _localBackground = false; // finish loading, discard without copying
            if (Inflight.Remove(key, out var request))
            {
                request.Abort();
                request.Dispose();
                ReleaseWork(key);
            }
        }

        private static bool IsProtected(Entry entry) =>
            entry.owners.Count > 0 || entry.legacyPinned && entry.generation >= _generation - 1;
        // Preserve the pre-existing current/previous-area grace period for legacy callers.
        // Pinning every legacy Get forever would retain every encountered monster atlas.
        // Explicit owner leases override generation and are never evicted while held.

        internal static long EstimateWorkBytes(long rawBytes, bool dxt1, bool softwareDecode)
        {
            long temporaryOutput = rawBytes * (softwareDecode ? (dxt1 ? 8 : 4) : 1);
            // compressed download and raw decoded chain coexist during upload; software decode
            // additionally holds the RGBA result while raw bytes remain alive.
            return rawBytes + rawBytes + temporaryOutput;
        }

        private static long EstimateWorkBytes(string key)
        {
            if (!_manifest.TryGetValue(key, out var info)) return 0;
            // Estimate compressed payload + raw DXT buffer + temporary RGBA software output.
            // Compressed size has no manifest entry; rawBytes is a deliberately conservative proxy.
            return EstimateWorkBytes(info.rawBytes, info.dxt1, !DxtSoftwareDecoder.NativeSupport);
        }

        private static bool CanReserveWork(string key)
        {
            if (WorkReservations.ContainsKey(key)) return true;
            long requested = EstimateWorkBytes(key);
            if (requested <= 0) return false;
            long evictable = 0;
            foreach (var pair in Loaded)
                if (!IsProtected(pair.Value)) evictable += pair.Value.bytes;
            return CanAdmitWork(Budget, ResidentImageBytes, _reservedWorkBytes, requested, evictable, Wanted.ContainsKey(key));
        }

        private static bool TryReserveWork(string key)
        {
            if (WorkReservations.ContainsKey(key)) return true;
            long requested = EstimateWorkBytes(key);
            if (requested <= 0) return false;
            if (!CanReserveWork(key)) return false;
            EvictUnprotectedUntil(requested);
            if (ResidentImageBytes + _reservedWorkBytes + requested > Budget &&
                !(_reservedWorkBytes == 0 && Wanted.ContainsKey(key))) return false;
            WorkReservations[key] = requested;
            _reservedWorkBytes += requested;
            return true;
        }

        private static void EvictUnprotectedUntil(long additionalBytes)
        {
            if (ResidentImageBytes + _reservedWorkBytes + additionalBytes <= Budget) return;
            PruneDestroyedOwners(force: true);
            if (ResidentImageBytes + _reservedWorkBytes + additionalBytes <= Budget) return;
            Scratch.Clear();
            foreach (var pair in Loaded)
                if (!IsProtected(pair.Value)) Scratch.Add(pair.Key);
            Scratch.Sort((a, b) => Loaded[a].generation.CompareTo(Loaded[b].generation));
            foreach (string path in Scratch)
            {
                if (ResidentImageBytes + _reservedWorkBytes + additionalBytes <= Budget) break;
                if (!Loaded.TryGetValue(path, out var entry) || IsProtected(entry)) continue;
                if (entry.texture) Object.Destroy(entry.texture);
                _loadedBytes -= entry.bytes;
                Loaded.Remove(path);
                if (ResidentImageBytes + _reservedWorkBytes + additionalBytes <= Budget) break;
            }
            Scratch.Clear();
        }

        private static void ReleaseWork(string key)
        {
            if (!WorkReservations.Remove(key, out long bytes)) return;
            _reservedWorkBytes = Math.Max(0, _reservedWorkBytes - bytes);
        }

        private static void MarkFailure(string key, string reason)
        {
            RetryAfter[key] = Time.unscaledTime + RetryDelay;
            Retrying.Remove(key);
            if (Wanted.TryGetValue(key, out var paths) && ShouldExposeFailure(paths.Count > 0)) Failed.Add(key);
            Debug.LogWarning($"Streamed texture '{key}' failed: {reason}");
        }

        private static int NextDecodeIndex()
        {
            if (DecodeQueue.Count == 0) return -1;
            int selected = -1;
            float best = float.MaxValue;
            for (int i = 0; i < DecodeQueue.Count; i++)
            {
                string key = DecodeQueue[i].path;
                if (!CanReserveWork(key)) continue;
                float rank = RequestRank(key);
                if (rank >= best) continue;
                selected = i;
                best = rank;
            }
            return selected;
        }

        private static void Request(string path, bool urgent)
        {
            string key = CacheKey(path);
            if (Failed.Contains(key) && !Retrying.Contains(key)) return;
            if (RetryAfter.TryGetValue(key, out float retry) && Time.unscaledTime < retry) return;
            if (_backgroundPending != null && CacheKey(_backgroundPending) == key)
                _backgroundPending = null;
            if (urgent) AddWaiter(key, path);
            if (Decoding.Contains(key) || Inflight.ContainsKey(key) || _localPath == key) return;
            int index = Pending.IndexOf(key);
            if (index >= 0)
            {
                if (urgent && index > 0) { Pending.RemoveAt(index); Pending.Insert(0, key); }
                return;
            }
            if (urgent) Pending.Insert(0, key); else Pending.Add(key);
            EnsureRunner();
        }

        private static void EnsureRunner()
        {
            if (_runner) return;
            var go = new GameObject("Streamed textures") { hideFlags = HideFlags.HideAndDontSave };
            if (Application.isPlaying) Object.DontDestroyOnLoad(go);
            _runner = go.AddComponent<Runner>();
        }

        private static void Pump()
        {
            if (_releaseTrimPending && _lastReleaseTrimFrame != Time.frameCount)
            {
                _lastReleaseTrimFrame = Time.frameCount;
                _releaseTrimPending = false;
                ReleaseTrimPasses++;
                TrimLoadedToBudget();
            }
            bool covered = LoadingWorkBudget.Covered;
            // Restore IO priority even if a PNG already claimed this frame.
            if (_localRequest != null && !_localBackground) _localRequest.priority = covered ? 0 : -1;
            if (_imageWorkFrame == Time.frameCount || _localCopiedFrame == Time.frameCount) return;
            if (covered && LoadingWorkBudget.RemainingMilliseconds < .5d) return;
            bool copiedDownload = false;
            bool copiedLocal = CompleteLocalRequest();
            if (copiedLocal && (!covered || LoadingWorkBudget.RemainingMilliseconds < .5d)) return;
            // Local assets use the same rank/admission policy but never wait for aliases.
            if (_localPath == null && _localStartedFrame != Time.frameCount && Decoding.Count < 2)
            {
                int selected = NextPendingIndex(localOnly: true);
                int remote = _aliases != null ? NextPendingIndex(remoteOnly: true) : -1;
                if (selected >= 0 && remote >= 0 && RequestRank(Pending[remote]) < RequestRank(Pending[selected])) selected = -1;
                if (selected >= 0)
                {
                    string key = Pending[selected];
                    Pending.RemoveAt(selected);
                    StartDownload(key);
                    if (!covered || LoadingWorkBudget.RemainingMilliseconds < .5d) return;
                }
            }
            if (_localPath == null && _localStartedFrame != Time.frameCount && _backgroundPending != null &&
                !ShouldDeferSpeculation && Pending.Count == 0 && Decoding.Count == 0 && Inflight.Count == 0 &&
                BaseGameBlobKeys.Contains(_backgroundPending) && EmbeddedReady && CanReserveWork(_backgroundPending))
            {
                string key = _backgroundPending;
                _backgroundPending = null;
                StartDownload(key, background: true);
                return;
            }
            if ((Pending.Count > 0 || _backgroundPending != null) && !EnsureAliases())
            {
                PumpDecode();
                return;
            }
            while (Inflight.Count < Downloads && Pending.Count > 0 && Decoding.Count < Downloads)
            {
                int selected = NextPendingIndex(remoteOnly: true);
                if (selected < 0) break;
                string path = Pending[selected];
                Pending.RemoveAt(selected);
                StartDownload(path);
            }
            if (_backgroundPending != null && SpeculationHasRoom && !ShouldDeferSpeculation)
            {
                string key = CacheKey(_backgroundPending);
                if (!HasRequestOrBlob(key) && CanReserveWork(key))
                {
                    _backgroundPending = null;
                    StartDownload(key, background: true);
                }
            }
            if (Inflight.Count > 0 && !copiedLocal)
            {
                Scratch.Clear();
                foreach (var pair in Inflight) if (pair.Value.isDone) Scratch.Add(pair.Key);
                foreach (string path in Scratch)
                {
                    var request = Inflight[path];
                    Inflight.Remove(path);
                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        using var scope = DownloadCopyMarker.Auto();
                        byte[] blob = request.downloadHandler.data;
                        if (Wanted.ContainsKey(path)) EnqueueDecode(path, blob);
                        else { StorePrefetched(path, blob); ReleaseWork(path); }
                    }
                    else
                    {
                        MarkFailure(path, request.error);
                        ReleaseWork(path);
                    }
                    request.Dispose();
                    _imageWorkFrame = Time.frameCount;
                    copiedDownload = true;
                    break; // One completed download/copy per frame; leave other handlers intact.
                }
                Scratch.Clear();
            }
            if (!copiedDownload || covered && LoadingWorkBudget.RemainingMilliseconds >= .5d) PumpDecode();
            // In gameplay copy and upload stay on separate frames. Under an opaque
            // transition they may share the bounded clock; still at most one upload.
        }

        private static int NextPendingIndex(bool localOnly = false, bool remoteOnly = false)
        {
            int selected = -1;
            float best = float.MaxValue;
            for (int i = 0; i < Pending.Count; i++)
            {
                string key = Pending[i];
                bool local = BaseGameBlobKeys.Contains(key);
                if (localOnly && !local || remoteOnly && local || local && !EmbeddedReady) continue;
                if (!CanReserveWork(key)) continue;
                float rank = RequestRank(key);
                if (rank >= best) continue;
                best = rank; selected = i;
            }
            return selected;
        }

        // On the web the embedded art travels in the boot_shared pack. A request made before the pack arrives (the prologue
        // is asked for as soon as New game is pressed) waits for it: looking right away would count as a failed download.
        private static bool EmbeddedReady => WebDeferredResources.Ready(WebDeferredResources.Shared);

        private static byte[] ReadBaseGameBlob(string key)
        {
            if (!BaseGameBlobKeys.Contains(key)) return null;
            string resourcePath = "BaseGameData/" + key;
            var asset = WebDeferredResources.Load<TextAsset>(resourcePath) ?? Resources.Load<TextAsset>(resourcePath);
            if (!asset) return null;
            byte[] bytes = asset.bytes;
            Resources.UnloadAsset(asset);
            return bytes;
        }

        private static UnityEngine.Object LocalRequestAsset(AsyncOperation operation) =>
            operation is ResourceRequest resource ? resource.asset :
            operation is AssetBundleRequest bundle ? bundle.asset : null;

        private static void RetiredLocalCompleted(AsyncOperation operation)
        {
            var asset = LocalRequestAsset(operation);
            if (asset) Resources.UnloadAsset(asset);
        }

        private static void RetireLocalRequest()
        {
            if (_localRequest != null)
            {
                if (_localRequest.isDone) RetiredLocalCompleted(_localRequest);
                else _localRequest.completed += RetiredLocalCompleted;
            }
            _localRequest = null; _localPath = null; _localBackground = false;
        }

        private static bool CompleteLocalRequest()
        {
            if (_localPath == null || _localRequest == null || !_localRequest.isDone ||
                _localStartedFrame == Time.frameCount) return false;
            string path = _localPath;
            var asset = LocalRequestAsset(_localRequest) as TextAsset;
            bool wanted = Wanted.ContainsKey(path), background = _localBackground;
            _localRequest = null; _localPath = null; _localBackground = false;
            _localCopiedFrame = _imageWorkFrame = Time.frameCount;
            try
            {
                if (!wanted && !background) { ReleaseWork(path); return true; }
                if (!asset)
                {
                    MarkFailure(path, "Embedded atlas is missing");
                    ReleaseWork(path);
                    return true;
                }
                byte[] blob;
                using (LocalCopyMarker.Auto()) blob = asset.bytes;
                LocalCopiedBytes += blob.Length; LocalCopies++;
                if (wanted) EnqueueDecode(path, blob);
                else { StorePrefetched(path, blob); ReleaseWork(path); }
            }
            catch (Exception exception)
            {
                MarkFailure(path, exception.Message);
                ReleaseWork(path);
            }
            finally { if (asset) Resources.UnloadAsset(asset); }
            return true;
        }

        private static void StartDownload(string key, bool background = false)
        {
            if (BaseGameBlobKeys.Contains(key) && (!EmbeddedReady || _localPath != null || _localStartedFrame == Time.frameCount))
            {
                if (!background && !Pending.Contains(key)) Pending.Add(key);
                else if (background) _backgroundPending = key;
                return;
            }
            if (!TryReserveWork(key))
            {
                if (!background && !Pending.Contains(key)) Pending.Insert(0, key);
                return;
            }
            if (BaseGameBlobKeys.Contains(key))
            {
                using (LocalLoadMarker.Auto())
                {
                    string resourcePath = "BaseGameData/" + key;
                    _localRequest = WebDeferredResources.LoadAsync<TextAsset>(resourcePath) ??
                        (AsyncOperation)Resources.LoadAsync<TextAsset>(resourcePath);
                }
                _localRequest.priority = !background && LoadingWorkBudget.Covered ? 0 : -1;
                _localPath = key; _localBackground = background;
                _localStartedFrame = _imageWorkFrame = Time.frameCount;
                return;
            }
            var request = UnityWebRequest.Get(Url(BlobPath(key) + Extension));
            request.timeout = 90;
            var operation = request.SendWebRequest();
            if (background) operation.priority = -1;
            Inflight[key] = request;
        }

#if !UNITY_WEBGL || UNITY_EDITOR
        private static bool NeedsWorker(byte[] blob) =>
            blob.Length > 4 && blob[0] == 'A' && blob[1] == 'D' && ((blob[2] == 'B' && blob[3] == 'R') || (blob[2] == 'D' && blob[3] == 'X'));
#endif

        private static void EnqueueDecode(string path, byte[] blob)
        {
            if (!Decoding.Add(path)) return;
            DecodeQueue.Add((path, blob));
            EnsureRunner();
        }

        private static void PumpDecode()
        {
            using var marker = DecodeMarker.Auto();
            // Worker completion still allocates/copies/uploads on the main thread. Spread that work
            // while walking, without indefinitely delaying an asset that is already needed on screen.
            bool covered = LoadingWorkBudget.Covered;
            if (covered && LoadingWorkBudget.RemainingMilliseconds < .5d) return;
            if (!covered && Time.unscaledTime < _nextUploadAt) return;
            if (!covered && MovementActive && IsSlowStreamingFrame(Time.unscaledDeltaTime, Application.targetFrameRate) && !ActorArtUrgent)
            {
                if (_uploadDeferredAt < 0f) _uploadDeferredAt = Time.unscaledTime;
                if (Time.unscaledTime - _uploadDeferredAt < .5f) return;
            }
            _uploadDeferredAt = -1f;
            if (_softJob != null) _imageWorkFrame = Time.frameCount;
            if (StepSoftDecode()) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            if (_brotliPath != null)
            {
                int status = AzureHdBrotliStatus();
                if (status == 0 && Time.unscaledTime < _brotliDeadline) return;
                _imageWorkFrame = Time.frameCount;
                string finished = _brotliPath;
                _brotliPath = null;
                Texture2D texture = null;
                if (status == 1)
                {
                    int rawBytes = (int)_manifest[finished].rawBytes;
                    var raw = RentDecodeBuffer(rawBytes);
                    if (AzureHdBrotliTake(raw, rawBytes) == 1) texture = DecodeTexture(finished, raw, isRaw: true, sliced: true);
                    else DecodeFailed(finished, "HD texture worker returned an unexpected result");
                }
                else
                {
                    AzureHdBrotliCancel();
                    DecodeFailed(finished, "HD texture worker failed or timed out");
                }
                if (_softJobPath != finished) FinishDecode(finished, texture);
                _nextUploadAt = Time.unscaledTime + (covered ? 0f : MovementActive && !ActorArtUrgent ? .2f : .016f);
                return;
            }
#endif
            if (DecodeQueue.Count == 0) return;
            int index = NextDecodeIndex();
            if (index < 0) return;
            var (path, blob) = DecodeQueue[index];
            if (!TryReserveWork(path)) return;
            DecodeQueue.RemoveAt(index);
            _imageWorkFrame = Time.frameCount;
#if UNITY_WEBGL && !UNITY_EDITOR
            // The browser worker handles both gzip and the newer encodings. IL2CPP's native
            // GZipStream can trap when a gzip blob reaches it in a release WebGL player.
            _brotliPath = path;
            _brotliDeadline = Time.unscaledTime + 30f;
            AzureHdBrotliStart(Url("brotli-worker.js"), blob, blob.Length, (int)_manifest[path].rawBytes);
#else
            var decoded = DecodeTexture(path, blob, isRaw: false, sliced: true);
            if (_softJobPath != path) FinishDecode(path, decoded);
            _nextUploadAt = Time.unscaledTime + (covered ? 0f : MovementActive && !ActorArtUrgent ? .2f : .016f);
#endif
        }

        private static void FinishDecode(string path, Texture2D texture)
        {
            Decoding.Remove(path);
            ReleaseWork(path);
            if (!texture) return; // Keep Wanted so the player's manual retry can re-request it.
            Failed.Remove(path);
            Retrying.Remove(path);
            if (!Wanted.Remove(path, out var paths))
            {
                if (Loaded.TryGetValue(path, out var unused) && !IsProtected(unused) && Loaded.Remove(path))
                {
                    _loadedBytes -= unused.bytes;
                    if (unused.texture) Object.Destroy(unused.texture);
                }
                return;
            }
            foreach (string logicalPath in paths)
            {
                Ready?.Invoke(logicalPath);
            }
        }

        private static void DecodeFailed(string path, string reason)
        {
            MarkFailure(path, reason);
        }

        // Decompressed atlases are several MB each and live only until they are uploaded. A browser tab cannot
        // collect garbage in the middle of a frame, so fresh arrays made its heap grow for good: one is reused.
        private const int KeptDecodeBytes = 12 << 20; // the largest atlas is just under this
        private static byte[] _decodeBuffer;

        /// <summary>At least <paramref name="bytes"/> long; its previous contents are gone.</summary>
        private static byte[] RentDecodeBuffer(int bytes)
        {
            // The sliced software decode (phones) reads its buffer over several frames: never hand that one out.
            if (_softJob != null || bytes > KeptDecodeBytes) return new byte[bytes];
            if (_decodeBuffer == null || _decodeBuffer.Length < bytes) _decodeBuffer = new byte[bytes];
            return _decodeBuffer;
        }

        /// <summary>
        /// Memory warning or the game going to the background on a phone: gives back everything that is not on
        /// screen. Blobs fetched ahead are downloaded again (browser cache) when their area comes near.
        /// </summary>
        internal static void ReleaseIdleMemory()
        {
            while (PrefetchOrder.First != null) DropPrefetched(PrefetchOrder.First.Value);
            if (_softJob == null) _decodeBuffer = null;
            PruneDestroyedOwners(force: true);
            Scratch.Clear();
            foreach (var pair in Loaded)
                if (!IsProtected(pair.Value)) Scratch.Add(pair.Key);
            foreach (string path in Scratch)
            {
                if (!Loaded.Remove(path, out var entry)) continue;
                _loadedBytes -= entry.bytes;
                if (entry.texture) Object.Destroy(entry.texture);
            }
            Scratch.Clear();
        }

        private static Texture2D DecodeTexture(string path, byte[] blob) => DecodeTexture(path, blob, isRaw: false);

        private static Texture2D DecodeTexture(string path, byte[] blob, bool isRaw, bool sliced = false)
        {
            if (!_manifest.TryGetValue(path, out var info)) return null;
            try
            {
                var raw = blob;
                if (!isRaw)
                {
#if UNITY_WEBGL && !UNITY_EDITOR
                    DecodeFailed(path, "Compressed texture data must be decoded by the browser worker");
                    return null;
#else
                    int rawBytes = (int)info.rawBytes;
                    raw = RentDecodeBuffer(rawBytes);
                    using var gzip = new GZipStream(new MemoryStream(blob), CompressionMode.Decompress);
                    int offset = 0;
                    while (offset < rawBytes)
                    {
                        int read = gzip.Read(raw, offset, rawBytes - offset);
                        if (read <= 0) break;
                        offset += read;
                    }
                    if (offset != rawBytes) throw new InvalidDataException($"expected {rawBytes} bytes, got {offset}");
#endif
                }
                if (raw.Length < info.rawBytes) throw new InvalidDataException($"expected {info.rawBytes} bytes, got {raw.Length}");
                bool native = DxtSoftwareDecoder.NativeSupport;
                if (!native && sliced)
                {
                    // Phones: decode over several frames (PumpDecode steps it), register when done.
                    _softJob = new DxtSoftwareDecoder.Job(raw, info.width, info.height, info.levels, info.dxt1, info.linear,
                        path.EndsWith("_VariantMask", StringComparison.Ordinal) ? DxtSoftwareDecoder.UsedChannels(raw, info.rawBytes, info.dxt1) : 4);
                    _softJobPath = path;
                    return null;
                }
                var texture = native
                    ? new Texture2D(info.width, info.height, info.dxt1 ? TextureFormat.DXT1 : TextureFormat.DXT5, info.mips, info.linear)
                    : DxtSoftwareDecoder.Decode(raw, info.width, info.height, info.levels, info.dxt1, info.linear);
                if (native) texture.LoadRawTextureData(raw);
                return Register(path, info, texture, native);
            }
            catch (Exception exception)
            {
                DecodeFailed(path, exception.Message);
                return null;
            }
        }

        // Software decode in progress (phones), stepped by PumpDecode within a per-frame time budget.
        private static DxtSoftwareDecoder.Job _softJob;
        private static string _softJobPath;
        private const double SoftDecodeBudgetMs = 6.0;
        internal static double DecodeBudgetMilliseconds(float delta, bool moving, int targetFps)
        {
            float frameMs = 1000f / (targetFps >= 60 ? 60f : 30f);
            // delta includes vsync sleep: a frame at its target rate does not mean the CPU has no spare time.
            float cap = moving ? (targetFps >= 60 ? 1.5f : 2.5f) : (targetFps >= 60 ? 4f : (float)SoftDecodeBudgetMs);
            float overrun = Mathf.Max(0f, Mathf.Max(0f, delta) * 1000f - frameMs * 1.1f);
            return Mathf.Clamp(cap - overrun * .5f, .5f, cap);
        }

        /// <summary>Steps the sliced decode; true while it still owns the frame's upload slot.</summary>
        private static bool StepSoftDecode()
        {
            if (_softJob == null) return false;
            string path = _softJobPath;
            Texture2D texture = null;
            try
            {
                double remaining = LoadingWorkBudget.RemainingMilliseconds;
                double budget = LoadingWorkBudget.Covered ? remaining :
                    DecodeBudgetMilliseconds(Time.unscaledDeltaTime, MovementActive, Application.targetFrameRate);
                if (budget < .5d || !_softJob.Step(budget)) return true;
                texture = Register(path, _manifest[path], _softJob.Texture, native: false);
            }
            catch (Exception exception)
            {
                if (_softJob.Texture) UnityEngine.Object.Destroy(_softJob.Texture);
                DecodeFailed(path, exception.Message);
            }
            _softJob = null;
            _softJobPath = null;
            FinishDecode(path, texture);
            return true;
        }

        private static Texture2D Register(string path, Info info, Texture2D texture, bool native)
        {
            using var marker = UploadMarker.Auto();
            {
                // An ExecuteAlways preview can bind this texture while Unity opens a build scene.
                texture.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
                // Resident banks keep the plain bank name so name-based checks (HasHdResidentArt, atlas reuse) still match.
                texture.name = path.StartsWith(ResidentPrefix, StringComparison.Ordinal) ? path.Substring(path.LastIndexOf('/') + 1) : Folder + "/" + path;
                texture.filterMode = info.filter;
                texture.wrapMode = info.wrap;
                // Monster atlases are minified on screen; trilinear mips softened them. Bias toward the sharper level.
                texture.mipMapBias = path.StartsWith("Monsters/", StringComparison.Ordinal) ? -0.75f : 0f;
                texture.Apply(false, true);
                // Software-decoded RGBA32 costs 4x DXT5 (8x DXT1): count what the GPU really holds.
                int channels = texture.format switch { TextureFormat.R8 => 1, TextureFormat.RG16 => 2, _ => 4 };
                long bytes = native ? info.rawBytes : info.rawBytes * (info.dxt1 ? 2 : 1) * channels;
                var entry = new Entry { texture = texture, bytes = bytes, generation = _generation };
                entry.legacyPinned = LegacyWaiters.Remove(path);
                if (OwnerWaiters.Remove(path, out var owners))
                    foreach (Object owner in owners)
                        if (owner) entry.owners.Add(owner);
                Loaded[path] = entry;
                _loadedBytes += bytes;
                TrimLoadedToBudget(path);
                return texture;
            }
        }

        private static void StorePrefetched(string path, byte[] blob)
        {
            if (Loaded.ContainsKey(path) || Prefetched.ContainsKey(path)) return;
            long budget = MobileProfile.Active ? 8L << 20 : PrefetchByteBudget;
            if (blob.Length > budget) return;
            Prefetched[path] = blob;
            PrefetchOrder.AddLast(path);
            _prefetchedBytes += blob.Length;
            while (_prefetchedBytes > budget && PrefetchOrder.Count > 1)
                DropPrefetched(PrefetchOrder.First.Value);
        }

        private static void DropPrefetched(string path)
        {
            if (!Prefetched.TryGetValue(path, out var blob)) return;
            _prefetchedBytes -= blob.Length;
            Prefetched.Remove(path);
            PrefetchOrder.Remove(path);
        }
    }
}
