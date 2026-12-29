using UnityEngine;

namespace AzureDreamsReimagined
{
    public static class MobileControlPreferences
    {
        public static float Size => Mathf.Clamp(PlayerPrefs.GetFloat("ad_touch_size", 1f), .75f, 1.25f);
        public static float Opacity => Mathf.Clamp(PlayerPrefs.GetFloat("ad_touch_opacity", 1f), .25f, 1f);
        public static bool LeftHanded => PlayerPrefs.GetInt("ad_touch_left", 0) != 0;
        public static int FrameRate => PlayerPrefs.GetInt("ad_mobile_fps", 60) == 30 ? 30 : 60;
        public static void Save(float size, float opacity, bool left, int fps)
        {
            PlayerPrefs.SetFloat("ad_touch_size", Mathf.Clamp(size, .75f, 1.25f));
            PlayerPrefs.SetFloat("ad_touch_opacity", Mathf.Clamp(opacity, .25f, 1f));
            PlayerPrefs.SetInt("ad_touch_left", left ? 1 : 0);
            if (fps != FrameRate) PlayerPrefs.SetInt("ad_mobile_fps", fps == 60 ? 60 : 30); // only a real choice
            PlayerPrefs.Save();
            if (MobileProfile.Active) Application.targetFrameRate = fps == 60 ? 60 : 30;
        }
    }
}
