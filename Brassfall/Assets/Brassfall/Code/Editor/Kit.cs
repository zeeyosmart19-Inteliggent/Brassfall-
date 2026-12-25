using System.IO;
using System.Linq;
using Brassfall.Sim;
using Brassfall.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Brassfall.Editor
{
    public sealed class EnvironmentModelRules : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            if (!assetPath.Contains("/Art/Environment/")) return;
            var m = (ModelImporter)assetImporter;
            m.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription; m.importAnimation = false; m.importCameras = false; m.importLights = false; m.isReadable = true; m.importNormals = ModelImporterNormals.Import; m.generateSecondaryUV = false;
        }
    }

    /// <summary>Places original kit pieces and scanned props with the right 4K materials, colliders and bullet surfaces.</summary>
    public static class Kit
    {
        const string Root = "Assets/Brassfall/Art/Environment/";

        public static Material Mat(string name) => name switch
        {
            "HullRed" => Surfaces.Get("rusty_painted_metal", 2.2f, new Color(0.80f, 0.72f, 0.70f), 0.8f),
            "HullDark" => Surfaces.Get("blue_metal_plate", 3f, new Color(0.62f, 0.68f, 0.74f), 0.85f, "_Hull"),
            "Rust" => Surfaces.Get("rusty_metal_02", 1f, new Color(0.42f, 0.30f, 0.23f), 0.6f, "_Dark"),
            "White" => Surfaces.Get("rusty_metal_02", 3.4f, new Color(0.66f, 0.66f, 0.60f), 0.8f),
            "Yellow" => Surfaces.Get("rusty_metal_02", 1.4f, new Color(0.86f, 0.53f, 0.09f), 0.8f, "_Yellow"),
            "Red" => Surfaces.Get("rusty_metal_02", 1.7f, new Color(0.50f, 0.13f, 0.09f), 0.8f, "_Red"),
            "Green" => Surfaces.Get("green_metal_rust", 1f), "Blue" => Surfaces.Get("blue_metal_plate", 2f), "Grate" => Surfaces.Get("metal_grate_rusty", 0.5f, new Color(0.62f, 0.55f, 0.50f)),
            "Concrete" => Surfaces.Get("concrete_wall_008", 2.7f, new Color(0.74f, 0.79f, 0.88f)), "Wood" => Surfaces.Get("weathered_brown_planks", 1.8f), "Steel" => Surfaces.Get("concrete_floor_worn_001", 3f, new Color(0.95f, 0.96f, 1f), 1f, "_Steel"),
            "Asphalt" => Surfaces.Get("asphalt_02", 3f), "Floor" => Surfaces.Get("concrete_floor_worn_001", 3f), "Mud" => Surfaces.Get("brown_mud_03", 1.3f), "Pavement" => Surfaces.Get("gravel_concrete_03", 2.1f), "Block" => Surfaces.Get("concrete_block_wall", 2f), "Sheet" => Surfaces.Get("box_profile_metal_sheet", 2f, new Color(0.55f, 0.55f, 0.55f), 0.9f),
            "Brick" => Surfaces.Get("brick_4", 1.6f, new Color(0.80f, 0.72f, 0.68f)), "OldPlaster" => Surfaces.Get("damaged_plaster", 2.6f), "Ochre" => Surfaces.Get("damaged_plaster", 2.6f, new Color(0.96f, 0.84f, 0.66f), 1f, "_Ochre"), "Rose" => Surfaces.Get("damaged_plaster", 2.6f, new Color(0.94f, 0.78f, 0.71f), 1f, "_Rose"),
            "RoofTile" => Surfaces.Get("clay_roof_tiles_02", 2f, new Color(0.66f, 0.66f, 0.66f)), "Cobble" => Surfaces.Get("cobblestone_floor_04", 2.2f, new Color(0.80f, 0.78f, 0.76f)), "Paver" => Surfaces.Get("brick_pavement_02", 2f), "Checker" => Surfaces.Get("floor_tiles_06", 2f), "Slab" => Surfaces.Get("floor_tiles_02", 2.4f, new Color(0.80f, 0.80f, 0.80f)), "WallTile" => Surfaces.Get("long_white_tiles", 1.5f, new Color(0.90f, 0.93f, 0.88f)), "RedTile" => Surfaces.Get("long_white_tiles", 1.5f, new Color(0.46f, 0.085f, 0.07f), 1f, "_Red"),
            "Tactile" => Surfaces.Get("anti_skid_tiles", 1f, new Color(1f, 0.82f, 0.28f)), "RedRock" => Surfaces.Get("marble_cliff_01", 5f, new Color(0.82f, 0.71f, 0.66f)), "Cliff" => Surfaces.Get("marble_cliff_05", 7f, new Color(0.86f, 0.88f, 0.92f)), "RedMarble" => Surfaces.Flat(Surfaces.Get("marble_rock_02", 4.2f, new Color(0.84f, 0.62f, 0.55f), 0.6f, "_Red"), 0.35f), "PaleMarble" => Surfaces.Flat(Surfaces.Get("marble_rock_02", 5f, new Color(1f, 0.97f, 0.93f), 0.6f), 0.35f),
            "Peel" => Surfaces.Get("white_rough_plaster", 2.8f, new Color(1f, 0.95f, 0.84f)), "FarRock" => Surfaces.Get("marble_cliff_05", 70f, new Color(0.62f, 0.64f, 0.70f), 0.5f, "_Far"), "FarRed" => Surfaces.Get("marble_cliff_01", 60f, new Color(0.74f, 0.56f, 0.50f), 0.5f, "_Far"), "FarSnow" => Surfaces.Get("snow_02", 45f, new Color(0.94f, 0.96f, 1f), 0.5f, "_Far"), "FarGrass" => Surfaces.Get("leafy_grass", 38f, new Color(0.46f, 0.54f, 0.40f), 0.4f, "_Far"), "RawMarble" => Surfaces.Get("marble_rock_01", 5f, new Color(0.92f, 0.62f, 0.54f)), "Grass" => Surfaces.Get("leafy_grass", 2.2f, new Color(0.80f, 0.86f, 0.70f)), "Snow" => Surfaces.Get("snow_02", 2.4f, new Color(0.94f, 0.96f, 1f)), "FreshSnow" => Surfaces.Get("snow_02", 3.2f, new Color(1.55f, 1.6f, 1.72f), 0.6f, "_Fresh"), "Stone" => Surfaces.Get("castle_wall_slates", 2.4f, new Color(1f, 1f, 1f)), "Slate" => Surfaces.Get("grey_roof_tiles_02", 2f), "Gravel" => Surfaces.Get("gravel_floor", 2f, new Color(0.80f, 0.80f, 0.80f)), "Panel" => Surfaces.Painted("corrugated_iron_02", 2f, new Color(0.60f, 0.72f, 0.70f), "_Panel"), "Tin" => Surfaces.Get("corrugated_iron_02", 2f, new Color(0.92f, 0.90f, 0.86f)), "Shutter" => Surfaces.Get("painted_metal_shutter", 2f, new Color(0.62f, 0.66f, 0.66f)),
            "Teal" => Surfaces.Get("blue_plaster_weathered", 2.4f), "GreyPlaster" => Surfaces.Get("grey_plaster_02", 2.6f), "Cream" => Surfaces.Get("beige_wall_001", 2.6f, new Color(1f, 0.96f, 0.86f)), "Trim" => Surfaces.Get("painted_plaster_wall", 2.2f, new Color(0.86f, 0.84f, 0.80f)),
            "Frame" => RenderSetup.Lit("Frame", new Color(0.16f, 0.17f, 0.17f), 0.1f, 0.42f), "PaneDark" => Pane(), "Dark" => RenderSetup.Lit("Dark", new Color(0.02f, 0.02f, 0.02f), 0f, 0.1f), "DoorPaint" => Surfaces.Get("weathered_brown_planks", 1.4f, new Color(0.40f, 0.50f, 0.48f), 0.9f, "_Door"),
            "Pipe" => Surfaces.Painted("painted_plaster_wall", 1.8f, new Color(0.42f, 0.44f, 0.43f), "_Pipe"), "Rail" => RenderSetup.Lit("Rail", new Color(0.10f, 0.105f, 0.11f), 0.7f, 0.5f), "Rib" => Surfaces.Get("rusty_metal_02", 1.2f, new Color(0.34f, 0.36f, 0.37f), 0.7f, "_Rib"), "GreenIron" => Surfaces.Painted("painted_plaster_wall", 1.8f, new Color(0.13f, 0.24f, 0.19f), "_Green"), "Brass" => RenderSetup.Lit("BrassMetal", new Color(0.72f, 0.52f, 0.24f), 1f, 0.7f), "Water" => RenderSetup.Lit("Water", new Color(0.012f, 0.026f, 0.030f), 0f, 0.95f),
            _ => throw new System.ArgumentException("No material for " + name)
        };

        /// <summary>Window glass. Mirrors the sky only: screen reflections break into streaks on it.</summary>
        static Material Pane() { var m = RenderSetup.Lit("PaneDark", new Color(0.022f, 0.028f, 0.032f), 0f, 0.9f); m.SetFloat("_ReceivesSSR", 0f); UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(m); EditorUtility.SetDirty(m); return m; }
        static SurfaceKind KindOf(string material) => material.Contains("wood") || material.Contains("Wood") || material.Contains("crate") || material.Contains("cardboard") ? SurfaceKind.Wood : material.Contains("oncrete") || material.Contains("barrier") ? SurfaceKind.Concrete : material.Contains("tire") || material.Contains("tyre") ? SurfaceKind.Fabric : SurfaceKind.Metal;

        /// <summary>One original piece. Local axes match the modelling file: X length, Z width, Y up.</summary>
        public static GameObject Piece(string name, Vector3 pos, float yaw = 0f, Transform parent = null) => Place(Root + "Kit/" + name + ".fbx", name, pos, yaw, parent, m => Mat(m), 1f, false);

        public static GameObject Prop(string id, Vector3 pos, float yaw = 0f, float scale = 1f, Transform parent = null, string only = null)
        {
            string dir = Root + "Props/" + id + "/";
            return Place(dir + id + ".fbx", id, pos, yaw, parent, m => PropMaterial(dir, id, m), scale, true, only);
        }

        static Material PropMaterial(string dir, string id, string slot)
        {
            if (slot.Contains("glass")) return RenderSetup.Lit("LampGlass", new Color(0.75f, 0.78f, 0.80f), 0f, 0.92f);
            string set = File.Exists(dir + slot + "_BaseColor.png") ? slot : Path.GetFileName(Directory.GetFiles(dir, "*_BaseColor.png").OrderBy(f => f.Length).First()).Replace("_BaseColor.png", ""), path = dir + "M_" + set + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null && !id.StartsWith("nat_")) return m;   // the outdoor ones are set up afresh each time, so a change here reaches them
            if (m == null) { m = new Material(Shader.Find("HDRP/Lit")); AssetDatabase.CreateAsset(m, path); }
            Texture2D Load(string kind) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}{set}_{kind}.png") ?? throw new FileNotFoundException(set + " " + kind);
            m.SetTexture("_BaseColorMap", Load("BaseColor")); m.SetTexture("_NormalMap", Load("Normal")); m.SetTexture("_MaskMap", Load("Mask")); m.SetFloat("_MetallicRemapMax", 1f); m.SetFloat("_SmoothnessRemapMax", 1f); m.enableInstancing = true;
            if (id.StartsWith("nat_") && ((TextureImporter)AssetImporter.GetAtPath($"{dir}{set}_BaseColor.png")).DoesSourceTextureHaveAlpha()) { m.SetFloat("_AlphaCutoffEnable", 1f); m.SetFloat("_AlphaCutoff", 0.4f); m.SetFloat("_DoubleSidedEnable", 1f); m.SetFloat("_DoubleSidedNormalMode", 1f); m.SetFloat("_SmoothnessRemapMax", 0.45f); m.doubleSidedGI = true; m.SetColor("_BaseColor", new Color(0.50f, 0.62f, 0.38f)); }
            else if (id.StartsWith("nat_")) { m.SetFloat("_SmoothnessRemapMax", 0.25f); m.SetColor("_BaseColor", new Color(1.3f, 1.38f, 1.5f)); if (id == "nat_cliff") { m.SetFloat("_DoubleSidedEnable", 1f); m.SetFloat("_DoubleSidedNormalMode", 1f); } }
            HDMaterial.ValidateMaterial(m); EditorUtility.SetDirty(m); return m;
        }

        static GameObject Place(string path, string name, Vector3 pos, float yaw, Transform parent, System.Func<string, Material> material, float scale, bool boxes, string only = null)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path) ?? throw new FileNotFoundException(path);
            var root = new GameObject(name); if (parent != null) root.transform.SetParent(parent, false);
            var g = (GameObject)PrefabUtility.InstantiatePrefab(model); g.transform.SetParent(root.transform, false); g.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * g.transform.localRotation; g.transform.localScale *= scale;
            if (only != null)
            {   // Some files hold a whole family side by side. Keep one member and stand it on the spot.
                PrefabUtility.UnpackPrefabInstance(g, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction); var parts = g.GetComponentsInChildren<MeshRenderer>(); if (!parts.Any(r => r.name.Contains(only))) throw new FileNotFoundException(name + " has no part " + only);
                foreach (var r in parts) if (!r.name.Contains(only)) UnityEngine.Object.DestroyImmediate(r.gameObject);
                var kept = g.GetComponentsInChildren<MeshRenderer>(); var box = kept[0].bounds; foreach (var r in kept) if (!r.name.Contains("cable")) box.Encapsulate(r.bounds); g.transform.position -= new Vector3(box.center.x, 0f, box.center.z);
            }
            foreach (var r in g.GetComponentsInChildren<MeshRenderer>())
            {
                r.sharedMaterials = r.sharedMaterials.Select(m => material(m == null ? "" : m.name)).ToArray();
                bool lower = r.name.Contains("_LOD") && !r.name.EndsWith("_LOD0"); if (lower) continue;
                var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                // Small loose props use a box, everything players walk on or through uses its true shape.
                // Cables and other hair-thin or empty meshes get no collider: Unity would give an empty mesh a huge default box.
                var b = mf.sharedMesh.bounds.size; if (mf.sharedMesh.vertexCount < 8 || r.name.Contains("cable") || Mathf.Max(b.x, b.y, b.z) < 1e-4f) continue;
                if (boxes && r.bounds.size.magnitude < 2.6f) r.gameObject.AddComponent<BoxCollider>(); else { var c = r.gameObject.AddComponent<MeshCollider>(); c.sharedMesh = mf.sharedMesh; }
                r.gameObject.AddComponent<Surface>().Kind = KindOf(r.sharedMaterials[0].name);
            }
            root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            foreach (var t in root.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
            return root;
        }

        /// <summary>Paint, stains and water. Normal is the direction the wall or floor faces; turn rotates it in its own plane.</summary>
        public static void Decal(string name, Vector3 at, Vector3 normal, float width, float height, float turn = 0f, Transform parent = null, float opacity = 1f)
        {
            var d = new GameObject("Decal_" + name).AddComponent<DecalProjector>(); var up = Mathf.Abs(normal.y) > 0.9f ? Vector3.forward : Vector3.up;
            d.transform.SetPositionAndRotation(at, Quaternion.LookRotation(-normal, up) * Quaternion.Euler(0, 0, turn)); d.pivot = Vector3.zero; d.size = new Vector3(width, height, 0.7f); d.material = Fx.DecalMaterial(name); d.drawDistance = 90f; d.fadeFactor = opacity; d.startAngleFade = 50f; d.endAngleFade = 75f; if (parent != null) d.transform.SetParent(parent, true);
        }

        public static GameObject Block(string material, Vector3 min, Vector3 max, SurfaceKind kind = SurfaceKind.Concrete, Transform parent = null)
        {
            var g = RenderSetup.Shape(PrimitiveType.Cube, "Block_" + material, (min + max) / 2f, max - min, Mat(material)); g.AddComponent<Surface>().Kind = kind; g.isStatic = true; if (parent != null) g.transform.SetParent(parent, true); return g;
        }
    }
}
