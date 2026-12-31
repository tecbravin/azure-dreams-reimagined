using UnityEngine;

namespace AzureDreamsReimagined.URP
{
    /// <summary>
    /// Keeps 60 fps on slow graphics chips by averaging fewer samples per pixel (UrpRenderScale). The visible pixel
    /// grid never changes; edges only get a little less smooth, and the smaller scene buffers also free video memory.
    /// A step that does not make the game faster (the processor or the screen is the limit) is undone.
    /// </summary>
    internal static class AdaptiveSupersampling
    {
        internal const int MaxRelief = 2;
        private const float WindowSeconds = 1.5f, SettleSeconds = 0.6f, FirstRetry = 45f, LongestRetry = 600f;
        private const float SlowShare = 0.35f;      // of the frames in a window
        private const float WorthwhileGain = 0.92f; // average frame time after / before

        private static int _relief, _frame, _slowWindows, _judgedFrom, _long;
        private static bool _judging;
        private static float _elapsed, _sum, _settle, _before, _calm, _blocked, _retry = FirstRetry;
        private static int _count, _slow;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void Reset()
        {
            _relief = _slowWindows = _count = _slow = _long = 0;
            _frame = -1;
            _judging = false;
            _elapsed = _sum = _before = _calm = _blocked = 0f;
            _settle = 5f; // the first seconds compile shaders and load the title
            _retry = FirstRetry;
        }

        /// <summary>Once per frame: how many steps of supersampling to give up now (0 to 2).</summary>
        internal static int Update(bool sceneHidden = false)
        {
            if (_frame == Time.frameCount) return _relief;
            _frame = Time.frameCount;
            // Nothing of the scene is drawn: these frames say nothing about its cost.
            if (Application.isFocused && !sceneHidden) Sample(Time.unscaledDeltaTime, Application.targetFrameRate);
            return _relief;
        }

        internal static int Sample(float delta, int targetFrameRate)
        {
            // A few long frames are loading, not the picture's cost; many in a row are a very slow computer.
            if (delta <= 0f || delta > 1f) return _relief;
            _long = delta > 0.12f ? _long + 1 : 0;
            if (_long is > 0 and < 6) return _relief;
            _blocked = Mathf.Max(0f, _blocked - delta);
            if (_settle > 0f) { _settle -= delta; return _relief; }
            float goal = 1f / (targetFrameRate > 0 && targetFrameRate < 60 ? targetFrameRate : 60);
            _elapsed += delta; _sum += delta; _count++;
            if (delta > goal * 1.12f) _slow++;
            if (_elapsed < WindowSeconds) return _relief;

            float average = _sum / _count;
            bool slow = _slow > _count * SlowShare;
            _elapsed = _sum = 0f; _count = _slow = 0;
            if (_judging)
            {
                _judging = false;
                if (slow && average > _before * WorthwhileGain)
                {
                    // A 60 Hz screen rounds the frame time up, which can hide the gain of the first step.
                    if (_relief < MaxRelief)
                    {
                        _judging = true;
                        Change(1);
                        return _relief;
                    }
                    Change(_judgedFrom - _relief);
                    _blocked = _retry; // something else is the limit: leave the picture alone for a while
                    _retry = Mathf.Min(_retry * 2f, LongestRetry);
                    return _relief;
                }
            }
            if (slow)
            {
                _calm = 0f;
                if (++_slowWindows < 2 || _blocked > 0f || _relief >= MaxRelief) return _relief;
                _before = average;
                _judgedFrom = _relief;
                _judging = true;
                Change(1);
                return _relief;
            }
            _slowWindows = 0;
            // Steady again: try the full smoothing back, less and less often if it keeps failing.
            if (_relief == 0 || (_calm += WindowSeconds) < _retry) return _relief;
            _retry = Mathf.Min(_retry * 2f, LongestRetry);
            Change(-1);
            return _relief;
        }

        private static void Change(int step)
        {
            _relief = Mathf.Clamp(_relief + step, 0, MaxRelief);
            _settle = SettleSeconds; // new buffers
            _slowWindows = 0;
            _calm = 0f;
        }
    }
}
