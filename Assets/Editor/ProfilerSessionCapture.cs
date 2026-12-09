// Temporary diagnostic: while EditorPrefs "AD.ProfilerCapture" is set, aggregates every recorded
// main-thread Profiler frame of a Play session into Validation/ProfilerCapture/session-*.json.
// Reads frames from the Profiler window history incrementally, so long sessions are covered.
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

namespace AzureDreamsReimagined.Editor
{
    [InitializeOnLoad]
    internal static class ProfilerSessionCapture
    {
        private const string Flag = "AD.ProfilerCapture";
        // Deep mode: every script method becomes a sample, so a blocking load shows which game method made it.
        private const string DeepFlag = "AD.ProfilerCapture.Deep";
        private static bool Deep => EditorPrefs.GetBool(DeepFlag, false);
        private static readonly string[] BlockingSamples =
            { "Loading.LockPersistentManager", "AsyncReadManager.SyncRequest", "Semaphore.WaitForSignal", "Loading.ReadObject", "GC.Collect" };
        private sealed class Blocker { public double Total, Max; public int Count; public string Area; }
        private static readonly Dictionary<string, Blocker> Blockers = new();
        private sealed class Stat { public double Self, Total, Gc, MaxSelf; public long Calls; public int Frames; }
        private sealed class Spike { public int Frame; public float Ms, PlayerMs; public string Area; public List<string> Top; }

        private static readonly Dictionary<string, Stat> Stats = new();
        private static readonly Dictionary<string, Stat> Paths = new();
        private static readonly Dictionary<string, List<float>> AreaFrames = new();
        private static readonly List<Spike> Spikes = new();
        private static readonly List<float> FrameMs = new(), PlayerMs = new();
        private static readonly List<int> Children = new();
        private static int _next = -1;
        private static double _gcTotal;
        private static int _gcFrames;
        private static double _lastWrite;

        static ProfilerSessionCapture()
        {
            if (!EditorPrefs.GetBool(Flag, false)) return;
            // Deep profiling needs a script reload to instrument methods: set it while the Editor is stopped,
            // so the domain reload of entering Play applies it.
            if (!EditorApplication.isPlayingOrWillChangePlaymode) ProfilerDriver.deepProfiling = Deep;
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode)
                {
                    ProfilerDriver.ClearAllFrames();
                    ProfilerDriver.profileEditor = false;
                    ProfilerDriver.enabled = true;
                    _next = -1;
                }
                else if (state == PlayModeStateChange.ExitingPlayMode) { Drain(); Write(); }
            };
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying || !ProfilerDriver.enabled) return;
            Drain();
            if (EditorApplication.timeSinceStartup - _lastWrite > 20) Write();
        }

        private static void Drain()
        {
            int first = ProfilerDriver.firstFrameIndex, last = ProfilerDriver.lastFrameIndex;
            if (last < 0) return;
            if (_next < first) _next = first;
            // Leave the newest frame alone: it may still be receiving samples.
            for (int budget = 0; _next < last && budget < 60; _next++, budget++) Process(_next);
        }

        private static string _area = "?";
        private static double _areaCheck;

        private static string CurrentArea()
        {
            if (EditorApplication.timeSinceStartup - _areaCheck < 0.5) return _area;
            _areaCheck = EditorApplication.timeSinceStartup;
            var controller = Object.FindAnyObjectByType<TowerGameController>();
            if (!controller) return _area = "none";
            var t = typeof(TowerGameController);
            const System.Reflection.BindingFlags f = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            string area = t.GetField("_area", f)?.GetValue(controller)?.ToString() ?? "?";
            string title = t.GetField("_titlePage", f)?.GetValue(controller)?.ToString() ?? "";
            bool interior = t.GetField("_interior", f)?.GetValue(controller) is Object o && o;
            if (title != "" && title != "Closed") return _area = "Title";
            return _area = interior ? area + "/Interior" : area;
        }

        private static void Process(int frame)
        {
            using var view = ProfilerDriver.GetHierarchyFrameDataView(frame, 0,
                HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnSelfTime, false);
            if (view == null || !view.valid) return;
            float frameMs = view.frameTimeMs;
            float player = 0f;
            var top = new List<(float self, string path)>();
            var seen = new HashSet<string>();
            double gcFrame = 0;
            void Walk(int id, string path, int depth)
            {
                string name = view.GetItemName(id);
                string p = depth <= 3 ? (path.Length == 0 ? name : path + "/" + name) : path;
                float self = view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnSelfTime);
                float total = view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnTotalTime);
                float gc = view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnGcMemory);
                float calls = view.GetItemColumnDataAsFloat(id, HierarchyFrameDataView.columnCalls);
                if (depth == 1 && name == "PlayerLoop") player = total;
                if (!Stats.TryGetValue(name, out var s)) Stats[name] = s = new Stat();
                s.Self += self; s.Gc += gc; s.Calls += (long)calls; if (self > s.MaxSelf) s.MaxSelf = self;
                if (seen.Add(name)) { s.Total += total; s.Frames++; }
                if (depth <= 3)
                {
                    if (!Paths.TryGetValue(p, out var ps)) Paths[p] = ps = new Stat();
                    ps.Total += total; ps.Frames++; if (total > ps.MaxSelf) ps.MaxSelf = total; ps.Gc += gc;
                }
                gcFrame += gc;
                string full = path.Length == 0 ? name : path + "/" + name;
                if (self > 0.3f) top.Add((self, full));
                if (self > 1.5f && System.Array.IndexOf(BlockingSamples, name) >= 0)
                {
                    if (!Blockers.TryGetValue(full, out var blocker)) Blockers[full] = blocker = new Blocker();
                    blocker.Total += self; blocker.Count++; blocker.Area = _area;
                    if (self > blocker.Max) blocker.Max = self;
                }
                Children.Clear();
                view.GetItemChildren(id, Children);
                var kids = Children.ToArray();
                foreach (int child in kids) Walk(child, depth < 6 || Deep ? (path.Length == 0 ? name : path + "/" + name) : path, depth + 1);
            }
            Children.Clear();
            view.GetItemChildren(view.GetRootItemID(), Children);
            foreach (int child in Children.ToArray()) Walk(child, "", 1);
            string area = CurrentArea();
            FrameMs.Add(frameMs); PlayerMs.Add(player);
            if (!AreaFrames.TryGetValue(area, out var list)) AreaFrames[area] = list = new List<float>();
            list.Add(player);
            _gcTotal += gcFrame; if (gcFrame > 0) _gcFrames++;
            if (player > 25f)
                Spikes.Add(new Spike { Frame = frame, Ms = frameMs, PlayerMs = player, Area = area,
                    Top = top.OrderByDescending(x => x.self).Take(10).Select(x => $"{x.self:F2} {Shorten(x.path)}").ToList() });
        }

        private static float Pct(List<float> v, float q)
        {
            if (v.Count == 0) return 0;
            var s = v.OrderBy(x => x).ToList();
            return s[Mathf.Clamp((int)(q * (s.Count - 1)), 0, s.Count - 1)];
        }

        private static void Write()
        {
            _lastWrite = EditorApplication.timeSinceStartup;
            if (FrameMs.Count == 0) return;
            var sb = new StringBuilder();
            int n = FrameMs.Count;
            sb.AppendLine($"frames {n}  frame p50 {Pct(FrameMs, .5f):F2} p95 {Pct(FrameMs, .95f):F2} p99 {Pct(FrameMs, .99f):F2} max {FrameMs.Max():F2} ms");
            sb.AppendLine($"PlayerLoop p50 {Pct(PlayerMs, .5f):F2} p95 {Pct(PlayerMs, .95f):F2} p99 {Pct(PlayerMs, .99f):F2} max {PlayerMs.Max():F2} ms; GC {_gcTotal / 1024:F0} KB total in {_gcFrames} frames");
            foreach (var a in AreaFrames)
                sb.AppendLine($"  area {a.Key}: {a.Value.Count} frames, PlayerLoop p50 {Pct(a.Value, .5f):F2} p95 {Pct(a.Value, .95f):F2} max {a.Value.Max():F2}");
            sb.AppendLine("\nTop self time (avg ms/frame over session, max single, GC KB, calls/frame):");
            foreach (var kv in Stats.OrderByDescending(x => x.Value.Self).Take(60))
                sb.AppendLine($"{kv.Value.Self / n,8:F3}  max {kv.Value.MaxSelf,7:F2}  gc {kv.Value.Gc / 1024,8:F1}  calls {kv.Value.Calls / (double)n,8:F1}  {kv.Key}");
            sb.AppendLine("\nTop GC allocators (KB total):");
            foreach (var kv in Stats.Where(x => x.Value.Gc > 0).OrderByDescending(x => x.Value.Gc).Take(30))
                sb.AppendLine($"{kv.Value.Gc / 1024,10:F1}  {kv.Key}");
            sb.AppendLine("\nPlayerLoop paths (avg total ms over frames present, max):");
            foreach (var kv in Paths.Where(x => x.Key.StartsWith("PlayerLoop")).OrderByDescending(x => x.Value.Total / n).Take(50))
                sb.AppendLine($"{kv.Value.Total / n,8:F3}  max {kv.Value.MaxSelf,7:F2}  {kv.Key}");
            sb.AppendLine($"\nSpikes > 25 ms PlayerLoop: {Spikes.Count}");
            foreach (var s in Spikes.OrderByDescending(x => x.PlayerMs).Take(40))
            {
                sb.AppendLine($"-- frame {s.Frame} [{s.Area}] player {s.PlayerMs:F1} ms (frame {s.Ms:F1})");
                foreach (var t in s.Top) sb.AppendLine("     " + t);
            }
            sb.AppendLine($"\nBlocking samples > 1.5 ms (full call path, total/max ms, count, last area): {Blockers.Count}");
            foreach (var kv in Blockers.OrderByDescending(x => x.Value.Max).Take(60))
                sb.AppendLine($"{kv.Value.Max,7:F1} max {kv.Value.Total,8:F1} total x{kv.Value.Count,-4} [{kv.Value.Area}] {Shorten(kv.Key)}");
            Directory.CreateDirectory("Validation/ProfilerCapture");
            File.WriteAllText(Deep ? "Validation/ProfilerCapture/session-deep.txt" : "Validation/ProfilerCapture/session.txt", sb.ToString());
        }

        private static string Shorten(string path) => path
            .Replace("AzureDreams.Runtime.dll!AzureDreamsReimagined::", "")
            .Replace("AzureDreams.Runtime.dll!AzureDreamsReimagined.Rendering::", "")
            .Replace(" [Invoke]", "").Replace("PlayerLoop/UpdateScene/", "");
    }
}
#endif
