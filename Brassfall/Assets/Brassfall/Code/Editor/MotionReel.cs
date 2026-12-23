using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text; using Brassfall.Characters; using Brassfall.Sim; using Brassfall.Weapons; using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.Rendering.HighDefinition;
namespace Brassfall.Editor
{
    /// <summary>
    /// Films a soldier who is driven by real game input on a measured floor, and measures sliding feet and jerks.
    /// Batch: MotionReel.Run [-reel a,b] [-reelOut dir] [-reelCells 14] [-reelVideo 1] [-reelView degrees] [-reelTeam ferrymen] [-reelGun id]
    /// </summary>
    public static class MotionReel
    {
        static int Row => eyes ? 4 : 8; static float near = 4.6f, high = 0.86f; static bool eyes; static float from; static string tag = "";
        sealed class FlatWorld : ICollisionWorld
        {
            public bool Sweep(Vector3 feet, float radius, float height, Vector3 d, float distance, out SweepHit hit) { hit = default; if (d.y > -0.01f) return false; float far = feet.y / -d.y; if (far > distance) return false; hit = new SweepHit { Distance = Mathf.Max(0f, far), Normal = Vector3.up }; return true; }
            public bool Overlaps(Vector3 feet, float radius, float height) => false;
        }
        readonly struct Do { public readonly float Seconds, X, Y, Turn, Pitch; public readonly Buttons Keys; public readonly string Hit; public Do(float seconds, float x = 0f, float y = 0f, Buttons keys = Buttons.None, float turn = 0f, float pitch = 0f, string hit = null) { Seconds = seconds; X = x; Y = y; Keys = keys; Turn = turn; Pitch = pitch; Hit = hit; } }
        const Buttons C = Buttons.Crouch, P = Buttons.Prone, A = Buttons.Aim, S = Buttons.Sprint, J = Buttons.Jump, F = Buttons.Fire, R = Buttons.Reload, W = Buttons.Swap, G = Buttons.Frag;
        static readonly Dictionary<string, Do[]> Acts = new()
        {
            ["idle"] = new Do[] { new(2.5f), new(0.35f, turn: 90f), new(1.6f), new(0.5f, turn: -180f), new(1.8f), new(1.2f, keys: A), new(1f, keys: A, turn: 40f) },
            ["run"] = new Do[] { new(0.5f), new(2.2f, 0, 1), new(1.2f) }, ["walk"] = new Do[] { new(0.4f, keys: A), new(3f, 0, 1, A), new(1f, keys: A) }, ["back"] = new Do[] { new(0.4f), new(2f, 0, -1), new(0.8f), new(2.4f, 0, -1, A), new(0.8f, keys: A) },
            ["strafe"] = new Do[] { new(0.4f), new(1.3f, 1, 0), new(1.3f, -1, 0), new(0.45f, 1, 0), new(0.45f, -1, 0), new(0.45f, 1, 0), new(0.8f) }, ["aimstrafe"] = new Do[] { new(0.3f, keys: A), new(2f, 1, 0, A), new(2f, -1, 0, A), new(0.7f, keys: A) },
            ["diagonal"] = new Do[] { new(0.3f), new(1.2f, 1, 1), new(1.2f, -1, 1), new(1.2f, 1, -1), new(1.2f, -1, -1), new(0.7f) }, ["sprint"] = new Do[] { new(0.4f), new(2.6f, 0, 1, S), new(1.2f) },
            ["turnrun"] = new Do[] { new(0.3f), new(1f, 0, 1), new(0.7f, 0, 1, turn: 120f), new(0.8f, 0, 1), new(0.5f, 0, 1, turn: -150f), new(0.9f, 0, 1), new(0.6f) },
            ["crouch"] = new Do[] { new(0.4f), new(1.6f, keys: C), new(2f, 0, 1, C), new(1.6f, 1, 0, C), new(1.6f, 0, -1, C), new(0.9f, keys: C), new(1.2f) }, ["kneel"] = new Do[] { new(0.2f), new(1.5f, keys: C) }, ["kneelrun"] = new Do[] { new(0.7f, 0, 1), new(1.3f, keys: C) }, ["prone"] = new Do[] { new(0.4f), new(2.4f, keys: P), new(2.4f, 0, 1, P), new(1.2f, 1, 0, P), new(1f, keys: P), new(2f) },
            ["jump"] = new Do[] { new(0.4f), new(0.1f, keys: J), new(1.4f), new(0.9f, 0, 1), new(0.1f, 0, 1, J), new(1.4f, 0, 1), new(0.6f) }, ["lean"] = new Do[] { new(0.3f, keys: A), new(1f, keys: A | Buttons.LeanRight), new(1f, keys: A | Buttons.LeanLeft), new(0.5f) },
            ["hands"] = new Do[] { new(0.6f), new(0.5f, keys: A), new(0.5f, 0, 1, A), new(0.7f, 0, 1), new(0.8f, 0, 1, S), new(0.5f), new(0.7f, keys: C), new(0.6f, keys: C | A), new(0.9f, keys: P), new(0.5f, keys: P | A) },
            ["reload"] = new Do[] { new(0.3f), new(0.15f, keys: F), new(0.35f), new(0.1f, keys: R), new(3.4f) }, ["hipcycle"] = new Do[] { new(0.3f), new(0.1f, keys: F), new(1.6f) }, ["reloaddry"] = new Do[] { new(0.2f), new(0.1f, keys: R), new(2.9f) }, ["reloadkneel"] = new Do[] { new(0.8f, keys: C), new(0.1f, keys: C | F), new(0.1f, keys: C), new(0.1f, keys: C | R), new(2.4f, keys: C) }, ["reloadlie"] = new Do[] { new(1.6f, keys: P), new(0.1f, keys: P | F), new(0.1f, keys: P), new(0.1f, keys: P | R), new(2.4f, keys: P) }, ["reloadrun"] = new Do[] { new(0.3f), new(0.15f, keys: F), new(0.35f, 0, 1), new(0.1f, 0, 1, R), new(2.2f, 0, 1), new(0.6f, 1, 0) }, ["throw"] = new Do[] { new(0.4f), new(0.1f, keys: G), new(1.3f) }, ["throwrun"] = new Do[] { new(0.6f, 0, 1), new(0.1f, 0, 1, G), new(1.2f, 0, 1) }, ["swap"] = new Do[] { new(0.4f), new(0.1f, keys: W), new(1.2f), new(0.1f, keys: W), new(1.4f) }, ["cycle"] = new Do[] { new(0.3f, keys: A), new(0.1f, keys: F | A), new(1.5f, keys: A) },
            // A hit: where it comes from, which part, how much. "die" is enough for anybody.
            ["hits"] = new Do[] { new(0.1f), new(0.32f, hit: "front Chest 24"), new(0.32f, hit: "left Arm 16"), new(0.32f, hit: "front Leg 20"), new(0.32f, hit: "back Chest 22"), new(0.3f, hit: "front Head 12") }, ["slide"] = new Do[] { new(1.3f, 0, 1, S), new(0.95f, 0, 1, C), new(0.6f, keys: C), new(0.5f, 0, 1) },
            ["diefront"] = new Do[] { new(0.4f), new(2.4f, hit: "front Chest die") }, ["dieback"] = new Do[] { new(0.4f), new(2.4f, hit: "back Chest die") }, ["dieside"] = new Do[] { new(0.4f), new(2.4f, hit: "left Chest die") }, ["diehead"] = new Do[] { new(0.4f), new(2.4f, hit: "front Head die") }, ["dierun"] = new Do[] { new(0.9f, 0, 1), new(2.4f, 0, 1, hit: "front Chest die") }, ["diestrafe"] = new Do[] { new(0.9f, 1, 0), new(2.4f, hit: "front Chest die") }, ["diecrouch"] = new Do[] { new(0.9f, keys: C), new(2.4f, keys: C, hit: "front Chest die") }, ["dieprone"] = new Do[] { new(1.6f, keys: P), new(2f, keys: P, hit: "front Head die") }, ["dieblast"] = new Do[] { new(0.4f), new(2.6f, hit: "left Blast die") },
            ["fight"] = new Do[] { new(0.7f, 0, 1), new(0.6f, 1, 0, F), new(0.5f, 0.3f, -1, F), new(0.4f, 0, 0, F | A, 15f), new(0.6f, -1, 0.2f, A), new(0.5f, 0, 1, S), new(0.6f, 0, 1), new(0.5f, keys: C | F), new(0.6f, 1, 0) },
        };

        public static void Run()
        {
            int code = 0;
            try
            {
                string output = Path.GetFullPath(Capture.Arg("-reelOut", "../captures/motion")); Directory.CreateDirectory(output); int cells = int.Parse(Capture.Arg("-reelCells", "24")); bool video = Capture.Arg("-reelVideo", "0") == "1"; float view = float.Parse(Capture.Arg("-reelView", "145")); near = float.Parse(Capture.Arg("-reelNear", "4.6")); high = float.Parse(Capture.Arg("-reelHigh", "0.86")); string team = Capture.Arg("-reelTeam", "stillwater"), gun = Capture.Arg("-reelGun", "corvane_ar1");
                var names = Capture.Arg("-reel", string.Join(",", Acts.Keys)).Split(','); EditorSceneManager.NewScene(NewSceneSetup.EmptyScene); Studio(); eyes = Capture.Arg("-reelEyes", "0") == "1"; int w = video ? eyes ? 1280 : 720 : eyes ? 480 : 250, h = video ? 720 : eyes ? 270 : 360; from = float.Parse(Capture.Arg("-reelFrom", "0")); var cam = Eye(w, h);
                var guns = gun.Split(','); foreach (var g in guns) foreach (var name in names) { tag = Capture.Arg("-reelTag", "") + (guns.Length > 1 ? "_" + g : ""); Film(name, Acts[name], cam, output, cells, video, view, team, g, w, h); } Debug.Log("REEL_OK " + names.Length * guns.Length);
            }
            catch (Exception e) { Debug.LogException(e); code = 3; }
            Batch.Exit(code);
        }

        static void Studio()
        {
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.transform.rotation = Quaternion.Euler(48f, 205f, 0f); sun.gameObject.AddComponent<HDAdditionalLightData>(); sun.intensity = 60000f; sun.shadows = LightShadows.Soft; var fill = new GameObject("Fill").AddComponent<Light>(); fill.type = LightType.Directional; fill.transform.rotation = Quaternion.Euler(20f, 20f, 0f); fill.gameObject.AddComponent<HDAdditionalLightData>(); fill.intensity = 22000f; fill.shadows = LightShadows.None;
            var v = new GameObject("Air").AddComponent<UnityEngine.Rendering.Volume>(); v.isGlobal = true; var e = v.profile.Add<Exposure>(true); e.mode.Override(ExposureMode.Fixed); e.fixedExposure.Override(12.7f); var env = v.profile.Add<VisualEnvironment>(true); env.skyType.Override((int)SkyType.Gradient); env.skyAmbientMode.Override(SkyAmbientMode.Dynamic); var sky = v.profile.Add<GradientSky>(true); sky.top.Override(new Color(0.35f, 0.42f, 0.5f) * 9000f); sky.middle.Override(new Color(0.5f, 0.53f, 0.56f) * 9000f); sky.bottom.Override(new Color(0.3f, 0.3f, 0.3f) * 9000f);
            const int size = 512; var tex = new Texture2D(size, size, TextureFormat.RGB24, true); for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) { bool line = x < 6 || y < 6, half = Mathf.Abs(x - size / 2) < 2 || Mathf.Abs(y - size / 2) < 2; tex.SetPixel(x, y, line ? new Color(0.75f, 0.45f, 0.2f) : half ? new Color(0.36f, 0.37f, 0.38f) : new Color(0.24f, 0.25f, 0.26f)); } tex.Apply(); tex.anisoLevel = 8;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.transform.localScale = new Vector3(20f, 1f, 20f); var m = new Material(Shader.Find("HDRP/Lit")); m.SetTexture("_BaseColorMap", tex); m.SetTextureScale("_BaseColorMap", new Vector2(200f, 200f)); m.SetFloat("_Smoothness", 0.2f); floor.GetComponent<Renderer>().sharedMaterial = m; Physics.SyncTransforms();
        }

        /// <summary>The hands and the gun the way the person who holds them sees them.</summary>
        static ViewModel Hands(SoldierRig rig, string gun, Camera cam)
        {
            cam.fieldOfView = 58f; cam.nearClipPlane = 0.03f; rig.ShadowOnly(true); foreach (var r in rig.GetComponentsInChildren<Renderer>(true)) r.enabled = false; var vm = RangeScene.AddGun(GunRig.Of(gun), cam.transform, rig.Fighter.Shooter, null, null); vm.gameObject.SetActive(true); foreach (var s in vm.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.forceMatrixRecalculationPerRender = true; vm.Ready(); vm.Owner = rig; vm.Follow(rig.Fighter.Shooter, rig.Fighter); vm.Owner = rig; rig.Fighter.Shooter.Fired += vm.Fire;
            var made = new Dictionary<Throwable, Transform>(); vm.Grenades = k => { if (!made.TryGetValue(k, out var t)) t = made[k] = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Brassfall/Art/Weapons/Throwables/{k}.prefab"), vm.transform)).transform; return t; }; return vm;
        }

        static Camera Eye(int w, int h) { var cam = new GameObject("Eye").AddComponent<Camera>(); cam.fieldOfView = 30f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 300f; cam.gameObject.AddComponent<HDAdditionalCameraData>().antialiasing = HDAdditionalCameraData.AntialiasingMode.SubpixelMorphologicalAntiAliasing; cam.targetTexture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); return cam; }

        /// <summary>A fighter without a match, for looking at how it moves.</summary>
        public static SoldierRig Actor(string team, string gun, Vector3 at, float yaw)
        {
            var f = new GameObject("Actor").AddComponent<Fighter>(); f.Setup(1, 0, "Actor", false); f.Shooter.Shared = true; f.Shooter.Bullets = new BulletSystem(64, 0); f.Shooter.Equip(gun, gun == WeaponCatalog.DefaultSidearm ? null : WeaponCatalog.DefaultSidearm); f.Spawn(at, yaw, new MoveConfig());
            var r = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Brassfall/Art/Characters/Fighters/{team}.prefab"))).GetComponent<SoldierRig>(); if (r.Gun != null) { r.Gun.gameObject.SetActive(false); r.Gun = null; } r.Init(); var guns = new Dictionary<string, Transform>(); void Give() { var g = GunRig.Of(f.Shooter.Info.Id); if (!guns.TryGetValue(g.Id, out var t)) { t = guns[g.Id] = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Brassfall/Art/Weapons/{g.Model}/{g.Model}_World.prefab"))).transform; t.SetParent(r.transform); } r.Carry(t, g.Hold); } r.Grenades = k => { var t = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Brassfall/Art/Weapons/Throwables/{k}.prefab"))).transform; t.SetParent(r.transform); return t; }; r.Fighter = f; Give(); f.Shooter.Changed += Give; r.Bind(f); foreach (var s in r.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.forceMatrixRecalculationPerRender = true; return r;
        }

        /// <summary>Compares the visible body with the zones that bullets are checked against. Batch: MotionReel.Zones</summary>
        public static void Zones()
        {
            int code = 0;
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene); Studio(); const float dt = 1f / 60f; var world = new FlatWorld(); var move = new MoveConfig();
                foreach (var (name, x, y, keys) in new[] { ("stand", 0f, 0f, Buttons.None), ("aim", 0f, 0f, A), ("run", 0f, 1f, Buttons.None), ("strafe", 1f, 0f, Buttons.None), ("kneel", 0f, 0f, C), ("crouchwalk", 0f, 1f, C), ("prone", 0f, 0f, P), ("crawl", 0f, 1f, P), ("lean", 0f, 0f, A | Buttons.LeanRight) })
                {
                    var rig = Actor("stillwater", "corvane_ar1", new Vector3(0f, 0.015f, 0f), 0f); var f = rig.Fighter; var sums = new Dictionary<string, Vector3>(); var bones = new[] { "head", "neck_01", "spine_03", "spine_01", "pelvis", "upperarm_l", "lowerarm_l", "hand_l", "upperarm_r", "lowerarm_r", "hand_r", "thigh_l", "calf_l", "foot_l", "thigh_r", "calf_r", "foot_r" }; int n = 0; var miss = new Dictionary<string, float>(); var worst = new Dictionary<string, float>();
                    for (int i = 0; i < 260; i++)
                    {
                        f.Step(new PlayerInput { Move = new Vector2(x, y), Buttons = keys }, dt, move, world); rig.Show(dt); if (i < 130) continue; n++; Physics.SyncTransforms();
                        foreach (var b in bones)
                        {
                            var t = rig.BoneOf(b); var at = t.position; if (b == "head") at += t.rotation * (Quaternion.Inverse(rig.RestOf(b)) * new Vector3(0f, 0.09f, 0.02f)); sums[b] = (sums.TryGetValue(b, out var s) ? s : default) + (at - f.State.Position);
                            float near = 9f; foreach (var z in UnityEngine.Object.FindObjectsByType<Brassfall.World.Hitbox>(FindObjectsInactive.Exclude)) if (z.OwnerId == f.Id && z.TryGetComponent(out Collider c)) { bool head = b == "head"; if (head != (z.Zone == HitZone.Head)) continue; near = Mathf.Min(near, Vector3.Distance(c.ClosestPoint(at), at)); } miss[b] = (miss.TryGetValue(b, out var m) ? m : 0f) + near; worst[b] = Mathf.Max(worst.TryGetValue(b, out var w) ? w : 0f, near);
                        }
                    }
                    Debug.Log($"ZONES {name} height {f.State.Height:F2}\n" + string.Join("\n", bones.Select(b => $"ZONES   {b,-11} at {(sums[b] / n).ToString("F2")} outside {miss[b] / n:F3} worst {worst[b]:F3}"))); UnityEngine.Object.DestroyImmediate(f.gameObject); UnityEngine.Object.DestroyImmediate(rig.gameObject);
                }
            }
            catch (Exception e) { Debug.LogException(e); code = 3; }
            Batch.Exit(code);
        }

        static void Shoot(Fighter f, SoldierRig rig, string what)
        {
            var w = what.Split(' '); var way = Quaternion.Euler(0f, f.State.Yaw, 0f) * (w[0] == "front" ? Vector3.back : w[0] == "back" ? Vector3.forward : w[0] == "left" ? Vector3.right : Vector3.left); bool blast = w[1] == "Blast"; var zone = blast ? HitZone.Chest : Enum.Parse<HitZone>(w[1]); string bone = zone switch { HitZone.Head => "head", HitZone.Leg => "calf_l", HitZone.Arm => "lowerarm_l", _ => "spine_03" };
            var hit = new Brassfall.World.HitInfo { Weapon = blast ? Brassfall.Modes.Match.Blast : WeaponCatalog.Get("corvane_ar1").Stats, Zone = zone, Point = rig.BoneOf(bone).position - way * 0.12f + Vector3.up * 0.05f, Direction = (way + Vector3.up * (blast ? 0.4f : 0f)).normalized, Attacker = 7, Speed = 700f }; f.Damage(w[2] == "die" ? 999f : float.Parse(w[2]), hit);
        }

        static void Film(string name, Do[] acts, Camera cam, string output, int cells, bool video, float view, string team, string gun, int w, int h)
        {
            const float dt = 1f / 60f; var rig = Actor(team, gun, new Vector3(0f, 0.015f, 0f), 0f); var f = rig.Fighter; var world = new FlatWorld(); var move = new MoveConfig(); float yaw = 0f, total = acts.Sum(a => a.Seconds); int ticks = Mathf.RoundToInt(total / dt), every = video ? 2 : Mathf.Max(1, int.Parse(Capture.Arg("-reelEvery", (ticks / cells).ToString()))), shot = 0, t = 0; var focus = f.State.Position; for (int i = 0; i < 60; i++) { f.Step(new PlayerInput { Yaw = yaw }, dt, move, world); rig.Show(dt); }
            string[] watch = { "pelvis", "spine_03", "head", "hand_l", "hand_r", "foot_l", "foot_r", "calf_l", "calf_r" }; var bone = watch.Select(rig.BoneOf).ToArray(); var was = new Vector3[watch.Length]; var speed = new Vector3[watch.Length]; var jerk = new float[watch.Length]; var jerkAt = new float[watch.Length]; var ball = new[] { rig.FootAt(0), rig.FootAt(1) }; var down = new bool[2]; float slide = 0f, slideSum = 0f, slideAt = 0f; int planted = 0, sunk = 0; float headOff = 0f, low = 9f; var log = new StringBuilder(); string last = ""; var turnWas = bone.Select(b => b.rotation).ToArray(); var spin = new float[watch.Length]; var spinAt = new float[watch.Length];
            var frames = new List<byte[]>(); var sheet = video ? null : new Texture2D(w * Mathf.Min(cells, Row), h * ((cells + Row - 1) / Row), TextureFormat.RGB24, false); var one = new Texture2D(w, h, TextureFormat.RGB24, false); string dir = output + "/" + name; if (video) { if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir); }
            float dead = 0f, wrong = 0f, bent = 0f, fastest = 0f, restAt = 0f; var mode = Physics.simulationMode; Physics.simulationMode = SimulationMode.Script; UnityEngine.Random.InitState(int.Parse(Capture.Arg("-reelSeed", "1")));
            var own = eyes ? Hands(rig, gun, cam) : null;
            foreach (var a in acts)
            {
                if (a.Hit != null) Shoot(f, rig, a.Hit);
                int n = Mathf.RoundToInt(a.Seconds / dt); float from = yaw;
                for (int i = 0; i < n; i++, t++)
                {
                    if (name == "reloaddry" && t == 6) f.Shooter.State.Ammo = 0; yaw = from + a.Turn * Mathf.SmoothStep(0f, 1f, (i + 1f) / n); if (!f.Alive) { dead += dt; rig.Dead(dt); Physics.Simulate(dt); foreach (var b in rig.Doll.Bodies) if (!b.isKinematic) { fastest = Mathf.Max(fastest, b.linearVelocity.magnitude); restAt = dead; } if (rig.Doll.Loose) foreach (var part in new[] { "calf_l", "calf_r", "lowerarm_l", "lowerarm_r" }) { float bend = rig.Doll.Bend(part); wrong = Mathf.Min(wrong, bend); bent = Mathf.Max(bent, bend); } }
                    else { f.Step(new PlayerInput { Move = new Vector2(a.X, a.Y), Yaw = yaw, Pitch = a.Pitch, Buttons = a.Keys }, dt, move, world); if (i == 0 && (a.Keys & G) != 0) f.Shooter.BeginThrow(Throwable.Frag); rig.Show(dt); }
                    for (int k = 0; k < 2; k++) { bool d = rig.FootDown(k); var b = rig.FootAt(k); if (d && down[k]) { float s = Vector3.Distance(b, ball[k]) / dt; planted++; slideSum += s; if (s > slide) { slide = s; slideAt = t * dt; } } ball[k] = b; down[k] = d; }
                    for (int k = 0; k < watch.Length; k++) { var v = (bone[k].position - was[k]) / dt; if (t > 1) { float g = (v - speed[k]).magnitude / dt; if (g > jerk[k]) { jerk[k] = g; jerkAt[k] = t * dt; } } speed[k] = v; was[k] = bone[k].position; float r = Quaternion.Angle(turnWas[k], bone[k].rotation) / dt; if (t > 0 && r > spin[k]) { spin[k] = r; spinAt[k] = t * dt; } turnWas[k] = bone[k].rotation; if (bone[k].position.y < 0.02f) sunk++; low = Mathf.Min(low, bone[k].position.y); }
                    var head = rig.BoneOf("head"); headOff = Mathf.Max(headOff, Vector3.Distance(head.position + head.up * 0f + Vector3.up * 0.09f, f.State.Eye)); string p = rig.Playing.Split('@')[0]; if (p != last) { log.Append($" {t * dt:F2}:{rig.Playing}"); last = p; }
                    if (own != null) { cam.transform.SetPositionAndRotation(f.State.Eye, Quaternion.Euler(f.State.Pitch, f.State.Yaw, 0f)); own.Show(dt); }
                    var follow = f.State.Position; if (!f.Alive) { var body = bone[0].position; follow = new Vector3(body.x, follow.y, body.z); } focus = Vector3.Lerp(focus, follow, f.Alive ? 0.35f : 0.12f); if (own != null && t % 4 == 0 && f.Shooter.ThrowTime >= 0f) log.Append($"\nREEL    throw {f.Shooter.ThrowTime:F2} elbow {(Quaternion.Inverse(cam.transform.rotation) * (rig.BoneOf("lowerarm_l").position - rig.BoneOf("head").position) + new Vector3(0f, -0.09f, -0.07f)).ToString("F2")} hand from the eyes {(Quaternion.Inverse(cam.transform.rotation) * (rig.BoneOf("hand_l").position - rig.BoneOf("head").position) + new Vector3(0f, -0.09f, -0.07f)).ToString("F2")}"); if (t * dt < MotionReel.from || t % every != 0 || !video && shot >= cells) continue; var eye = Quaternion.Euler(0f, view, 0f) * new Vector3(0f, 0f, near); if (own == null) { cam.transform.position = focus + eye + Vector3.up * (high + 0.49f * near / 4.6f); cam.transform.LookAt(focus + Vector3.up * high); } cam.Render(); if (shot == 0) for (int k = 0; k < 6; k++) { cam.Render(); UnityEngine.Rendering.AsyncGPUReadback.WaitAllRequests(); }
                    RenderTexture.active = cam.targetTexture; if (video) { one.ReadPixels(new Rect(0, 0, w, h), 0, 0); File.WriteAllBytes($"{dir}/{shot:D4}.jpg", one.EncodeToJPG(90)); } else sheet.ReadPixels(new Rect(0, 0, w, h), shot % Row * w, sheet.height - h * (shot / Row + 1)); RenderTexture.active = null; shot++;
                }
            }
            if (!video) { sheet.Apply(); File.WriteAllBytes($"{output}/{name}{tag}.png", sheet.EncodeToPNG()); }
            Debug.Log($"REEL {name} {total:F1}s switches {rig.Switches} slide mean {slideSum / Mathf.Max(1, planted):F3} worst {slide:F2} m/s @{slideAt:F2} planted {planted / (2f * ticks):P0} head off {headOff:F2} low {low:F2} sunk {sunk}{(f.Alive ? "" : $" DEAD fastest {fastest:F1} m/s, at rest after {restAt:F1} s, joints {wrong:F0} to {bent:F0} deg")}\nREEL   push(m/s2) {string.Join(" ", watch.Select((b, k) => $"{b} {jerk[k]:F0}@{jerkAt[k]:F2}"))}\nREEL   spin(deg/s) {string.Join(" ", watch.Select((b, k) => $"{b} {spin[k]:F0}@{spinAt[k]:F2}"))}\nREEL   {log}");
            if (own != null) UnityEngine.Object.DestroyImmediate(own.gameObject); Physics.simulationMode = mode; UnityEngine.Object.DestroyImmediate(rig.Fighter.gameObject); UnityEngine.Object.DestroyImmediate(rig.gameObject);
        }
    }
}
