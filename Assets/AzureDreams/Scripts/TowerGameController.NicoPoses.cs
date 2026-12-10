using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private RetailTownResidentSpriteView _nicoDialoguePose;

        // Remake-only gestures from HDBase/nico/new-poses; not retail animation IDs.
        // Child and swimsuit scenes retain their own sprites. Unsupported banks
        // simply reject PlayClip, keeping their existing presentation.
        private void ApplyNicoDialoguePose(NPCController npc, int expression)
        {
            if (!npc || !AssetMode.IsReimagined) return;
            string clip = expression switch
            {
                NicoNeutral => "pose_wave",
                NicoFlustered => "pose_shy",
                NicoCollecting => "pose_parcel",
                NicoCounting => "pose_think",
                NicoWorried => "pose_pout",
                NicoPlayful => "pose_playful",
                _ => null
            };
            if (clip == null) return;
            var view = npc.GetComponent<RetailTownResidentSpriteView>();
            if (view && view.PlayClip(clip)) _nicoDialoguePose = view;
        }

        private float _nicoWaitingPoseCheck;

        /// <summary>
        /// While Nico waits in the square for fountain donations she holds the collection box
        /// (pose_parcel, her portrait 2) until Koh talks to her; during the talk the portrait poses
        /// take over, and once the talk closes she holds the box again. Twice a second, so the HD
        /// bank arriving late or a style switch is picked up. Remake-only gesture.
        /// </summary>
        private void TickNicoWaitingPose()
        {
            if (Time.unscaledTime < _nicoWaitingPoseCheck) return;
            _nicoWaitingPoseCheck = Time.unscaledTime + .5f;
            if (_area != Area.Town || _interior || !AssetMode.IsReimagined) return;
            int stage = StoryStage("nico");
            if (stage is not (NicoFirstDonation or NicoSecondDonation)) return;
            var nico = FindStoryActor("nico");
            if (!nico || _storySpeaker == nico || _activeTownNpc == nico || _nicoDialoguePose) return;
            var view = nico.GetComponent<RetailTownResidentSpriteView>();
            if (!view || view.CurrentClip == "pose_parcel") return;
            view.PlayClip("pose_parcel"); // false on banks without the remake poses: nothing changes
        }

        private void ResetNicoDialoguePose()
        {
            if (_nicoDialoguePose) _nicoDialoguePose.ResumeLocomotion();
            _nicoDialoguePose = null;
        }
    }
}
