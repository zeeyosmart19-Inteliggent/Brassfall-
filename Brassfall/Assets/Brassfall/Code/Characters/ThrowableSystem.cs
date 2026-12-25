using System;
using Brassfall.Sim;
using UnityEngine;

namespace Brassfall.Characters
{
    /// <summary>Flying grenades and standing smoke. One fixed array, stepped by the match.</summary>
    public sealed class ThrowableSystem
    {
        public struct Flying { public Throwable Kind; public Vector3 Position, Velocity; public float Fuse, Next; public int Owner; public uint Serial; public bool Stuck; public Vector3 Normal; }
        /// <summary>Ground that burns.</summary>
        public struct Blaze { public Vector3 Centre; public float Radius, Age, Life, Tick; public int Owner; public uint Serial; }
        public const float FireRadius = 3.1f, FireLife = 7f, FireEvery = 0.25f, FireDamage = 6f, StunRadius = 9f, StunTime = 3.4f, SensorRadius = 13f, SensorEvery = 1.6f, SensorLife = 13f, DecoyLife = 11f, BreachRadius = 5.2f, BreachDamage = 135f, ShellSpeed = 44f, ShellArms = 0.32f, ShellRadius = 5.6f;
        public struct Cloud { public Vector3 Centre; public float Radius, Age, Life; }
        public const float Speed = 17f, Gravity = 13f, FragRadius = 7.5f, FragDamage = 115f, FlashRadius = 22f, SmokeRadius = 3.8f, SmokeLife = 14f;
        public readonly Flying[] Live = new Flying[64]; public int Count { get; private set; }
        public readonly Cloud[] Clouds = new Cloud[16]; public int CloudCount { get; private set; }
        public readonly Blaze[] Fires = new Blaze[12]; public int FireCount { get; private set; }
        /// <summary>Burst: it went off. Acted: a decoy or a sensor on the ground does its work once. Burned: a fire hurts once.</summary>
        public Action<Flying> Burst, Acted; public Action<Blaze> Burned; public Action<Vector3, float> Bounced;
        readonly int mask; uint serial;
        public ThrowableSystem(int world) => mask = world;
        public static float Fuse(Throwable t) => t switch { Throwable.Frag => 2.6f, Throwable.Flash => 1.7f, Throwable.Stun => 1.6f, Throwable.Fire => 3f, Throwable.Decoy => DecoyLife, Throwable.Sensor => SensorLife, Throwable.Breach => 2.8f, Throwable.Shell => 4f, _ => 1.9f };

        public void Throw(int owner, Throwable kind, Vector3 from, Vector3 velocity)
        {
            if (Count == Live.Length) return;
            Live[Count++] = new Flying { Owner = owner, Kind = kind, Position = from, Velocity = velocity, Fuse = Fuse(kind), Next = 1f, Normal = Vector3.up, Serial = ++serial };
        }
        /// <summary>Moves the newest grenade ahead by the time its message was on the way.</summary>
        public void Hurry(float seconds) { if (Count == 0) return; int only = Count - 1; for (; seconds > 0.001f && Count > only; seconds -= 1f / 60f) Fly(only, 1f / 60f); }
        public void Clear() { Count = CloudCount = FireCount = 0; }

        public void Step(float dt)
        {
            for (int i = Count - 1; i >= 0; i--) Fly(i, dt);
            for (int i = CloudCount - 1; i >= 0; i--)
            {
                ref var c = ref Clouds[i]; c.Age += dt; c.Radius = SmokeRadius * Mathf.Clamp01(c.Age / 1.2f) * Mathf.Clamp01((c.Life - c.Age) / 2f);
                if (c.Age >= c.Life) Clouds[i] = Clouds[--CloudCount];
            }
            for (int i = FireCount - 1; i >= 0; i--)
            {
                ref var b = ref Fires[i]; b.Age += dt; b.Radius = FireRadius * Mathf.Clamp01(0.45f + b.Age / 0.9f); b.Tick -= dt;
                // Smoke takes the air from a fire.
                for (int k = 0; k < CloudCount; k++) if (Clouds[k].Age > 0.4f && (Clouds[k].Centre - b.Centre).sqrMagnitude < SmokeRadius * SmokeRadius) b.Age = Mathf.Max(b.Age, b.Life - 0.2f);
                if (b.Tick <= 0f) { b.Tick += FireEvery; Burned?.Invoke(b); }
                if (b.Age >= b.Life) Fires[i] = Fires[--FireCount];
            }
        }

        void Fly(int i, float dt)
        {
            {
                ref var g = ref Live[i]; bool now = false; if (!g.Stuck) g.Velocity += Vector3.down * (Gravity * dt); var move = g.Velocity * dt; float d = move.magnitude;
                if (d > 1e-4f && Physics.SphereCast(g.Position, 0.035f, move / d, out var hit, d, mask, QueryTriggerInteraction.Ignore))
                {
                    float hard = -Vector3.Dot(g.Velocity, hit.normal); g.Position += move / d * Mathf.Max(0f, hit.distance - 0.002f);
                    bool sticks = g.Kind is Throwable.Sensor or Throwable.Breach, breaks = g.Kind == Throwable.Fire && hit.normal.y > 0.5f || g.Kind == Throwable.Shell && Fuse(Throwable.Shell) - g.Fuse > ShellArms;
                    if (breaks) { now = true; g.Normal = hit.normal; } if (sticks) { g.Stuck = true; g.Normal = hit.normal; g.Velocity = Vector3.zero; if (g.Kind == Throwable.Sensor) g.Next = 0.5f; }
                    g.Velocity = Vector3.Reflect(g.Velocity, hit.normal) * (g.Kind == Throwable.Shell ? 0.25f : 0.42f); if (hit.normal.y > 0.7f && g.Velocity.magnitude < 0.9f) g.Velocity = Vector3.zero; if (hard > 1.2f) Bounced?.Invoke(g.Position, hard);
                }
                else g.Position += move;
                g.Fuse -= dt; if (now) g.Fuse = 0f; if (g.Fuse > 0f && g.Kind is Throwable.Decoy or Throwable.Sensor && g.Velocity.sqrMagnitude < 0.04f && (g.Next -= dt) <= 0f)
                {
                    // A decoy fires in short bursts with pauses, the same for everybody who hears it.
                    uint beat = (uint)(g.Fuse * 10f) * 2654435761u >> 24; g.Next = g.Kind == Throwable.Sensor ? SensorEvery : beat % 5 == 0 ? 0.9f : 0.13f + beat % 7 * 0.05f; Acted?.Invoke(g);
                }
                if (g.Fuse > 0f) return;
                var done = g; Live[i] = Live[--Count];
                if (done.Kind == Throwable.Smoke && CloudCount < Clouds.Length) Clouds[CloudCount++] = new Cloud { Centre = done.Position + Vector3.up * 1.4f, Life = SmokeLife };
                if (done.Kind == Throwable.Fire)
                {
                    if (Physics.Raycast(done.Position + Vector3.up * 0.1f, Vector3.down, out var floor, 6f, mask, QueryTriggerInteraction.Ignore)) done.Position = floor.point;
                    if (FireCount < Fires.Length) Fires[FireCount++] = new Blaze { Centre = done.Position, Life = FireLife, Owner = done.Owner, Serial = done.Serial, Radius = 1f, Tick = 0.1f };
                }
                Burst?.Invoke(done);
            }
        }

        /// <summary>True when standing smoke hides one point from the other.</summary>
        public bool Smoked(Vector3 a, Vector3 b)
        {
            for (int i = 0; i < CloudCount; i++)
            {
                var d = b - a; float t = Mathf.Clamp01(Vector3.Dot(Clouds[i].Centre - a, d) / Mathf.Max(d.sqrMagnitude, 1e-4f)), r = Clouds[i].Radius * 0.85f;
                if ((a + d * t - Clouds[i].Centre).sqrMagnitude < r * r) return true;
            }
            return false;
        }

        /// <summary>Throwing direction that lands near a point, or false when it is out of reach.</summary>
        public static bool Solve(Vector3 from, Vector3 to, out Vector3 velocity)
        {
            var flat = new Vector3(to.x - from.x, 0f, to.z - from.z); float x = flat.magnitude, y = to.y - from.y, v2 = Speed * Speed, under = v2 * v2 - Gravity * (Gravity * x * x + 2f * y * v2);
            velocity = default; if (under < 0f || x < 0.5f) return false;
            float angle = Mathf.Atan2(v2 - Mathf.Sqrt(under), Gravity * x); velocity = flat / x * (Mathf.Cos(angle) * Speed) + Vector3.up * (Mathf.Sin(angle) * Speed); return true;
        }
    }
}
