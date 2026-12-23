using System;
using Brassfall.Sim;
using UnityEngine;

namespace Brassfall.Editor
{
    /// <summary>Small things without collision that make a place look used. Added after a map is built, so the layout never changes.</summary>
    public static partial class MapScenes
    {
        static readonly Color ink = new(0.10f, 0.08f, 0.07f), chalk = new(0.90f, 0.86f, 0.74f);

        static void Details(string map)
        {
            m.Use("Paper0", Mason.Plant("Paper0", new Color(0.62f, 0.60f, 0.54f))); m.Use("Paper1", Mason.Plant("Paper1", new Color(0.46f, 0.38f, 0.27f))); m.Use("Can0", RenderSetup.Lit("Can0", new Color(0.40f, 0.05f, 0.04f), 0.4f, 0.6f)); m.Use("Can1", RenderSetup.Lit("Can1", new Color(0.55f, 0.56f, 0.57f), 0.9f, 0.6f)); m.Use("Bottle", RenderSetup.Lit("Bottle", new Color(0.03f, 0.10f, 0.05f), 0f, 0.92f));
            m.Use("Fall0", Mason.Plant("Fall0", new Color(0.36f, 0.17f, 0.04f))); m.Use("Fall1", Mason.Plant("Fall1", new Color(0.26f, 0.09f, 0.03f))); m.Use("Dry", Mason.Plant("Dry", new Color(0.38f, 0.30f, 0.15f)));
            switch (map)
            {
                case "KilnStreet": Litter(150, -46, 12, 46, 23, 0); Litter(150, -46, -23, 46, -12, 0); Chips("Brick", 160, -46, -23, 46, 23, 0, 0.09f); Fallen(500, -46, 10, 46, 23, 0); break;
                case "Line6Terminus": Station(); break;
                case "ColdLedger":
                    Pair(s => { foreach (var (x0, z0, x1, z1) in new[] { (17f, 13.2f, 24.6f, 19.2f), (32.4f, -4.4f, 38.4f, 4.6f), (26.6f, 9.4f, 34f, 15f), (18.4f, -18.4f, 25f, -12.4f), (29f, -21.5f, 35.4f, -13.4f) }) { Drift(s * x0, z0, s * x1, z0); Drift(s * x0, z1, s * x1, z1); Drift(s * x0, z0, s * x0, z1); Drift(s * x1, z0, s * x1, z1); } Drift(s * 47.5f, -26, s * 47.5f, 26); Drift(s * 0.6f, 26.4f, s * 47, 26.4f); Drift(s * 0.6f, -26.3f, s * 47, -26.3f); Drift(s * 1.2f, 9.5f, s * 8.4f, 9.5f); Drift(s * 1.2f, -9.5f, s * 8.4f, -9.5f); });
                    Litter(170, -14, -8, 14, 8, 0.02f, papers: true); Chips("Cliff", 150, -46, -26, 46, -10, 0, 0.14f); Chips("Cliff", 150, -46, 10, 46, 26, 0, 0.14f); break;
                case "TurbineHall":
                    Litter(90, -33, -13, 33, 13, 0); Litter(80, -46, 15, 46, 26, 0, papers: true); Litter(80, -46, -26, 46, -15, 0); Chips("Concrete", 140, -47, -26, 47, 26, 0, 0.05f); foreach (int f in new[] { -1, 1 }) Beams("GreenIron", 34.6f, 47.8f, f * 1f, f * 13.8f, 5.86f, 3.2f, 0.16f, 0.32f);
                    Pair(s => { foreach (float z in new[] { -4.2f, 4.2f }) m.Pipe("Pipe", V(s * 34.6f, 5.3f, z), V(s * 47.8f, 5.3f, z), 0.12f); foreach (int f in new[] { -1, 1 }) { float w = f > 0 ? 2.2f : -2f; for (int i = 0; i < 9; i++) m.Turned("Frame", V(s * 38.1f, 1.2f + i * 0.11f, w + f * 0.02f), V(1.3f, 0.03f, 0.07f), Quaternion.Euler(f * 35f, 0, 0), SurfaceKind.Metal, false, 0.004f); m.Trim("Frame", V(s * 39.2f, 0.25f, w), V(s * 40.1f, 2.3f, w + f * 0.03f)); m.Trim("Brass", V(s * 39.28f, 1.2f, w), V(s * 39.34f, 1.35f, w + f * 0.09f)); } foreach (float x in new[] { 37.2f, 40.4f }) { Poster(V(s * (x + (x < 38 ? -0.02f : 0.02f)), 1.7f, 0.1f), x < 38 ? 90 * s : -90 * s, 2.4f, 0.8f, "Ink4", chalk, "COMPRESSOR " + (s < 0 ? 1 : 2), "starts without warning"); } m.Trim("Rib", V(s * 37.1f, 2.7f, -2.1f), V(s * 40.5f, 2.84f, 2.3f)); m.Trim("Rib", V(s * 37.12f, 0, -2.08f), V(s * 40.48f, 0.16f, 2.28f)); m.Pipe("Pipe", V(s * 38.8f, 2.8f, 0), V(s * 38.8f, 5.9f, 0), 0.22f); Poster(V(s * 47.9f, 2.4f, 0), 90 * s, 3.4f, 1.1f, "Ink4", chalk, s < 0 ? "WEST BAY" : "EAST BAY", "ear protection past this door"); foreach (float x in new[] { 6f, 20f, 29f }) Poster(V(s * x, 2.0f, 13.93f), 0, 1.0f, 0.7f, "Ink3", ink, "DANGER", "11 000 V"); Poster(V(s * 14.2f, 1.75f, -13.93f), 180, 1.4f, 1.9f, "Ink1", chalk, "", "SHIFT RULES", "1. gloves on", "2. lamp checked", "3. never alone", ""); }); break;
                case "RedQuarry":
                    Chips("RedRock", 520, -46, -26, 46, -8, 0, 0.20f); Chips("RedRock", 260, -46, -8, -24, 26, 0, 0.18f); Chips("RedRock", 260, 24, -8, 46, 26, 0, 0.18f); Chips("PaleMarble", 260, -22, -8, 22, 8, -2.2f, 0.16f); Chips("PaleMarble", 260, -22, 13, 22, 26, 2.2f, 0.18f); Pair(s => { Tufts(420, s * 25f, -26, s * 47f, 26); Tufts(160, s * 1f, -26.4f, s * 24f, -24f); }); Litter(50, -20, -24, 20, -12, 0); break;
                case "MonsoonMarket": Litter(260, -14, -9.5f, 14, 9.5f, 0.03f); Litter(180, -46, 11, 46, 22.6f, 0); Litter(180, -46, -23.6f, 46, -11, 0); break;
                case "Sanatorium": Fallen(5200, -47, -26, 47, -8.4f, 0); Fallen(1500, -46, 12, 46, 26, 0); Fallen(260, -46, -8, -18, 11, 0); Fallen(260, 18, -8, 46, 11, 0); Litter(230, -16.6f, -7.6f, 16.6f, 10.6f, 0.02f, papers: true); Chips("Peel", 150, -17.6f, -9, 17.6f, 12, 0.02f, 0.05f); break;
            }
        }

        static void Litter(int n, float x0, float z0, float x1, float z1, float y, bool papers = false)
        {
            for (int i = 0; i < n; i++)
            {
                var at = V(m.R(x0, x1), y, m.R(z0, z1)); float a = m.R(0, 6.28f); var u = V(Mathf.Cos(a), 0, Mathf.Sin(a)); var w = V(-u.z, 0, u.x);
                if (papers || i % 5 < 3) { float l = m.R(0.10f, 0.15f), b = l * 0.71f; string mat = m.Rng.Next(3) == 0 ? "Paper1" : "Paper0"; float lift = m.R(0.004f, 0.035f); Vector3 mid = at + Vector3.up * 0.005f; m.Face(mat, Vector3.up, mid - u * l - w * b, mid - u * l + w * b, mid + w * b, mid - w * b); m.Face(mat, Vector3.up, mid - w * b, mid + w * b, mid + u * l + w * b + Vector3.up * lift, mid + u * l - w * b + Vector3.up * lift); }
                else if (i % 5 == 3) m.Rod(m.Rng.Next(2) == 0 ? "Can0" : "Can1", at + V(0, 0.033f, 0), at + V(0, 0.033f, 0) + u * 0.115f, 0.032f, 12);
                else { m.Rod("Bottle", at + V(0, 0.036f, 0), at + V(0, 0.036f, 0) + u * 0.16f, 0.035f, 12); m.Rod("Bottle", at + V(0, 0.036f, 0) + u * 0.16f, at + V(0, 0.036f, 0) + u * 0.25f, 0.035f, 12, SurfaceKind.Glass, false, 0.013f); }
            }
        }
        /// <summary>Broken bits lying about, many small and a few large.</summary>
        static void Chips(string mat, int n, float x0, float z0, float x1, float z1, float y, float max) { for (int i = 0; i < n; i++) { float s = Mathf.Lerp(0.025f, max, Mathf.Pow(m.R(0, 1), 3f)); var c = V(m.R(x0, x1), y + s * 0.2f, m.R(z0, z1)); m.Turned(mat, c, V(s * m.R(0.8f, 1.7f), s * m.R(0.5f, 0.9f), s), Quaternion.Euler(m.R(-35, 35), m.R(0, 360), m.R(-35, 35)), SurfaceKind.Concrete, false, s * 0.2f); } }
        static void Fallen(int n, float x0, float z0, float x1, float z1, float y) { for (int i = 0; i < n; i++) { float a = m.R(0, 6.28f); var u = V(Mathf.Cos(a), m.R(-0.02f, 0.25f), Mathf.Sin(a)).normalized; m.Leaf(m.Rng.Next(3) == 0 ? "Fall1" : "Fall0", V(m.R(x0, x1), y + 0.008f, m.R(z0, z1)), u, V(-u.z, m.R(-0.2f, 0.2f), u.x).normalized, m.R(0.05f, 0.10f), m.R(0.03f, 0.06f)); } }
        static void Tufts(int n, float x0, float z0, float x1, float z1) { for (int i = 0; i < n; i++) { var at = V(m.R(x0, x1), -0.01f, m.R(z0, z1)); float h = m.R(0.10f, 0.30f); for (int k = 0; k < 14; k++) { float a = m.R(0, 6.28f); var d = V(Mathf.Cos(a), 0, Mathf.Sin(a)); m.Leaf("Dry", at + d * 0.03f, (Vector3.up + d * m.R(0.1f, 0.9f)).normalized, V(-d.z, 0, d.x), h * m.R(0.6f, 1.2f), 0.010f); } } }
        /// <summary>Snow blown against the foot of a wall.</summary>
        static void Drift(float x0, float z0, float x1, float z1) { float len = Mathf.Abs(x1 - x0) + Mathf.Abs(z1 - z0); int n = Mathf.Max(2, (int)(len / 0.9f)); for (int i = 0; i <= n; i++) { float t = i / (float)n; m.Turned("Snow", V(Mathf.Lerp(x0, x1, t) + m.R(-0.12f, 0.12f), m.R(-0.10f, 0.02f), Mathf.Lerp(z0, z1, t) + m.R(-0.12f, 0.12f)), V(m.R(1.1f, 1.7f), m.R(0.30f, 0.50f), m.R(1.1f, 1.7f)), Quaternion.Euler(m.R(-9, 9), m.R(0, 90), m.R(-9, 9)), SurfaceKind.Snow, false, 0.14f); } }
        /// <summary>Roof beams across a room, one every few metres.</summary>
        static void Beams(string mat, float x0, float x1, float z0, float z1, float top, float step, float w, float h) { foreach (int s in x0 >= 0 ? new[] { -1, 1 } : new[] { 1 }) for (float x = x0 + step / 2; x < x1; x += step) m.Box(mat, V(s * x - w / 2, top - h, z0), V(s * x + w / 2, top, z1), SurfaceKind.Metal, false); }

        static void Station()
        {
            foreach (int f in new[] { -1, 1 }) { Beams("Trim", -47.8f, 47.8f, f * 13.3f, f * 26.4f, 4.4f, 3.4f, 0.34f, 0.36f); m.Box("Trim", V(-47.8f, 4.02f, f * 19.8f), V(47.8f, 4.4f, f * 20.2f), SurfaceKind.Concrete, false); }
            // soil: nothing outside the rooms may show, not even through a crack
            foreach (var (a, b) in new[] { (V(-56, -1.9f, -36), V(56, -1.6f, 36)), (V(-56, 9.6f, -36), V(56, 10f, 36)), (V(-56, -1.9f, -36), V(56, 10f, -35)), (V(-56, -1.9f, 35), V(56, 10f, 36)), (V(-57, -1.9f, -36), V(-56, 10f, 36)), (V(56, -1.9f, -36), V(57, 10f, 36)) }) m.Box("Dark", a, b, SurfaceKind.Dirt, false);
            Beams("Rib", 34.4f, 47.9f, -12.3f, 12.3f, 5f, 3.3f, 0.2f, 0.34f);
            Pair(s =>
            {   // kiosks: tiled foot, cornice and a paper on every blank side
                foreach (int f in new[] { -1, 1 })
                {
                    float z0 = f * 6.9f, z1 = f * 9.7f; m.Trim("RedTile", V(s * 16.57f, 0, z0 - f * 0.03f), V(s * 18.83f, 0.8f, z1 + f * 0.03f)); m.Trim("Brass", V(s * 16.56f, 0.8f, z0 - f * 0.04f), V(s * 18.84f, 0.84f, z1 + f * 0.04f));
                    Poster(V(s * 16.58f, 1.7f, f * 8.3f), 90 * s, 1.5f, 1.3f, f > 0 ? "Ink2" : "Ink4", chalk, f > 0 ? "THE EVENING" : "HOT SOUP", f > 0 ? "LANTERN" : "AND BREAD", f > 0 ? "every day at 5" : "3 coins"); Poster(V(s * 18.82f, 1.7f, f * 8.3f), -90 * s, 1.5f, 1.3f, "Ink1", chalk, "NIGHT TRAINS", "BLANKETS FREE");
                }
                foreach (int f in new[] { -1, 1 }) { Poster(V(s * 1.62f, 1.6f, f * 10.9f), -90 * s, 1.6f, 1.4f, s < 0 ? "Ink2" : "Ink4", chalk, "LOST", "PROPERTY", "ask at window 3"); }
                Litter(110, Mathf.Min(s * 1, s * 47), 14, Mathf.Max(s * 1, s * 47), 26, 0); Litter(60, Mathf.Min(s * 1, s * 47), 6.8f, Mathf.Max(s * 1, s * 47), 12, 0); Litter(60, Mathf.Min(s * 1, s * 47), -12, Mathf.Max(s * 1, s * 47), -6.8f, 0); Litter(40, Mathf.Min(s * 1, s * 26), -2.8f, Mathf.Max(s * 1, s * 26), 2.8f, 0); Litter(50, Mathf.Min(s * 1, s * 26), 3.4f, Mathf.Max(s * 1, s * 26), 6f, -1.09f); Litter(60, Mathf.Min(s * 1, s * 47), -26, Mathf.Max(s * 1, s * 47), -14, 0);
            });
            foreach (int f in new[] { -1, 1 }) { m.Trim("RedTile", V(-1.63f, 0, f * 9.37f), V(1.63f, 0.8f, f * 12.4f)); m.Trim("Rib", V(-1.7f, 2.5f, f * 9.3f), V(1.7f, 2.62f, f * 12.4f)); m.Box("DoorPaint", V(-0.55f, 0.02f, f * 9.38f), V(0.55f, 2.1f, f * 9.34f), SurfaceKind.Wood, false); }
        }
    }
}
