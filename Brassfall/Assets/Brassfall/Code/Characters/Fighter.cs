using System;
using Brassfall.Core;
using Brassfall.Sim;
using Brassfall.World;
using UnityEngine;

namespace Brassfall.Characters
{
    /// <summary>One living participant: movement state, health, armour, guns and hit zones. The body you see is a separate SoldierRig.</summary>
    public sealed class Fighter : MonoBehaviour, IDamageable
    {
        public const int BodyLayer = 8;
        public int Id, Team; public string DisplayName;
        public float Health = 100f, Armor; public bool Helmet, Alive = true;
        [NonSerialized] public PlayerState State, Previous;
        [NonSerialized] public PlayerInput Input;
        [NonSerialized] public float BlindUntil, BlindFull;
        /// <summary>Dazed by a stun grenade: slow legs and a heavy head, wearing off towards the end.</summary>
        [NonSerialized] public float StunUntil, StunFull;
        public float Dazed(float now) => StunFull > 0f ? Mathf.Clamp01((StunUntil - now) / (StunFull * 0.7f)) : 0f;
        /// <summary>Until when a sensor shows this fighter, to which team, and where it was.</summary>
        [NonSerialized] public float MarkedUntil; [NonSerialized] public int MarkedFor = -1; [NonSerialized] public Vector3 MarkedAt;
        public Shooter Shooter { get; private set; }
        public LocalPlayer Local { get; private set; }
        /// <summary>Which team an attacker belongs to, or -1. Friends never hurt each other.</summary>
        public Func<int, int> TeamOf = _ => -1;
        public event Action<Fighter, HitInfo, float> Hurt, Died;
        /// <summary>True when a host elsewhere decides everything about this fighter.</summary>
        [NonSerialized] public bool Puppet; public HitInfo LastHit { get; private set; }
        readonly float[] damageBy = new float[32];
        Transform body; readonly Collider[] zones = new Collider[9]; float shownHeight = -1f; Vector3 shownWay;

        public void Setup(int id, int team, string label, bool local)
        {
            Id = id; Team = team; DisplayName = name = label; Local = local ? GetComponent<LocalPlayer>() : null;
            Shooter = GetComponent<Shooter>(); if (Shooter == null) Shooter = gameObject.AddComponent<Shooter>();
            Shooter.OwnerId = id; BuildZones();
            if (Local != null) Local.Ticked += (input, _) => { Previous = State; Input = input; State = Local.State; PlaceZones(); };
        }

        public Vector3 Eye => State.Eye;
        public Vector3 Chest => State.Position + Vector3.up * (State.Height * 0.74f);
        public Quaternion Aim => Quaternion.Euler(Input.Pitch, Input.Yaw, 0f);

        public void Spawn(Vector3 at, float yaw, MoveConfig c)
        {
            Health = GameInfo.MaxHealth; Alive = true; BlindUntil = StunUntil = MarkedUntil = 0f; Array.Clear(damageBy, 0, damageBy.Length);
            State = Previous = new PlayerState { Position = at, Yaw = yaw, Height = c.StandHeight, Grounded = true }; Input = new PlayerInput { Yaw = yaw };
            if (Local != null) Local.Place(at, yaw);
            body.gameObject.SetActive(true); shownHeight = -1f; PlaceZones();
        }

        /// <summary>Advances a bot. The local player advances itself and is mirrored in.</summary>
        public void Step(PlayerInput input, float dt, MoveConfig c, ICollisionWorld world)
        {
            Previous = State; input.Slow = Shooter.Info.MoveScale * Load; Input = input;
            State = PlayerSim.Step(State, input, dt, c, world);
            Shooter.Tick(input, State.Eye, dt); PlaceZones();
        }

        /// <summary>How hard somebody hits, 1 for everyone but the raiders of a wave.</summary>
        public System.Func<int, float> PowerOf;
        /// <summary>1, or less while carrying something heavy.</summary>
        [NonSerialized] public float Load = 1f;
        public void TakeHit(in HitInfo hit)
        {
            if (Puppet || !Alive || (hit.Attacker != Id && TeamOf(hit.Attacker) == Team)) return;
            float armor = hit.Zone == HitZone.Head && !Helmet ? 0f : Armor, before = armor;
            float d = Ballistics.Damage(hit.Weapon, hit.Zone, hit.Speed, ref armor) * (PowerOf != null ? PowerOf(hit.Attacker) : 1f); Armor -= before - armor;
            Damage(d, hit);
        }

        public void Damage(float d, in HitInfo hit)
        {
            if (Puppet || !Alive || d <= 0f) return; LastHit = hit;
            d = Mathf.Min(d, Health); Health -= d; if (hit.Attacker >= 0 && hit.Attacker < damageBy.Length) damageBy[hit.Attacker] += d;
            Hurt?.Invoke(this, hit, d);
            if (Health > 0.01f) return;
            Health = 0f; Alive = false; body.gameObject.SetActive(false); Died?.Invoke(this, hit, d);
        }

        /// <summary>Places a puppet for this tick.</summary>
        public void Show(in PlayerState s, Buttons held) { Previous = State; State = s; Input = new PlayerInput { Yaw = s.Yaw, Pitch = s.Pitch, Buttons = held }; PlaceZones(); }
        /// <summary>A puppet dies because the host said so.</summary>
        public void Fall(in HitInfo hit) { if (!Alive) return; LastHit = hit; Health = 0f; Alive = false; body.gameObject.SetActive(false); Died?.Invoke(this, hit, 100f); }
        /// <summary>Not in the match at the moment, without having died.</summary>
        public void Gone() { Alive = false; Health = 0f; body.gameObject.SetActive(false); if (Local != null) Local.enabled = false; }
        /// <summary>Moves only the hit zones, for checking a shot against the past.</summary>
        public void ZonesAt(in PlayerState s, float pitch) => PlaceZones(s, pitch);

        /// <summary>The other player who did the most damage, if it was enough to count.</summary>
        public int Assist(int killer) { int best = -1; float most = 35f; for (int i = 0; i < damageBy.Length; i++) if (i != killer && damageBy[i] > most) { most = damageBy[i]; best = i; } return best; }

        // Hit zones follow the simulation, not the animation, so a server can rewind them exactly.
        void BuildZones()
        {
            if (body != null) return;
            body = new GameObject("Zones").transform; body.SetParent(null); body.gameObject.layer = BodyLayer; DontSave(body);
            // One moving body for all zones. Without it the engine takes them for scenery and sorts the whole map again whenever somebody moves.
            var r0 = body.gameObject.AddComponent<Rigidbody>(); r0.isKinematic = true; r0.useGravity = false; r0.interpolation = RigidbodyInterpolation.None; r0.automaticCenterOfMass = false; r0.automaticInertiaTensor = false;
            (HitZone zone, float r)[] parts = { (HitZone.Head, 0.115f), (HitZone.Chest, 0.185f), (HitZone.Stomach, 0.165f), (HitZone.Leg, 0.095f), (HitZone.Leg, 0.095f), (HitZone.Leg, 0.075f), (HitZone.Leg, 0.075f), (HitZone.Arm, 0.06f), (HitZone.Arm, 0.06f) };
            for (int i = 0; i < parts.Length; i++)
            {
                var g = new GameObject(parts[i].zone.ToString()) { layer = BodyLayer }; g.transform.SetParent(body, false); var h = g.AddComponent<Hitbox>(); h.Zone = parts[i].zone; h.OwnerId = Id; h.SetOwner(this);
                if (i == 0) { var s = g.AddComponent<SphereCollider>(); s.radius = parts[i].r; zones[i] = s; } else { var c = g.AddComponent<CapsuleCollider>(); c.radius = parts[i].r; zones[i] = c; }
            }
        }
        static void DontSave(Transform t) => t.gameObject.hideFlags = HideFlags.DontSave;
        void OnDestroy() { if (body != null) { if (Application.isPlaying) Destroy(body.gameObject); else DestroyImmediate(body.gameObject); } }

        /// <summary>
        /// Where a body is around its feet, z forward: head, upper chest, lower chest, belt, hips, knees, ankles, and shoulder and elbow of both arms.
        /// Measured on the soldiers you see (MotionReel.Zones), so that bullets hit what is drawn: standing, running, on a knee, crouch-walking, lying.
        /// </summary>
        static readonly Vector3[][] shapes =
        {
            new Vector3[] { new(0f, 1.66f, 0.05f), new(-0.03f, 1.38f, -0.03f), new(-0.08f, 1.12f, -0.08f), new(-0.05f, 0.92f, -0.05f), new(-0.12f, 0.88f, 0.02f), new(0.05f, 0.88f, -0.12f), new(-0.05f, 0.51f, 0.19f), new(0.12f, 0.48f, -0.16f), new(-0.05f, 0.07f, 0.22f), new(0f, 0.07f, -0.27f), new(-0.17f, 1.35f, 0.10f), new(-0.09f, 1.22f, 0.33f), new(0.19f, 1.34f, -0.10f), new(0.25f, 1.20f, 0.03f) },
            new Vector3[] { new(0.01f, 1.66f, 0.07f), new(-0.01f, 1.38f, -0.04f), new(-0.02f, 1.12f, -0.14f), new(-0.03f, 0.93f, -0.17f), new(-0.13f, 0.88f, -0.17f), new(0.08f, 0.88f, -0.18f), new(-0.15f, 0.52f, -0.08f), new(0.08f, 0.52f, -0.10f), new(-0.12f, 0.16f, -0.26f), new(0.04f, 0.16f, -0.28f), new(-0.17f, 1.32f, 0.06f), new(-0.12f, 1.09f, 0.18f), new(0.20f, 1.35f, -0.09f), new(0.30f, 1.15f, -0.10f) },
            new Vector3[] { new(0.03f, 1.11f, 0.13f), new(0f, 0.84f, 0.02f), new(-0.03f, 0.62f, -0.09f), new(-0.05f, 0.46f, -0.16f), new(-0.12f, 0.41f, -0.08f), new(0.02f, 0.41f, -0.22f), new(0.12f, 0.46f, 0.23f), new(0.25f, 0.15f, -0.03f), new(0.04f, 0.08f, 0.09f), new(0f, 0.13f, -0.34f), new(-0.17f, 0.79f, 0.12f), new(-0.05f, 0.74f, 0.36f), new(0.21f, 0.82f, 0f), new(0.30f, 0.65f, 0.12f) },
            new Vector3[] { new(0.04f, 1.11f, 0.30f), new(0.01f, 0.88f, 0.14f), new(-0.03f, 0.72f, -0.08f), new(-0.02f, 0.59f, -0.17f), new(-0.13f, 0.55f, -0.16f), new(0.09f, 0.55f, -0.18f), new(-0.11f, 0.38f, 0.19f), new(0.14f, 0.40f, 0.16f), new(-0.10f, 0.10f, -0.06f), new(0.07f, 0.10f, -0.06f), new(-0.12f, 0.76f, 0.24f), new(-0.02f, 0.75f, 0.48f), new(0.21f, 0.91f, 0.08f), new(0.30f, 0.74f, 0.20f) },
            new Vector3[] { new(0f, 0.52f, 0.05f), new(0f, 0.27f, -0.18f), new(-0.02f, 0.20f, -0.38f), new(-0.03f, 0.17f, -0.52f), new(-0.13f, 0.15f, -0.60f), new(0.07f, 0.14f, -0.62f), new(-0.31f, 0.09f, -0.96f), new(0.24f, 0.09f, -0.99f), new(-0.35f, 0.08f, -1.38f), new(0.18f, 0.08f, -1.40f), new(-0.20f, 0.24f, -0.10f), new(-0.11f, 0.20f, 0.12f), new(0.20f, 0.23f, -0.11f), new(0.28f, 0.07f, 0.01f) },
        };
        static readonly (int from, int to)[] spans = { (0, 0), (1, 2), (3, 3), (4, 6), (5, 7), (6, 8), (7, 9), (10, 11), (12, 13) }; readonly Vector3[] joint = new Vector3[14];

        void PlaceZones() => PlaceZones(State, Input.Pitch);
        void PlaceZones(in PlayerState s, float pitch)
        {
            body.SetPositionAndRotation(s.Position, Quaternion.Euler(0f, s.Yaw, 0f)); var way = Quaternion.Euler(0f, -s.Yaw, 0f) * new Vector3(s.Velocity.x, 0f, s.Velocity.z);
            float key = s.Height + s.Lean * 0.01f; if (Mathf.Abs(key - shownHeight) < 5e-4f && (way - shownWay).sqrMagnitude < 0.0025f) return; shownHeight = key; shownWay = way;
            float h = s.Height, speed = way.magnitude, moving = Mathf.Clamp01(speed / 3f), ahead = speed > 0.1f ? way.z / speed : 0f; bool low = h < 1.25f; float k = low ? Mathf.InverseLerp(1.25f, 0.65f, h) : Mathf.InverseLerp(1.8f, 1.25f, h);
            for (int i = 0; i < joint.Length; i++)
            {
                // Running is measured forwards. To the side or backwards the legs swing the other way, so there the still body is the better guess.
                Vector3 Tall() => Vector3.Lerp(shapes[0][i], shapes[1][i], moving * Mathf.Max(0.35f, ahead)); Vector3 Crouched() => Vector3.Lerp(shapes[2][i], shapes[3][i], Mathf.Clamp01(speed / 1.2f));
                var p = low ? Vector3.Lerp(Crouched(), shapes[4][i], k) : Vector3.Lerp(Tall(), Crouched(), k); float share = i switch { 0 or 1 or >= 10 => 1f, 2 => 0.7f, 3 => 0.4f, _ => 0f }; p.x += s.Lean * 0.30f * share; joint[i] = p;
            }
            for (int i = 0; i < zones.Length; i++)
            {
                Vector3 a = joint[spans[i].from], b = joint[spans[i].to], along = b - a; var t = zones[i].transform; t.localPosition = (a + b) * 0.5f; if (zones[i] is not CapsuleCollider c) continue;
                if (i == 2) { along = joint[2] - (joint[4] + joint[5]) * 0.5f; c.height = Mathf.Max(along.magnitude * 0.6f, 0.06f) + 2f * c.radius; } else c.height = along.magnitude + 2f * c.radius;
                t.localRotation = Quaternion.FromToRotation(Vector3.up, along); if (i is 5 or 6) c.radius = Mathf.Lerp(0.075f, 0.105f, moving);
            }
        }
    }
}
