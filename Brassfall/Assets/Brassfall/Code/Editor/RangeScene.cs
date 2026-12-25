using System;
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
            MapScenes.List();
            PlayerSettings.productName = "Brassfall"; PlayerSettings.companyName = "Brassfall"; PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "game.brassfall.dev");
            Debug.Log("RANGE_OK");
        }

        const string Held = "Assets/Brassfall/Resources/Guns/";
        /// <summary>One gun in somebody's hands, switched off until it is held.</summary>
        internal static ViewModel AddGun(GunRig rig, Transform camera, Shooter shooter, LocalPlayer player, CombatEffects effects)
        {
            var vm = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Held + rig.Id + ".prefab"), camera)).GetComponent<ViewModel>(); vm.Shooter = shooter; vm.Player = player; vm.Effects = effects; return vm;
        }

        /// <summary>Batch step: writes the two forms of every gun that the game loads when somebody holds it. With "-bfGuns A,B" only these models.</summary>
        public static void Armory()
        {
            System.IO.Directory.CreateDirectory(Held); var args = Environment.GetCommandLineArgs(); int n = Array.IndexOf(args, "-bfGuns"); var only = n < 0 ? null : args[n + 1].Split(','); int made = 0; AssetDatabase.Refresh();
            foreach (var model in GunRig.All.Where(r => only == null || only.Contains(r.Model)).GroupBy(r => r.Model).Select(g => g.First())) { if (n >= 0 || model.Arms != null) { WeaponImport.BuildPrefab(model.Model); SoldierImport.WorldGun(model.Model); } }
            foreach (var r in GunRig.All.Where(r => only == null || only.Contains(r.Model)))
            {
                var gun = Ready(r); PrefabUtility.SaveAsPrefabAsset(gun, Held + r.Id + ".prefab"); UnityEngine.Object.DestroyImmediate(gun);
                var other = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Brassfall/Art/Weapons/{r.Model}/{r.Model}_World.prefab")); PrefabUtility.SaveAsPrefabAsset(other, Held + r.Id + "_World.prefab"); UnityEngine.Object.DestroyImmediate(other); made++;
            }
            AssetDatabase.SaveAssets(); Debug.Log("ARMORY_OK " + made);
        }

        static GameObject Ready(GunRig rig)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Brassfall/Art/Weapons/{rig.Model}/{rig.Model}.prefab"); if (prefab == null) throw new System.IO.FileNotFoundException(rig.Model);
            var gun = (GameObject)PrefabUtility.InstantiatePrefab(prefab); gun.transform.localPosition = Vector3.zero; var vm = gun.AddComponent<ViewModel>(); vm.WeaponId = rig.Id; vm.Arms = gun.GetComponent<WeaponArms>();
            var meshes = gun.GetComponentsInChildren<MeshRenderer>(true); Transform[] Parts(string n) => meshes.Where(m => m.name == n + "_A" || m.name == n + "_B").Select(m => m.transform).ToArray(); vm.Pump = Parts("Pump"); vm.Bolt = Parts("Bolt"); vm.Magazine = Parts("Magazine"); vm.Charging = Parts("Charging");
            Bounds Of(Transform[] t) { var b = t[0].GetComponent<Renderer>().bounds; foreach (var x in t) b.Encapsulate(x.GetComponent<Renderer>().bounds); return new Bounds(gun.transform.InverseTransformPoint(b.center), gun.transform.InverseTransformVector(b.size)); }
            vm.MagazineBase = new Vector3(0f, -0.05f, 0.05f); if (vm.Magazine.Length > 0) { var b = Of(vm.Magazine); vm.MagazineBase = b.center + Vector3.down * (Mathf.Abs(b.size.y) * 0.5f - 0.02f); } if (vm.Bolt.Length > 0) { var b = Of(vm.Bolt); vm.BoltKnob = new Vector3(b.center.x + Mathf.Abs(b.size.x) * 0.5f - 0.012f, 0.008f, -0.125f); }
            var flash = new GameObject("MuzzleFlash").AddComponent<Light>(); flash.transform.SetParent(gun.transform, false); flash.transform.localPosition = rig.Muzzle; flash.type = LightType.Point; flash.gameObject.AddComponent<HDAdditionalLightData>(); flash.lightUnit = LightUnit.Lumen; flash.intensity = 60000f; flash.range = 12f; flash.color = new Color(1f, 0.72f, 0.4f); flash.enabled = false; vm.Flash = flash; vm.Muzzle = flash.transform; gun.transform.localPosition = rig.Hip; gun.SetActive(false); return gun;
        }

        internal static AudioClip[] AllSounds() => AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Brassfall/Audio" }).Select(x => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(x))).ToArray();

        /// <summary>Joins the recordings of docs/trace.sh into the list of graphics programs the game prepares while a map loads.</summary>
        public static void Pipelines()
        {
            string dir = "Assets/Brassfall/Resources/Pipelines", from = System.IO.Path.GetFullPath("../captures/pipelines"); System.IO.Directory.CreateDirectory(dir); var all = new UnityEngine.Rendering.GraphicsStateCollection(); int files = 0;
            foreach (var f in System.IO.Directory.GetFiles(from, "*.graphicsstate")) { var one = new UnityEngine.Rendering.GraphicsStateCollection(f); if (files == 0) { all.runtimePlatform = one.runtimePlatform; all.graphicsDeviceType = one.graphicsDeviceType; all.qualityLevelName = one.qualityLevelName; } if (!all.Append(one)) throw new System.InvalidOperationException("cannot join " + f); files++; }
            if (files == 0) throw new System.IO.FileNotFoundException(from); if (!all.SaveToFile(dir + "/Metal.graphicsstate")) throw new System.IO.IOException(dir); AssetDatabase.Refresh(); var back = Resources.Load<UnityEngine.Rendering.GraphicsStateCollection>("Pipelines/Metal"); if (back == null || back.totalGraphicsStateCount == 0) throw new System.InvalidOperationException("the list is empty"); Debug.Log($"PIPELINES_OK {files} recordings, {back.variantCount} shaders, {back.totalGraphicsStateCount} states, {back.graphicsDeviceType} {back.qualityLevelName}");
        }

        /// <summary>Every map keeps a list of the sounds, and older maps still hold guns that are now loaded when they are needed. This brings the list up to date, takes the guns out and leaves the rest of the map, with its baked light, as it is.</summary>
        static GameObject[] Thrown() => System.Enum.GetNames(typeof(Throwable)).Select(n => AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Brassfall/Art/Weapons/Throwables/{n}.prefab")).ToArray();
        public static void Sounds()
        {
            var clips = AllSounds(); int changed = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Brassfall/Maps" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid); var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single); var sound = UnityEngine.Object.FindAnyObjectByType<Brassfall.Audio.GameAudio>(); if (sound == null) continue; var held = UnityEngine.Object.FindObjectsByType<ViewModel>(FindObjectsInactive.Include);
                var view = UnityEngine.Object.FindAnyObjectByType<Brassfall.Modes.MatchView>(); var thrown = Thrown(); if (thrown.Any(t => t == null)) throw new System.Exception("A throwable has no model"); if (sound.Clips.SequenceEqual(clips) && held.Length == 0 && view.Throwables.SequenceEqual(thrown)) continue; view.Throwables = thrown; EditorUtility.SetDirty(view); sound.Clips = clips; EditorUtility.SetDirty(sound); foreach (var h in held) UnityEngine.Object.DestroyImmediate(h.gameObject);
                EditorSceneManager.MarkSceneDirty(scene); if (!EditorSceneManager.SaveScene(scene)) throw new System.Exception("Not saved: " + path); changed++;
            }
            Debug.Log($"SOUNDS_OK {clips.Length} sounds, {changed} maps changed");
        }

        /// <summary>The match, everything it shows, its sounds and the interface.</summary>
        public static void AddMatch()
        {
            var g = new GameObject("Match"); var match = g.AddComponent<Brassfall.Modes.Match>(); var player = UnityEngine.Object.FindAnyObjectByType<LocalPlayer>(); match.Player = player; match.Effects = UnityEngine.Object.FindAnyObjectByType<CombatEffects>(); var view = g.AddComponent<Brassfall.Modes.MatchView>(); view.Match = match; view.First = UnityEngine.Object.FindAnyObjectByType<FirstPerson>();
            view.Soldiers = SoldierImport.Teams.Select(t => AssetDatabase.LoadAssetAtPath<GameObject>(SoldierImport.Dir + t + ".prefab")).ToArray();
            view.Throwables = Thrown(); UnityEngine.Object.FindAnyObjectByType<GameUi>().Match = match; UnityEngine.Object.FindAnyObjectByType<GameUi>().View = view; var sound = g.AddComponent<Brassfall.Audio.GameAudio>(); sound.Match = match; sound.Effects = match.Effects; sound.Clips = AllSounds(); player.View.gameObject.AddComponent<Brassfall.Audio.MasterLimiter>();
            view.Charge = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Brassfall/Art/Weapons/Throwables/Charge.prefab");
        }

        /// <summary>Player, camera, held weapon with arms, muzzle light and temporary HUD.</summary>
        public static void AddPlayer(Vector3 position, float yaw)
        {
            var player = new GameObject("Player"); player.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f)); var move = player.AddComponent<LocalPlayer>(); var shooter = player.AddComponent<Shooter>();
            var camera = new GameObject("PlayerCamera") { tag = "MainCamera" }; camera.transform.SetPositionAndRotation(position + Vector3.up * 1.6f, Quaternion.Euler(0f, yaw, 0f));
            var cam = camera.AddComponent<Camera>(); cam.fieldOfView = 58f; cam.nearClipPlane = 0.03f; cam.farClipPlane = 1500f; cam.allowDynamicResolution = true;
            var hd = camera.AddComponent<HDAdditionalCameraData>(); hd.antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing; hd.allowDynamicResolution = true; camera.AddComponent<AudioListener>(); move.View = camera.transform;

            var effects = shooter.Effects = Fx.Create(); var first = camera.AddComponent<FirstPerson>(); first.Shooter = shooter; first.Camera = cam;
            var hud = new GameObject("HUD"); hud.AddComponent<SmokeRun>(); hud.AddComponent<DemoRun>(); hud.AddComponent<TourRun>(); var ui = hud.AddComponent<GameUi>(); ui.Player = move; ui.First = first;
        }
    }
}
