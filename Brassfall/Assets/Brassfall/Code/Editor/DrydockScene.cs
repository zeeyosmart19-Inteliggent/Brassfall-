using System;
using System.Collections.Generic;
using System.Linq;
using Brassfall.Sim;
using Brassfall.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Brassfall.Editor
{
    /// <summary>Drydock Nine: a ship-breaking yard. West team -X, east team +X. North lane = shed, middle = dock and hull, south = container quay.</summary>
    public static class DrydockScene
    {
        public const string Path = "Assets/Brassfall/Maps/DrydockNine.unity";

        public static void Build()
        {
            int code = 0;
            try { Make(); Debug.Log("DRYDOCK_OK"); } catch (Exception e) { Debug.LogException(e); code = 3; }
            Batch.Exit(code);
        }

        static void Make()
        {
            AssetDatabase.Refresh();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSetup.CreateLook("Drydock", new Vector3(25f, 24f, 0f), 90000f, 5500f, 11.7f, 700f, 3.4f, 1.5f);
            Ground(); Hull(); Shed(); Quay(); Yards(); Edges(); Skyline(); Screens(); Clutter(); Fittings(); Paint(); Markers();
            var area = new Bounds(V(0, 3.4f, 1), V(98, 14, 58)); LightBake.Prepare(area, 1f); LightBake.Walkable(area, "Assets/Brassfall/Maps/DrydockNine_Nav.asset");
            LightBake.Mirror("Shed", V(0, 3.2f, 19f), V(35, 7.6f, 14.2f)); LightBake.Mirror("HullDeck", V(-1f, 2.4f, 0), V(9.6f, 5.6f, 9.8f)); LightBake.Mirror("HullFore", V(6.6f, 2.0f, 0), V(5.4f, 4f, 8.6f)); LightBake.Mirror("OfficeW", V(-38, 1.8f, 13.5f), V(8, 3.4f, 7)); LightBake.Mirror("OfficeE", V(38, 1.8f, 13.5f), V(8, 3.4f, 7));
            RangeScene.AddPlayer(new Vector3(-40f, 0.1f, 2f), 90f); RangeScene.AddMatch();
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), Path);
            MapScenes.List();
            AssetDatabase.SaveAssets();
        }

        static Transform Group(string n) => new GameObject(n).transform;
        static Vector3 V(float x, float y, float z) => new(x, y, z);

        static void Ground()
        {
            var g = Group("Ground");
            Kit.Block("Asphalt", V(-48, -4, 8.5f), V(48, 0, 30), SurfaceKind.Concrete, g); Kit.Block("Pavement", V(-48, -4, -27), V(48, 0, -8.5f), SurfaceKind.Concrete, g);
            Kit.Block("Asphalt", V(-48, -4, -8.5f), V(-24, 0, 8.5f), SurfaceKind.Concrete, g); Kit.Block("Asphalt", V(26, -4, -8.5f), V(48, 0, 8.5f), SurfaceKind.Concrete, g);
            Kit.Block("Mud", V(-24, -4, -8.5f), V(26, -3, 8.5f), SurfaceKind.Dirt, g);
            foreach (float z in new[] { -8.5f, 8.5f }) { float s = Mathf.Sign(z); Kit.Block("Concrete", V(-24, -3.2f, Mathf.Min(z, z - s * 0.35f)), V(26, 0.02f, Mathf.Max(z, z - s * 0.35f)), SurfaceKind.Concrete, g); Kit.Block("Concrete", V(-24, -3.2f, Mathf.Min(z, z - s * 0.9f)), V(26, -2.55f, Mathf.Max(z, z - s * 0.9f)), SurfaceKind.Concrete, g); }
            // ramps into the dock at the west end, stairs at the east end
            var ramp = Kit.Block("Concrete", V(-5.4f, -0.5f, -3.2f), V(5.4f, 0, 3.2f), SurfaceKind.Concrete, g); ramp.name = "Ramp"; float len = Mathf.Sqrt(10f * 10f + 3f * 3f); ramp.transform.localScale = V(len, 0.5f, 6.4f); ramp.transform.SetPositionAndRotation(V(-19f, -1.5f, 0f) - Quaternion.Euler(0, 0, -16.7f) * V(0, 0.25f, 0), Quaternion.Euler(0, 0, -16.7f));
            Kit.Piece("Stairs3", V(21.3f, -3, 6.6f), 0, g); Kit.Piece("Stairs3", V(21.3f, -3, -6.6f), 0, g);
            foreach (float z in new[] { -8.75f, 8.75f }) for (int i = 0; i < 16; i++) { float x = -24 + i * 3.1f; if ((z < 0 && x > 0.2f && x < 5.2f) || (z > 0 && x > 4.0f && x < 9.6f) || x > 20) continue; Kit.Piece("Railing3", V(x, 0, z), 0, g); }
        }

        /// <summary>A shipping crate 0.82 long, 0.34 high and 0.42 wide, times s.</summary>
        static GameObject Big(Vector3 at, float yaw, float s, Transform g) => Woodwork.Crate(at, yaw, new Vector3(Mathf.Round(82f * s) / 100f, Mathf.Round(34f * s) / 100f, Mathf.Round(42f * s) / 100f), g);

        static void Hull()
        {
            var g = Group("Ship"); Kit.Piece("Hull", V(-6, -2.2f, 0), 0, g);
            for (int i = 0; i < 9; i++) Kit.Piece("KeelBlock", V(-4.8f + i * 2.6f, -3, 0), 90, g);
            for (int i = 0; i < 5; i++) { Kit.Piece("Shore", V(-3f + i * 3.4f, -3, -8.0f), 0, g); if (i != 3) Kit.Piece("Shore", V(-3f + i * 3.4f, -3, 8.0f), 180, g); }
            Kit.Piece("Gangway", V(3.5f, 0, -6.75f), 90, g); Kit.Piece("Gangway", V(7.5f, 0, 6.75f), 90, g);
            Kit.Piece("Stairs3", V(-10.15f, -3, 2.2f), 0, g);
            Kit.Piece("ScrapPlates", V(-10f, -3, -4.6f), 25, g); Kit.Piece("ScrapPlates", V(17.5f, -3, -5.4f), 100, g);
            Big(V(-1f, 0.02f, -2.6f), 12, 1.5f, g); Kit.Prop("old_military_crate", V(-0.4f, 0.02f, 3.2f), 80, 1.3f, g); Kit.Prop("Barrel_01", V(5.6f, 0.02f, 2.9f), 0, 1, g); Kit.Prop("propane_tank", V(4.9f, 0.02f, 3.4f), 0, 1, g); Kit.Prop("portable_generator", V(-3.6f, 0.02f, -3.3f), 60, 1, g);
            Kit.Prop("cardboard_box_01", V(11.2f, 0.02f, -1.6f), 20, 1.2f, g); Kit.Prop("metal_tool_chest", V(-3.2f, 0.02f, 3.4f), 160, 1, g);
        }

        static void Shed()
        {
            var g = Group("Shed"); const float Z = 19f;
            for (int i = 0; i < 8; i++) Kit.Piece("ShedFrame", V(-17.5f + i * 5, 0, Z), 0, g);
            for (int i = 0; i < 7; i++) Kit.Piece("ShedRoof", V(-15f + i * 5, 0, Z), 0, g);
            Kit.Block("Floor", V(-17.6f, -0.02f, 11.9f), V(17.6f, 0.03f, 26.1f), SurfaceKind.Concrete, g);
            void Wall(float x0, float x1, float z, float y0 = 1.1f, float y1 = 6.1f) => Kit.Block("Sheet", V(x0, y0, z - 0.05f), V(x1, y1, z + 0.05f), SurfaceKind.Metal, g);
            void Base(float x0, float x1, float z) => Kit.Block("Block", V(x0, 0, z - 0.14f), V(x1, 1.1f, z + 0.14f), SurfaceKind.Concrete, g);
            foreach (var (a, b) in new[] { (-17.6f, -9.6f), (-6.4f, 6.4f), (9.6f, 17.6f) }) { Base(a, b, 11.85f); Wall(a, b, 11.85f, 1.1f, 2.0f); Wall(a, b, 11.85f, 3.4f, 6.1f); for (float x = a + 1.2f; x < b - 0.6f; x += 2.4f) Kit.Piece("WindowFrame", V(x, 2.05f, 11.85f), 0, g); }
            foreach (float c in new[] { -8f, 8f }) Wall(c - 1.6f, c + 1.6f, 11.85f, 3.4f, 6.1f);
            Base(-17.6f, 17.6f, 26.15f); Wall(-17.6f, 17.6f, 26.15f);
            foreach (float x in new[] { -17.6f, 17.6f })
                foreach (var (a, b) in new[] { (11.85f, 16.6f), (21.4f, 26.15f) }) { Kit.Block("Block", V(x - 0.14f, 0, a), V(x + 0.14f, 1.1f, b), SurfaceKind.Concrete, g); Kit.Block("Sheet", V(x - 0.05f, 1.1f, a), V(x + 0.05f, 6.1f, b), SurfaceKind.Metal, g); }
            foreach (float x in new[] { -17.6f, 17.6f }) Kit.Block("Sheet", V(x - 0.05f, 4.4f, 16.6f), V(x + 0.05f, 6.1f, 21.4f), SurfaceKind.Metal, g);
            // cover inside: a line of racks, crates and two machines, leaving two aisles
            foreach (var (x, z, y) in new[] { (-12f, 22.6f, 90f), (-12f, 23.6f, 90f), (-4f, 23.2f, 0f), (-3f, 23.2f, 0f), (4.6f, 14.8f, 0f), (5.6f, 14.8f, 0f), (-6.2f, 14.8f, 0f), (-7.2f, 14.8f, 0f), (12.5f, 21.8f, 90f), (12.5f, 22.8f, 90f) }) Kit.Prop("worn_metal_rack", V(x, 0.03f, z), y, 1.1f, g);
            foreach (var (x, z, s) in new[] { (-8.5f, 17.4f, 2.4f), (-1.2f, 18.8f, 2.6f), (6.8f, 19.4f, 2.4f), (0.6f, 14.2f, 2.0f), (13.2f, 15.2f, 2.4f), (-14.2f, 14.6f, 2.2f), (-10.6f, 20.7f, 2.4f) }) { Big(V(x, 0.03f, z), x * 17f, s, g); Big(V(x + 0.15f, 0.03f + 0.34f * s, z + 0.05f), x * 17f + 8f, s * 0.95f, g); }
            for (int i = 0; i < 7; i++) Kit.Prop(i % 3 == 0 ? "barrel_03" : "Barrel_01", V(-16f + i % 4 * 0.66f, 0.03f, 24.4f + i / 4 * 0.68f), i * 47, 1, g);
            Kit.Prop("utility_box_01", V(15.8f, 0.03f, 25.5f), 180, 1.2f, g); Kit.Prop("metal_tool_chest", V(2.6f, 0.03f, 25.1f), 180, 1.3f, g); Kit.Prop("portable_generator", V(9f, 0.03f, 24.8f), 30, 1.2f, g);
            Kit.Prop("overhead_crane", V(-2f, 4.6f, Z), 90, 1.06f, g);
        }

        static void Quay()
        {
            var g = Group("Quay");
            void C(string kind, float x, float z, float yaw, int level = 0) => Kit.Piece("Container" + kind, V(x, level * 2.6f, z), yaw, g);
            C("Red", -17f, -12.6f, 0); C("Blue", -17f, -12.6f, 2, 1); C("Green", -10.2f, -17.4f, 90); C("Blue", -7.2f, -17.0f, 90); C("Red", -8.6f, -17.2f, 90, 1);
            C("Open", -1.2f, -13.0f, 0); C("Green", 4.2f, -21.2f, 0); C("Red", 4.4f, -21.2f, 0, 1); C("Blue", 11.2f, -14.2f, 90); C("Red", 13.8f, -14.6f, 90); C("Green", 12.4f, -14.4f, 90, 1);
            C("Open", 19.5f, -20.4f, 180); C("Blue", 21f, -12.2f, 0); C("Green", -21f, -22.8f, 90); C("Red", -21f, -22.8f, 90, 1); C("Blue", 24.6f, -24.2f, 90); C("Green", -3.6f, -24.4f, 0);
            Kit.Piece("GantryCrane", V(2f, 0, -17.6f), 0, g);
            for (int i = 0; i < 9; i++) Kit.Piece("Bollard", V(-42f + i * 10.5f, 0, -26.0f), 0, g);
            for (int i = 0; i < 6; i++) Kit.Prop("concrete_road_barrier", V(-13.6f + i * 5.1f, 0, -9.9f - i % 2 * 0.7f), i % 2 * 24f, 1.15f, g);
            foreach (var (x, z) in new[] { (-14f, -21.5f), (-13.3f, -21.9f), (-13.7f, -20.8f), (8.4f, -18.2f), (9f, -17.8f), (16.6f, -23.8f), (17.2f, -24.2f), (2.4f, -19.4f) }) Kit.Prop("barrel_03", V(x, 0, z), x * 31, 1, g);
            foreach (var (x, z, s) in new[] { (0.9f, -19f, 2.2f), (-12.8f, -14.3f, 2.4f), (15.6f, -19.6f, 2.2f), (8.2f, -24.8f, 2.2f) }) Big(V(x, 0, z), x * 13, s, g);
            // Shields the gap the west team comes through, as the containers do for the east.
            foreach (var (x, z, s) in new[] { (-3.6f, -20.6f, 2.5f), (-4.7f, -20.2f, 2.3f), (-0.5f, -20.7f, 2.3f) }) for (int l = 0; l < 3; l++) Big(V(x + l * 0.06f, l * 0.34f * s, z - l * 0.04f), x * 23f + l * 7f, s, g);
            for (int i = 0; i < 5; i++) Kit.Prop("old_tyre", V(-5.4f + i % 2 * 0.1f, 0.02f + i * 0.165f, -21.4f), i * 40, 1, g).transform.rotation *= Quaternion.Euler(90, 0, 0);
            Kit.Piece("ScrapPlates", V(7.4f, 0, -11.6f), 40, g);
        }

        static void Yards()
        {
            foreach (int s in new[] { -1, 1 })
            {
                var g = Group(s < 0 ? "WestYard" : "EastYard");
                void C(string kind, float x, float z, float yaw, int level = 0) => Kit.Piece("Container" + kind, V(s * x, level * 2.6f, z), yaw, g);
                C(s < 0 ? "Blue" : "Green", 31.5f, 0f, 90); C(s < 0 ? "Red" : "Blue", 31.5f, 0f, 92, 1); C(s < 0 ? "Green" : "Red", 29.6f, -14.6f, 0); C("Blue", 34f, -22f, 90); C("Red", 27.4f, 20.6f, 90); C("Green", 27.6f, 20.4f, 91, 1);
                // site office: block walls, two doors, one window toward the dock
                float x0 = s < 0 ? -42f : 34f, x1 = x0 + 8f; const float z0 = 10f, z1 = 17f;
                void W(float ax, float az, float bx, float bz, float y0 = 0f, float y1 = 3.2f) => Kit.Block("Concrete", V(Mathf.Min(ax, bx) - 0.12f, y0, Mathf.Min(az, bz) - 0.12f), V(Mathf.Max(ax, bx) + 0.12f, y1, Mathf.Max(az, bz) + 0.12f), SurfaceKind.Concrete, g);
                W(x0, z1, x1, z1); W(x0, z0, x0 + 3f, z0); W(x0 + 4.4f, z0, x1, z0); W(x0 + 3f, z0, x0 + 4.4f, z0, 2.3f);
                float outer = s < 0 ? x0 : x1, inner = s < 0 ? x1 : x0; W(outer, z0, outer, z1); W(inner, z0, inner, z0 + 1.6f); W(inner, z0 + 3.0f, inner, z1 - 2.6f); W(inner, z1 - 1f, inner, z1); W(inner, z0 + 1.6f, inner, z0 + 3f, 2.3f); W(inner, z1 - 2.6f, inner, z1 - 1f, 0, 1.05f); W(inner, z1 - 2.6f, inner, z1 - 1f, 2.3f);
                Kit.Block("Concrete", V(x0 - 0.5f, 3.2f, z0 - 0.5f), V(x1 + 0.5f, 3.5f, z1 + 0.5f), SurfaceKind.Concrete, g); Kit.Block("Floor", V(x0, 0, z0), V(x1, 0.04f, z1), SurfaceKind.Tile, g);
                Kit.Piece("WindowFrame", V(inner, 1.05f, z1 - 1.8f), 90, g); Kit.Prop("utility_box_01", V(outer - s * 0.6f, 0.04f, z1 - 0.7f), 90 * s, 1f, g); Kit.Prop("worn_metal_rack", V(x0 + 6.2f, 0.04f, z1 - 0.55f), 180, 1.05f, g);
                for (int i = 0; i < 5; i++) Kit.Prop("concrete_road_barrier_02", V(s * 25.6f, 0, -7f + i * 3.4f), 90, 1f, g);
                for (int i = 0; i < 3; i++) Kit.Prop("modular_industrial_pipes_01", V(s * (24.5f + i * 0.9f), 1.05f, 27.6f), 0, 1f, g);
                Big(V(s * 36f, 0, -6.4f), 30, 2.6f, g); Big(V(s * 37.4f, 0, -7.6f), 70, 2.4f, g); Kit.Prop("flood_lights", V(s * 29f, 0, 8.6f), s < 0 ? 90 : -90, 1f, g, "standing_double_a"); Kit.Prop("Barrel_01", V(s * 33.2f, 0, 5.4f), 0, 1, g); Kit.Prop("Barrel_01", V(s * 33.9f, 0, 5.8f), 60, 1, g);
            }
        }

        static void Edges()
        {
            var g = Group("Edges");
            Kit.Block("Concrete", V(-48.6f, 0, 28.4f), V(48.6f, 5.2f, 29), SurfaceKind.Concrete, g); Kit.Block("Concrete", V(-48.6f, 0, -27), V(-48, 5.2f, 29), SurfaceKind.Concrete, g); Kit.Block("Concrete", V(48, 0, -27), V(48.6f, 5.2f, 29), SurfaceKind.Concrete, g);
            for (int i = 0; i < 17; i++) foreach (float z in new[] { 28.2f }) Kit.Block("Concrete", V(-48 + i * 6f - 0.25f, 0, z - 0.25f), V(-48 + i * 6f + 0.25f, 5.6f, z + 0.25f), SurfaceKind.Concrete, g);
            for (int i = 0; i < 31; i++) Kit.Piece("Railing3", V(-46.5f + i * 3f, 0, -26.8f), 0, g);
            Kit.Block("Concrete", V(-48.6f, -5, -27.5f), V(48.6f, 0.02f, -26.9f), SurfaceKind.Concrete, g);
            // invisible limits: nobody leaves over the water or climbs out
            void Limit(Vector3 c, Vector3 s) { var b = new GameObject("Limit").AddComponent<BoxCollider>(); b.transform.position = c; b.size = s; b.transform.SetParent(g, true); b.gameObject.layer = 2; }
            Limit(V(0, 10, -27.1f), V(98, 24, 0.3f)); Limit(V(0, 14, 28.6f), V(98, 18, 0.5f)); Limit(V(-48.3f, 14, 0), V(0.5f, 18, 58)); Limit(V(48.3f, 14, 0), V(0.5f, 18, 58));
            var sea = RenderSetup.Shape(PrimitiveType.Plane, "Sea", V(0, -1.7f, -1027f), V(400, 1, 200), RenderSetup.Lit("Sea", new Color(0.012f, 0.028f, 0.034f), 0f, 0.93f)); UnityEngine.Object.DestroyImmediate(sea.GetComponent<Collider>()); sea.transform.SetParent(g, true);
            // far shore: low hills and sheds, only ever seen through haze
            var far = RenderSetup.Lit("FarShore", new Color(0.10f, 0.11f, 0.11f), 0f, 0.1f); var rng = new System.Random(4);
            for (int i = 0; i < 46; i++) { var h = RenderSetup.Shape(PrimitiveType.Cube, "Far", V(-700 + i * 31 + rng.Next(-9, 9), 4, -560 - rng.Next(0, 190)), V(24 + rng.Next(0, 60), 8 + rng.Next(0, 26), 30), far); UnityEngine.Object.DestroyImmediate(h.GetComponent<Collider>()); h.transform.SetParent(g, true); }
        }

        /// <summary>The rest of the breaking yard, outside the walls. Never reachable, so no colliders.</summary>
        static void Skyline()
        {
            var g = Group("Skyline"); var rng = new System.Random(11);
            Kit.Block("Mud", V(-420, -6, 29), V(420, -0.3f, 520), SurfaceKind.Dirt, g); Kit.Block("Mud", V(-420, -6, -27), V(-48.6f, -0.3f, 29), SurfaceKind.Dirt, g); Kit.Block("Mud", V(48.6f, -6, -27), V(420, -0.3f, 29), SurfaceKind.Dirt, g);
            foreach (var (x, z, w, h, d) in new[] { (-30f, 62f, 46f, 13f, 22f), (34f, 58f, 38f, 10f, 18f), (0f, 104f, 60f, 18f, 26f), (-96f, 40f, 30f, 12f, 40f), (98f, 36f, 32f, 15f, 44f), (-88f, -10f, 26f, 8f, 18f) }) { Kit.Block("Sheet", V(x - w / 2, 0, z - d / 2), V(x + w / 2, h, z + d / 2), SurfaceKind.Metal, g); Kit.Block("Steel", V(x - w / 2 - 0.6f, h, z - d / 2 - 0.6f), V(x + w / 2 + 0.6f, h + 0.5f, z + d / 2 + 0.6f), SurfaceKind.Metal, g); }
            Kit.Piece("GantryCrane", V(-62f, 0, 44f), 20, g).transform.localScale = Vector3.one * 1.7f; Kit.Piece("GantryCrane", V(70f, 0, 52f), -35, g).transform.localScale = Vector3.one * 2.1f; Kit.Piece("GantryCrane", V(8f, 0, 78f), 5, g).transform.localScale = Vector3.one * 2.4f;
            Kit.Piece("Hull", V(74f, -0.4f, -6f), 162, g).transform.localScale = Vector3.one * 1.5f;
            for (int i = 0; i < 26; i++) { string kind = new[] { "Red", "Blue", "Green" }[rng.Next(3)]; float x = -78 + i * 6.3f, z = 35f + rng.Next(0, 3) * 2.6f; for (int l = 0; l <= rng.Next(1, 4); l++) Kit.Piece("Container" + kind, V(x, l * 2.6f, z), rng.Next(2) * 180, g); }
            foreach (var c in g.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
        }

        /// <summary>Sheeted scaffolds that stop shots across the whole map. Staggered pairs keep the path open but bent.</summary>
        static void Screens()
        {
            var g = Group("Screens");
            void S(float x0, float z0, float x1, float z1, float y0 = 0.12f, float y1 = 2.9f)
            {
                bool sheet = Mathf.Abs(x0 + z0) % 3 < 1.5f;
                Vector3 lo = V(Mathf.Min(x0, x1) - 0.03f, y0, Mathf.Min(z0, z1) - 0.03f), hi = V(Mathf.Max(x0, x1) + 0.03f, y1, Mathf.Max(z0, z1) + 0.03f); if (sheet) Kit.Block("Sheet", lo, hi, SurfaceKind.Metal, g); else Woodwork.Boards(lo, hi, g); float len = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(z1 - z0)); int n = Mathf.Max(1, Mathf.RoundToInt(len / 1.6f)); bool along = Mathf.Abs(x1 - x0) > 0.1f;
                for (int i = 0; i <= n; i++) { var p = Vector3.Lerp(V(x0, 0, z0), V(x1, 0, z1), i / (float)n) + (along ? V(0, 0, 0.09f) : V(0.09f, 0, 0)); Kit.Block("Rust", V(p.x - 0.03f, y0 < 0 ? -3f : 0f, p.z - 0.03f), V(p.x + 0.03f, y1 + 0.25f, p.z + 0.03f), SurfaceKind.Metal, g); }
                foreach (float y in new[] { y0 + 0.35f, y1 - 0.2f }) { var a = V(Mathf.Min(x0, x1), y, Mathf.Min(z0, z1)); var b = V(Mathf.Max(x0, x1), y, Mathf.Max(z0, z1)); var o = along ? V(0, 0, 0.16f) : V(0.16f, 0, 0); Kit.Block("Rust", a + o - Vector3.one * 0.025f, b + o + Vector3.one * 0.025f, SurfaceKind.Metal, g); }
            }
            S(0f, -5.4f, 0f, -8.6f, -0.6f); S(-10f, 5.4f, -10f, 8.6f, -0.6f);              // over the dock, beside the ship
            S(-12.4f, 8.8f, -12.4f, 10.5f); S(-10.2f, 10.2f, -10.2f, 11.7f); S(11.8f, 8.8f, 11.8f, 10.5f); S(13.8f, 10.2f, 13.8f, 11.7f);   // north walkway
            S(0f, -8.8f, 0f, -10.4f); S(-2.6f, -10.1f, -2.6f, -11.8f);                      // south walkway
            S(0f, 21.6f, 0f, 26f, 0.03f, 3.2f); S(-9f, -23.0f, -9f, -26.7f); S(16f, -22.4f, 16f, -26.7f);
            foreach (int s in new[] { -1, 1 }) S(s * 35f, -3.4f, s * 35f, -7.6f);
            S(10f, 26.2f, 10f, 27.4f); S(12f, 27.1f, 12f, 28.4f); S(-14f, 3.4f, -14f, 8.6f, -0.6f); S(-12f, -5.6f, -12f, -8.6f, -0.6f); S(4.4f, 9.75f, 4.4f, 11.7f); S(6.5f, 10.3f, 8.9f, 10.3f); S(-10f, -8.8f, -10f, -10.3f); S(-15f, 5.9f, -15f, 7.4f, -2.95f, -0.7f); S(8.4f, 16.5f, 8.4f, 18.3f, 0.03f, 2.5f); S(-6.4f, -12.2f, -6.4f, -14.0f); S(-44.6f, -13.6f, -44.6f, -16.2f);
            S(27.5f, 1.6f, 27.5f, 7.0f); S(29.5f, -5.2f, 29.5f, -1.6f);
        }

        /// <summary>Loose things a working yard is full of. Low enough to shoot over, or in corners, so the three lanes stay clear.</summary>
        static void Clutter()
        {
            var g = Group("Clutter"); var rng = new System.Random(23); float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            foreach (var (x, z, n) in new[] { (-23.5f, 24.5f, 6), (-22f, 25.2f, 3), (22.8f, 24.8f, 5), (-38.5f, 7.6f, 4), (38.5f, 7.6f, 4), (-33f, -25f, 7), (33.5f, -25.2f, 6), (15.6f, 25.2f, 4), (-9.6f, 25.2f, 5), (7.6f, -24.9f, 3), (-14.6f, -25.2f, 5) }) for (int i = 0; i < n; i++) Kit.Piece("Pallet", V(x + R(-0.04f, 0.04f), i * 0.157f, z + R(-0.04f, 0.04f)), R(-5, 5), g);
            foreach (var (x, z, yaw) in new[] { (-44.5f, 20f, 15f), (44.2f, 21f, 160f), (-25.8f, 12.5f, 95f), (26f, 13f, 80f), (-27.5f, -24.8f, 5f), (28.5f, -11.2f, 40f) }) Kit.Piece("CableReel", V(x, 0, z), yaw, g);
            foreach (var (x, z, yaw) in new[] { (-45.6f, -20f, 90f), (45.6f, -19f, 90f), (-24.4f, -10.6f, 4f), (24.2f, 10.4f, 178f) }) Kit.Piece("Skip", V(x, 0, z), yaw, g);
            foreach (var (x, z, yaw) in new[] { (-39f, 23.5f, 8f), (39f, 24f, 172f), (-6.2f, -26f, 2f), (17.6f, -26f, 1f), (-13f, 13f, 0f), (12.2f, 25.4f, 0f), (12.4f, -5.6f, 20f) }) Kit.Piece("PlankPile", V(x, x == 12.4f ? -3f : 0.01f, z), yaw, g);
            foreach (var (x, z, yaw) in new[] { (-46.8f, -12f, 0f), (-46.8f, 9f, 0f), (46.8f, -12f, 180f), (46.8f, 9f, 180f), (-22.5f, -25.9f, 90f), (0f, -25.9f, 90f), (22.5f, -25.9f, 90f), (-20.6f, 27.4f, -90f), (20.6f, 27.4f, -90f) }) Kit.Piece("LampPost", V(x, 0, z), yaw, g);
            foreach (var (x, y, z) in new[] { (-1.6f, 0.05f, 2.4f), (8.4f, 0.05f, -1.8f) })
            {
                Kit.Prop("flood_lights", V(x, y, z), x * 40f, 0.8f, g, "standing_double_c"); var l = new GameObject("WorkLight").AddComponent<Light>(); l.type = LightType.Spot; l.spotAngle = 125; l.innerSpotAngle = 70; l.gameObject.AddComponent<HDAdditionalLightData>(); l.lightUnit = LightUnit.Lumen; l.intensity = 90000f; l.range = 14f; l.useColorTemperature = true; l.colorTemperature = 4300f; l.shadows = LightShadows.Soft; l.transform.SetPositionAndRotation(V(x, y + 1.7f, z), Quaternion.LookRotation(V(4f, 1.8f, 0) - V(x, y + 1.7f, z) + V(0.01f, 0, 0))); l.transform.SetParent(g, true);
            }
            foreach (float x in new[] { -12.5f, -2.5f, 7.5f, 15f }) { var l = new GameObject("ShedLamp").AddComponent<Light>(); l.type = LightType.Spot; l.spotAngle = 118; l.innerSpotAngle = 60; l.gameObject.AddComponent<HDAdditionalLightData>(); l.lightUnit = LightUnit.Lumen; l.intensity = 60000f; l.range = 13f; l.useColorTemperature = true; l.colorTemperature = 4000f; l.shadows = x < 0 ? LightShadows.Soft : LightShadows.None; l.transform.SetPositionAndRotation(V(x, 5.9f, 19.4f), Quaternion.Euler(90, 0, 0)); l.transform.SetParent(g, true); }
        }

        /// <summary>Painted markings, water, oil, tyre tracks, rust runs and dirt.</summary>
        /// <summary>Pipes, cable runs, boxes and floor wear that make the ship and the shed look used. Flat against walls or floor, so nothing changes for play.</summary>
        static void Fittings()
        {
            var g = Group("Fittings"); var rng = new System.Random(77); float R(float a, float b) => a + (float)rng.NextDouble() * (b - a); var up = Vector3.up;
            var round = new Dictionary<string, List<CombineInstance>>(); var cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            void Tube(Vector3 a, Vector3 b, float w, string m) { if (!round.TryGetValue(m, out var l)) round[m] = l = new List<CombineInstance>(); l.Add(new CombineInstance { mesh = cylinder, transform = Matrix4x4.TRS((a + b) / 2f, Quaternion.FromToRotation(Vector3.up, b - a), new Vector3(w, Vector3.Distance(a, b) / 2f, w)) }); }
            void Pipe(Vector3 a, Vector3 b, float w, string m) { Tube(a, b, w, m); int n = Mathf.Max(1, Mathf.FloorToInt(Vector3.Distance(a, b) / 1.3f)); var d = (b - a).normalized * 0.018f; for (int i = 0; i <= n; i++) { var p = Vector3.Lerp(a, b, (i + 0.15f) / (n + 0.3f)); Tube(p - d, p + d, w * 1.35f, "Rust"); } }
            // both bulkheads of the ship, each side
            foreach (var (x, face, door) in new[] { (8.84f, -1f, -1.2f), (8.96f, 1f, -1.2f), (1.14f, -1f, 0f), (1.26f, 1f, 0f) })
            {
                float o = x + face * 0.09f; foreach (var (y, w, m) in new[] { (2.86f, 0.11f, "White"), (2.70f, 0.07f, "Red"), (2.58f, 0.045f, "Rust") }) Pipe(V(o, y, -3.9f), V(o, y, 3.9f), w, m);
                Pipe(V(o, 0.05f, 2.55f), V(o, 2.70f, 2.55f), 0.07f, "Red"); Pipe(V(o, 0.05f, 2.72f), V(o, 2.58f, 2.72f), 0.045f, "Rust"); Pipe(V(o, 1.35f, door - 1.25f), V(o, 2.58f, door - 1.25f), 0.03f, "Rust"); Kit.Prop("utility_box_01", V(x + face * 0.14f, 0.75f, door - 1.25f), face < 0 ? 90 : -90, 1f, g);
                var n = V(face, 0, 0); for (int i = 0; i < 5; i++) { float z = -3.4f + i * 1.7f; Kit.Decal("streaks", V(x, 1.9f, z), n, 1.7f, 2.2f, 0, g, R(0.55f, 1f)); Kit.Decal("grime", V(x, 0.45f, z + 0.5f), n, 2.2f, 1.1f, 0, g, R(0.6f, 1f)); }
            }
            for (int i = 0; i < 14; i++) { Kit.Decal(i % 3 == 0 ? "oil" : i % 3 == 1 ? "sand" : "grime", V(R(-4f, 14f), 0.02f, R(-3.6f, 3.6f)), up, R(1.2f, 3.2f), R(1.2f, 3.2f), R(0, 360), g, R(0.5f, 0.95f)); }
            // shed floor: marked aisles, forklift tracks, dust along the walls and spills around the machines
            foreach (float z in new[] { 16.1f, 21.9f }) for (int i = 0; i < 11; i++) Kit.Decal("line_yellow", V(-15f + i * 3f, 0.03f, z), up, 0.12f, 3f, 90, g, R(0.55f, 0.9f));
            for (int i = 0; i < 9; i++) Kit.Decal("tyres", V(-15f + i * 3.8f, 0.03f, 19f + Mathf.Sin(i * 0.9f) * 1.1f), up, 2.6f, 4.4f, 90 + R(-10, 10), g, R(0.55f, 0.9f));
            for (int i = 0; i < 22; i++) Kit.Decal(i % 2 == 0 ? "oil" : "sand", V(R(-16.5f, 16.5f), 0.03f, i % 3 == 0 ? R(16f, 22f) : i % 3 == 1 ? R(12.3f, 14f) : R(24f, 25.8f)), up, R(0.9f, 3f), R(0.9f, 3f), R(0, 360), g, R(0.6f, 1f));
            for (int i = 0; i < 12; i++) { float x = -16.2f + i * 2.95f; Kit.Decal("grime", V(x, 0.6f, 26.05f), Vector3.back, 3f, 1.3f, 0, g, R(0.6f, 1f)); Kit.Decal("streaks", V(x + 1f, 2.6f, 26.05f), Vector3.back, 2.4f, 3f, 0, g, R(0.5f, 0.9f)); }
            for (int i = 0; i < 8; i++) Kit.Decal("cracks", V(R(-15f, 15f), 0.03f, R(13f, 25f)), up, R(2.4f, 4f), R(2.4f, 4f), R(0, 360), g, 0.9f);
            Pipe(V(-17.2f, 3.3f, 25.95f), V(17.2f, 3.3f, 25.95f), 0.09f, "Red"); Pipe(V(-17.2f, 3.12f, 25.97f), V(17.2f, 3.12f, 25.97f), 0.05f, "White"); foreach (float x in new[] { -13.4f, -0.6f, 10.4f }) { Pipe(V(x, 1.5f, 25.96f), V(x, 3.12f, 25.96f), 0.035f, "White"); Kit.Prop("utility_box_01", V(x, 0.95f, 25.9f), 180, 1f, g); }
            // One mesh per material, split between ship and shed, so all these pipes cost a handful of draws.
            foreach (var (m, all) in round) foreach (bool ship in new[] { true, false })
            {
                var part = all.Where(c => c.transform.GetPosition().z < 10f == ship).ToArray(); if (part.Length == 0) continue; var mesh = new Mesh { name = "Pipes_" + m }; mesh.CombineMeshes(part); var o = new GameObject("Pipes_" + m); o.AddComponent<MeshFilter>().sharedMesh = mesh; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = Kit.Mat(m); if (m == "Rust") r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; o.transform.SetParent(g, true); o.isStatic = true;
            }
            foreach (var d in g.GetComponentsInChildren<DecalProjector>()) d.drawDistance = 32f;
        }

        static void Paint()
        {
            var g = Group("Paint"); var rng = new System.Random(31); float R(float a, float b) => a + (float)rng.NextDouble() * (b - a); var up = Vector3.up;
            foreach (var (x, z, s) in new[] { (-38f, -4f, 5f), (-30f, 6.5f, 3.6f), (37f, 3.5f, 5.4f), (29f, -7f, 3.6f), (-22f, -20f, 4.6f), (-4.6f, -18.6f, 4f), (8.6f, -11.4f, 3.6f), (17f, -16.6f, 5.2f), (30f, -19f, 4.4f), (-41f, -18f, 4.8f), (40f, -17f, 4f), (-29f, 16f, 4.4f), (24f, 17f, 4f) }) Kit.Decal("puddle_" + rng.Next(2), V(x, 0, z), up, s, s * R(0.6f, 0.95f), R(0, 360), g);
            foreach (var (x, z) in new[] { (-15f, 2.5f), (-17.5f, -3.6f), (16.6f, 3f), (19f, -2f), (5f, -6.6f) }) Kit.Decal("puddle_" + rng.Next(2), V(x, -3, z), up, R(3f, 5f), R(2.4f, 4f), R(0, 360), g);
            for (int i = 0; i < 26; i++) { float x = R(-46, 46), z = rng.Next(2) == 0 ? R(-25, -10) : R(10, 27); Kit.Decal("oil", V(x, 0, z), up, R(1f, 3f), R(1f, 3f), R(0, 360), g, R(0.5f, 1f)); }
            for (int i = 0; i < 22; i++) Kit.Decal("cracks", V(R(-46, 46), 0, i % 2 == 0 ? R(-26, -9) : R(9, 27)), up, R(3, 5.5f), R(3, 5.5f), R(0, 360), g, 0.85f);
            for (int i = 0; i < 24; i++) Kit.Decal("sand", V(R(-46, 46), 0, i % 2 == 0 ? R(-26, -10) : R(10, 27)), up, R(2, 6), R(2, 6), R(0, 360), g, R(0.4f, 0.9f));
            foreach (int s in new[] { -1, 1 }) { for (int i = 0; i < 6; i++) Kit.Decal("tyres", V(s * (25f + i * 3.8f), 0, -9.4f + Mathf.Sin(i) * 0.8f), up, 3f, 4.4f, 90 + R(-9, 9), g, 0.8f); for (int i = 0; i < 4; i++) Kit.Decal("tyres", V(s * 26.6f, 0, -8f + i * 4.4f), up, 3f, 4.6f, R(-8, 8), g, 0.7f); }
            for (int i = 0; i < 16; i++) foreach (float z in new[] { -9.55f, 9.35f }) Kit.Decal("line_yellow", V(-23f + i * 3f, 0, z), up, 0.16f, 3f, 90, g);
            for (int i = 0; i < 6; i++) foreach (int s in new[] { -1, 1 }) Kit.Decal("line_yellow", V(s * (14f - i * 4.6f + (s < 0 ? 0 : 6)), 0, -19.5f), up, 0.14f, 6f, 0, g, 0.8f);
            Kit.Decal("hazard", V(2.7f, 0, -9.2f), up, 5f, 0.5f, 0, g); Kit.Decal("hazard", V(6.8f, 0, 9.2f), up, 5.4f, 0.5f, 0, g); foreach (float x in new[] { -8f, 8f }) Kit.Decal("hazard", V(x, 0.03f, 11.4f), up, 3.2f, 0.45f, 0, g);
            Kit.Decal("sign_keepclear", V(-24.6f, 0, 2.6f), up, 3.4f, 3.4f, 90, g); Kit.Decal("sign_keepclear", V(24.6f, 0, -2.6f), up, 3.2f, 3.2f, -90, g);
            // walls
            Kit.Decal("sign_dock9", V(-10f, -1.2f, 8.15f), Vector3.back, 3.4f, 3.4f, 0, g); Kit.Decal("sign_dock9", V(-34f, 2.5f, 28.4f), Vector3.back, 5f, 5f, 0, g); Kit.Decal("sign_a", V(17.6f, 3f, 14.2f), Vector3.right, 2.4f, 2.4f, 0, g); Kit.Decal("sign_a", V(-17.6f, 3f, 14.2f), Vector3.left, 2.4f, 2.4f, 0, g); Kit.Decal("sign_hardhat", V(-34f, 1.7f, 16.1f), Vector3.right, 2f, 2f, 0, g); Kit.Decal("sign_c", V(4.2f, 1.4f, -19.98f), Vector3.forward, 1.7f, 1.7f, 0, g); Kit.Decal("sign_load", V(-17f, 1.4f, -11.38f), Vector3.forward, 1.6f, 1.6f, 0, g); Kit.Decal("sign_ship", V(9f, 4.7f, -5.2f), new Vector3(0.18f, 0, -1).normalized, 6.4f, 6.4f, 0, g);
            for (int i = 0; i < 40; i++) { float t = -46f + i % 16 * 6f + R(-0.5f, 0.5f); if (i < 16) { Kit.Decal("streaks", V(t, 3.6f, 28.4f), Vector3.back, 5f, 3.4f, 0, g, R(0.4f, 0.9f)); Kit.Decal("grime", V(t + 2, 1f, 28.4f), Vector3.back, 6f, 2.2f, 0, g); } else if (i < 24) foreach (int s in new[] { -1, 1 }) { float z = -23.5f + (i - 16) * 6.4f; Kit.Decal("streaks", V(s * 48f, 3.6f, z), V(-s, 0, 0), 5f, 3.4f, 0, g, R(0.4f, 0.9f)); Kit.Decal("grime", V(s * 48f, 1f, z), V(-s, 0, 0), 6.5f, 2.2f, 0, g); } else foreach (int s in new[] { -1, 1 }) { float x = -22f + (i - 24) * 3.1f; Kit.Decal(i % 2 == 0 ? "streaks" : "grime", V(x, i % 2 == 0 ? -1f : -2f, s * 8.15f), V(0, 0, -s), 3.4f, 2.2f, 0, g, 0.9f); } }
            foreach (int s in new[] { -1, 1 }) { float inner = s * 34f; Kit.Decal("streaks", V(inner, 2f, 13.8f), V(-s, 0, 0), 2f, 2.4f, 0, g); Kit.Decal("grime", V(s * 38f, 0.9f, 10f), Vector3.back, 6f, 1.8f, 0, g); }
        }

        static void Markers()
        {
            var g = Group("Markers");
            // The two halves of this map differ. These starts and zones bring both ends close to half of the rounds, see "Balance" in PROGRESS.md.
            for (int t = 0; t < 2; t++) for (int i = 0; i < 8; i++) { var s = new GameObject($"Spawn_{t}_{i}").AddComponent<SpawnPoint>(); s.Team = t; s.transform.SetPositionAndRotation(V(t == 0 ? -43.4f - i / 4 * 2.4f : 40.2f + i / 4 * 2.4f, 0.05f, -8f + i % 4 * 4.4f), Quaternion.Euler(0, t == 0 ? 90 : -90, 0)); s.transform.SetParent(g); }
            for (int t = 0; t < 2; t++) for (int i = 0; i < 8; i++) { var s = new GameObject($"Forward_{t}_{i}").AddComponent<SpawnPoint>(); s.Team = t; s.Forward = true; s.transform.SetPositionAndRotation(V((t == 0 ? -1 : 1) * 28.9f, 0.05f, -9.4f + i * 1.7f), Quaternion.Euler(0, t == 0 ? 90 : -90, 0)); s.transform.SetParent(g); }
            void Zone(string l, Vector3 p, float r) { var z = new GameObject("Zone_" + l).AddComponent<ObjectiveZone>(); z.Label = l; z.Radius = r; z.transform.position = p; z.transform.SetParent(g); }
            Zone("A", V(0, 0.05f, 20.6f), 4.5f); Zone("B", V(0.5f, 0.05f, 0f), 4.5f); Zone("C", V(0.4f, 0.05f, -17.4f), 4.5f);
            RenderSetup.Viewpoint("1_dock", V(-22.5f, 1.7f, 3.5f), V(0, 1.4f, 0), 62); RenderSetup.Viewpoint("2_quay", V(-26f, 1.7f, -19.5f), V(0, 2.6f, -15f), 62); RenderSetup.Viewpoint("3_shed", V(-16.2f, 1.7f, 20f), V(4, 2.0f, 18.4f), 65); RenderSetup.Viewpoint("4_hull", V(-4.6f, 1.7f, -0.8f), V(8, 1.4f, 0.6f), 68); RenderSetup.Viewpoint("5_west", V(-44f, 1.7f, -7f), V(-20, 2.2f, 2f), 62); RenderSetup.Viewpoint("6_air", V(-40f, 26f, -34f), V(4, 0, 2), 50);
        }
    }
}
