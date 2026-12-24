using System.Collections.Generic; using System.IO; using System.Linq; using System.Text; using UnityEditor.Profiling; using UnityEditorInternal; using UnityEngine;
namespace Brassfall.Editor
{
    /// <summary>Reads profiles recorded by a build ("-profiler-enable -profiler-log-file x.raw") and writes what the slow frames were busy with.
    /// Batch step StutterReport.Run with -bfProfiles folder; writes x.txt next to every x.raw.</summary>
    public static class StutterReport
    {
        public static void Run()
        {
            foreach (var file in Directory.GetFiles(Capture.Arg("-bfProfiles", "."), "*.raw").OrderBy(f => f)) { ProfilerDriver.ClearAllFrames(); if (!ProfilerDriver.LoadProfile(file, false)) { Debug.LogError("Cannot read " + file); continue; } File.WriteAllText(Path.ChangeExtension(file, ".txt"), Read()); Debug.Log("STUTTER_OK " + Path.GetFileName(file)); }
        }

        static string Read()
        {
            var text = new StringBuilder(); int first = ProfilerDriver.firstFrameIndex, last = ProfilerDriver.lastFrameIndex; var ms = new List<float>(); double began = -1; var blame = new Dictionary<string, (int n, float ms)>();
            for (int f = first; f <= last; f++)
            {
                using var main = ProfilerDriver.GetRawFrameDataView(f, 0); if (!main.valid) continue; if (began < 0) began = main.frameStartTimeMs; float t = main.frameTimeMs; ms.Add(t); if (t < 25f) continue;
                text.AppendLine($"#{f} at {(main.frameStartTimeMs - began) / 1000:F2}s {t:F1}ms gpu={main.frameGpuTimeMs:F1}ms"); var top = Top(main); text.AppendLine("  main: " + Line(top)); foreach (var (k, v) in top.Take(3)) { blame.TryGetValue(k, out var b); blame[k] = (b.n + 1, b.ms + v.ms); }
                for (int i = 1; i < 200; i++) { using var other = ProfilerDriver.GetRawFrameDataView(f, i); if (!other.valid) break; var busy = other.threadName is "Render Thread" or "UnityGfxDeviceWorker" ? null : Top(other); if (busy == null || t < 60f || !busy.Any(b => b.Key != "Idle" && b.Value.ms > 4f)) { if (busy != null) continue; } else { text.AppendLine($"    {other.threadGroupName}/{other.threadName}: " + Line(busy.Take(4).ToList())); continue; } text.AppendLine($"  {other.threadName}: " + Line(Top(other))); }
            }
            ms.Sort(); return $"frames={ms.Count} median={ms[ms.Count / 2]:F1} p99={ms[(int)(ms.Count * 0.99f)]:F1}\n" + string.Join("\n", blame.OrderByDescending(b => b.Value.ms).Take(15).Select(b => $"{b.Value.ms,8:F0}ms in {b.Value.n} slow frames: {b.Key}")) + "\n" + text;
        }

        static string Line(List<KeyValuePair<string, (float ms, int n)>> top) => string.Join(" | ", top.Take(9).Select(p => $"{p.Key} {p.Value.ms:F1}ms x{p.Value.n}"));

        /// <summary>Time spent in each marker itself, without what it calls.</summary>
        static List<KeyValuePair<string, (float ms, int n)>> Top(RawFrameDataView v)
        {
            var sum = new Dictionary<string, (float ms, int n)>(); var stack = new Stack<(int left, string name)>();
            for (int i = 0; i < v.sampleCount; i++)
            {
                string name = v.GetSampleName(i) ?? "?"; float t = v.GetSampleTimeMs(i); while (stack.Count > 0 && stack.Peek().left == 0) stack.Pop();
                if (stack.Count > 0) { var p = stack.Pop(); sum.TryGetValue(p.name, out var a); sum[p.name] = (a.ms - t, a.n); stack.Push((p.left - 1, p.name)); }
                sum.TryGetValue(name, out var s); sum[name] = (s.ms + t, s.n + 1); int kids = v.GetSampleChildrenCount(i); if (kids > 0) stack.Push((kids, name));
            }
            return sum.OrderByDescending(p => p.Value.ms).ToList();
        }
    }
}
