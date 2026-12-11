using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private RetailTownResidentSpriteView _residentDialoguePose;

        // Remake-only poses translated from accepted portraits, not retail IDs.
        // Event-driven: no per-frame searches or allocations.
        private void ApplyResidentDialoguePose(Component npc, string portrait) // town NPCs and the tower-event Selfi
        {
            if (!AssetMode.IsReimagined || !npc || string.IsNullOrEmpty(portrait)) return;
            string clip = portrait switch
            {
                "Dialogue/Weedy_variant0_frame0" => "pose_hands_behind",
                "Dialogue/Weedy_variant1_frame0" or "Dialogue/Weedy_variant1_frame1" or
                    "Dialogue/Weedy_variant1_frame2" or "Dialogue/Weedy_variant1_frame3" => "pose_book",
                "Dialogue/MiyaRetail_variant0_frame0" or "Dialogue/MiyaRetail_variant1_frame0" => "pose_clasp",
                "Dialogue/MiyaRetail_variant2_frame0" or "Dialogue/MiyaRetail_variant3_frame0" => "pose_excited",
                "Dialogue/MiyaRetail_variant4_frame0" or "Dialogue/MiyaRetail_variant5_frame0" => "pose_bow",
                "Dialogue/Wreath_variant0_frame0" => "pose_polite",
                "Dialogue/Wreath_variant1_frame0" => "pose_hand_chest",
                "Dialogue/Wreath_variant2_frame0" or "Dialogue/WreathBrokenAmulet" => "pose_sad",
                "Dialogue/Vivian_variant0_frame0" or "Dialogue/Vivian_variant1_frame0" => "pose_hands_behind",
                "Dialogue/VivianRetail_variant2_frame0" or "Dialogue/VivianRetail_variant3_frame0" => "pose_cheeks",
                "Dialogue/VivianRetail_variant4_frame0" => "pose_dance",
                "Dialogue/PattyRetail_variant0_frame0" or "Dialogue/Patty_variant0_frame0" => "pose_hands_behind",
                "Dialogue/PattyRetail_variant1_frame0" or "Dialogue/Patty_variant1_frame0" or
                    "Dialogue/PattyRetail_variant2_frame0" or "Dialogue/Patty_variant2_frame0" => "pose_hand_hip",
                "Dialogue/PattyRetail_variant3_frame0" or "Dialogue/Patty_variant3_frame0" => "pose_cheeks",
                "Dialogue/SelfiRetail_variant0_frame0" or "Dialogue/SelfiRetail_variant1_frame0" or
                    "Dialogue/Selfi_variant0_frame0" or "Dialogue/Selfi_variant1_frame0" => "pose_hand_hip",
                "Dialogue/SelfiRetail_variant2_frame0" or "Dialogue/SelfiRetail_variant3_frame0" or
                    "Dialogue/Selfi_variant2_frame0" or "Dialogue/Selfi_variant3_frame0" => "pose_coy",
                "Dialogue/SelfiRetail_variant4_frame0" or "Dialogue/Selfi_variant4_frame0" => "pose_giggle",
                "Dialogue/FurRetail_variant0_frame0" => "pose_polite",
                "Dialogue/FurRetail_variant1_frame0" => "pose_candy",
                "Dialogue/FurRetail_variant2_frame0" => "pose_troubled",
                "Dialogue/FurRetail_variant3_frame0" => "pose_chin",
                "Dialogue/FurRetail_variant4_frame0" => "pose_heart",
                "Dialogue/Fur_variant0_frame0" => "pose_polite",
                "Dialogue/Fur_variant1_frame0" => "pose_candy",
                "Dialogue/Fur_variant2_frame0" => "pose_troubled",
                "Dialogue/Fur_variant3_frame0" => "pose_chin",
                "Dialogue/Fur_variant4_frame0" => "pose_heart",
                "Dialogue/CherrlRetail_variant0_frame0" => "pose_chappy",
                "Dialogue/CherrlRetail_variant1_frame0" => "pose_cheek",
                "Dialogue/CherrlRetail_variant7_frame0" => "pose_clasp",
                "Dialogue/CherrlRetail_variant8_frame0" => "pose_clasp",
                "Dialogue/Cherrl_variant0_frame0" => "pose_chappy",
                "Dialogue/Cherrl_variant1_frame0" => "pose_cheek",
                "Dialogue/Cherrl_variant7_frame0" => "pose_clasp",
                "Dialogue/Cherrl_variant8_frame0" => "pose_clasp",
                _ => null
            };
            if (clip == null) return;
            var view = npc.GetComponent<RetailTownResidentSpriteView>();
            if (view && view.PlayClip(clip)) _residentDialoguePose = view;
        }

        /// <summary>The portrait FindDialoguePortrait shows for ordinary talk, for the residents with pose clips.</summary>
        private static string DefaultTalkPortrait(string speaker) => speaker switch
        {
            "Mia" or "Miya" => MiaPortrait(0),
            "Vivian" => VivianPortrait(0),
            "Wreath" => WreathPortrait,
            "Weedy" => WeedyPortrait,
            "Patty" => PattyPortrait(0),
            "Selfi" => SelfiPortrait(0),
            "Fur" => FurPortrait(0),
            "Cherrl" => CherrlPortrait(0),
            _ => null
        };

        /// <summary>Back to walking/idle once no dialogue window is open (covers talks closed by any path).</summary>
        private void TickResidentDialoguePose()
        {
            if (_residentDialoguePose && !IsDialogueWindowActive) ResetResidentDialoguePose();
        }

        private void ResetResidentDialoguePose()
        {
            if (_residentDialoguePose) _residentDialoguePose.ResumeLocomotion();
            _residentDialoguePose = null;
        }
    }
}
