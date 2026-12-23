using System.Collections.Generic;
using System.IO;
using Brassfall.Sim;
using Brassfall.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Brassfall.Editor
{
    /// <summary>Crates and hoardings made of separate boards. Each board shows one real board of the 4K scan, never the same stretch twice in a row, so nothing repeats.</summary>
    public static class Woodwork
    {
        const string Dir = "Assets/Brassfall/Art/Environment/Kit/Woodwork/"; const float Scan = 1.8f; const int Rows = 13;

        static Material Board(string variant, Color tint)
        {
            var m = Surfaces.Get("weathered_brown_planks", 1f, tint, 1f, "_" + variant); m.SetFloat("_UVBase", 0f); m.SetFloat("_TexWorldScale", 1f); m.SetFloat("_InvTilingScale", 1f); HDMaterial.ValidateMaterial(m); EditorUtility.SetDirty(m); return m;
        }

        sealed class Builder
        {
            readonly List<Vector3> v = new(), n = new(); readonly List<Vector2> uv = new(); readonly List<int>[] tris = { new(), new(), new() }; readonly System.Random rng;
            public Builder(int seed) { rng = new System.Random(seed); }
            public float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            void Face(int sub, Vector3 normal, Vector2[] t, params Vector3[] p)
            {
                if (Vector3.Dot(Vector3.Cross(p[1] - p[0], p[2] - p[0]), normal) < 0f) { System.Array.Reverse(p); t = (Vector2[])t.Clone(); System.Array.Reverse(t); }
                int s = v.Count; for (int i = 0; i < p.Length; i++) { v.Add(p[i]); n.Add(normal); uv.Add(t[i]); } for (int i = 2; i < p.Length; i++) { tris[sub].Add(s); tris[sub].Add(s + i - 1); tris[sub].Add(s + i); }
            }

            /// <summary>A board along the turned X axis with softened edges.</summary>
            public void Add(Vector3 centre, Vector3 size, Quaternion turn, int sub = 0, float edge = 0.004f)
            {
                var h = size / 2f; float e = Mathf.Min(edge, Mathf.Min(h.y, h.z) * 0.5f), u0 = R(0f, 1f), row = (rng.Next(Rows) + 0.5f) / Rows + 0.04f, half = 0.44f / Rows; bool wide = h.y >= h.z; float broad = wide ? h.y : h.z; float flip = rng.Next(2) == 0 ? 1f : -1f;
                Vector2 Uv(Vector3 p, int axis) { float across = axis == (wide ? 2 : 1) || axis == 3 ? (wide ? p.y : p.z) : wide ? h.y * 0.6f + p.z * 0.3f : h.z * 0.6f + p.y * 0.3f; if (axis == 0) return new Vector2(u0 + p.z / Scan * 0.4f, 1f - row + p.y / Mathf.Max(broad, 1e-4f) * half * 0.5f); return new Vector2(u0 + flip * p.x / Scan, 1f - row + Mathf.Clamp(across / Mathf.Max(broad, 1e-4f), -1f, 1f) * half); }
                void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int axis)
                {
                    var normal = Vector3.Cross(b - a, c - a).normalized; if (Vector3.Dot(normal, (a + b + c + d) / 4f) < 0f) normal = -normal; Face(sub, turn * normal, new[] { Uv(a, axis), Uv(b, axis), Uv(c, axis), Uv(d, axis) }, centre + turn * a, centre + turn * b, centre + turn * c, centre + turn * d);
                }
                float x = h.x, y = h.y, z = h.z, yi = y - e, zi = z - e, xi = x - e;
                foreach (int s in new[] { -1, 1 })
                {
                    Quad(new(-xi, -yi, s * z), new(xi, -yi, s * z), new(xi, yi, s * z), new(-xi, yi, s * z), 2); Quad(new(-xi, s * y, -zi), new(xi, s * y, -zi), new(xi, s * y, zi), new(-xi, s * y, zi), 1); Quad(new(s * x, -yi, -zi), new(s * x, yi, -zi), new(s * x, yi, zi), new(s * x, -yi, zi), 0);
                    foreach (int q in new[] { -1, 1 })
                    {
                        Quad(new(-xi, s * yi, q * z), new(xi, s * yi, q * z), new(xi, s * y, q * zi), new(-xi, s * y, q * zi), 3); Quad(new(s * xi, -yi, q * z), new(s * xi, yi, q * z), new(s * x, yi, q * zi), new(s * x, -yi, q * zi), 0); Quad(new(s * xi, q * y, -zi), new(s * xi, q * y, zi), new(s * x, q * yi, zi), new(s * x, q * yi, -zi), 0);
                        foreach (int w in new[] { -1, 1 }) { Vector3 a = new(s * xi, q * yi, w * z), b = new(s * xi, q * y, w * zi), c = new(s * x, q * yi, w * zi); var normal = new Vector3(s, q, w).normalized; Face(sub, turn * normal, new[] { Uv(a, 0), Uv(b, 0), Uv(c, 0) }, centre + turn * a, centre + turn * b, centre + turn * c); }
                    }
                }
            }

            public Mesh Done(string name)
            {
                var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.subMeshCount = 3; for (int i = 0; i < 3; i++) m.SetTriangles(tris[i], i); m.RecalculateBounds(); m.RecalculateTangents(); MeshUtility.Optimize(m);
                Directory.CreateDirectory(Dir); string path = Dir + name + ".asset"; var old = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (old != null) { EditorUtility.CopySerialized(m, old); Object.DestroyImmediate(m); return old; } AssetDatabase.CreateAsset(m, path); return m;
            }
        }

        static GameObject Show(string name, Mesh mesh, Material wood, Vector3 at, float yaw, Transform parent)
        {
            var g = new GameObject(name); g.AddComponent<MeshFilter>().sharedMesh = mesh; g.AddComponent<MeshRenderer>().sharedMaterials = new[] { wood, Board("Batten", new Color(0.78f, 0.76f, 0.72f)), Kit.Mat("Rust") }; g.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f)); if (parent != null) g.transform.SetParent(parent, true); g.isStatic = true; return g;
        }

        /// <summary>A shipping crate. Sizes are length, height and width in metres.</summary>
        public static GameObject Crate(Vector3 at, float yaw, Vector3 size, Transform parent)
        {
            int kind = Mathf.Abs(Mathf.RoundToInt(at.x * 7f + at.z * 13f + at.y * 3f)) % 3; string name = $"Crate_{Mathf.RoundToInt(size.x * 100)}_{Mathf.RoundToInt(size.y * 100)}_{Mathf.RoundToInt(size.z * 100)}_{kind}"; var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(Dir + name + ".asset");
            if (mesh == null || !made.Contains(name))
            {
                made.Add(name); var b = new Builder(name.GetHashCode() ^ 77); const float t = 0.022f, bw = 0.095f, bt = 0.026f, skid = 0.07f; Vector3 h = size / 2f; float low = skid, high = size.y, tall = high - low, mid = low + tall / 2f; var up = Quaternion.Euler(0f, 0f, 90f);
                int rows = Mathf.Max(3, Mathf.RoundToInt(tall / 0.145f)); float step = tall / rows; float ix = h.x - bt, iz = h.z - bt;
                foreach (int s in new[] { -1, 1 })
                    for (int r = 0; r < rows; r++)
                    {
                        float y = low + step * (r + 0.5f); b.Add(new(b.R(-0.003f, 0.003f), y, s * (iz - t / 2 + b.R(-0.0025f, 0.0025f))), new(ix * 2f, step - 0.004f, t), Quaternion.Euler(b.R(-0.5f, 0.5f), 0f, b.R(-0.12f, 0.12f)));
                        b.Add(new(s * (ix - t / 2 + b.R(-0.0025f, 0.0025f)), y, 0f), new(iz * 2f - t * 2f, step - 0.004f, t), Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(b.R(-0.5f, 0.5f), 0f, b.R(-0.12f, 0.12f)));
                    }
                int lid = Mathf.Max(3, Mathf.RoundToInt(iz * 2f / 0.145f)); float ls = iz * 2f / lid; for (int r = 0; r < lid; r++) b.Add(new(0f, high - bt - t / 2 + b.R(-0.002f, 0.002f), -iz + ls * (r + 0.5f)), new(ix * 2f, t, ls - 0.004f), Quaternion.Euler(b.R(-0.4f, 0.4f), b.R(-0.1f, 0.1f), 0f));
                int posts = size.x > 1.4f ? 3 : 2;
                foreach (int s in new[] { -1, 1 })
                {
                    float z = s * (h.z - bt / 2); for (int p = 0; p < posts; p++) { float x = Mathf.Lerp(-h.x + bw / 2, h.x - bw / 2, p / (posts - 1f)); b.Add(new(x, mid, z), new(tall, bw, bt), up, 1); }
                    for (int p = 0; p < posts - 1; p++) { float x0 = Mathf.Lerp(-h.x + bw, h.x - bw, p / (posts - 1f)), x1 = Mathf.Lerp(-h.x + bw, h.x - bw, (p + 1f) / (posts - 1f)); foreach (float y in new[] { low + bw / 2, high - bw / 2 }) b.Add(new((x0 + x1) / 2f, y, z), new(x1 - x0 - (posts > 2 ? bw * 0.5f : 0f), bw, bt), Quaternion.identity, 1); if (kind != 1) { float dx = x1 - x0 - bw * 0.9f, dy = tall - bw * 2f; b.Add(new((x0 + x1) / 2f, mid, z - s * 0.002f), new(Mathf.Sqrt(dx * dx + dy * dy) * 0.985f, bw * 0.9f, bt - 0.004f), Quaternion.Euler(0f, 0f, (p % 2 == 0 ? 1f : -1f) * Mathf.Atan2(dy, dx) * Mathf.Rad2Deg), 1); } }
                    float ex = s * (h.x - bt / 2); foreach (int q in new[] { -1, 1 }) b.Add(new(ex, mid, q * (h.z - bt - bw / 2)), new(tall, bt, bw), up, 1); foreach (float y in new[] { low + bw / 2, high - bw / 2 }) b.Add(new(ex, y, 0f), new(iz * 2f - bw * 2f, bw, bt), Quaternion.Euler(0f, 90f, 0f), 1);
                    b.Add(new(0f, skid / 2, s * (h.z - 0.09f)), new(size.x - 0.04f, skid, 0.1f), Quaternion.identity, 1); foreach (int q in new[] { -1, 1 }) b.Add(new(q * (h.x - bw / 2), high - bt / 2, 0f), new(size.z - 0.01f, bt, bw), Quaternion.Euler(0f, 90f, 0f), 1);
                    // steel straps wrapped around the corners, with bolt heads
                    foreach (int q in new[] { -1, 1 }) foreach (float y in new[] { low + 0.07f, high - 0.07f })
                    {
                        b.Add(new(q * (h.x - 0.06f), y, s * (h.z + 0.0015f)), new(0.124f, 0.045f, 0.003f), Quaternion.identity, 2, 0.001f); b.Add(new(q * (h.x + 0.0015f), y, s * (h.z - 0.06f)), new(0.124f, 0.045f, 0.003f), Quaternion.Euler(0f, 90f, 0f), 2, 0.001f);
                        foreach (float o in new[] { 0.035f, 0.095f }) { b.Add(new(q * (h.x - o), y, s * (h.z + 0.005f)), new(0.014f, 0.014f, 0.006f), Quaternion.Euler(0f, 0f, 45f), 2, 0.002f); b.Add(new(q * (h.x + 0.005f), y, s * (h.z - o)), new(0.014f, 0.014f, 0.006f), Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(0f, 0f, 45f), 2, 0.002f); }
                    }
                }
                mesh = b.Done(name);
            }
            var tint = kind == 0 ? Board("Crate", new Color(1f, 0.93f, 0.82f)) : kind == 1 ? Board("CrateGrey", new Color(0.80f, 0.84f, 0.86f)) : Board("CrateDark", new Color(0.72f, 0.64f, 0.56f));
            var g = Show("Crate", mesh, tint, at, yaw, parent); var c = g.AddComponent<BoxCollider>(); c.center = new(0f, size.y / 2f, 0f); c.size = size; g.AddComponent<Surface>().Kind = SurfaceKind.Wood; return g;
        }
        static readonly HashSet<string> made = new();

        /// <summary>A hoarding: rows of boards butted end to end at staggered joints, nailed to the uprights behind.</summary>
        public static void Boards(Vector3 min, Vector3 max, Transform parent)
        {
            var solid = Kit.Block("Wood", min, max, SurfaceKind.Wood, parent); Object.DestroyImmediate(solid.GetComponent<MeshRenderer>()); Object.DestroyImmediate(solid.GetComponent<MeshFilter>());
            Vector3 size = max - min, mid = (min + max) / 2f; bool along = size.x > size.z; float length = along ? size.x : size.z; int seed = Mathf.RoundToInt(min.x * 31f + min.z * 17f + min.y * 5f); var b = new Builder(seed); int rows = Mathf.Max(2, Mathf.RoundToInt(size.y / 0.17f)); float step = size.y / rows; const float t = 0.028f;
            for (int r = 0; r < rows; r++)
            {
                float y = -size.y / 2f + step * (r + 0.5f), x = -length / 2f; int joints = Mathf.Max(1, Mathf.RoundToInt(length / 1.6f)); int first = joints > 1 ? 1 + r % 2 : joints;
                for (int k = 0; k < joints;) { int span = Mathf.Min(k == 0 ? first : 2, joints - k); float len = span * length / joints; float over = r % 5 == 2 ? b.R(0f, 0.05f) : b.R(-0.01f, 0.015f); b.Add(new(x + len / 2f + (k + span == joints ? over / 2f : 0f), y + b.R(-0.003f, 0.003f), b.R(-0.004f, 0.004f)), new(len - 0.0015f + (k + span == joints ? over : 0f), step - b.R(0.001f, 0.006f), t + b.R(-0.004f, 0.004f)), Quaternion.Euler(b.R(-0.9f, 0.9f), b.R(-0.15f, 0.15f), b.R(-0.15f, 0.15f))); foreach (float o in new[] { 0.04f, len - 0.04f }) foreach (float q in new[] { -0.045f, 0.045f }) foreach (int s in new[] { -1, 1 }) b.Add(new(x + o, y + q, s * 0.0185f), new(0.009f, 0.009f, 0.004f), Quaternion.Euler(0f, 0f, 45f), 2, 0.0015f); x += len; k += span; }
            }
            Show("Boards", b.Done("Boards_" + seed), Board("Crate", new Color(1f, 0.93f, 0.82f)), mid, along ? 0f : 90f, parent);
        }
    }
}
