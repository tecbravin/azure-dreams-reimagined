using System.Runtime.InteropServices;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Phone behaviour: chosen frame rate, screen kept on, and town progress saved whenever the game goes to the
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
                Application.targetFrameRate = MobileControlPreferences.FrameRate; // 60 by default (owner, 2026-12-29); 30 in the options saves battery
                Screen.sleepTimeout = SleepTimeout.NeverSleep;
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            if (MobileProfile.Active) Azure_KeepScreenOn();
            Azure_SaveOnHide(gameObject.name); // desktop tabs benefit too (closing the tab)
#endif
            Application.lowMemory -= ReleaseIdleMemory;
            Application.lowMemory += ReleaseIdleMemory;
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) EnterBackground();
            if (MobileProfile.Active) AudioListener.pause = paused; // sound effects/videos stop in the background
        }

        /// <summary>
        /// The tab was hidden, closed, or the app switched away (also called from the page). Phones kill background
        /// apps by memory, so whatever is not on screen goes after the save.
        /// </summary>
        public void EnterBackground()
        {
            SaveForBackground();
            StopAmbientSound();
            if (MobileProfile.Active) ReleaseIdleMemory();
        }

        private void ReleaseIdleMemory()
        {
            StreamedTextures.ReleaseIdleMemory();
            MonsterPalettes.TrimUnreferenced();
            System.GC.Collect();
            UnloadAssetsForLowMemory();
        }

        /// <summary>
        /// Phones: collect while the screen is covered (area and floor changes) instead of letting it happen, as a
        /// hitch, during play. The old area has just been dropped, so the new one reuses its memory.
        /// </summary>
        private static void CollectGarbageBehindFade()
        {
            if (MobileProfile.Active && Application.isPlaying) System.GC.Collect();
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
