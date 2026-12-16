using System.Runtime.InteropServices;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Phone behaviour: 30 fps, screen kept on, and town progress saved whenever the game goes to the
    /// background (app switch, tab hidden, page closed), since phones kill background apps/tabs.
    /// </summary>
    public sealed partial class TowerGameController
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void Azure_KeepScreenOn();
        [DllImport("__Internal")] private static extern void Azure_SaveOnHide(string gameObjectName);
#endif

        private float _lastBackgroundSave = -10f;

        private void ApplyMobileProfile()
        {
            if (MobileProfile.Active)
            {
                Application.targetFrameRate = MobileControlPreferences.FrameRate; // half the heat and battery of 60; the game logic is turn/tick based
                Screen.sleepTimeout = SleepTimeout.NeverSleep;
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            if (MobileProfile.Active) Azure_KeepScreenOn();
            Azure_SaveOnHide(gameObject.name); // desktop tabs benefit too (closing the tab)
#endif
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) SaveForBackground();
            if (MobileProfile.Active) AudioListener.pause = paused; // sound effects/videos stop in the background
        }

        /// <summary>
        /// Town progress only (the same save that buying, building or returning from the tower does).
        /// Skipped in the tower (runs are not saved mid-floor), on the title/prologue, and during a
        /// scene change, when the world is half-built. Also called from the page (Azure_SaveOnHide).
        /// </summary>
        public void SaveForBackground()
        {
            if (Time.unscaledTime - _lastBackgroundSave < 1f) return; // focus + pause + hide can fire together
            if (!_player || _area != Area.Town || _titlePage != TitlePage.Closed || _prologue != Prologue.Off ||
                HomecomingPlaying || _changingInterior) return;
            _lastBackgroundSave = Time.unscaledTime;
            PersistTownProgress();
            PlayerPrefs.Save();
        }
    }
}
