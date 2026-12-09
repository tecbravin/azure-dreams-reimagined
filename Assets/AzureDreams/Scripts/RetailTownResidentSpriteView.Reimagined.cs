using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class RetailTownResidentSpriteView
    {
        // Native F_act_niko: TOWN.BIN initializer0x4c07c, slot11, tables0x800d6568/6570.
        // The overlay retains the48frame IDs and all native clips/ticks.
        private int _presentedDirection = 1;
        private string _residentArtPath;
        // Equipped Selfi: DUNGEON resource50, bank0x177d800, native idle33/walk18.
        // Patty: F_act_paty, TOWN.BIN initializer0x4d95c, slot8, tables0x800d6988/6990.
        // Vivian: F_act_vivian slot12, TOWN.BIN0x4f334, tables0x800d6f74/6f7c.
        // Fur/Cherrl/Mia/Ghosh: F_act banks retain their source metadata and native tables in the HD JSON.
        // Cherrl variants: TOWN.BIN initializers0x48964/489ac/489fc; native tables in each JSON.
        // Family native banks: Guy register0x49940; Wreath initializer0x49e8c; Weedy0x4fed8 (TOWN.BIN).
        // gy_kneel is a remake pose composed from gy cel43 for the prologue (no retail kneeling cel).
        // Native prologue children: register_person TOWN.BIN0x4eecc/0x4f134,96px recovered banks.
        // Master/Coppe: TOWN.BIN initializers0x4d6e0/0x49e44; native bank metadata retained.
        // Tonka/Pen: TOWN.BIN initializers0x4d800/0x4fd70; original21cels and native clips retained.
        // Jorda/Fon: TOWN.BIN initializers0x47ea8/0x49698; native tables remain in JSON.
        // Silver: F_act_silver TOWN.BIN0x4eaf0, tables0x800d6c4c/6c54; blue Grandpa art requested by owner.
        // Elders: F_act_gigi TOWN.BIN0x49740 and F_act_obasan0x4d314; native tables retained in JSON.
        internal static bool HasHdResidentArt(string bank) => bank is "pool_narder" or "niko" or "selfy_equipped" or "paty" or "vivian" or "far" or "cheril" or "mia" or "gosh" or "cheril_window" or "cheril_bed" or "cheril_recovery" or "gy" or "gy_kneel" or "rees" or "wedy" or "YoungNico" or "YoungKoh" or "gigi" or "obasan" or "silver" or "yoda" or "fon" or "mamonoya" or "koppe" or "bary" or "kimani" or "kimotouto" or "KimBig" or "KimLittle" or "tonka" or "pen" or "serohiki" or "aniki" or "ayasii" or "baba" or "bet" or "brten" or "dai" or "der" or "ethrk" or "ett" or "hal" or "hunter1" or "hunter2" or "hunter3" or "hunter4" or "hunter5" or "hush" or "kei" or "kicca" or "kiku" or "kyaku" or "mie" or "min" or "miru" or "nako" or "narder" or "neko" or "nerdia" or "nikotiti" or "nouhuko" or "obasan2" or "odori1" or "odori2" or "odori3" or "odori4" or "okami" or "otouto" or "oyaji" or "ozisan" or "pool_aniki" or "pool_baba" or "pool_bary" or "pool_cheril" or "pool_far" or "pool_gigi" or "pool_gosh" or "pool_hunter1" or "pool_kiku" or "pool_kimani" or "pool_kimotouto" or "pool_mia" or "pool_miru" or "pool_niko" or "pool_obasan" or "pool_otouto" or "pool_oyaji" or "pool_paty" or "pool_selfy" or "pool_slot83" or "pool_slot84" or "pool_vivian" or "ran" or "romi" or "roost" or "selfy" or "setumeiin" or "sinn" or "slot79" or "slot80" or "slot82" or "sun" or "wata" or "ArcadeBoy" or "ArcadeGirl" or "CasinoWoman" or "CasinoOldMan" or "CasinoLoser" or "CasinoGambler" or "RouletteAttendant" or "CasinoBroke" or "SlotAttendant";
        internal static string ResidentArtPath(string bank) => bank is "YoungNico" or "YoungKoh"
            ? "Town/Residents/Prologue/" + bank : bank is "KimBig" or "KimLittle" or "ArcadeBoy" or "ArcadeGirl" or "CasinoWoman" or "CasinoOldMan" or "CasinoLoser" or "CasinoGambler" or "RouletteAttendant" or "CasinoBroke" or "SlotAttendant"
            ? "Town/Residents/" + bank : HasHdResidentArt(bank)
            ? "Town/Residents/Retail/" + bank : null;
        private void OnEnable() { AssetMode.ArtChanged += ReloadResidentArt; StreamedTextures.Ready += OnResidentReady; }
        private void OnDisable() { AssetMode.ArtChanged -= ReloadResidentArt; StreamedTextures.Ready -= OnResidentReady; }
        private void OnResidentReady(string path) { if (!this || path == _residentArtPath) ReloadResidentArt(); }

        private void ResolveResidentArtAssets()
        {
            string path = _residentArtPath ??= _atlas ? ResidentArtPath(_atlas.name) : null;
            if (path == null) return;
            var atlas = AssetMode.Load<Texture2D>(path);
            var data = AssetMode.Load<TextAsset>(path);
            if (!atlas || !data) return;
            _atlas = atlas;
            _animationData = data;
        }

        private void ReloadResidentArt()
        {
            // A destroyed view whose OnDisable never ran (DestroyImmediate on an object that was never enabled by
            // Unity) must not keep receiving style events.
            if (!this) { AssetMode.ArtChanged -= ReloadResidentArt; StreamedTextures.Ready -= OnResidentReady; return; }
            string path = _residentArtPath;
            if (path == null || _frames == null) return;
            var atlas = AssetMode.Load<Texture2D>(path);
            var data = AssetMode.Load<TextAsset>(path);
            if (!atlas || !data || atlas == _atlas) return;
            int direction = _presentedDirection;
            string clip = _clip?.key;
            double ticks = _ticks;
            bool explicitClip = _explicitClip, moving = _moving;
            var material = _renderer ? _renderer.sharedMaterial : null;
            var rotation = _renderer ? _renderer.transform.rotation : Quaternion.identity;
            var properties = new MaterialPropertyBlock();
            if (_renderer) _renderer.GetPropertyBlock(properties);
            ConfigureArt(atlas, data, _pixelsPerUnit, path);
            if (!string.IsNullOrEmpty(clip)) SelectClip(clip);
            _ticks = ticks;
            _explicitClip = explicitClip;
            _moving = moving;
            if (_renderer)
            {
                if (material) _renderer.sharedMaterial = material;
                _renderer.SetPropertyBlock(properties);
                _renderer.transform.rotation = rotation;
                SetSeated(_seated);
                PresentFrame(Mathf.Clamp(direction, 0, _clip.directions.Length - 1));
            }
        }

        private static void ReleaseFieldObject(Object value)
        {
            if (!value) return;
            if (Application.isPlaying) Destroy(value);
            else DestroyImmediate(value);
        }
    }
}
