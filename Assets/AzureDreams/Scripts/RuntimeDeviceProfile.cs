using System.Runtime.InteropServices;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public static class RuntimeDeviceProfile
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int Azure_IsMobileDevice();
#endif
        public static bool IsMobile()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return Azure_IsMobileDevice() != 0;
#else
            // Device wrappers also honor the Editor Device Simulator shims.
            return UnityEngine.Device.Application.isMobilePlatform ||
                UnityEngine.Device.SystemInfo.deviceType == DeviceType.Handheld;
#endif
        }
    }
}
