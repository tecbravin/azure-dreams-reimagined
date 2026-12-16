using System;
using UnityEngine;

namespace AzureDreamsReimagined
{
    // One live coverage probe; never infer an opaque screen from "input blocked".
    // Both PNG and atlas work share the same per-frame clock.
    internal static class LoadingWorkBudget
    {
        internal sealed class Registration : IDisposable
        {
            internal UnityEngine.Object Owner;
            internal Func<bool> Opaque;
            internal double Until;
            internal bool Expired;
            public void Dispose()
            {
                if (_current == this) _current = null;
                Owner = null; Opaque = null;
            }
        }
        private static Registration _current;
        private static int _workFrame = -1;
        private static double _deadline;
        internal static Registration Register(UnityEngine.Object owner, Func<bool> opaque)
        {
            _current?.Dispose();
            return _current = new Registration { Owner = owner, Opaque = opaque };
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            _current?.Dispose(); _workFrame = -1; _deadline = 0d;
        }
        internal static bool Covered
        {
            get
            {
                var r = _current;
                if (r == null) return false;
                if (!r.Owner) { r.Dispose(); return false; }
                if (!r.Opaque()) { r.Until = 0d; r.Expired = false; return false; }
                double now = Time.realtimeSinceStartupAsDouble;
                if (r.Until == 0d) r.Until = now + 30d;
                if (now >= r.Until) r.Expired = true;
                return !r.Expired;
            }
        }
        internal static double RemainingMilliseconds
        {
            get
            {
                if (!Covered) return 0d;
                double now = Time.realtimeSinceStartupAsDouble;
                if (_workFrame != Time.frameCount)
                {
                    _workFrame = Time.frameCount;
                    _deadline = now + (Application.targetFrameRate >= 60 ? .008d : .012d);
                }
                return Math.Max(0d, (_deadline - now) * 1000d);
            }
        }
    }
}
