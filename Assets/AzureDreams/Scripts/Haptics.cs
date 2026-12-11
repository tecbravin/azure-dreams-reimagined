using System.Runtime.InteropServices;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Short vibrations on phones (browser Vibration API; Android browsers, iOS Safari has none).
    /// Used for Koh taking damage, critical hits, level ups and the touch buttons. No-op elsewhere.
    /// </summary>
    public static class Haptics
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void Azure_Vibrate(int milliseconds);
#endif
        public static void Pulse(int milliseconds)
        {
            if (!MobileProfile.Active || milliseconds <= 0) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            Azure_Vibrate(milliseconds);
#elif UNITY_ANDROID || UNITY_IOS
            if (milliseconds >= 30) Handheld.Vibrate(); // the only native call; too long for button taps
#endif
        }
    }
}
