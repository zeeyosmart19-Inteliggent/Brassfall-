using Brassfall.Sim;
using UnityEngine;

namespace Brassfall.Characters
{
    /// <summary>First-person weapon motion: sway, bob, spring recoil, aiming, pumping and shell loading.</summary>
    public sealed class ViewModel : MonoBehaviour
    {
        public Shooter Shooter;
        public LocalPlayer Player;
        public Transform Pump, Bolt, Muzzle;
        public CombatEffects Effects;
        /// <summary>Weapon-space centre of the ejection port.</summary>
        public Vector3 EjectionPort = new(0.022f, 0.036f, -0.02f);
        bool ejected = true;
        public Light Flash;
        public WeaponArms Arms;
        public Vector3 HipPosition = new(0.12f, -0.15f, 0.30f), AimPosition = new(0f, -0.0835f, 0.24f);
        public float PumpTravel = 0.085f;
        Vector3 kick, kickSpeed, twist, twistSpeed, pumpRest, boltRest;
        Quaternion lastView; Vector2 sway; float bob, sinceShot = 9f, load;

        void Start()
        {
            if (Pump != null) pumpRest = Pump.localPosition;
            if (Bolt != null) boltRest = Bolt.localPosition;
            if (Arms != null) Arms.Init();
            lastView = transform.parent.rotation;
            Shooter.Fired += () => { sinceShot = 0f; kickSpeed += new Vector3(0f, 0.25f, -2.6f); twistSpeed += new Vector3(-260f, Random.Range(-40f, 40f), Random.Range(-60f, 60f)); ejected = false; if (Effects != null) Effects.Muzzle(Muzzle.position, transform.forward, 1f); };
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.033f);
            sinceShot += dt;
            float aim = Mathf.SmoothStep(0f, 1f, Shooter.Aim01), hip = 1f - aim * 0.85f;

            // The weapon trails behind the view, so turning feels heavy.
            var delta = Quaternion.Inverse(lastView) * transform.parent.rotation; lastView = transform.parent.rotation;
            var e = delta.eulerAngles;
            sway = Vector2.Lerp(sway, new Vector2(Mathf.Clamp(Mathf.DeltaAngle(0f, e.y), -4f, 4f), Mathf.Clamp(Mathf.DeltaAngle(0f, e.x), -4f, 4f)), 1f - Mathf.Exp(-14f * dt));

            var v = Player.State.Velocity; float speed = Player.State.Grounded ? new Vector2(v.x, v.z).magnitude : 0f;
            bob += dt * (2.2f + speed * 1.55f);
            float stride = Mathf.Clamp01(speed / 6.2f);
            var bobOffset = new Vector3(Mathf.Cos(bob) * 0.012f, -Mathf.Abs(Mathf.Sin(bob)) * 0.014f, 0f) * (stride * hip) + new Vector3(0f, Mathf.Sin(Time.time * 1.5f) * 0.0016f, 0f) * hip;

            Spring(ref kick, ref kickSpeed, 230f, 21f, dt);
            Spring(ref twist, ref twistSpeed, 190f, 17f, dt);
            load = Mathf.MoveTowards(load, Shooter.State.Phase == WeaponPhase.Reloading ? 1f : 0f, dt * 4f);
            float push = Shooter.State.Phase == WeaponPhase.Reloading ? Mathf.Sin(Mathf.Clamp01(1f - Shooter.State.PhaseTime / Shooter.Weapon.ShellTime) * Mathf.PI) : 0f;
            float sprint = speed > 5.2f ? 1f - aim : 0f;

            transform.localPosition = Vector3.Lerp(HipPosition, AimPosition, aim) + bobOffset + kick + new Vector3(-sway.x * 0.0025f, sway.y * 0.0025f, 0f) * hip + new Vector3(-0.035f, 0.075f, 0.03f) * load + new Vector3(0f, push * 0.006f, 0f);
            transform.localRotation = Quaternion.Euler(twist + new Vector3(sway.y * 0.7f, -sway.x * 0.9f, -sway.x * 0.8f) * hip + new Vector3(-17f, -14f, -34f) * load + new Vector3(12f, -22f, 6f) * sprint + new Vector3(0f, -2.5f, 0f) * hip);

            // Pump: a short pause after the shot, back fast, then forward.
            float t = (sinceShot - 0.16f) / 0.42f, slide = t is > 0f and < 1f ? Mathf.Sin(Mathf.SmoothStep(0f, 1f, t) * Mathf.PI) : 0f;
            if (!ejected && t > 0.42f) { ejected = true; if (Effects != null) Effects.Eject(transform.TransformPoint(EjectionPort), transform.rotation, transform.TransformDirection(new Vector3(Random.Range(1.9f, 2.6f), Random.Range(1.2f, 1.8f), Random.Range(-0.7f, -0.2f))) + Player.State.Velocity); }
            if (Pump != null) Pump.localPosition = pumpRest + Pump.parent.InverseTransformVector(transform.TransformVector(Vector3.back * (PumpTravel * slide)));
            if (Bolt != null) Bolt.localPosition = boltRest + Bolt.parent.InverseTransformVector(transform.TransformVector(Vector3.back * (PumpTravel * 0.8f * slide)));
            if (Arms != null) Arms.Pose(PumpTravel * slide, load, Shooter.State.Phase == WeaponPhase.Reloading ? Mathf.Clamp01(1f - Shooter.State.PhaseTime / Shooter.Weapon.ShellTime) : 0f);
            if (Flash != null) Flash.enabled = sinceShot < 0.035f && !Brassfall.Core.GameOptions.ReducedFlash;
        }

        static void Spring(ref Vector3 x, ref Vector3 v, float stiffness, float damping, float dt)
        {
            v += (-stiffness * x - damping * v) * dt;
            x += v * dt;
        }
    }
}
