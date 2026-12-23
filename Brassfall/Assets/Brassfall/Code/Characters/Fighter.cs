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
        public Shooter Shooter { get; private set; }
        public LocalPlayer Local { get; private set; }
        /// <summary>Which team an attacker belongs to, or -1. Friends never hurt each other.</summary>
        public Func<int, int> TeamOf = _ => -1;
        public event Action<Fighter, HitInfo, float> Hurt, Died;
        /// <summary>True when a host elsewhere decides everything about this fighter.</summary>
        [NonSerialized] public bool Puppet; public HitInfo LastHit { get; private set; }
        readonly float[] damageBy = new float[32];
        Transform body; readonly Collider[] zones = new Collider[7]; float shownHeight = -1f;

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
            Health = GameInfo.MaxHealth; Alive = true; BlindUntil = 0f; Array.Clear(damageBy, 0, damageBy.Length);
            State = Previous = new PlayerState { Position = at, Yaw = yaw, Height = c.StandHeight, Grounded = true }; Input = new PlayerInput { Yaw = yaw };
            if (Local != null) Local.Place(at, yaw);
            body.gameObject.SetActive(true); shownHeight = -1f; PlaceZones();
        }

        /// <summary>Advances a bot. The local player advances itself and is mirrored in.</summary>
        public void Step(PlayerInput input, float dt, MoveConfig c, ICollisionWorld world)
        {
            Previous = State; input.Slow = Shooter.Info.MoveScale; Input = input;
            State = PlayerSim.Step(State, input, dt, c, world);
            Shooter.Tick(input, State.Eye, dt); PlaceZones();
        }

        public void TakeHit(in HitInfo hit)
        {
            if (Puppet || !Alive || (hit.Attacker != Id && TeamOf(hit.Attacker) == Team)) return;
            float armor = hit.Zone == HitZone.Head && !Helmet ? 0f : Armor, before = armor;
            float d = Ballistics.Damage(hit.Weapon, hit.Zone, hit.Speed, ref armor); Armor -= before - armor;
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
            (HitZone zone, float r)[] parts = { (HitZone.Head, 0.115f), (HitZone.Chest, 0.185f), (HitZone.Stomach, 0.165f), (HitZone.Leg, 0.085f), (HitZone.Leg, 0.085f), (HitZone.Arm, 0.06f), (HitZone.Arm, 0.06f) };
            for (int i = 0; i < parts.Length; i++)
            {
                var g = new GameObject(parts[i].zone.ToString()) { layer = BodyLayer }; g.transform.SetParent(body, false); var h = g.AddComponent<Hitbox>(); h.Zone = parts[i].zone; h.OwnerId = Id; h.SetOwner(this);
                if (i == 0) { var s = g.AddComponent<SphereCollider>(); s.radius = parts[i].r; zones[i] = s; } else { var c = g.AddComponent<CapsuleCollider>(); c.radius = parts[i].r; zones[i] = c; }
            }
        }
        static void DontSave(Transform t) => t.gameObject.hideFlags = HideFlags.DontSave;
        void OnDestroy() { if (body != null) { if (Application.isPlaying) Destroy(body.gameObject); else DestroyImmediate(body.gameObject); } }

        void PlaceZones() => PlaceZones(State, Input.Pitch);
        void PlaceZones(in PlayerState s, float pitch)
        {
            body.SetPositionAndRotation(s.Position, Quaternion.Euler(0f, s.Yaw, 0f));
            float key = s.Height + s.Lean * 0.01f + pitch * 1e-4f; if (Mathf.Abs(key - shownHeight) < 5e-4f) return; shownHeight = key;
            float h = s.Height, k = h / 1.8f, lean = s.Lean * 0.30f, reach = Mathf.Lerp(0.02f, 0.10f, Mathf.InverseLerp(1.8f, 1.2f, h));
            void Put(int i, float x, float y, float z, float length, float tip = 0f) { var t = zones[i].transform; t.localPosition = new Vector3(x, y, z); t.localRotation = Quaternion.Euler(tip, 0f, 0f); if (zones[i] is CapsuleCollider c) c.height = Mathf.Max(length, c.radius * 2f); }
            Put(0, lean, h - 0.12f, 0.03f + reach, 0f); Put(1, lean * 0.8f, h - 0.48f, reach * 0.8f, 0.52f); Put(2, lean * 0.4f, h - 0.80f * Mathf.Lerp(0.8f, 1f, k), reach * 0.3f, 0.40f);
            float leg = Mathf.Max(0.2f, h - 0.85f); Put(3, -0.11f, leg * 0.5f, 0f, leg); Put(4, 0.11f, leg * 0.5f, 0f, leg);
            Put(5, -0.20f + lean, h - 0.42f, 0.22f + reach, 0.44f, 70f); Put(6, 0.22f + lean, h - 0.42f, 0.14f + reach, 0.40f, 70f);
        }
    }
}
