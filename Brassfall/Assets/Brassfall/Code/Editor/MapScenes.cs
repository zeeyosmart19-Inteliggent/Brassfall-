using System;
using System.Collections.Generic;
using System.Linq;
using Brassfall.Core;
using Brassfall.Sim;
using Brassfall.UI;
using Brassfall.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Brassfall.Editor
{
    /// <summary>Builds the maps after Drydock Nine. Every map is about 96 by 54 metres, west team -X, east team +X, lanes A north, B middle, C south. What matters for the fight is mirrored, so neither end is better.</summary>
    public static partial class MapScenes
    {
        sealed class Plan { public string Name; public Action Make; public Vector3 Sun; public float Lux, Kelvin, Exposure, Fog, Adapt, Ambient = 1.4f; public Vector3 Menu; public float MenuYaw; public Vector3 A, B, C; public float Clouds = 0.55f, Probe = 1.25f, Lamps = 1f; public (string label, Vector3 at, Vector3 to, float fov)[] Views; }
        static Mason m; static Transform props, paint; static Plan now;
        public static string PathOf(string name) => "Assets/Brassfall/Maps/" + name + ".unity";
        static Vector3 V(float x, float y, float z) => new(x, y, z);

        /// <summary>Builds every map, or those named with -bfMaps A,B.</summary>
        public static void Build()
        {
            int code = 0; string only = Capture.Arg("-bfMaps", null);
            foreach (var p in Plans().Concat(OpenPlans())) { if (only != null && !only.Split(',').Contains(p.Name)) continue; try { Make(p); Debug.Log("MAPBUILD_OK " + p.Name); } catch (Exception e) { Debug.LogError("MAPBUILD_BAD " + p.Name); Debug.LogException(e); code = 3; } }
            Scenes(); AssetDatabase.SaveAssets(); Batch.Exit(code);
        }

        /// <summary>The start scene, then every map in menu order.</summary>
        public static void Scenes()
        {
            const string boot = "Assets/Brassfall/Maps/Boot.unity"; EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); new GameObject("Boot").AddComponent<MapBoot>(); var c = new GameObject("Black").AddComponent<Camera>(); c.gameObject.AddComponent<HDAdditionalCameraData>().clearColorMode = HDAdditionalCameraData.ClearColorMode.Color; c.GetComponent<HDAdditionalCameraData>().backgroundColorHDR = Color.black; EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), boot); List();
        }

        /// <summary>Puts the start scene and every finished map in the build list.</summary>
        public static void List()
        {
            EditorBuildSettings.scenes = new[] { "Assets/Brassfall/Maps/Boot.unity" }.Concat(MapList.All.Select(x => PathOf(x.Scene)).Where(System.IO.File.Exists)).Append("Assets/Brassfall/Maps/ProvingGround.unity").Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
        }

        /// <summary>Looks for the best place for the two soldiers of the menu: free ground, nothing in front of them, light on their faces and a view behind them.</summary>
        static (Vector3 at, float yaw) FindMenu(Plan p)
        {
            Physics.SyncTransforms(); var sun = -(Quaternion.Euler(p.Sun) * Vector3.forward); var lamps = UnityEngine.Object.FindObjectsByType<Light>().Where(l => l.name == "Lamp" && l.intensity > 1f).ToArray(); float best = float.MinValue; Vector3 spot = p.Menu; float face = p.MenuYaw;
            bool Free(Vector3 q) => !Physics.CheckCapsule(q + Vector3.up * 0.55f, q + Vector3.up * 1.75f, 0.5f, 1, QueryTriggerInteraction.Ignore);
            float grey = Mathf.Pow(2f, p.Exposure) * 2.5f; // what a middle grey needs here, in lux
            for (float x = -46f; x <= -3f; x += 1.5f) for (float z = -25.5f; z <= 25.5f; z += 1.5f)
            {
                var at = V(x, 0.02f, z); if (!Physics.Raycast(at + Vector3.up * 1.5f, Vector3.down, out var floor, 1.7f, 1) || Mathf.Abs(floor.point.y) > 0.06f || !Free(at)) continue;
                for (int yaw = 0; yaw < 360; yaw += 20)
                {
                    var turn = Quaternion.Euler(0, yaw, 0); var a = at + turn * V(-0.62f, 0, 0); var b = at + turn * V(0.62f, 0, -0.35f); var eye = at + turn * V(0.75f, 1.42f, 2.75f); if (!Free(a) || !Free(b) || Physics.CheckSphere(eye, 0.6f, 1, QueryTriggerInteraction.Ignore)) continue;
                    if (new[] { a, b, b + turn * V(1f, 0, 0) }.Any(q => Physics.Linecast(eye, q + Vector3.up * 0.4f, 1) || Physics.Linecast(eye, q + Vector3.up * 1.6f, 1))) continue;
                    var chest = at + Vector3.up * 1.35f; var front = turn * Vector3.forward; float light = 0f; if (!Physics.Raycast(chest, sun, 120f, 1)) light += p.Lux * Mathf.Max(0f, Vector3.Dot(sun, front)) * 0.7f;
                    foreach (var l in lamps) { var to = l.transform.position - chest; float d = to.magnitude; if (d > l.range || l.type == LightType.Spot && Vector3.Angle(-to, l.transform.forward) > l.spotAngle * 0.5f || Physics.Raycast(chest, to / d, d - 0.25f, 1)) continue; light += l.intensity / 12.57f / (d * d) * Mathf.Max(0f, Vector3.Dot(to / d, front)); }
                    float view = 0f; for (int i = -3; i <= 3; i++) view += Physics.Raycast(eye, turn * Quaternion.Euler(0, 180 + i * 9 + 4, 0) * Vector3.forward, out var w, 40f, 1) ? w.distance : 40f; view /= 7f;
                    float bright = Mathf.Log(Mathf.Max(light, 1f) / grey, 2f), score = -Mathf.Abs(bright - 0.6f) * 1.4f + Mathf.Min(view, 26f) / 9f; if (score > best) { best = score; spot = at; face = yaw; }
                }
            }
            Debug.Log($"MENU {p.Name} {spot} {face} score {best:F1}"); return (spot, face);
        }

        static void Make(Plan p)
        {
            now = p; EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); var look = RenderSetup.CreateLook(p.Name, p.Sun, p.Lux, p.Kelvin, p.Exposure, p.Fog, p.Adapt, p.Ambient); if (look.TryGet(out CloudLayer cl)) { cl.opacity.Override(Mathf.Clamp01(p.Clouds + 0.2f)); cl.layerA.opacityR.Override(p.Clouds); cl.layerA.opacityG.Override(p.Clouds * 0.8f); }
            m = new Mason(p.Name, p.Name.Length * 131 + p.Name[0]) { Power = p.Lamps }; props = new GameObject("Props").transform; paint = new GameObject("Paint").transform; p.Make(); Details(p.Name); m.Finish(); Nature.Finish(p.Name); Limits(); Markers(p);
            foreach (var d in paint.GetComponentsInChildren<DecalProjector>()) d.drawDistance = 38f;
            var area = new Bounds(V(0, 3.4f, 0), V(97, 14, 55)); LightBake.Prepare(area, p.Probe); foreach (var (c, size) in Halls(p.Name)) LightBake.Mirror(p.Name, c, size + Vector3.one * 0.6f, 0f, 0.2f); if (p.Name == "Line6Terminus") new GameObject("Underground"); LightBake.Walkable(area, $"Assets/Brassfall/Maps/{p.Name}_Nav.asset");
            RangeScene.AddPlayer(V(-41f, 0.1f, 2f), 90f); RangeScene.AddMatch(); var ui = UnityEngine.Object.FindAnyObjectByType<GameUi>(); if (p.Name is "KilnStreet" or "RedQuarry" or "MonsoonMarket" or "FernwoodVale" or "FrostpinePass") (ui.MenuSpot, ui.MenuYaw) = FindMenu(p); else { ui.MenuSpot = p.Menu; ui.MenuYaw = p.MenuYaw; } EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), PathOf(p.Name));
        }

        /// <summary>Rooms that need reflections of their own, or shiny floors inside would mirror the open sky.</summary>
        static (Vector3, Vector3)[] Halls(string map) => map switch
        {
            "KilnStreet" => new[] { (V(-9.4f, 3.6f, 0), V(7.2f, 7.2f, 16)), (V(9.4f, 3.6f, 0), V(7.2f, 7.2f, 16)) },
            "Line6Terminus" => new[] { (V(0, 3.4f, 0), V(68, 9f, 25)), (V(0, 2.1f, 19.8f), V(96, 4.6f, 13.6f)), (V(0, 2.1f, -19.8f), V(96, 4.6f, 13.6f)), (V(-41, 2.4f, 0), V(14, 5.2f, 25)), (V(41, 2.4f, 0), V(14, 5.2f, 25)) },
            "ColdLedger" => new[] { (V(0, 3.4f, 0), V(29.6f, 7.4f, 17.6f)) },
            "TurbineHall" => new[] { (V(0, 5.6f, 0), V(68, 12f, 28)), (V(0, 2.6f, 20.6f), V(96, 5.6f, 13)), (V(0, 2.6f, -20.6f), V(96, 5.6f, 13)), (V(-41, 2.8f, 0), V(13.6f, 6f, 28)), (V(41, 2.8f, 0), V(13.6f, 6f, 28)) },
            "RedQuarry" => new[] { (V(0, 2.2f, -18f), V(37, 4.8f, 10)) },
            "MonsoonMarket" => new[] { (V(0, 2.4f, 0), V(29, 5.2f, 19.4f)) },
            _ => new[] { (V(0, 1.9f, 1.4f), V(12, 4f, 5.4f)), (V(-11.4f, 1.9f, 1.4f), V(11, 4f, 5.4f)), (V(11.4f, 1.9f, 1.4f), V(11, 4f, 5.4f)), (V(0, 1.9f, 7.5f), V(33.6f, 4f, 6.6f)), (V(0, 1.9f, -4.7f), V(33.6f, 4f, 6.4f)) }
        };

        static void Limits()
        {
            var g = new GameObject("Limits").transform; void L(Vector3 c, Vector3 s) { var b = new GameObject("Limit").AddComponent<BoxCollider>(); b.transform.position = c; b.size = s; b.transform.SetParent(g, true); b.gameObject.layer = 2; }
            L(V(0, 8, -27.2f), V(98, 30, 0.4f)); L(V(0, 8, 27.2f), V(98, 30, 0.4f)); L(V(-48.2f, 8, 0), V(0.4f, 30, 56)); L(V(48.2f, 8, 0), V(0.4f, 30, 56));
        }

        static void Markers(Plan p)
        {
            var g = new GameObject("Markers").transform; void Spawn(string n, int t, bool ahead, Vector3 at) { var s = new GameObject(n).AddComponent<SpawnPoint>(); s.Team = t; s.Forward = ahead; s.transform.SetPositionAndRotation(at, Quaternion.Euler(0, t == 0 ? 90 : -90, 0)); s.transform.SetParent(g); }
            for (int t = 0; t < 2; t++) for (int i = 0; i < 8; i++) { int s = t == 0 ? -1 : 1; Spawn($"Spawn_{t}_{i}", t, false, V(s * (43f + i / 4 * 2.4f), 0.05f, -7f + i % 4 * 4.4f)); Spawn($"Forward_{t}_{i}", t, true, V(s * 28.9f, 0.05f, -9.4f + i * 1.7f)); }
            foreach (var (l, at) in new[] { ("A", p.A), ("B", p.B), ("C", p.C) }) { var z = new GameObject("Zone_" + l).AddComponent<ObjectiveZone>(); z.Label = l; z.Radius = 4.5f; z.transform.position = at; z.transform.SetParent(g); } foreach (var v in p.Views) RenderSetup.Viewpoint(v.label, v.at, v.to, v.fov);
        }

        // ---------------------------------------------------------------- small helpers
        static void Pair(Action<int> f) { f(-1); f(1); }
        static void Floor(string mat, float x0, float z0, float x1, float z1, SurfaceKind k = SurfaceKind.Concrete, float y = 0f, float deep = 0.6f) => m.Box(mat, V(x0, y - deep, z0), V(x1, y, z1), k, true, 0.004f);
        static void P(string id, float x, float z, float yaw = 0f, float scale = 1f, float y = 0f) => Kit.Prop(id, V(x, y, z), yaw, scale, props);
        static void Piece(string id, float x, float z, float yaw = 0f, float y = 0f) => Kit.Piece(id, V(x, y, z), yaw, props);
        static void Crate(float x, float z, float yaw, float size = 2.2f, float y = 0f) => Woodwork.Crate(V(x, y, z), yaw, V(Mathf.Round(82f * size) / 100f, Mathf.Round(34f * size) / 100f, Mathf.Round(42f * size) / 100f), props);
        static void Crates(float x, float z, float yaw, int high = 2, float size = 2.3f, float y = 0f) { for (int i = 0; i < high; i++) Crate(x + i * 0.05f, z - i * 0.04f, yaw + i * 7f, size, y + i * Mathf.Round(34f * size) / 100f); }
        static void Mark(string n, float x, float z, float w, float h, float turn = 0f, float strength = 1f, float y = 0f) => Kit.Decal(n, V(x, y, z), Vector3.up, w, h, turn, paint, strength);
        static void OnWall(string n, Vector3 at, Vector3 face, float w, float h, float strength = 1f) => Kit.Decal(n, at, face, w, h, 0f, paint, strength);
        /// <summary>Wear on the ground: spills, cracks, dirt, puddles.</summary>
        static void Wear(int n, float x0, float z0, float x1, float z1, float y, params string[] kinds) { for (int i = 0; i < n; i++) { float s = m.R(1.4f, 4.4f); string k = kinds[i % kinds.Length]; Mark(k, m.R(x0, x1), m.R(z0, z1), s, s * m.R(0.7f, 1f), m.R(0, 360), m.R(0.45f, 0.95f), y); } }
        static void WallWear(int n, float x0, float x1, float z, float face, float y = 0f) { for (int i = 0; i < n; i++) { float x = m.R(x0, x1); OnWall(i % 2 == 0 ? "streaks" : "grime", V(x, y + (i % 2 == 0 ? 2.4f : 0.5f), z), V(0, 0, face), m.R(1.8f, 3.6f), i % 2 == 0 ? 2.6f : 1.1f, m.R(0.4f, 0.9f)); } }
        static void WireRun(Vector3 a, Vector3 b, float sag, float r = 0.012f) { const int n = 10; Vector3 last = a; for (int i = 1; i <= n; i++) { float t = i / (float)n; var p = Vector3.Lerp(a, b, t) - Vector3.up * sag * 4f * t * (1 - t); m.Rod("Rail", last, p, r, 6); last = p; } }
        /// <summary>A lamp on a wall bracket.</summary>
        static void WallLamp(Vector3 at, Vector3 out_, float lumen = 26000f, float kelvin = 3000f, bool shadows = false) { m.Rod("Rail", at, at + out_ * 0.35f + Vector3.up * 0.1f, 0.018f, 8); var h = at + out_ * 0.38f; m.Rod("GreenIron", h + Vector3.up * 0.12f, h - Vector3.up * 0.06f, 0.06f, 16, SurfaceKind.Metal, false, 0.19f); m.Rod("GlowWarm", h - Vector3.up * 0.06f, h - Vector3.up * 0.10f, 0.1f, 14); m.Lamp(h - Vector3.up * 0.2f, lumen, 11f, kelvin, Vector3.down + out_ * 0.3f, 140f, shadows); }
        /// <summary>A long ceiling tube light.</summary>
        static void Tube(float x, float y, float z, bool alongX, float lumen, float kelvin = 4300f, bool shadows = false, bool lit = true) { var h = alongX ? V(0.65f, 0.035f, 0.10f) : V(0.10f, 0.035f, 0.65f); m.Box("Frame", V(x, y, z) - h, V(x, y, z) + h, SurfaceKind.Metal, false); var t = alongX ? V(0.6f, 0, 0) : V(0, 0, 0.6f); foreach (int s in new[] { -1, 1 }) { var o = (alongX ? V(0, -0.05f, 0.045f) : V(0.045f, -0.05f, 0)); if (s < 0) o = Vector3.Scale(o, V(-1, 1, -1)); m.Rod(lumen > 0 ? "GlowCold" : "Trim", V(x, y, z) - t + o, V(x, y, z) + t + o, 0.018f, 8); } if (lit && lumen > 0) m.Lamp(V(x, y - 0.14f, z), lumen, 12f, kelvin * 1.3f, Vector3.down, 150f, shadows); }
        static readonly string[] greens = { "Leaf0", "Leaf1", "Leaf2" };
        static void Plants() { m.Use("Leaf0", Mason.Plant("0", new Color(0.065f, 0.13f, 0.035f))); m.Use("Leaf1", Mason.Plant("1", new Color(0.10f, 0.18f, 0.05f))); m.Use("Leaf2", Mason.Plant("2", new Color(0.15f, 0.20f, 0.06f))); m.Use("Blade0", Mason.Plant("Blade0", new Color(0.12f, 0.19f, 0.05f))); m.Use("Blade1", Mason.Plant("Blade1", new Color(0.21f, 0.23f, 0.09f))); m.Use("Hedge", RenderSetup.Lit("HedgeCore", new Color(0.018f, 0.032f, 0.012f), 0, 0.1f)); }
        /// <summary>Real blades standing on the ground.</summary>
        static void Blades(int tufts, float x0, float z0, float x1, float z1, Func<float, float, bool> skip = null) { for (int i = 0; i < tufts; i++) { float x = m.R(x0, x1), z = m.R(z0, z1); if (skip != null && skip(x, z)) continue; float h = m.R(0.05f, 0.13f) * (Mathf.PerlinNoise(x * 0.3f + 40, z * 0.3f + 40) + 0.55f); for (int k = 0; k < 4; k++) { float a = m.R(0, 6.28f); var d = V(Mathf.Cos(a), 0, Mathf.Sin(a)); m.Leaf(m.Rng.Next(3) == 0 ? "Blade1" : "Blade0", V(x, -0.01f, z) + d * 0.02f, (Vector3.up + d * m.R(0.15f, 0.75f)).normalized, V(-d.z, 0, d.x), h * m.R(0.7f, 1.3f), 0.011f); } } }
        /// <summary>A clipped hedge: a dark core under thousands of leaves.</summary>
        static void HedgeRow(float x0, float z0, float x1, float z1, float h, float w = 0.95f)
        {
            var c = V((x0 + x1) / 2, h / 2, (z0 + z1) / 2); var s = V(Mathf.Abs(x1 - x0) + w, h, Mathf.Abs(z1 - z0) + w); m.Turned("Hedge", c, s - V(0.34f, 0.2f, 0.34f), Quaternion.identity, SurfaceKind.Dirt, false, 0.08f); m.Solid(c, s, Quaternion.identity, SurfaceKind.Dirt);
            void Side(Vector3 o, Vector3 u, Vector3 v, Vector3 n) { int count = (int)(u.magnitude * v.magnitude * 4 * 270); for (int i = 0; i < count; i++) { var p = o + u * m.R(-1, 1) + v * m.R(-1, 1); float bump = 0.10f * (Mathf.PerlinNoise((p.x + p.z) * 1.7f + 30, p.y * 2.1f + 30) - 0.45f); var a = (n * m.R(0.1f, 0.9f) + V(m.R(-1, 1), m.R(-0.7f, 0.9f), m.R(-1, 1))).normalized; m.Leaf(greens[m.Rng.Next(5) / 2], p + n * (bump + m.R(-0.05f, 0.03f)), a, Vector3.Cross(a, V(m.R(-1, 1), m.R(-1, 1), m.R(-1, 1))).normalized, m.R(0.07f, 0.13f), m.R(0.04f, 0.07f)); } }
            foreach (int k in new[] { -1, 1 }) { Side(c + V(k * s.x / 2, 0, 0), V(0, 0, s.z / 2), V(0, h / 2, 0), V(k, 0, 0)); Side(c + V(0, 0, k * s.z / 2), V(s.x / 2, 0, 0), V(0, h / 2, 0), V(0, 0, k)); } Side(c + V(0, h / 2, 0), V(s.x / 2, 0, 0), V(0, 0, s.z / 2), Vector3.up);
        }
        /// <summary>Washing on a line, hanging in soft folds.</summary>
        static void Cloth(string mat, Vector3 top, float w, float h) { const int n = 16; float o = m.R(0, 9); Vector3 At(int i, float v) => top + V((i / (float)n - 0.5f) * w * (1f - 0.04f * v), -h * v, (Mathf.Sin(i * 1.35f + o) * 0.028f + Mathf.Sin(i * 0.5f + o) * 0.05f) * (0.35f + v)); for (int i = 0; i < n; i++) for (int k = 0; k < 4; k++) { Vector3 a = At(i, k / 4f), b = At(i + 1, k / 4f), c = At(i + 1, (k + 1) / 4f), d = At(i, (k + 1) / 4f); foreach (int s in new[] { -1, 1 }) m.Face(mat, V(0, 0, s), a, b, c, d); } }
        /// <summary>A framed notice or poster. Every text is made up for this game.</summary>
        static void Poster(Vector3 at, float yaw, float w, float h, string back, Color ink, params string[] lines) { var q = Quaternion.Euler(0, yaw, 0); m.Turned("Frame", at, V(w + 0.1f, h + 0.1f, 0.035f), q, SurfaceKind.Metal, false); m.Turned(back, at + q * V(0, 0, -0.014f), V(w, h, 0.016f), q, SurfaceKind.Plaster, false, 0.002f); for (int i = 0; i < lines.Length; i++) if (lines[i].Length > 0) Words(lines[i], at + q * V(0, h * (0.5f - (i + 0.7f) / (lines.Length + 0.4f)), -0.026f), yaw, Mathf.Min(w / Mathf.Max(3f, lines[i].Length) * 1.35f, h / lines.Length * 0.7f), ink); }
        static void Glows() { m.Use("Yellow", Surfaces.Painted("painted_plaster_wall", 1.8f, new Color(0.70f, 0.46f, 0.09f), "_Yellow")); m.Use("Ink1", RenderSetup.Lit("Ink1", new Color(0.05f, 0.12f, 0.20f), 0, 0.5f)); m.Use("Ink2", RenderSetup.Lit("Ink2", new Color(0.36f, 0.07f, 0.04f), 0, 0.5f)); m.Use("Ink3", RenderSetup.Lit("Ink3", new Color(0.62f, 0.55f, 0.38f), 0, 0.4f)); m.Use("Ink4", RenderSetup.Lit("Ink4", new Color(0.05f, 0.16f, 0.11f), 0, 0.5f)); m.Use("GlowWarm", Mason.Glow("Warm", new Color(1f, 0.62f, 0.28f), 9000f)); m.Use("GlowCold", Mason.Glow("Cold", new Color(0.82f, 0.94f, 1f), 9000f)); }
        static void Weather(bool snow, float amount, Vector3 wind) { var w = new GameObject("Weather").AddComponent<Brassfall.World.Weather>(); w.Snow = snow; w.Amount = amount; w.Wind = wind; w.Drop = Fx.WeatherDrop(snow); }
        static GameObject Bare(GameObject g) { foreach (var c in g.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c); return g; }
        /// <summary>A rolling shelf unit full of file boxes. Solid.</summary>
        static void FileShelf(float x, float z, bool alongX, float length = 3f, float high = 2.3f, float y = 0f)
        {
            Quaternion q = Quaternion.Euler(0, alongX ? 0 : 90, 0); Vector3 at = V(x, y, z); void B(string mat, Vector3 c, Vector3 s, bool solid = false) => m.Turned(mat, at + q * c, s, q, SurfaceKind.Metal, solid, 0.005f);
            foreach (float u in new[] { -length / 2, length / 2 }) B("GreenIron", V(u, high / 2, 0), V(0.05f, high, 0.62f)); int rows = Mathf.RoundToInt(high / 0.42f); for (int r = 0; r <= rows; r++) B("GreenIron", V(0, 0.08f + r * (high - 0.1f) / rows, 0), V(length, 0.03f, 0.6f)); float hy = (high - 0.1f) / rows;
            for (int r = 0; r < rows; r++) for (float u = -length / 2 + 0.06f; u < length / 2 - 0.12f;) { float w = m.R(0.07f, 0.26f), h = hy * m.R(0.66f, 0.88f); if (u + w > length / 2 - 0.05f) break; if (m.Rng.Next(9) > 0) foreach (int s in new[] { -1, 1 }) B(new[] { "Box1", "Box2", "Box3", "Box4" }[m.Rng.Next(4)], V(u + w / 2, 0.1f + r * hy + h / 2, s * m.R(0.14f, 0.16f)), V(w - 0.008f, h, 0.26f)); u += w; }
            m.Solid(at + Vector3.up * high / 2, V(length, high, 0.62f), q, SurfaceKind.Wood);
        }
        static void Boxes() { m.Use("Box1", RenderSetup.Lit("Box1", new Color(0.36f, 0.27f, 0.17f), 0, 0.2f)); m.Use("Box2", RenderSetup.Lit("Box2", new Color(0.24f, 0.10f, 0.08f), 0, 0.3f)); m.Use("Box3", RenderSetup.Lit("Box3", new Color(0.12f, 0.17f, 0.16f), 0, 0.3f)); m.Use("Box4", RenderSetup.Lit("Box4", new Color(0.50f, 0.46f, 0.38f), 0, 0.2f)); }
        /// <summary>Hills far beyond the map.</summary>
        static void Range(string mat, string cap, int n, float near, float far, float low, float high, float from = 0f, float to = 360f) { for (int i = 0; i < n; i++) { float w = Mathf.Lerp(from, to, (i + m.R(0f, 0.9f)) / n) * Mathf.Deg2Rad, h = m.R(low, high), r = h * m.R(1.0f, 1.6f), d = Mathf.Max(m.R(near, far), r * 1.3f + 70f); Peak(mat, cap, V(Mathf.Cos(w) * d, -8, Mathf.Sin(w) * d), h, r); } }
        static void Peak(string mat, string cap, Vector3 at, float h, float r)
        {
            const int N = 72, K = 26; var o = m.R(0, 99); float Rad(int i, int k) { float t = k / (float)K; float w = i % N * Mathf.PI * 2f / N, u = Mathf.Cos(w), z = Mathf.Sin(w); float ridge = 1f - Mathf.Abs(Mathf.PerlinNoise(u * 2.2f + o, z * 2.2f + o + t * 1.1f) * 2f - 1f); return r * Mathf.Pow(1 - t, 0.9f) * (0.62f + 0.55f * ridge + 0.26f * (Mathf.PerlinNoise(u * 5f + o, z * 5f + t * 6f + 20) - 0.5f) + 0.16f * (Mathf.PerlinNoise(u * 13f + o, z * 13f + t * 17f + 60) - 0.5f)); } Vector3 Pt(int i, int k) { float a = i * Mathf.PI * 2 / N; return at + V(Mathf.Cos(a) * Rad(i, k), h * k / K + (k == 0 || k == K ? 0 : h * 0.05f * (Mathf.PerlinNoise(i % N * 0.6f, k * 0.7f + o) - 0.5f)), Mathf.Sin(a) * Rad(i, k)); }
            for (int k = 0; k < K; k++) for (int i = 0; i < N; i++) { Vector3 a = Pt(i, k), b = Pt(i + 1, k), c = Pt(i + 1, k + 1), d = Pt(i, k + 1), n = (a + b + c + d) / 4 - at - Vector3.up * h * k / K * 0.6f; float steep = Vector3.Cross(b - a, d - a).normalized.y; string mm = k >= K * 0.35f && Mathf.Abs(steep) > 0.34f || k > K * 0.72f ? cap : mat; m.Face(mm, n, a, b, c); if (k < K - 1) m.Face(mm, n, a, c, d); }
        }
    }
}
