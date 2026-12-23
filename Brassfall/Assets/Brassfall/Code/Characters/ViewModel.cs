using System;
using Brassfall.Sim;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Brassfall.Characters
{
    /// <summary>First-person motion of one gun: sway, bob, spring recoil, aiming, cycling the action, reloading and switching.</summary>
    public sealed class ViewModel : MonoBehaviour
    {
        public Shooter Shooter; public LocalPlayer Player; public string WeaponId = "varrow_p12";
        public Transform[] Pump = Array.Empty<Transform>(), Bolt = Array.Empty<Transform>(), Magazine = Array.Empty<Transform>(), Charging = Array.Empty<Transform>();
        public Transform Muzzle; public CombatEffects Effects; public Light Flash; public WeaponArms Arms;
        /// <summary>Weapon-space bottom centre of the magazine, where the left hand takes hold.</summary>
        public Vector3 MagazineBase, BoltKnob;
        public GunRig Rig => rig ??= GunRig.Of(WeaponId); GunRig rig;
        /// <summary>True while a telescopic sight fills the screen.</summary>
        public bool Scoped { get; private set; }
        Transform[] parts; Vector3[] rest; Quaternion[] restTurn; Renderer[] looks; bool ejected = true; Fighter who;
        /// <summary>Movement of whoever holds the gun.</summary>
        PlayerState Body => who != null ? who.State : Player != null ? Player.State : default;
        Vector3 kick, kickSpeed, twist, twistSpeed; Quaternion lastView; Vector2 sway; float bob, sinceShot = 9f, load, side;

        void Awake()
        {
            parts = new Transform[Pump.Length + Bolt.Length + Magazine.Length + Charging.Length]; Pump.CopyTo(parts, 0); Bolt.CopyTo(parts, Pump.Length); Magazine.CopyTo(parts, Pump.Length + Bolt.Length); Charging.CopyTo(parts, Pump.Length + Bolt.Length + Magazine.Length);
            rest = Array.ConvertAll(parts, p => transform.InverseTransformPoint(p.position)); restTurn = Array.ConvertAll(parts, p => Quaternion.Inverse(transform.rotation) * p.rotation); looks = GetComponentsInChildren<Renderer>(true);
        }

        void OnEnable()
        {
            if (Arms != null) Arms.Init(); lastView = transform.parent.rotation; kick = kickSpeed = twist = twistSpeed = default; load = 0f; sinceShot = 9f; ejected = true; if (Flash != null) Flash.enabled = false;
        }

        /// <summary>Hands the gun to somebody else. Null is the player at this computer.</summary>
        public void Follow(Shooter shooter, Fighter fighter) { Shooter = shooter; who = fighter; if (isActiveAndEnabled) OnEnable(); }

        public void Fire()
        {
            if (!isActiveAndEnabled) return; float steady = Mathf.Lerp(1f, 0.6f, Shooter.Aim01);
            sinceShot = 0f; kickSpeed += new Vector3(0f, 0.1f * Rig.Kick, -Rig.Kick) * steady; twistSpeed += new Vector3(-Rig.Rise, Random.Range(-0.16f, 0.16f) * Rig.Rise, Random.Range(-0.24f, 0.24f) * Rig.Rise) * steady; ejected = false; side = Random.value;
            if (Effects != null) Effects.Muzzle(Muzzle.position, transform.forward, Rig.Action == GunAction.Pump ? 1f : Rig.Action == GunAction.Slide ? 0.55f : 0.7f);
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.033f); if (dt <= 0f) return; sinceShot += dt; var state = Shooter.State; var stats = Shooter.Weapon;
            float aim = Mathf.SmoothStep(0f, 1f, Shooter.Aim01), hip = 1f - aim * 0.85f;

            // The weapon trails behind the view, so turning feels heavy.
            var delta = Quaternion.Inverse(lastView) * transform.parent.rotation; lastView = transform.parent.rotation; var e = delta.eulerAngles;
            sway = Vector2.Lerp(sway, new Vector2(Mathf.Clamp(Mathf.DeltaAngle(0f, e.y), -4f, 4f), Mathf.Clamp(Mathf.DeltaAngle(0f, e.x), -4f, 4f)), 1f - Mathf.Exp(-14f * dt));

            var body = Body; var v = body.Velocity; float speed = body.Grounded ? new Vector2(v.x, v.z).magnitude : 0f; bob += dt * (2.2f + speed * 1.55f); float stride = Mathf.Clamp01(speed / 6.2f);
            var bobOffset = new Vector3(Mathf.Cos(bob) * 0.012f, -Mathf.Abs(Mathf.Sin(bob)) * 0.014f, 0f) * (stride * hip) + new Vector3(0f, Mathf.Sin(Time.time * 1.5f) * 0.0016f, 0f) * hip;
            Spring(ref kick, ref kickSpeed, 230f, 21f, dt); Spring(ref twist, ref twistSpeed, 190f, 17f, dt);

            bool reloading = state.Phase == WeaponPhase.Reloading, shells = stats.ShellByShell; load = Mathf.MoveTowards(load, reloading ? 1f : 0f, dt * 4f);
            float whole = shells ? stats.ShellTime : state.Ammo > 0 ? stats.ReloadPartial : stats.ReloadEmpty, progress = reloading ? Mathf.Clamp01(1f - state.PhaseTime / whole) : 0f, push = reloading && shells ? Mathf.Sin(progress * Mathf.PI) : 0f;
            float sprint = speed > 5.2f ? 1f - aim : 0f, away = Mathf.SmoothStep(0f, 1f, Shooter.Swap01);
            var tilt = shells ? new Vector3(-17f, -14f, -34f) : Rig.Action == GunAction.Slide ? new Vector3(-20f, -8f, -16f) : new Vector3(-17f, -14f, -34f); var lift = shells ? new Vector3(-0.035f, 0.075f, 0.03f) : Rig.Action == GunAction.Slide ? new Vector3(-0.03f, 0.055f, 0.02f) : new Vector3(-0.045f, 0.098f, 0.05f);

            transform.localPosition = Vector3.Lerp(Rig.Hip, Rig.Aim, aim) + bobOffset + kick + new Vector3(-sway.x * 0.0025f, sway.y * 0.0025f, 0f) * hip + lift * load + new Vector3(0f, push * 0.006f, 0f) + new Vector3(0.04f, -0.42f, -0.06f) * away;
            transform.localRotation = Quaternion.Euler(twist + new Vector3(sway.y * 0.7f, -sway.x * 0.9f, -sway.x * 0.8f) * hip + tilt * load + new Vector3(12f, -22f, 6f) * sprint + new Vector3(0f, -2.5f, 0f) * hip + new Vector3(38f, -12f, 8f) * away);

            float pump = 0f, bolt = 0f, turn = 0f, eject = 0.03f;
            switch (Rig.Action)
            {
                case GunAction.Pump: { float t = (sinceShot - 0.16f) / 0.42f; pump = t is > 0f and < 1f ? Mathf.Sin(Mathf.SmoothStep(0f, 1f, t) * Mathf.PI) : 0f; bolt = pump * 0.8f; eject = 0.34f; break; }
                case GunAction.Bolt: { float t = (sinceShot - 0.28f) / 0.95f; if (t is > 0f and < 1f) { turn = Mathf.SmoothStep(0f, 1f, t / 0.18f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 0.82f) / 0.18f)); bolt = Mathf.SmoothStep(0f, 1f, (t - 0.18f) / 0.28f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 0.52f) / 0.30f)); } eject = 0.70f; break; }
                default: bolt = Mathf.Clamp01(1f - Mathf.Abs(sinceShot - 0.022f) / 0.026f); if (Rig.Action == GunAction.Slide && state.Ammo == 0 && progress < 0.86f) bolt = 1f; break;
            }
            Vector3 mag = default; float charge = 0f;
            if (Arms != null) { if (shells) Arms.Pose(Rig.Travel * pump, load, progress); else Arms.PoseMagazine(reloading ? progress : 0f, state.Ammo == 0, MagazineBase, Rig.Charge, out mag, out charge); if (Rig.Action == GunAction.Bolt) Arms.ReachRight(BoltKnob, turn, bolt * Rig.Travel); }
            if (Rig.Action != GunAction.Slide) bolt = Mathf.Max(bolt, charge); else if (state.Ammo == 0 && reloading && progress >= 0.86f) bolt = 1f - Mathf.Clamp01((progress - 0.86f) * 18f);

            int k = 0; for (int i = 0; i < Pump.Length; i++, k++) Move(k, Vector3.back * (Rig.Travel * pump), Quaternion.identity);
            var axis = new Vector3(0f, Rig.Muzzle.y, 0f); var lifted = Quaternion.AngleAxis(48f * turn, Vector3.forward); for (int i = 0; i < Bolt.Length; i++, k++) Move(k, Vector3.back * (Rig.Travel * bolt) + (axis + lifted * (rest[k] - axis) - rest[k]), lifted);
            for (int i = 0; i < Magazine.Length; i++, k++) Move(k, mag, Quaternion.identity); for (int i = 0; i < Charging.Length; i++, k++) Move(k, Vector3.back * (0.05f * charge), Quaternion.identity);

            if (!ejected && sinceShot > eject) { ejected = true; if (Effects != null) Effects.Eject(transform.TransformPoint(Rig.Port), transform.rotation, transform.TransformDirection(new Vector3(1.9f + side * 0.7f, 1.2f + side * 0.6f, -0.7f + side * 0.5f)) + body.Velocity, Rig.Brass); }
            if (Flash != null) Flash.enabled = sinceShot < 0.035f && !Core.GameOptions.ReducedFlash;
            bool scope = Shooter.Info.Zoom >= 3f && Shooter.Aim01 > 0.9f; if (scope != Scoped) { Scoped = scope; foreach (var r in looks) if (r != null) r.enabled = !scope; }
        }

        /// <summary>Where the lit dot of a reflex sight appears: along the barrel, seen through the glass from the eye.</summary>
        public bool Dot(Camera eye, out Vector3 view, out float strength)
        {
            view = default; strength = 0f; if (Rig.Glass.x <= 0f || Shooter.Aim01 < 0.3f || !isActiveAndEnabled) return false;
            var at = transform.InverseTransformPoint(eye.transform.position); var off = new Vector2(Mathf.Abs(at.x) / Rig.Glass.x, Mathf.Abs(at.y + Rig.Aim.y) / Rig.Glass.y); strength = Mathf.Clamp01((1f - Mathf.Max(off.x, off.y)) * 6f); view = eye.WorldToViewportPoint(eye.transform.position + transform.forward * 100f); return strength > 0f;
        }

        void OnDisable() { if (Scoped) { Scoped = false; foreach (var r in looks) if (r != null) r.enabled = true; } }

        void Move(int i, Vector3 offset, Quaternion turn) => parts[i].SetPositionAndRotation(transform.TransformPoint(rest[i] + offset), transform.rotation * turn * restTurn[i]);

        static void Spring(ref Vector3 x, ref Vector3 v, float stiffness, float damping, float dt) { v += (-stiffness * x - damping * v) * dt; x += v * dt; }
    }
}
