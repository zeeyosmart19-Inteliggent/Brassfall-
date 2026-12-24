using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Brassfall.Sim;
using Brassfall.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Brassfall.Editor
{
    /// <summary>An opening in a wall. At is its middle along the wall.</summary>
    public struct Gap { public float At, Width, Sill, Head; public string Fill; public Gap(float at, float width, float sill, float head, string fill = "open") { At = at; Width = width; Sill = sill; Head = head; Fill = fill; } }

    /// <summary>Builds architecture out of bevelled blocks with scanned materials. Everything of one material in one area becomes one mesh; colliders stay simple boxes.</summary>
    public sealed class Mason
    {
        sealed class Heap { public readonly List<Vector3> V = new(), N = new(); public readonly List<int> T = new(); }
        readonly Dictionary<(string, int, int), Heap> heaps = new(); readonly Transform root, solids; readonly string map; readonly Dictionary<string, Material> own = new(); public readonly System.Random Rng; /// <summary>Share of house windows with a light on.</summary>
        public float LitWindows; /// <summary>How much stronger than written every lamp burns, to match the brightness of the map.</summary>
        public float Power = 1f;
        static readonly int[] cube = Cube();
        public Mason(string map, int seed) { this.map = map; Rng = new System.Random(seed); root = new GameObject("Architecture").transform; solids = new GameObject("Solids").transform; }
        public float R(float a, float b) => a + (float)Rng.NextDouble() * (b - a);
        public static Vector3 V(float x, float y, float z) => new(x, y, z);
        public Transform Root => root;
        public void Use(string name, Material m) => own[name] = m;
        Material Mat(string n) => own.TryGetValue(n, out var m) ? m : Kit.Mat(n);

        // ---------------------------------------------------------------- blocks
        static int Id(int a, int s, int b, int c) => a * 8 + (s > 0 ? 4 : 0) + (b > 0 ? 2 : 0) + (c > 0 ? 1 : 0);
        static Vector3 Corner(int i, Vector3 h, float e) { int a = i / 8, b = (a + 1) % 3, c = (a + 2) % 3; var p = Vector3.zero; p[a] = (i & 4) != 0 ? h[a] : -h[a]; p[b] = ((i & 2) != 0 ? 1 : -1) * (h[b] - e); p[c] = ((i & 1) != 0 ? 1 : -1) * (h[c] - e); return p; }
        static int[] Cube()
        {
            var t = new List<int>(); var h = Vector3.one; void Tri(int i, int j, int k) { Vector3 p = Corner(i, h, 0.2f), q = Corner(j, h, 0.2f), r = Corner(k, h, 0.2f); if (Vector3.Dot(Vector3.Cross(q - p, r - p), p + q + r) < 0f) (j, k) = (k, j); t.Add(i); t.Add(j); t.Add(k); } void Quad(int i, int j, int k, int l) { Tri(i, j, k); Tri(i, k, l); }
            for (int a = 0; a < 3; a++) foreach (int s in new[] { -1, 1 }) { Quad(Id(a, s, -1, -1), Id(a, s, 1, -1), Id(a, s, 1, 1), Id(a, s, -1, 1)); int b = (a + 1) % 3; foreach (int u in new[] { -1, 1 }) Quad(Id(a, s, u, -1), Id(a, s, u, 1), Id(b, u, 1, s), Id(b, u, -1, s)); }
            foreach (int x in new[] { -1, 1 }) foreach (int y in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) Tri(Id(0, x, y, z), Id(1, y, z, x), Id(2, z, x, y)); return t.ToArray();
        }
        Heap At(string m, Vector3 p) { var k = m.StartsWith("Far") ? (m, p.x < 0 ? 0 : 1, p.z < 0 ? 0 : 1) : (m, Mathf.FloorToInt((p.x + 200f) / 24f), Mathf.FloorToInt((p.z + 200f) / 24f)); if (!heaps.TryGetValue(k, out var h)) heaps[k] = h = new Heap(); return h; }

        /// <summary>A bevelled block. Solid blocks stop players and bullets.</summary>
        public void Turned(string mat, Vector3 centre, Vector3 size, Quaternion turn, SurfaceKind kind = SurfaceKind.Concrete, bool solid = true, float bevel = 0.012f)
        {
            var h = size / 2f; if (h.x < 0.001f || h.y < 0.001f || h.z < 0.001f) return; float e = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.4f); var b = At(mat, centre); int s = b.V.Count;
            for (int i = 0; i < 24; i++) { b.V.Add(centre + turn * Corner(i, h, e)); var n = Vector3.zero; n[i / 8] = (i & 4) != 0 ? 1f : -1f; b.N.Add(turn * n); } foreach (int t in cube) b.T.Add(s + t); if (solid) Solid(centre, size, turn, kind);
        }
        public void Box(string mat, Vector3 a, Vector3 b, SurfaceKind kind = SurfaceKind.Concrete, bool solid = true, float bevel = 0.012f) { Vector3 lo = Vector3.Min(a, b), hi = Vector3.Max(a, b); Turned(mat, (lo + hi) / 2f, hi - lo, Quaternion.identity, kind, solid, bevel); }
        /// <summary>A plain see-through thin detail nobody can bump into.</summary>
        public void Trim(string mat, Vector3 a, Vector3 b, float bevel = 0.006f) => Box(mat, a, b, SurfaceKind.Metal, false, bevel);
        public void Solid(Vector3 centre, Vector3 size, Quaternion turn, SurfaceKind kind) { var g = new GameObject("Solid_" + kind); g.transform.SetPositionAndRotation(centre, turn); g.AddComponent<BoxCollider>().size = size; g.AddComponent<Surface>().Kind = kind; g.transform.SetParent(solids, true); g.isStatic = true; }

        /// <summary>Faces with their own points, for roofs, vaults and rocks.</summary>
        public void Face(string mat, Vector3 out_, params Vector3[] p) { var b = At(mat, p[0]); var n = Vector3.Cross(p[1] - p[0], p[2] - p[0]).normalized; bool flip = Vector3.Dot(n, out_) < 0f; if (flip) n = -n; int s = b.V.Count; foreach (var q in p) { b.V.Add(q); b.N.Add(n); } for (int i = 2; i < p.Length; i++) { b.T.Add(s); b.T.Add(s + (flip ? i : i - 1)); b.T.Add(s + (flip ? i - 1 : i)); } }

        public void Rod(string mat, Vector3 a, Vector3 c, float radius, int sides = 14, SurfaceKind kind = SurfaceKind.Metal, bool solid = false, float top = -1f)
        {
            if (top < 0f) top = radius; var b = At(mat, (a + c) / 2f); var turn = Quaternion.FromToRotation(Vector3.up, c - a); int s = b.V.Count; for (int i = 0; i <= sides; i++) { float w = i * Mathf.PI * 2f / sides; var d = turn * V(Mathf.Cos(w), 0, Mathf.Sin(w)); b.V.Add(a + d * radius); b.V.Add(c + d * top); b.N.Add(d); b.N.Add(d); }
            for (int i = 0; i < sides; i++) { int k = s + i * 2; b.T.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 }); }
            foreach (int end in new[] { 0, 1 }) { int m = b.V.Count; var n = turn * (end == 0 ? Vector3.down : Vector3.up); b.V.Add(end == 0 ? a : c); b.N.Add(n); for (int i = 0; i <= sides; i++) { float w = i * Mathf.PI * 2f / sides; b.V.Add((end == 0 ? a : c) + turn * V(Mathf.Cos(w), 0, Mathf.Sin(w)) * (end == 0 ? radius : top)); b.N.Add(n); } for (int i = 0; i < sides; i++) { b.T.Add(m); b.T.Add(m + 1 + i + (end == 0 ? 0 : 1)); b.T.Add(m + 1 + i + (end == 0 ? 1 : 0)); } }
            if (!solid) return; float len = Vector3.Distance(a, c), w2 = Mathf.Max(radius, top) * 2f; if (w2 < 0.7f) { Solid((a + c) / 2f, V(w2 * 0.9f, len, w2 * 0.9f), turn, kind); return; }
            for (int i = 0; i < 4; i++) { float half = Mathf.PI / 8f; Solid((a + c) / 2f, V(w2 * Mathf.Cos(half), len, w2 * Mathf.Sin(half)), turn * Quaternion.Euler(0, i * 45f, 0), kind); }
        }
        /// <summary>A pipe with flanges every couple of metres.</summary>
        public void Pipe(string mat, Vector3 a, Vector3 b, float radius, bool solid = false) { Rod(mat, a, b, radius, radius > 0.2f ? 20 : 10, SurfaceKind.Metal, solid); int n = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(a, b) / 2.4f)); var d = (b - a).normalized * Mathf.Max(0.02f, radius * 0.12f); for (int i = 0; i <= n; i++) { var p = Vector3.Lerp(a, b, (i + 0.2f) / (n + 0.4f)); Rod("Rust", p - d, p + d, radius * 1.22f, radius > 0.2f ? 20 : 10); } }

        // ---------------------------------------------------------------- walls
        /// <summary>A wall from a to b on the floor plan, with real openings. Out is the side that shows sills and frames.</summary>
        public void Wall(string mat, float ax, float az, float bx, float bz, float y0, float y1, float thick = 0.3f, SurfaceKind kind = SurfaceKind.Concrete, string trim = null, params Gap[] gaps)
        {
            var a = V(ax, 0, az); var dir = V(bx - ax, 0, bz - az); float len = dir.magnitude; dir /= len; var turn = Quaternion.FromToRotation(Vector3.right, dir); if (dir.x < -0.99f) turn = Quaternion.Euler(0, 180, 0);
            void Part(string m, float u0, float u1, float v0, float v1, float d0, float d1, bool solid, SurfaceKind k) { if (u1 - u0 < 0.01f || v1 - v0 < 0.01f) return; Turned(m, a + turn * V((u0 + u1) / 2f, (v0 + v1) / 2f, (d0 + d1) / 2f), V(u1 - u0, v1 - v0, Mathf.Abs(d1 - d0)), turn, k, solid); }
            float half = thick / 2f, at = 0f; string edge = trim ?? mat;
            // Openings may sit above each other: walls are cut into columns, each column filled around its gaps.
            var cuts = new SortedSet<float> { 0f, len }; foreach (var g in gaps) { cuts.Add(Mathf.Clamp(g.At - g.Width / 2f, 0f, len)); cuts.Add(Mathf.Clamp(g.At + g.Width / 2f, 0f, len)); } var list = cuts.ToArray();
            for (int i = 1; i < list.Length; i++) { float u0 = list[i - 1], u1 = list[i], mid = (u0 + u1) / 2f; float v = y0; foreach (var g in gaps.Where(g => Mathf.Abs(g.At - mid) < g.Width / 2f).OrderBy(g => g.Sill)) { Part(mat, u0, u1, v, y0 + g.Sill, -half, half, true, kind); v = y0 + g.Head; } Part(mat, u0, u1, v, y1, -half, half, true, kind); at = u1; }
            foreach (var g in gaps)
            {
                float u0 = g.At - g.Width / 2f, u1 = g.At + g.Width / 2f, v0 = y0 + g.Sill, v1 = y0 + g.Head; const float f = 0.07f; if (g.Fill == "hole") continue;
                foreach (int s in new[] { -1, 1 }) { Part(edge, u0 - 0.1f, u0 + 0.015f, v0, v1 + 0.12f, s * half, s * (half + 0.035f), false, kind); Part(edge, u1 - 0.015f, u1 + 0.1f, v0, v1 + 0.12f, s * half, s * (half + 0.035f), false, kind); Part(edge, u0 - 0.16f, u1 + 0.16f, v1 - 0.015f, v1 + 0.16f, s * half, s * (half + 0.055f), false, kind); if (g.Sill > 0.2f) Part(edge, u0 - 0.14f, u1 + 0.14f, v0 - 0.07f, v0 + 0.01f, s * half, s * (half + 0.09f), false, kind); }
                if (g.Fill is "window" or "glass" or "bars")
                {
                    if (g.Fill == "window") { Part(LitWindows > 0f && Rng.NextDouble() < LitWindows ? "WinLit" : "PaneDark", u0, u1, v0, v1, -0.02f, 0.02f, true, SurfaceKind.Glass); }
                    if (g.Fill != "bars") { Part("Frame", u0, u0 + f, v0, v1, -0.05f, 0.05f, false, kind); Part("Frame", u1 - f, u1, v0, v1, -0.05f, 0.05f, false, kind); Part("Frame", u0 + f, u1 - f, v0, v0 + f, -0.048f, 0.048f, false, kind); Part("Frame", u0 + f, u1 - f, v1 - f, v1, -0.048f, 0.048f, false, kind); int n = Mathf.Max(1, Mathf.RoundToInt(g.Width / 0.65f)); for (int i = 1; i < n; i++) { float u = Mathf.Lerp(u0, u1, i / (float)n); Part("Frame", u - 0.022f, u + 0.022f, v0 + f, v1 - f, -0.04f, 0.04f, false, kind); } int rows = Mathf.Max(1, Mathf.RoundToInt((v1 - v0) / 0.75f)); for (int i = 1; i < rows; i++) { float w = Mathf.Lerp(v0, v1, i / (float)rows); Part("Frame", u0 + f, u1 - f, w - 0.018f, w + 0.018f, -0.036f, 0.036f, false, kind); } }
                    else for (float u = u0 + 0.12f; u < u1 - 0.05f; u += 0.14f) Part("Rust", u - 0.011f, u + 0.011f, v0, v1, -0.011f, 0.011f, false, kind);
                }
                else if (g.Fill == "door")
                {
                    Part("DoorPaint", u0 + 0.03f, u1 - 0.03f, v0, v1 - 0.03f, -0.035f, 0.035f, true, SurfaceKind.Wood); foreach (int s in new[] { -1, 1 }) { for (int c = 0; c < 2; c++) for (int r = 0; r < 3; r++) { float w = (g.Width - 0.06f) / 2f, h = (v1 - v0 - 0.1f) / 3f; Part("DoorPaint", u0 + 0.13f + c * w, u0 + w - 0.07f + c * w, v0 + 0.12f + r * h, v0 + h - 0.02f + r * h, s * 0.035f, s * 0.052f, false, kind); } Part("Frame", u1 - 0.17f, u1 - 0.12f, v0 + 1.0f, v0 + 1.16f, s * 0.04f, s * 0.10f, false, kind); }
                }
                else if (g.Fill == "shutter") { Part("Shutter", u0, u1, v0, v1, -0.03f, 0.03f, true, SurfaceKind.Metal); Part("Rust", u0 - 0.05f, u1 + 0.05f, v1 - 0.02f, v1 + 0.26f, -half - 0.12f, -half + 0.02f, false, kind); Part("Rust", u0 - 0.05f, u1 + 0.05f, v1 - 0.02f, v1 + 0.26f, half - 0.02f, half + 0.12f, false, kind); }
            }
        }

        /// <summary>A closed building with windows on every floor, ledges, plinth, gutters and a roof. Seen from outside only.</summary>
        public void House(string mat, float x0, float z0, float x1, float z1, float height, string trim = "Trim", string roof = "RoofTile", float rise = 2.2f, float floor = 3.1f, float spacing = 2.6f, bool shops = false, bool ridgeX = true, float baseY = 0f)
        {
            Box("Dark", V(x0 + 0.34f, baseY, z0 + 0.34f), V(x1 - 0.34f, baseY + height - 0.05f, z1 - 0.34f)); int floors = Mathf.Max(1, Mathf.FloorToInt(height / floor)); const float t = 0.3f;
            Gap[] Openings(float len)
            {
                var g = new List<Gap>(); int n = Mathf.Max(1, Mathf.FloorToInt((len - 0.8f) / spacing)); float step = len / n; for (int f = 0; f < floors; f++) for (int i = 0; i < n; i++) { float at = step * (i + 0.5f), y = f * floor; if (f == 0) { int k = Rng.Next(5); if (shops && step > 2.2f && k < 3) g.Add(new Gap(at, Mathf.Min(2.1f, step - 0.6f), 0f, 2.5f, "shutter")); else if (k == 3) g.Add(new Gap(at, 1.05f, 0f, 2.25f, "door")); else g.Add(new Gap(at, 1.1f, 1.0f, 2.4f, "window")); } else g.Add(new Gap(at, 1.0f, y + 0.95f, y + 2.45f, "window")); } return g.ToArray();
            }
            Wall(mat, x0, z0 + t / 2, x1, z0 + t / 2, baseY, baseY + height, t, SurfaceKind.Concrete, trim, Openings(x1 - x0)); Wall(mat, x0, z1 - t / 2, x1, z1 - t / 2, baseY, baseY + height, t, SurfaceKind.Concrete, trim, Openings(x1 - x0));
            Wall(mat, x0 + t / 2, z0 + t, x0 + t / 2, z1 - t, baseY, baseY + height, t, SurfaceKind.Concrete, trim, Openings(z1 - z0 - 2 * t)); Wall(mat, x1 - t / 2, z0 + t, x1 - t / 2, z1 - t, baseY, baseY + height, t, SurfaceKind.Concrete, trim, Openings(z1 - z0 - 2 * t));
            void Band(float y, float h, float o) { Trim(trim, V(x0 - o, y, z0 - o), V(x1 + o, y + h, z0 + 0.02f), 0.02f); Trim(trim, V(x0 - o, y, z1 - 0.02f), V(x1 + o, y + h, z1 + o), 0.02f); Trim(trim, V(x0 - o, y, z0 + 0.02f), V(x0 + 0.02f, y + h, z1 - 0.02f), 0.02f); Trim(trim, V(x1 - 0.02f, y, z0 + 0.02f), V(x1 + o, y + h, z1 - 0.02f), 0.02f); }
            for (int f = 1; f < floors; f++) Band(baseY + f * floor + 0.1f, 0.14f, 0.07f); Band(baseY + height - 0.22f, 0.22f, 0.16f); Band(baseY + height, 0.1f, 0.26f);
            foreach (var (x, z) in new[] { (x0 - 0.07f, z0 + 0.35f), (x1 + 0.07f, z1 - 0.35f) }) { Rod("Pipe", V(x, baseY, z), V(x, baseY + height, z), 0.05f, 10); for (float y = 0.5f; y < height; y += 1.8f) Rod("Rust", V(x, baseY + y, z), V(x, baseY + y + 0.06f, z), 0.066f, 10); }
            if (rise > 0f) Gable(roof, x0, z0, x1, z1, baseY + height + 0.08f, rise, ridgeX, mat); else { Box(trim, V(x0 + 0.1f, baseY + height - 0.05f, z0 + 0.1f), V(x1 - 0.1f, baseY + height + 0.06f, z1 - 0.1f)); foreach (float z in new[] { z0, z1 - 0.25f }) Box(mat, V(x0, baseY + height, z), V(x1, baseY + height + 0.75f, z + 0.25f)); foreach (float x in new[] { x0, x1 - 0.25f }) Box(mat, V(x, baseY + height, z0 + 0.25f), V(x + 0.25f, baseY + height + 0.75f, z1 - 0.25f)); }
        }

        /// <summary>A pitched roof with overhang, gable walls and a ridge.</summary>
        public void Gable(string roof, float x0, float z0, float x1, float z1, float y, float rise, bool ridgeX, string wall)
        {
            const float o = 0.45f, t = 0.12f; if (ridgeX)
            {
                float m = (z0 + z1) / 2f, half = (z1 - z0) / 2f, len = Mathf.Sqrt(half * half + rise * rise) + o, ang = Mathf.Atan2(rise, half) * Mathf.Rad2Deg;
                foreach (int s in new[] { -1, 1 }) { var turn = Quaternion.Euler(s * ang, 0, 0); Turned(roof, V((x0 + x1) / 2f, y + rise, m) + turn * V(0, t / 2, s * len / 2f), V(x1 - x0 + o * 2, t, len), turn, SurfaceKind.Tile); Rod("Pipe", V(x0 - o, y - 0.18f, m + s * (half + o)), V(x1 + o, y - 0.18f, m + s * (half + o)), 0.07f, 10); }
                foreach (float x in new[] { x0 + 0.02f, x1 - 0.02f }) Face(wall, V(x < (x0 + x1) / 2 ? -1 : 1, 0, 0), V(x, y - 0.1f, z0), V(x, y - 0.1f, z1), V(x, y + rise, m)); Rod(roof, V(x0 - o, y + rise + t, m), V(x1 + o, y + rise + t, m), 0.13f, 10);
            }
            else
            {
                float m = (x0 + x1) / 2f, half = (x1 - x0) / 2f, len = Mathf.Sqrt(half * half + rise * rise) + o, ang = Mathf.Atan2(rise, half) * Mathf.Rad2Deg;
                foreach (int s in new[] { -1, 1 }) { var turn = Quaternion.Euler(0, 0, -s * ang); Turned(roof, V(m, y + rise, (z0 + z1) / 2f) + turn * V(s * len / 2f, t / 2, 0), V(len, t, z1 - z0 + o * 2), turn, SurfaceKind.Tile); Rod("Pipe", V(m + s * (half + o), y - 0.18f, z0 - o), V(m + s * (half + o), y - 0.18f, z1 + o), 0.07f, 10); }
                foreach (float z in new[] { z0 + 0.02f, z1 - 0.02f }) Face(wall, V(0, 0, z < (z0 + z1) / 2 ? -1 : 1), V(x0, y - 0.1f, z), V(x1, y - 0.1f, z), V(m, y + rise, z)); Rod(roof, V(m, y + rise + t, z0 - o), V(m, y + rise + t, z1 + o), 0.13f, 10);
            }
        }

        /// <summary>Stairs going up along yaw (0 = +Z, 90 = +X) from the middle of the lowest edge. The steps are looks, a smooth slope carries the feet.</summary>
        public void Stairs(string mat, Vector3 foot, float yaw, float width, float rise, float run, bool rails = false, SurfaceKind kind = SurfaceKind.Concrete)
        {
            int n = Mathf.CeilToInt(rise / 0.17f); var q = Quaternion.Euler(0, yaw, 0); float sr = rise / n, st = run / n; for (int i = 0; i < n; i++) Turned(mat, foot + q * V(0, sr * (i + 1) / 2f, st * i + (run - st * i) / 2f), V(width, sr * (i + 1), run - st * i), q, kind, false, 0.018f);
            float len = Mathf.Sqrt(rise * rise + run * run), ang = Mathf.Atan2(rise, run) * Mathf.Rad2Deg; var turn = q * Quaternion.Euler(-ang, 0, 0); Solid(foot + q * V(0, rise / 2f, run / 2f) - turn * V(0, 0.2f, 0), V(width, 0.4f, len), turn, kind); foreach (int s in new[] { -1, 1 }) for (int k = 0; k < 4; k++) { float f = (k + 0.5f) / 4f, h = rise * k / 4f; if (h > 0.05f) Solid(foot + q * V(s * (width / 2f - 0.05f), h / 2f, run * f), V(0.1f, h, run / 4f), q, kind); }
            if (!rails) return; foreach (int s in new[] { -1, 1 }) { float x = s * (width / 2f - 0.06f); Rod("Rail", foot + q * V(x, 0.95f, 0), foot + q * V(x, rise + 0.95f, run), 0.025f, 10); for (int i = 0; i <= n; i += 3) Rod("Rail", foot + q * V(x, sr * i, st * i), foot + q * V(x, sr * i + 0.95f, st * i), 0.016f, 8); }
        }
        /// <summary>A safety railing. Bullets pass, people do not.</summary>
        public void Railing(Vector3 a, Vector3 b, float height = 1.05f)
        {
            foreach (float h in new[] { height, height * 0.55f, 0.12f }) Rod("Rail", a + Vector3.up * h, b + Vector3.up * h, h == height ? 0.026f : 0.016f, 10); int n = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(a, b) / 1.4f)); for (int i = 0; i <= n; i++) { var p = Vector3.Lerp(a, b, i / (float)n); Rod("Rail", p, p + Vector3.up * height, 0.022f, 8); }
            var d = b - a; Solid((a + b) / 2f + Vector3.up * height * 0.5f, V(d.magnitude, height, 0.05f), Quaternion.LookRotation(Vector3.Cross(d.normalized, Vector3.up)), SurfaceKind.Metal);
        }

        /// <summary>A round arch or tunnel lining along X or Z, seen from below. Thick ribs every few metres when wanted.</summary>
        public void Vault(string mat, Vector3 a, Vector3 b, float radius, float squash = 1f, float thick = 0.25f, int steps = 18, float ribs = 0f)
        {
            var d = (b - a).normalized; var side = Vector3.Cross(Vector3.up, d); Vector3 P(Vector3 o, int i, float r) { float w = Mathf.PI * i / steps; return o + side * Mathf.Cos(w) * r + Vector3.up * Mathf.Sin(w) * r * squash; }
            var m = (a + b) / 2f; for (int i = 0; i < steps; i++) { Vector3 p = P(m, i, radius), q = P(m, i + 1, radius), up = (p + q) / 2f - m; var turn = Quaternion.LookRotation(d, Vector3.Cross(d, q - p).normalized * Mathf.Sign(Vector3.Dot(Vector3.Cross(d, q - p), up))); Turned(mat, (p + q) / 2f + turn * Vector3.up * thick / 2f, V(Vector3.Distance(p, q) + thick * 0.3f, thick, Vector3.Distance(a, b)), turn, SurfaceKind.Concrete, true, 0.004f); }
            if (ribs <= 0f) return; float len = Vector3.Distance(a, b); int n = Mathf.RoundToInt(len / ribs); for (int k = 0; k <= n; k++) { var c = Vector3.Lerp(a, b, k / (float)n); for (int i = 0; i < steps; i++) { Vector3 p = P(c, i, radius), q = P(c, i + 1, radius), up = (p + q) / 2f - c; var turn = Quaternion.LookRotation(d, Vector3.Cross(d, q - p).normalized * Mathf.Sign(Vector3.Dot(Vector3.Cross(d, q - p), up))); Turned("Rib", (p + q) / 2f, V(Vector3.Distance(p, q) + 0.02f, 0.16f, 0.34f), turn, SurfaceKind.Metal, false); } }
        }

        /// <summary>A rough stone with broken faces, never two alike.</summary>
        public void Rock(string mat, Vector3 at, Vector3 size, float yaw, SurfaceKind kind = SurfaceKind.Concrete, int cuts = 14)
        {
            const int N = 12, M = 8; var planes = Enumerable.Range(0, cuts).Select(_ => { var n = V(R(-1, 1), R(-0.5f, 1), R(-1, 1)).normalized; return (n, R(0.62f, 0.95f)); }).ToArray(); var q = Quaternion.Euler(0, yaw, 0);
            Vector3 P(int i, int j) { float u = i % N * Mathf.PI * 2f / N, v = Mathf.PI * j / M; var d = V(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u)); float r = 1.15f; foreach (var (n, k) in planes) { float c = Vector3.Dot(d, n); if (c > 0.01f) r = Mathf.Min(r, k / c); } d *= r; return at + q * Vector3.Scale(d, size / 2f) + Vector3.up * size.y * 0.42f; }
            var mid = at + Vector3.up * size.y * 0.42f; for (int j = 0; j < M; j++) for (int i = 0; i < N; i++) { Vector3 a = P(i, j), b = P(i + 1, j), c = P(i + 1, j + 1), e = P(i, j + 1), o = (a + b + c + e) / 4f - mid; if (j > 0) Face(mat, o, a, b, c); if (j < M - 1) Face(mat, o, a, c, e); }
            Solid(at + Vector3.up * size.y * 0.4f, Vector3.Scale(size, V(0.78f, 0.84f, 0.62f)), q, kind); Solid(at + Vector3.up * size.y * 0.38f, Vector3.Scale(size, V(0.60f, 0.76f, 0.84f)), q, kind);
        }

        // ---------------------------------------------------------------- light
        /// <summary>A lamp that also lights by bounce. Shadows are drawn once and kept, so many lamps stay cheap.</summary>
        public Light Lamp(Vector3 at, float lumen, float range, float kelvin, Vector3? aim = null, float angle = 120f, bool shadows = false, Color? tint = null, bool fog = false)
        {
            var l = new GameObject("Lamp").AddComponent<Light>(); l.type = aim == null ? LightType.Point : LightType.Spot; var h = l.gameObject.AddComponent<HDAdditionalLightData>(); if (aim != null) { l.spotAngle = angle; l.innerSpotAngle = angle * 0.55f; l.transform.rotation = Quaternion.LookRotation(aim.Value + V(0.001f, 0, 0.002f)); } l.lightUnit = LightUnit.Lumen; l.intensity = lumen * Power; l.range = range; l.lightmapBakeType = LightmapBakeType.Mixed;
            if (tint != null) l.color = tint.Value; else { l.useColorTemperature = true; l.colorTemperature = kelvin; } l.shadows = shadows ? LightShadows.Soft : LightShadows.None; if (shadows) h.shadowUpdateMode = ShadowUpdateMode.OnEnable; h.fadeDistance = 60f; h.affectsVolumetric = fog; l.transform.position = at; l.transform.SetParent(root, true); return l;
        }
        /// <summary>One thin leaf or blade, seen from both sides when its material is.</summary>
        public void Leaf(string mat, Vector3 at, Vector3 along, Vector3 side, float length, float width) { var b = At(mat, at); int s = b.V.Count; var n = Vector3.Cross(along, side).normalized; if (n.y < 0) n = -n; n = (n + Vector3.up * 0.6f).normalized; b.V.Add(at); b.V.Add(at + along * length * 0.5f + side * width / 2); b.V.Add(at + along * length); b.V.Add(at + along * length * 0.5f - side * width / 2); for (int i = 0; i < 4; i++) b.N.Add(n); b.T.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 }); }
        /// <summary>A two-sided plant colour.</summary>
        public static Material Plant(string name, Color c) { var m = RenderSetup.Lit("Plant_" + name, c, 0f, 0.38f); m.SetFloat("_DoubleSidedEnable", 1f); m.SetFloat("_DoubleSidedNormalMode", 1f); m.doubleSidedGI = true; HDMaterial.ValidateMaterial(m); EditorUtility.SetDirty(m); return m; }
        public static Material Glow(string name, Color c, float strength) { var m = RenderSetup.Lit("Glow_" + name, new Color(0.05f, 0.05f, 0.05f), 0f, 0.6f); m.SetColor("_EmissiveColor", c * strength); m.SetFloat("_EmissiveExposureWeight", 0.75f); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; HDMaterial.ValidateMaterial(m); EditorUtility.SetDirty(m); return m; }

        // ---------------------------------------------------------------- finish
        /// <summary>Writes the merged meshes beside the scene.</summary>
        /// <summary>Grass, leaves and litter are too small to matter for bounced light.</summary>
        /// <summary>One plain mesh per material for the light baker. The real ones, with 4K scans and thousands of parts, need over 16 GB there.</summary>
        public static GameObject Stand()
        {
            var all = GameObject.Find("Architecture"); if (all == null) return null;
            var top = new GameObject("BakeStandIn"); var parts = all.GetComponentsInChildren<MeshFilter>().Select(f => (f, r: f.GetComponent<MeshRenderer>())).Where(x => x.f.sharedMesh != null && !Tiny(x.f.sharedMesh.name) && !x.f.sharedMesh.name.StartsWith("Far") && !x.f.sharedMesh.name.StartsWith("Glow"));
            foreach (var g in parts.GroupBy(x => x.r.sharedMaterial))
            {
                var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>(); foreach (var (f, _) in g) { int s = v.Count; v.AddRange(f.sharedMesh.vertices); n.AddRange(f.sharedMesh.normals); foreach (int i in f.sharedMesh.triangles) t.Add(i + s); }
                var m = new Mesh { indexFormat = IndexFormat.UInt32 }; m.SetVertices(v); m.SetNormals(n); var uv = v.Select((_, i) => new Vector2(i % 4 is 1 or 2 ? 1 : 0, i % 4 >= 2 ? 1 : 0)).ToArray(); m.SetUVs(0, uv); m.SetUVs(1, uv); m.SetTriangles(t, 0); m.RecalculateBounds();
                var plain = new Material(Shader.Find("HDRP/Lit")); plain.SetColor("_BaseColor", Average(g.Key)); HDMaterial.ValidateMaterial(plain);   // one-sided on purpose: that is how the baker notices light points inside solid things and ignores them
                var o = new GameObject("StandIn_" + g.Key.name); o.transform.SetParent(top.transform); o.AddComponent<MeshFilter>().sharedMesh = m; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = plain; r.receiveGI = ReceiveGI.LightProbes; r.scaleInLightmap = 0.1f; GameObjectUtility.SetStaticEditorFlags(o, StaticEditorFlags.ContributeGI);
            }
            if (GameObject.Find("Underground") != null)
            {   // Earth all round. Its faces look outward, so light points between the rooms and the soil see only back faces and are thrown away.
                var earth = GameObject.CreatePrimitive(PrimitiveType.Cube); earth.transform.SetParent(top.transform); earth.transform.position = V(0, 5f, 0); earth.transform.localScale = V(130f, 24f, 90f); var r = earth.GetComponent<MeshRenderer>(); r.sharedMaterial = RenderSetup.Lit("Dark", new Color(0.02f, 0.02f, 0.02f), 0f, 0.1f); r.receiveGI = ReceiveGI.LightProbes; GameObjectUtility.SetStaticEditorFlags(earth, StaticEditorFlags.ContributeGI);
            }
            Debug.Log($"STAND_OK {top.transform.childCount} materials"); return top;
        }
        /// <summary>The colour a scan has from far away.</summary>
        static Color Average(Material m)
        {
            var c = m.GetColor("_BaseColor"); var t = m.GetTexture("_BaseColorMap"); if (t == null) return c;
            var small = RenderTexture.GetTemporary(16, 16, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear); var mid = RenderTexture.GetTemporary(256, 256, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear); Graphics.Blit(t, mid); Graphics.Blit(mid, small); RenderTexture.active = small;
            var p = new Texture2D(16, 16, TextureFormat.RGBAFloat, false, true); p.ReadPixels(new Rect(0, 0, 16, 16), 0, 0); RenderTexture.active = null; var sum = Vector4.zero; foreach (var q in p.GetPixels()) sum += (Vector4)q; sum /= 256f; UnityEngine.Object.DestroyImmediate(p); RenderTexture.ReleaseTemporary(small); RenderTexture.ReleaseTemporary(mid);
            var l = c.linear; return new Color(l.r * sum.x, l.g * sum.y, l.b * sum.z).gamma;
        }
        static bool Tiny(string mat) => mat.StartsWith("Leaf") || mat.StartsWith("Blade") || mat.StartsWith("Fall") || mat.StartsWith("Paper") || mat.StartsWith("Can") || mat.StartsWith("Fruit") || mat is "Dry" or "Bottle";
        public void Finish()
        {
            string path = $"Assets/Brassfall/Maps/{map}_Meshes.asset"; AssetDatabase.DeleteAsset(path); bool first = true; long tris = 0;
            foreach (var (k, h) in heaps.OrderBy(x => x.Key))
            {
                var m = new Mesh { name = $"{k.Item1}_{k.Item2}_{k.Item3}", indexFormat = h.V.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(h.V); m.SetNormals(h.N); m.SetTangents(h.N.Select(n => { var t = Vector3.Cross(n, Mathf.Abs(n.y) > 0.9f ? Vector3.right : Vector3.up).normalized; return new Vector4(t.x, t.y, t.z, 1f); }).ToArray());  m.SetTriangles(h.T, 0); m.RecalculateBounds(); MeshUtility.SetMeshCompression(m, ModelImporterMeshCompression.Off); tris += h.T.Count / 3;
                if (first) AssetDatabase.CreateAsset(m, path); else AssetDatabase.AddObjectToAsset(m, path); first = false;
                var g = new GameObject(m.name); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = Mat(k.Item1); if (k.Item1.StartsWith("Glow") || k.Item1.StartsWith("Far")) r.shadowCastingMode = ShadowCastingMode.Off; g.transform.SetParent(root, true); g.isStatic = true;
                GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.OccluderStatic);   // bounced light uses the simple copies from Stand()
            }
            Debug.Log($"MAP {map} meshes {heaps.Count} triangles {tris} solids {solids.childCount}");
        }
    }
}
