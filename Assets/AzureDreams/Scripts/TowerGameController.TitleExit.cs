using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private static bool TitleExitOnPlatform(RuntimePlatform platform) => platform == RuntimePlatform.WindowsPlayer;
        private static bool TitleExitAvailable => TitleExitOnPlatform(Application.platform);

        private static void ExitFromTitle()
        {
            if (TitleExitAvailable) Application.Quit();
        }
    }
}
