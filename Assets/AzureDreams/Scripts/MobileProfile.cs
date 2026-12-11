using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Cached "is this a phone/tablet" for per-frame and per-load decisions (the WebGL check is a
    /// JS call). Used to lighten the load on mobile: no supersampling, smaller fractal bake, no
    /// dialogue depth of field, 30 fps, a smaller decoded-texture budget and no screen sleep.
    /// </summary>
    public static class MobileProfile
    {
        private static bool? _active;
        public static bool Active => _active ??= RuntimeDeviceProfile.IsMobile();
    }
}
