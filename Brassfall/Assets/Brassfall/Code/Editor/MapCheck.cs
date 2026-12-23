using System.Collections.Generic;
using System.IO;
using System.Linq;
using Brassfall.Core;
using Brassfall.World;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace Brassfall.Editor
{
    /// <summary>Measures every map against the layout rules and draws its floor plan with the sight lines that are too long. Batch: -bfSteps MapCheck.Run [-bfMaps A,B] [-captureOut dir]</summary>
    public static class MapCheck
    {
        const float Pace = 5.3f; const int Px = 8;
        static float Walk(Vector3 a, Vector3 b) { var p = new NavMeshPath(); if (!NavMesh.SamplePosition(a, out var ha, 1.2f, -1) || !NavMesh.SamplePosition(b, out var hb, 1.2f, -1) || !NavMesh.CalculatePath(ha.position, hb.position, -1, p) || p.status != NavMeshPathStatus.PathComplete) return 999f; float d = 0; for (int i = 1; i < p.corners.Length; i++) d += Vector3.Distance(p.corners[i - 1], p.corners[i]); return d; }
        public static void Run()
        {
            string only = Capture.Arg("-bfMaps", null), dir = Path.GetFullPath(Capture.Arg("-captureOut", "../captures/plans")); Directory.CreateDirectory(dir); int bad = 0;
            foreach (var map in MapList.All) if (only == null || only.Split(',').Contains(map.Scene)) { EditorSceneManager.OpenScene(MapScenes.PathOf(map.Scene)); Physics.SyncTransforms(); bad += One(map.Scene, Path.Combine(dir, map.Scene + ".png")); }
            Debug.Log("CHECK done problems " + bad); Batch.Exit(0);
        }
        static int One(string name, string file)
        {
            var problems = new List<string>(); void Bad(string s) => problems.Add(s); var all = Object.FindObjectsByType<SpawnPoint>(); var zones = Object.FindObjectsByType<ObjectiveZone>().OrderBy(z => z.Label).ToArray(); SpawnPoint[] Of(int t, bool f) => all.Where(s => s.Team == t && s.Forward == f).ToArray(); string note = "";
            foreach (var s in all) { var p = s.transform.position; var hit = Physics.OverlapCapsule(p + Vector3.up * 0.5f, p + Vector3.up * 1.5f, 0.35f, 1, QueryTriggerInteraction.Ignore); if (hit.Length > 0) Bad($"{s.name} {p:F1} inside {hit[0].name} {hit[0].bounds}"); if (!NavMesh.SamplePosition(p, out _, 0.6f, -1)) Bad($"{s.name} {p:F1} off the floor"); }
            foreach (var z in zones)
            {
                float w = Of(0, false).Average(s => Walk(s.transform.position, z.transform.position)), e = Of(1, false).Average(s => Walk(s.transform.position, z.transform.position)), far = Of(0, false).Concat(Of(1, false)).Max(s => Walk(s.transform.position, z.transform.position)); note += $" {z.Label} {w:F0}/{e:F0} max {far:F0}"; if (far >= 90) Bad($"zone {z.Label} too far {far:F0}"); if (Mathf.Abs(w - e) / Pace >= 1.5f) Bad($"zone {z.Label} uneven {w:F1} {e:F1}");
                if (z.Label != "B") for (int t = 0; t < 2; t++) { float mine = Of(t, true).Average(s => Walk(s.transform.position, z.transform.position)), theirs = Of(1 - t, false).Average(s => Walk(s.transform.position, z.transform.position)); if (mine >= theirs - 5.3f) Bad($"defend {t} {z.Label} {mine:F0} against {theirs:F0}"); }
            }
            float contact = Of(0, false).SelectMany(a => Of(1, false).Select(b => Walk(a.transform.position, b.transform.position))).Min() / 2 / Pace; note += $" contact {contact:F1}s"; if (contact is < 8 or > 12) Bad($"contact {contact:F1}s");
            foreach (var s in Object.FindObjectsByType<Surface>()) if (s.TryGetComponent(out Collider c) && s.TryGetComponent(out Renderer r) && c.bounds.size.magnitude > r.bounds.size.magnitude * 1.8f + 0.1f) Bad($"collider {s.name} {s.transform.position:F1}");
            var start = Of(0, false)[0].transform.position; var eyes = new List<Vector3>(); for (float x = -47; x <= 47; x += 2.5f) for (float z = -26; z <= 27.5f; z += 2.5f) foreach (float y in new[] { 0f, -2.2f, 2.2f, 3.5f }) if (NavMesh.SamplePosition(new Vector3(x, y, z), out var h, 0.5f, -1) && !eyes.Any(q => (q - h.position - Vector3.up * 1.55f).sqrMagnitude < 0.2f) && Walk(start, h.position) < 900f) eyes.Add(h.position + Vector3.up * 1.55f);
            var lines = new List<(Vector3 a, Vector3 b)>(); for (int i = 0; i < eyes.Count; i++) for (int j = i + 1; j < eyes.Count; j++) if ((eyes[i] - eyes[j]).sqrMagnitude > 3600f && !Physics.Linecast(eyes[i], eyes[j], ~0, QueryTriggerInteraction.Ignore)) lines.Add((eyes[i], eyes[j]));
            if (lines.Count > 0) Bad($"{lines.Count} long sight lines, longest {lines.Max(l => Vector3.Distance(l.a, l.b)):F0}");
            foreach (var g in lines.GroupBy(l => { var a = l.a.x < l.b.x ? l.a : l.b; var b = l.a.x < l.b.x ? l.b : l.a; return (Mathf.RoundToInt(a.z / 4), Mathf.RoundToInt(b.z / 4)); }).OrderByDescending(g => g.Count()).Take(8)) { var l = g.First(); var at0 = Vector3.Lerp(l.a, l.b, (0 - l.a.x) / (l.b.x - l.a.x)); Bad($"  sight x{g.Count()} {l.a:F0} -> {l.b:F0} crosses the middle at z {at0.z:F1} y {at0.y:F1}"); }
            if (lines.Count > 0 && name != "DrydockNine") Suggest(lines, all, zones); Draw(file, lines, all, zones); Debug.Log($"CHECK {name} eyes {eyes.Count}{note} problems {problems.Count}\n" + string.Join("\n", problems.Take(40).Select(p => "CHECK   " + p))); return problems.Count;
        }
        /// <summary>Looks for the mirrored pairs of short walls that cut the most long lines, leave 1.3 m to walk on every side and stay clear of spawns and zone centres.</summary>
        static void Suggest(List<(Vector3 a, Vector3 b)> lines, SpawnPoint[] spawns, ObjectiveZone[] zones)
        {
            var free = new List<(Bounds b, Vector2 size)>(); foreach (var size in new[] { new Vector2(0.5f, 4.4f), new Vector2(0.5f, 3f), new Vector2(2.2f, 2.2f), new Vector2(3.4f, 0.5f) }) for (float x = 0; x <= 46f; x += 0.7f) for (float z = -25.8f; z <= 26f; z += 0.7f)
            {
                if (x > 0 && x < size.x / 2 + 0.7f) continue; if (!NavMesh.SamplePosition(new Vector3(x, 0, z), out var h, 0.4f, -1) && !NavMesh.SamplePosition(new Vector3(x, 2.2f, z), out h, 0.4f, -1) && !NavMesh.SamplePosition(new Vector3(x, -2.2f, z), out h, 0.4f, -1)) continue; float y = h.position.y; if (Mathf.Abs(y - Mathf.Round(y / 2.2f) * 2.2f) > 0.2f) continue;
                bool ok = true; foreach (int s in new[] { -1, 1 }) { var c = new Vector3(s * x, y + 1.2f, z); if (Physics.CheckBox(c, new Vector3(size.x / 2 + 1.25f, 0.9f, size.y / 2 + 1.25f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) { ok = false; break; } if (spawns.Any(q => Mathf.Abs(q.transform.position.x - c.x) < size.x / 2 + 1.8f && Mathf.Abs(q.transform.position.z - z) < size.y / 2 + 1.4f) || zones.Any(q => Mathf.Abs(q.transform.position.x - c.x) < size.x / 2 + 1.5f && Mathf.Abs(q.transform.position.z - z) < size.y / 2 + 1.5f)) { ok = false; break; } foreach (var o in new[] { new Vector3(1, 0, 1), new Vector3(1, 0, -1), new Vector3(-1, 0, 1), new Vector3(-1, 0, -1) }) if (!NavMesh.SamplePosition(new Vector3(c.x + o.x * (size.x / 2 + 0.5f), y, z + o.z * (size.y / 2 + 0.5f)), out _, 0.35f, -1)) ok = false; }
                if (ok) free.Add((new Bounds(new Vector3(x, y + 1.3f, z), new Vector3(size.x, 2.6f, size.y)), size));
            }
            var left = lines.ToList(); for (int pick = 0; pick < 9 && left.Count > 0 && free.Count > 0; pick++)
            {
                static bool Cuts(Bounds b, (Vector3 a, Vector3 b) l) { foreach (int s in new[] { -1, 1 }) { var q = b; q.center = new Vector3(b.center.x * s, b.center.y, b.center.z); var d = l.b - l.a; if (q.IntersectRay(new Ray(l.a, d), out float t) && t < d.magnitude) return true; } return false; }
                var best = free.Select(f => (f, n: left.Count(l => Cuts(f.b, l)))).OrderByDescending(v => v.n - v.f.size.x * v.f.size.y * 0.02f).First(); if (best.n == 0) break; left.RemoveAll(l => Cuts(best.f.b, l)); var g = best.f.b; g.Expand(2.6f); free.RemoveAll(f => f.b.Intersects(g)); Debug.Log($"CHECK   wall x {best.f.b.center.x:F1} z {best.f.b.center.z:F1} floor {best.f.b.min.y:F1} size {best.f.size.x}x{best.f.size.y} cuts {best.n} leaves {left.Count}");
            }
        }
        static void Draw(string file, List<(Vector3 a, Vector3 b)> lines, SpawnPoint[] spawns, ObjectiveZone[] zones)
        {
            int w = 98 * Px, h = 56 * Px; var t = new Texture2D(w, h, TextureFormat.RGB24, false); var c = new Color[w * h]; Vector3 At(int i, int j) => new((i + 0.5f) / Px - 49f, 0, (j + 0.5f) / Px - 28f);
            for (int j = 0; j < h; j += 2) for (int i = 0; i < w; i += 2)
            {
                var p = At(i, j); float ground = NavMesh.SamplePosition(p, out var n, 0.15f, -1) || NavMesh.SamplePosition(p + Vector3.up * 2.2f, out n, 0.4f, -1) || NavMesh.SamplePosition(p - Vector3.up * 1.5f, out n, 0.8f, -1) ? n.position.y : -99f; float g0 = ground > -50 ? ground : 0f; bool Hit(float y) => Physics.CheckBox(new Vector3(p.x, y, p.z), Vector3.one * 0.12f, Quaternion.identity, 1, QueryTriggerInteraction.Ignore);
                var col = Hit(g0 + 1.55f) ? new Color(0.12f, 0.12f, 0.14f) : Hit(g0 + 0.7f) ? new Color(0.5f, 0.42f, 0.3f) : ground < -50 ? new Color(0.35f, 0.25f, 0.4f) : Color.Lerp(new Color(0.62f, 0.72f, 0.85f), new Color(0.98f, 0.95f, 0.75f), Mathf.InverseLerp(-2.3f, 3.6f, ground)); for (int a = 0; a < 2; a++) for (int b = 0; b < 2; b++) c[(j + b) * w + i + a] = col;
            }
            void Dot(Vector3 p, float r, Color k) { int cx = (int)((p.x + 49) * Px), cy = (int)((p.z + 28) * Px), q = (int)(r * Px); for (int y = -q; y <= q; y++) for (int x = -q; x <= q; x++) if (x * x + y * y <= q * q && cx + x >= 0 && cx + x < w && cy + y >= 0 && cy + y < h) c[(cy + y) * w + cx + x] = Color.Lerp(c[(cy + y) * w + cx + x], k, r > 2 ? 0.25f : 1f); }
            foreach (var z in zones) Dot(z.transform.position, z.Radius, Color.green); foreach (var s in spawns) Dot(s.transform.position, 0.35f, s.Forward ? Color.magenta : Color.blue); int step = Mathf.Max(1, lines.Count / 60); for (int i = 0; i < lines.Count; i += step) for (float u = 0; u <= 1; u += 0.002f) Dot(Vector3.Lerp(lines[i].a, lines[i].b, u), 0.07f, Color.red);
            t.SetPixels(c); t.Apply(); File.WriteAllBytes(file, t.EncodeToPNG()); Object.DestroyImmediate(t);
        }
    }
}
