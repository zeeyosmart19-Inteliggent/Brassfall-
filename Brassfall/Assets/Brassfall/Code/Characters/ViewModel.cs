using System;
using Brassfall.Sim;
using Brassfall.Weapons;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Brassfall.Characters
{
    /// <summary>First-person motion of one gun: sway, bob, spring recoil, aiming, cycling the action, reloading and switching.</summary>
    public sealed class ViewModel : MonoBehaviour
    {
        public Shooter Shooter; public LocalPlayer Player; public string WeaponId = "varrow_p12";
        public Transform[] Pump = Array.Empty<Transform>(), Bolt = Array.Empty<Transform>(), Magazine = Array.Empty<Transform>(), Charging = Array.Empty<Transform>();
        public Transform Muzzle; public CombatEffects Effects; public Light Flash; public WeaponArms Arms; float flashPower, room = 1f;
        /// <summary>Weapon-space bottom centre of the magazine, where the left hand takes hold.</summary>
        public Vector3 MagazineBase, BoltKnob;
        /// <summary>The body this gun belongs to. Its recorded chest makes the gun move while walking, and its recorded arm throws.</summary>
        [NonSerialized] public SoldierRig Owner; [NonSerialized] public Func<Throwable, Transform> Grenades;
        /// <summary>This gun is being put away while the next one waits.</summary>
        [NonSerialized] public bool Leaving;
        public GunRig Rig => rig ??= GunRig.Of(WeaponId); GunRig rig;
        /// <summary>True while a telescopic sight fills the screen.</summary>
        public bool Scoped { get; private set; }
        Transform[] parts; Vector3[] rest; Quaternion[] restTurn; Renderer[] looks; bool ejected = true; Fighter who;
        /// <summary>Movement of whoever holds the gun.</summary>
        PlayerState Body => who != null ? who.State : Player != null ? Player.State : default;
        Vector3 kick, kickSpeed, twist, twistSpeed; Quaternion lastView; Vector2 sway; Vector3 chestSlow; float sinceShot = 9f, load, side, sprint, recA, recB, recK; bool chestKnown; Transform grenade; Throwable grenadeKind;

        void Awake() => Ready();
        /// <summary>Remembers where every moving part rests.</summary>
        public void Ready()
        {
            if (parts != null) return;
            // The names decide, not a saved list: a gun that is modelled again may have more pieces than before.
            var all = GetComponentsInChildren<MeshRenderer>(true); Transform[] Named(string n) => Array.ConvertAll(Array.FindAll(all, m => m.name == n + "_A" || m.name == n + "_B"), m => m.transform); Pump = Named("Pump"); Bolt = Named("Bolt"); Magazine = Named("Magazine"); Charging = Named("Charging");
            parts = new Transform[Pump.Length + Bolt.Length + Magazine.Length + Charging.Length]; Pump.CopyTo(parts, 0); Bolt.CopyTo(parts, Pump.Length); Magazine.CopyTo(parts, Pump.Length + Bolt.Length); Charging.CopyTo(parts, Pump.Length + Bolt.Length + Magazine.Length);
            rest = Array.ConvertAll(parts, p => transform.InverseTransformPoint(p.position)); restTurn = Array.ConvertAll(parts, p => Quaternion.Inverse(transform.rotation) * p.rotation); looks = GetComponentsInChildren<Renderer>(true);
        }

        void OnEnable()
        {
            if (Arms != null) Arms.Init(); lastView = transform.parent.rotation; kick = kickSpeed = twist = twistSpeed = default; load = sprint = 0f; sinceShot = 9f; ejected = true; chestKnown = false; if (Flash != null) Flash.enabled = false;
        }

        /// <summary>Hands the gun to somebody else. Null is the player at this computer.</summary>
        public void Follow(Shooter shooter, Fighter fighter) { Shooter = shooter; who = fighter; Leaving = false; if (isActiveAndEnabled) OnEnable(); }

        public void Fire()
        {
            if (!isActiveAndEnabled || Leaving) return; float steady = Mathf.Lerp(1f, 0.6f, Shooter.Aim01);
            sinceShot = 0f; kickSpeed += new Vector3(0f, 0.1f * Rig.Kick, -Rig.Kick) * steady; twistSpeed += new Vector3(-Rig.Rise, Random.Range(-0.16f, 0.16f) * Rig.Rise, Random.Range(-0.24f, 0.24f) * Rig.Rise) * steady; ejected = false; side = Random.value;
            if (Effects != null) room = Effects.Openness(Muzzle.position);
            if (Effects != null) Effects.Muzzle(Muzzle.position, transform.forward, Rig.Action == GunAction.Pump ? 1f : Rig.Action == GunAction.Slide ? 0.55f : 0.7f);
        }

        void LateUpdate() => Show(Mathf.Min(Time.deltaTime, 0.033f));

        public void Show(float dt)
        {
            if (dt <= 0f) return; sinceShot += dt; var state = Leaving ? new WeaponState { Ammo = 1 } : Shooter.State; var stats = Leaving ? WeaponCatalog.Get(WeaponId).Stats : Shooter.Weapon;
            float aim = Mathf.SmoothStep(0f, 1f, Shooter.Aim01), hip = 1f - aim * 0.85f;

            // The weapon trails behind the view, so turning feels heavy.
            var delta = Quaternion.Inverse(lastView) * transform.parent.rotation; lastView = transform.parent.rotation; var e = delta.eulerAngles;
            sway = Vector2.Lerp(sway, new Vector2(Mathf.Clamp(Mathf.DeltaAngle(0f, e.y), -4f, 4f), Mathf.Clamp(Mathf.DeltaAngle(0f, e.x), -4f, 4f)), 1f - Mathf.Exp(-14f * dt));

            var body = Body; var v = body.Velocity; float speed = body.Grounded ? new Vector2(v.x, v.z).magnitude : 0f; var eye = transform.parent;
            // The gun moves with the recorded chest of the body it hangs on: only the quick part of it, the slow part is the walk itself.
            var bob = new Vector3(0f, Mathf.Sin(Time.time * 1.5f) * 0.0016f, 0f); var roll = Vector3.zero;
            if (Owner != null && Owner.isActiveAndEnabled)
            {
                var chest = Owner.BoneOf("spine_03"); var now = Quaternion.Inverse(Quaternion.Euler(0f, eye.eulerAngles.y, 0f)) * (chest.position - eye.position); if (!chestKnown || (now - chestSlow).sqrMagnitude > 0.16f) { chestSlow = now; chestKnown = true; }
                chestSlow = Vector3.Lerp(chestSlow, now, 1f - Mathf.Exp(-dt / 0.28f)); var quick = Vector3.ClampMagnitude(now - chestSlow, 0.06f); bob += new Vector3(quick.x * 0.42f, quick.y * 0.34f, quick.z * 0.18f); roll = new Vector3(-quick.y * 45f, quick.x * 55f, -quick.x * 80f);
            }
            Spring(ref kick, ref kickSpeed, 230f, 21f, dt); Spring(ref twist, ref twistSpeed, 190f, 17f, dt);

            bool reloading = state.Phase == WeaponPhase.Reloading, shells = stats.ShellByShell, slide = Rig.Action == GunAction.Slide, dry = state.Ammo == 0; load = Mathf.MoveTowards(load, reloading ? 1f : 0f, dt * 4.5f);
            float whole = shells ? stats.ShellTime : dry ? stats.ReloadEmpty : stats.ReloadPartial, progress = reloading ? Mathf.Clamp01(1f - state.PhaseTime / whole) : 0f, push = reloading && shells ? Mathf.Clamp01(1f - Mathf.Abs(progress - 0.93f) / 0.07f) : 0f; if (reloading) HandWork.When(progress, shells, dry, out recA, out recB, out recK);
            sprint = Mathf.Lerp(sprint, Mathf.InverseLerp(4.9f, 5.9f, speed) * (1f - aim) * (1f - load), 1f - Mathf.Exp(-9f * dt)); float away = Mathf.SmoothStep(0f, 1f, Leaving ? (1f - Shooter.Swap01) / 0.38f : Shooter.Swap01 / 0.62f), thrown = Shooter.ThrowTime, swing = thrown < 0f || Owner == null ? 0f : Mathf.SmoothStep(0f, 1f, thrown / 0.15f) * (1f - Mathf.SmoothStep(0f, 1f, (thrown - 0.60f) / 0.33f));

            // Loading turns the gun the way it was turned in the recording. In front of your own eyes a good half of that is enough.
            float r = Mathf.SmoothStep(0f, 1f, load); var lift = Vector3.zero; var tilt = Quaternion.identity;
            if (r > 0f)
            {
                var rec = ReloadMotion.Get(); var m = rec.At(shells ? HandWork.Fetch : recA); if (recK > 0f && !shells) m = ReloadMotion.Moment.Lerp(m, rec.At(recB), recK); var start = rec.At(HandWork.Begin); float share = r * (slide ? 0.42f : 0.55f);
                tilt = Quaternion.Slerp(Quaternion.identity, m.Gun * Quaternion.Inverse(start.Gun), share); lift = (m.At - start.At) * share + (slide ? new Vector3(-0.015f, 0.035f, 0f) : new Vector3(-0.03f, 0.045f, 0.03f)) * (r * Mathf.InverseLerp(4f, 40f, Quaternion.Angle(tilt, Quaternion.identity)));
            }

            transform.localPosition = Vector3.Lerp(Rig.Hip, Rig.Aim, aim) + bob * hip + kick + new Vector3(-sway.x * 0.0025f, sway.y * 0.0025f, 0f) * hip + lift + new Vector3(0f, push * 0.005f, push * 0.006f) + new Vector3(0.04f, -0.42f, -0.06f) * away + new Vector3(0.05f, -0.09f, -0.03f) * swing + new Vector3(0f, -0.02f, -0.01f) * sprint;
            transform.localRotation = Quaternion.Euler(twist + roll * hip + new Vector3(sway.y * 0.7f, -sway.x * 0.9f, -sway.x * 0.8f) * hip + new Vector3(12f, -22f, 6f) * sprint + new Vector3(0f, -2.5f, 0f) * hip + new Vector3(38f, -12f, 8f) * away + new Vector3(16f, 10f, -14f) * swing) * tilt * Quaternion.Euler(Rig.Turn); bool bare = Shooter.Info.Melee && Arms != null && Owner != null && Owner.isActiveAndEnabled && Owner.Bare; if (bare) BareRight(away);

            float pump = 0f, bolt = 0f, turn = 0f, eject = 0.03f;
            switch (Rig.Action)
            {
                case GunAction.Pump: { float t = (sinceShot - 0.16f) / 0.42f; pump = t is > 0f and < 1f ? Mathf.Sin(Mathf.SmoothStep(0f, 1f, t) * Mathf.PI) : 0f; bolt = pump * 0.8f; eject = 0.34f; break; }
                case GunAction.Bolt: { float t = (sinceShot - 0.28f) / 0.95f; if (t is > 0f and < 1f) { turn = Mathf.SmoothStep(0f, 1f, t / 0.18f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 0.82f) / 0.18f)); bolt = Mathf.SmoothStep(0f, 1f, (t - 0.18f) / 0.28f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 0.52f) / 0.30f)); } eject = 0.70f; break; }
                default: bolt = Mathf.Clamp01(1f - Mathf.Abs(sinceShot - 0.022f) / 0.026f); if (slide && dry && progress < HandWork.RackEnd) bolt = 1f; break;
            }
            var loose = new WeaponArms.Loose { Turn = Quaternion.identity };
            if (Arms != null)
            {
                var view = Quaternion.Inverse(transform.localRotation); var task = new WeaponArms.Task { Aim = aim, Roll = Rig.StraightStock ? WeaponArms.StockRoll : Shooter.Info.Class == WeaponClass.Pistol ? WeaponArms.PistolRoll : 0f, Bend = Shooter.Info.Class == WeaponClass.Pistol ? WeaponArms.PistolBend : WeaponArms.AimBend, Pump = Rig.Travel * pump, Load = load, A = recA, B = recB, K = recK, Shells = shells, Slide = slide, Magazine = shells ? new Vector3(0.002f, -0.036f, 0.06f) : MagazineBase, Bolt = Rig.Charge, View = view, Head = view * (Head - transform.localPosition), Knob = BoltKnob, Reach = turn, Back = Rig.Action == GunAction.Bolt ? bolt * Rig.Travel : 0f };
                if (bare) BareLeft(ref task, view, away); else if (swing > 0f) Throw(ref task, view, swing, thrown); loose = Arms.Pose(task, dt); Hold(swing > 0.3f && thrown < Shooter.ThrowRelease, task);
            }
            if (!slide) bolt = Mathf.Max(bolt, loose.Bolt * 0.05f / Mathf.Max(Rig.Travel, 0.05f)); else if (dry && reloading && progress >= HandWork.RackEnd) bolt = 1f - Mathf.Clamp01((progress - HandWork.RackEnd) * 18f);

            int k = 0; for (int i = 0; i < Pump.Length; i++, k++) Move(k, Vector3.back * (Rig.Travel * pump), Quaternion.identity);
            var axis = new Vector3(0f, Rig.Muzzle.y, 0f); var lifted = Quaternion.AngleAxis(48f * turn, Vector3.forward); for (int i = 0; i < Bolt.Length; i++, k++) Move(k, Vector3.back * (Rig.Travel * bolt) + (axis + lifted * (rest[k] - axis) - rest[k]), lifted);
            for (int i = 0; i < Magazine.Length; i++, k++) Move(k, loose.Pivot + loose.Move + loose.Turn * (rest[k] - loose.Pivot) - rest[k], loose.Turn); for (int i = 0; i < Charging.Length; i++, k++) Move(k, Vector3.back * (0.05f * loose.Bolt), Quaternion.identity);

            if (!ejected && sinceShot > eject) { ejected = true; if (Effects != null && Rig.Brass >= 0f) Effects.Eject(transform.TransformPoint(Rig.Port), transform.rotation, transform.TransformDirection(new Vector3(1.9f + side * 0.7f, 1.2f + side * 0.6f, -0.7f + side * 0.5f)) + body.Velocity, Rig.Brass); }
            if (Flash != null) { if (flashPower == 0f) flashPower = Flash.intensity; Flash.intensity = flashPower * CombatEffects.Glare * (Effects != null && CombatEffects.Peak < 100f ? room : 1f); Flash.enabled = sinceShot < 0.035f && !Core.GameOptions.ReducedFlash; }
            bool scope = Shooter.Info.Scope && Shooter.Aim01 > 0.9f; if (scope != Scoped) { Scoped = scope; foreach (var part in looks) if (part != null) part.enabled = !scope; }
        }

        /// <summary>Where the lit dot of a reflex sight appears: along the barrel, seen through the glass from the eye.</summary>
        public bool Dot(Camera eye, out Vector3 view, out float strength)
        {
            view = default; strength = 0f; if (Rig.Glass.x <= 0f || Shooter.Aim01 < 0.3f || !isActiveAndEnabled) return false;
            var at = transform.InverseTransformPoint(eye.transform.position); var off = new Vector2(Mathf.Abs(at.x) / Rig.Glass.x, Mathf.Abs(at.y + Rig.Aim.y) / Rig.Glass.y); strength = Mathf.Clamp01((1f - Mathf.Max(off.x, off.y)) * 6f); view = eye.WorldToViewportPoint(eye.transform.position + transform.forward * 100f); return strength > 0f;
        }

        /// <summary>The neck of the recorded people, seen from their eyes.</summary>
        static readonly Vector3 Head = new(0f, -0.09f, -0.07f);

        /// <summary>A picture shows less than two eyes do. The throwing arm is moved up and in, so that you see it.</summary>
        static readonly Vector3 ThrowShift = new(0.12f, 0.22f, 0.14f);
        /// <summary>The left arm of the body throws, and these hands show exactly that arm.</summary>
        void Throw(ref WeaponArms.Task task, Quaternion view, float swing, float time)
        {
            Vector3 hand = Owner.BoneOf("hand_l").position, along = Owner.BoneOf("middle_01_l").position - hand, across = Owner.BoneOf("index_01_l").position - Owner.BoneOf("pinky_01_l").position; var eye = transform.parent; Vector3 Seen(Vector3 way) => view * eye.InverseTransformDirection(way);
            task.Free = swing; task.FreeWrist = view * (Head + eye.InverseTransformDirection(hand - Owner.BoneOf("head").position) + ThrowShift - transform.localPosition); task.FreeLook = Quaternion.LookRotation(Seen(along), Seen(Vector3.Cross(across, along))); task.FreeWay = Seen(Owner.BoneOf("lowerarm_l").position - hand).normalized; task.Open = Mathf.InverseLerp(Shooter.ThrowRelease - 0.04f, Shooter.ThrowRelease + 0.03f, time);
        }
        /// <summary>A picture shows less than two eyes do, so hands without a gun are shown a little higher and further away.</summary>
        static readonly Vector3 BareShift = new(0.01f, 0.27f, 0.12f);
        /// <summary>Recorded hands swing far out. This keeps them inside the picture without ever stopping them hard.</summary>
        static float Soft(float v, float most) => most * (float)Math.Tanh(v / most);
        void Seen(bool left, out Vector3 wrist, out Quaternion look, out Vector3 fore)
        {
            string s = left ? "_l" : "_r"; var eye = transform.parent; Vector3 hand = Owner.BoneOf("hand" + s).position, along = eye.InverseTransformDirection(Owner.BoneOf("middle_01" + s).position - hand), across = eye.InverseTransformDirection(Owner.BoneOf("index_01" + s).position - Owner.BoneOf("pinky_01" + s).position);
            wrist = Head + eye.InverseTransformDirection(hand - Owner.BoneOf("head").position) + BareShift; wrist.z = Mathf.Max(wrist.z, 0.27f); wrist.x = Soft(wrist.x, wrist.z * 0.66f); wrist.y = Soft(wrist.y + wrist.z * 0.08f, wrist.z * 0.36f) - wrist.z * 0.08f; look = Quaternion.LookRotation(along, Vector3.Cross(across, along) * (left ? 1f : -1f)); fore = eye.InverseTransformDirection(Owner.BoneOf("lowerarm" + s).position - hand).normalized;
        }
        /// <summary>The blade goes where the recorded right hand goes. At the ready it rests in the corner of the picture, and the Crusted always show the recorded hands.</summary>
        void BareRight(float away)
        {
            Seen(false, out var wrist, out var look, out _); var turn = look * Quaternion.Inverse(Arms.GripLook); float k = Rig.Bare ? 1f : Owner.Blow; var at = wrist - turn * Arms.GripWrist + new Vector3(0.04f, -0.42f, -0.06f) * away;
            transform.localPosition = Vector3.Lerp(transform.localPosition, at, k); transform.localRotation = Quaternion.Slerp(transform.localRotation, turn, k);
        }
        void BareLeft(ref WeaponArms.Task task, Quaternion view, float away)
        {
            Seen(true, out var wrist, out var look, out var fore); wrist += Rig.Bare ? new Vector3(0f, -0.4f, 0f) * away : new Vector3(-0.05f, -0.62f + 0.50f * Mathf.SmoothStep(0f, 1f, Owner.Blow) - 0.3f * away, 0.10f); task.Free = 1f; task.FreeWrist = view * (wrist - transform.localPosition); task.FreeLook = view * look; task.FreeWay = view * fore; task.Open = Rig.Bare ? Owner.Open * 1.4f : 0.15f;
            Seen(false, out _, out _, out var right); task.RightWay = view * right; task.RightFree = Rig.Bare ? 1f : Owner.Blow; task.RightOpen = Rig.Bare ? Owner.Open * 1.4f : 0f; task.Fist = !Rig.Bare;
        }
        void Hold(bool on, in WeaponArms.Task task)
        {
            if (on && Grenades != null && (grenade == null || grenadeKind != Shooter.ThrowKind)) { if (grenade != null) grenade.gameObject.SetActive(false); grenadeKind = Shooter.ThrowKind; grenade = Grenades(grenadeKind); } if (grenade == null) return; if (grenade.gameObject.activeSelf != on) grenade.gameObject.SetActive(on);
            if (on) grenade.SetPositionAndRotation(transform.TransformPoint(task.FreeWrist + task.FreeLook * new Vector3(0f, 0.045f, 0.088f)), transform.rotation * task.FreeLook * Quaternion.Euler(0f, 0f, 90f));
        }

        void OnDisable() { if (grenade != null) grenade.gameObject.SetActive(false); if (Scoped) { Scoped = false; foreach (var r in looks) if (r != null) r.enabled = true; } }

        void Move(int i, Vector3 offset, Quaternion turn) => parts[i].SetPositionAndRotation(transform.TransformPoint(rest[i] + offset), transform.rotation * turn * restTurn[i]);

        static void Spring(ref Vector3 x, ref Vector3 v, float stiffness, float damping, float dt) { v += (-stiffness * x - damping * v) * dt; x += v * dt; }
    }
}
