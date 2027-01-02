using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Original (retail) field sprites for town residents, recovered from TOWN.BIN by
    /// Tools/extract_retail_town_residents.py. Each bank is one native person slot
    /// (register_person 0x800C3050: slot, idle/walk tables, action tables) rendered with the
    /// CLUT offset its initializer stores in SpriteFrameState.clut. Atlases live in
    /// Resources/Town/Residents/Retail/&lt;bank&gt;.png + .json and are played by
    /// <see cref="RetailTownResidentSpriteView"/> with the original ticks.
    /// Excludes the seven heroines, Beldo, Koh and Kewne (they keep their own views).
    /// </summary>
    internal static class RetailResidentBanks
    {
        public const string Folder = "Town/Residents/Retail/";

        // Unity npc id -> native bank (F_act_* name; slot = F_act - 62 = dialogue speaker id).
        // Only identities confirmed by symbol name, scene speaker tables or visual match.
        // Gym Kims keep their scene-specific minigame clips via ApplyNativeMinigameResident.
        private static readonly Dictionary<string, string> Banks = new()
        {
            ["center_nada"] = "narder",
            ["center_hear"] = "kiku",
            ["center_jacof"] = "nouhuko",
            ["center_pop"] = "oyaji",
            ["center_uncle"] = "der",
            ["center_aunt"] = "obasan",
            ["center_aunt_2"] = "ran",
            ["library_keeper"] = "gigi",
            ["library_reader_woman"] = "narder",
            ["library_reader_man"] = "miru",
            ["rhodes_butler"] = "slot80",
            ["shin"] = "sinn",
            ["windmill_shin"] = "sinn",
            ["windmill_farmer"] = "nouhuko",
            ["temple_romi"] = "romi",
            ["temple_aunt"] = "obasan",
            ["temple_dai"] = "dai",
            ["temple_kicca"] = "kicca",
            ["library_dai"] = "dai",
            ["library_kicca"] = "kicca",
            ["library_hal"] = "hal",
            ["family_uncle"] = "ozisan", // speaker 46, TOWN.BIN 0x66C147
            ["nico"] = "niko",
            ["selfi"] = "selfy", // Civilian outfit in town; tower visitors explicitly equip her.
            ["patty"] = "paty",
            ["vivian"] = "vivian",
            ["vivian_walk"] = "vivian",
            ["mia"] = "mia",
            ["cherrl"] = "cheril",
            ["nadia"] = "nerdia",
            ["fur"] = "far",
            ["hal"] = "hal",
            ["hush"] = "hush",
            ["silver"] = "silver",
            ["race_host"] = "der",
            ["tonka"] = "tonka",
            ["barry"] = "bary",
            ["kim_big"] = "kimani",
            ["kim_little"] = "kimotouto",
            ["gym_barry"] = "bary",
            ["coppe"] = "koppe",
            ["bar_barten"] = "brten",
            ["okami"] = "okami",
            ["bet"] = "bet",
            ["race_bet"] = "bet",
            ["arcade_bet"] = "bet",
            ["bowling_gambler"] = "bet",
            ["carpenter_bet"] = "bet",
            // Arcade attendant: speaker 0x2B in the arcade scripts (TOWN.BIN 0x4B2059 / 0x4B4011) = person slot 43,
            // F_act_setumeiin ("explainer").
            ["arcade_attendant"] = "setumeiin",
            ["dar"] = "der",
            ["construction_pen"] = "pen",
            ["wookie"] = "wata",
            // Gym (speaker table TOWN.BIN 0x47159C: speaker id = person slot).
            ["gym_woman"] = "narder",
            ["gym_developer"] = "ayasii",
            ["gym_legs"] = "oyaji",
            ["gym_hunter"] = "hunter1",
            // Monster shop keeper (table 0x601750: mamonoya + hunters 1-3).
            ["master"] = "mamonoya",
            ["monster_shop_hunter_1"] = "hunter1",
            ["monster_shop_hunter_2"] = "hunter2",
            ["monster_shop_hunter_3"] = "hunter3",
            ["bar_hunter_1"] = "hunter1",
            ["bar_hunter_2"] = "hunter2",
            ["bar_hunter_3"] = "hunter3",
            // Racetrack lobby (table 0x4D1104: bet, kicca, silver, dai, setumeiin, horses).
            ["race_clerk"] = "kicca",
            ["race_husband"] = "dai",
            // Temple priest: appears with Koh's family in the prologue tables (0x3F55E0).
            ["jorda"] = "yoda",
            // Isaac (windmill): TOWN.BIN 0x2ADC20 tests Ftt_fkoya_isaku_scene00 flags for speaker 30.
            ["isaac"] = "ethrk",
            // Shiela (fortune teller): only speaker of her house overlay (0x62A408, slot 79,
            // beyond the F_act_* list); her text lives at 0x62C028.
            ["shiela"] = "slot79",
            // Chero, the travelling cellist (F_act_serohiki = "cello player", green outfit).
            ["chero"] = "serohiki",
            // Restored pool (TOWN.BIN overlay 0x51E000; swimsuit bodies from package 0x8B8000).
            ["pool_ghosh"] = "pool_gosh",
            ["pool_nico"] = "pool_niko",
            ["pool_selfi"] = "pool_selfy",
            ["pool_patty"] = "pool_paty",
            ["pool_fur"] = "pool_far",
            ["pool_cherrl"] = "pool_cheril",
            ["pool_swimmer_a"] = "pool_slot83",
            ["pool_swimmer_b"] = "pool_slot84",
            ["pool_girl"] = "pool_kiku",
            ["pool_kid"] = "pool_miru",
            ["pool_grandpa"] = "pool_gigi",
            ["pool_woman"] = "pool_narder", // Owner-requested pool-only HD outfit; native alias retains narder.
            ["pool_hunter"] = "pool_hunter1",
            ["pool_aunt"] = "pool_obasan",
            ["pool_man"] = "pool_oyaji",
            ["pool_grandma"] = "pool_baba",
            ["pool_barry"] = "pool_bary",
            ["pool_kim_big"] = "pool_kimani",
            ["pool_kim_little"] = "pool_kimotouto",
            ["pool_heckler_big"] = "pool_aniki",
            // Theater audience (speaker table TOWN.BIN 0x4A1574) and Vivian's backup dancers (slots 70-73).
            // Restaurant hunter: speaker 0x34 (slot 52) of his line at TOWN.BIN 0x569427.
            ["restaurant_hunter"] = "hunter1",
            ["theater_aniki"] = "aniki",
            ["theater_otouto"] = "otouto",
            ["theater_hunter"] = "hunter1",
            ["theater_romi"] = "romi",
            ["theater_mother"] = "narder",
            ["theater_kid_1"] = "miru",
            ["theater_kid_2"] = "kiku",
            ["theater_dancer_1"] = "odori1",
            // The original stage is Vivian, Mie, Kei, odori1 and odori2 (records at TOWN.BIN 0x4A2034).
            ["theater_dancer_2"] = "mie",
            ["theater_dancer_3"] = "kei",
            ["theater_dancer_4"] = "odori2",
            ["mie"] = "mie",
            ["kei"] = "kei",
            ["ett"] = "ett",
            // On the disc but never placed by the original (TowerGameController.ForgottenResidents.cs).
            ["extra_casino_bunny"] = "slot81",
            ["extra_clinic_aunt"] = "obasan",
            ["extra_stall_aunt"] = "obasan",
            ["extra_clinic_hunter"] = "hunter4",
            ["extra_smith_hunter"] = "hunter4",
            ["extra_fountain_baba"] = "baba",
            ["theater_baba"] = "baba",
            ["extra_stall_customer"] = "kyaku",
            ["extra_arcade_customer"] = "kyaku",
            ["extra_bowling_customer"] = "kyaku",
            ["pool_heckler_little"] = "pool_otouto",
            ["nico_dad"] = "nikotiti",
            ["grandpa"] = "gigi",
            ["aunt"] = "obasan",
            ["guy"] = "gy",
            ["wreath"] = "rees",
            ["weedy"] = "wedy",
            ["cat"] = "neko",
        };

        internal static string BankFor(string npcId)
        {
            if (string.IsNullOrEmpty(npcId)) return null;
            if (Banks.TryGetValue(npcId, out var bank)) return bank;
            // Story variants of Fon and Ghosh ("construction_fon", "vivian_walk_ghosh", ...).
            if (npcId == "fon" || npcId.EndsWith("_fon")) return "fon";
            if (npcId == "ghosh" || npcId.StartsWith("ghosh_") || npcId.EndsWith("_ghosh") ||
                npcId.Contains("_ghosh_")) return "gosh";
            return null;
        }

        /// <summary>Replaces any reconstructed/captured body with the retail field sprite.</summary>
        internal static bool Apply(GameObject instance, string npcId)
        {
            if (!instance) return false;
            string bank = BankFor(npcId);
            // "cheril" (F_act_cheril) is the nurse outfit (white cap, apron).  Cherrl only
            // wears it after she decides to become a nurse (Fp_cheriru_kangofu 4605, set when
            // the route reaches the nurse debut, stage 10); before that, or on the other
            // ending, she keeps her own clothes: holding Chappy, or the shawl while the toy
            // is gone.
            if (npcId == "cherrl" && !CherrlWearsNurseOutfit())
                bank = TownSaveVariables.GetBool("town.story.cherrl.toyThrown") &&
                    !TownSaveVariables.GetBool("town.story.cherrl.toyReturned") ? "cheril_window" : "cheril_bed";
            if (bank == null) return false;
            return ApplyBank(instance, bank);
        }

        private const int CherrlNurseDebutStage = 10;
        private const int CherrlNurseFlag = 4605; // Fp_cheriru_kangofu

        internal static bool CherrlWearsNurseOutfit()
        {
            int stage = TownSaveVariables.GetInt("town.story.cherrl.stage");
            // Stages13/14 are the home/mascot branch, not later nursing stages.
            // Also repair presentation in older saves carrying a stale nursing flag.
            return (stage is >= CherrlNurseDebutStage and <= 12 || stage == 100) &&
                TownRetailScriptFlags.CreatePersistent().IsFlagSet(CherrlNurseFlag);
        }

        internal static bool ApplyBank(GameObject instance, string bank)
        {
            if (!instance || string.IsNullOrEmpty(bank)) return false;
            string path = Folder + bank;
            var retail = instance.GetComponent<RetailTownResidentSpriteView>();
            if (!retail) retail = instance.AddComponent<RetailTownResidentSpriteView>();
            var atlas = AssetMode.LoadForOwner<Texture2D>(path, retail);
            var data = AssetMode.LoadForOwner<TextAsset>(path, retail);
            if (!atlas || !data) return false;
            if (retail && retail.UsesArt(atlas, data, path)) return true;
            if (!RetailTownResidentSpriteView.HasHdResidentArt(bank) || !AssetMode.IsReimagined) atlas.filterMode = FilterMode.Point;

            // Remove every competing presentation before the retail view creates its child.
            foreach(var view in instance.GetComponentsInChildren<MonsterTurnSpriteView>(true)) view.enabled=false;
            foreach (var view in instance.GetComponentsInChildren<NicoSpriteView>(true)) { view.enabled=false; RemovePresentation(view); }
            foreach (var view in instance.GetComponentsInChildren<OriginalTownSpriteView>(true)) RemovePresentation(view);
            foreach (var view in instance.GetComponentsInChildren<RacetrackResidentSpriteView>(true)) RemovePresentation(view);
            foreach (var view in instance.GetComponentsInChildren<SilverSpriteView>(true)) RemovePresentation(view);
            foreach (var view in instance.GetComponentsInChildren<TownCharacterSpriteView>(true)) RemovePresentation(view);
            foreach (var view in instance.GetComponentsInChildren<TownHumanoidView>(true)) RemovePresentation(view);
            foreach (var view in instance.GetComponentsInChildren<WeedyIdleAnimation>(true)) RemovePresentation(view);
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;

            if (!retail) retail = instance.AddComponent<RetailTownResidentSpriteView>();
            // Some residents are configured before ActorSpriteDepth.Awake creates their shadow.
            bool deepShadow = AssetMode.IsReimagined && bank is ("nerdia" or "okami" or "obasan2");
            bool paintedLighting = deepShadow || bank is "hunter1" or "hunter2" or "hunter3" or "hunter4" or "hunter5"
                or "pool_hunter1" or "obasan" or "obasan2" or "pool_obasan";
            if (paintedLighting)
            {
                if (!instance.TryGetComponent<Rendering.ActorSpriteDepth>(out _))
                    instance.AddComponent<Rendering.ActorSpriteDepth>();
                if (!instance.TryGetComponent<Rendering.ActorGroundShadow>(out _))
                    instance.AddComponent<Rendering.ActorGroundShadow>();
            }
            retail.ConfigureArt(atlas, data, RetailTownResidentSpriteView.TownPixelsPerUnit, path);
            if (instance.TryGetComponent<Rendering.ActorSpriteDepth>(out var depth))
            {
                depth.StrongFaceFill = deepShadow;
                depth.SoftenFaceShadows = deepShadow || bank is "cheril_bed" or "cheril_window" or "cheril_recovery" or "nerdia" or "pool_obasan";
                depth.IgnoreCloudShadow = paintedLighting || depth.SoftenFaceShadows ||
                    bank is "cheril" or "pool_cheril" or "pool_gigi" or "pool_baba";
            }
            if (instance.TryGetComponent<ActorLocomotionView>(out var locomotion))
                locomotion.UseRetailTownSprite(retail);
            return true;
        }

        private static void RemovePresentation(Object view)
        {
            if (Application.isPlaying) Object.Destroy(view);
            else Object.DestroyImmediate(view);
        }
    }
}
