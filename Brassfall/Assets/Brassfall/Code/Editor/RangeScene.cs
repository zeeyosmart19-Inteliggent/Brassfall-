using System.Linq;
using Brassfall.Characters;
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
    /// <summary>First playable scene: a grey shooting range with the real weapon, movement and bullets.</summary>
    public static class RangeScene
    {
        const string Path = "Assets/Brassfall/Maps/ProvingGround.unity";
        static GameObject Block(string n, Vector3 p, Vector3 s, Material m, SurfaceKind k) { var g = RenderSetup.Shape(PrimitiveType.Cube, n, p, s, m); g.AddComponent<Surface>().Kind = k; g.isStatic = true; return g; }

        public static void Build()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSetup.CreateLook("GoldenHour", new Vector3(16f, -128f, 0f), 100000f, 5900f, 11.6f, 320f);
            var ground = Surfaces.Get("asphalt_02", 3f); var concrete = Surfaces.Get("concrete_block_wall", 2f); var sheet = Surfaces.Get("box_profile_metal_sheet", 2f); var plateSteel = Surfaces.Get("blue_metal_plate", 2f);
            var wood = RenderSetup.Lit("Wood", new Color(0.36f, 0.25f, 0.16f), 0f, 0.3f); var steel = RenderSetup.Lit("RoughSteel", new Color(0.55f, 0.55f, 0.56f), 1f, 0.55f); var orange = RenderSetup.Lit("SignalOrange", new Color(0.85f, 0.27f, 0.06f), 0f, 0.4f);
            Block("Ground", new Vector3(0, -0.5f, 20), new Vector3(60, 1, 80), ground, SurfaceKind.Concrete);
            Block("BackWall", new Vector3(0, 3, 50), new Vector3(40, 6, 1), concrete, SurfaceKind.Concrete); Block("LeftWall", new Vector3(-20, 3, 20), new Vector3(1, 6, 60), concrete, SurfaceKind.Concrete); Block("RightWall", new Vector3(20, 3, 20), new Vector3(1, 6, 60), concrete, SurfaceKind.Concrete); Block("RearWall", new Vector3(0, 3, -10), new Vector3(40, 6, 1), concrete, SurfaceKind.Concrete);
            for (int i = 0; i < 5; i++) Block("Bench" + i, new Vector3(-6 + i * 3, 0.5f, 2.5f), new Vector3(1.8f, 1f, 0.5f), wood, SurfaceKind.Wood);
            for (int i = 0; i < 6; i++) Block("Step" + i, new Vector3(12, 0.125f * (i + 1), 10 + i * 0.4f), new Vector3(3, 0.25f * (i + 1), 0.4f), concrete, SurfaceKind.Concrete);
            Block("Platform", new Vector3(12, 0.75f, 14.4f), new Vector3(3, 1.5f, 4), concrete, SurfaceKind.Concrete); Block("LowBeam", new Vector3(-12, 1.75f, 12), new Vector3(5, 0.7f, 2), plateSteel, SurfaceKind.Metal);
            for (int i = 0; i < 3; i++) Block("Container" + i, new Vector3(-16.5f + i * 0.4f, 1.3f, 22 + i * 7.5f), new Vector3(2.44f, 2.6f, 6.1f), i == 1 ? plateSteel : sheet, SurfaceKind.Metal);
            Block("ContainerTop", new Vector3(-16.4f, 3.9f, 24.5f), new Vector3(2.44f, 2.6f, 6.1f), plateSteel, SurfaceKind.Metal);
            float[] distances = { 7, 12, 18, 25, 35 };
            for (int i = 0; i < distances.Length; i++)
            {
                var pivot = new GameObject("Target" + i).AddComponent<SteelTarget>(); pivot.transform.position = new Vector3(-4 + i * 2, 0.05f, distances[i]);
                var plate = RenderSetup.Shape(PrimitiveType.Cube, "Plate", Vector3.zero, new Vector3(0.48f, 1.7f, 0.03f), i % 2 == 0 ? orange : steel);
                plate.transform.SetParent(pivot.transform, false); plate.transform.localPosition = Vector3.up * 0.85f; plate.AddComponent<Surface>().Kind = SurfaceKind.Metal; plate.AddComponent<Hitbox>().Zone = HitZone.Chest;
            }

            AddPlayer(new Vector3(0, 0.1f, -2), 0f);
            RenderSetup.Viewpoint("range", new Vector3(0, 1.7f, -2f), new Vector3(0, 1.4f, 12f), 58f);
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), Path);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Path, true) };
            PlayerSettings.productName = "Brassfall"; PlayerSettings.companyName = "Brassfall"; PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "game.brassfall.dev");
            Debug.Log("RANGE_OK");
        }

        /// <summary>Player, camera, held weapon with arms, muzzle light and temporary HUD.</summary>
        public static void AddPlayer(Vector3 position, float yaw)
        {
            var player = new GameObject("Player"); player.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f)); var move = player.AddComponent<LocalPlayer>(); var shooter = player.AddComponent<Shooter>();
            var camera = new GameObject("PlayerCamera") { tag = "MainCamera" }; camera.transform.SetPositionAndRotation(position + Vector3.up * 1.6f, Quaternion.Euler(0f, yaw, 0f));
            var cam = camera.AddComponent<Camera>(); cam.fieldOfView = 58f; cam.nearClipPlane = 0.03f; cam.farClipPlane = 1500f; cam.allowDynamicResolution = true;
            var hd = camera.AddComponent<HDAdditionalCameraData>(); hd.antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing; hd.allowDynamicResolution = true; camera.AddComponent<AudioListener>(); move.View = camera.transform;

            var gun = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Brassfall/Art/Weapons/VarrowP12/VarrowP12.prefab"));
            gun.transform.SetParent(camera.transform, false); var vm = gun.AddComponent<ViewModel>(); vm.Shooter = shooter; vm.Player = move; gun.transform.localPosition = vm.HipPosition;
            Transform Part(string n) => gun.GetComponentsInChildren<Transform>().First(t => t.name == n);
            vm.Arms = gun.GetComponent<WeaponArms>(); vm.Pump = Part("Pump_B"); vm.Bolt = Part("Bolt_B");
            var flash = new GameObject("MuzzleFlash").AddComponent<Light>(); flash.transform.SetParent(gun.transform, false); flash.transform.localPosition = new Vector3(0, 0.034f, 0.62f); flash.type = LightType.Point; flash.gameObject.AddComponent<HDAdditionalLightData>(); flash.lightUnit = LightUnit.Lumen; flash.intensity = 60000f; flash.range = 12f; flash.color = new Color(1f, 0.72f, 0.4f); flash.enabled = false; vm.Flash = flash; vm.Muzzle = flash.transform; vm.Effects = shooter.Effects = Fx.Create();
            var hud = new GameObject("HUD"); hud.AddComponent<RangeHud>().Shooter = shooter; hud.AddComponent<SmokeRun>(); hud.AddComponent<DemoRun>();
        }
    }
}
