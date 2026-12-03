using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const string GuyPortrait = "Dialogue/Guy_variant0_frame0";
        private const string GuyStartledPortrait = "Dialogue/Guy_variant2_frame0";
        private const string GuyKneelingPortrait = "Dialogue/Guy_variant1_frame0";

        private Texture2D GuyDialoguePortrait(string path)
        {
            if (AssetMode.IsReimagined) return StreamPortrait(path);
            return StreamPortrait(path switch
            {
                GuyStartledPortrait => "Dialogue/Guy_variant1_frame0",
                GuyKneelingPortrait => "Dialogue/Guy_variant2_frame0",
                _ => path
            });
        }
    }
}
