using System;
using Brassfall.Sim;
using UnityEngine;

namespace Brassfall.Characters
{
    /// <summary>Flying grenades and standing smoke. One fixed array, stepped by the match.</summary>
    public sealed class ThrowableSystem
    {
        public struct Flying { public Throwable Kind; public Vector3 Position, Velocity; public float Fuse; public int Owner; public uint Serial; }
        public struct Cloud { public Vector3 Centre; public float Radius, Age, Life; }
        public const float Speed = 17f, Gravity = 13f, FragRadius = 7.5f, FragDamage = 115f, FlashRadius = 22f, SmokeRadius = 3.8f, SmokeLife = 14f;
        public readonly Flying[] Live = new Flying[32]; public int Count { get; private set; }
        public readonly Cloud[] Clouds = new Cloud[16]; public int CloudCount { get; private set; }
        public Action<Flying> Burst; public Action<Vector3, float> Bounced;
        readonly int mask; uint serial;
        public ThrowableSystem(int world) => mask = world;
        public static float Fuse(Throwable t) => t == Throwable.Frag ? 2.6f : t == Throwable.Flash ? 1.7f : 1.9f;

        public void Throw(int owner, Throwable kind, Vector3 from, Vector3 velocity)
        {
            if (Count == Live.Length) return;
            Live[Count++] = new Flying { Owner = owner, Kind = kind, Position = from, Velocity = velocity, Fuse = Fuse(kind), Serial = ++serial };
        }
        /// <summary>Moves the newest grenade ahead by the time its message was on the way.</summary>
        public void Hurry(float seconds) { if (Count == 0) return; int only = Count - 1; for (; seconds > 0.001f && Count > only; seconds -= 1f / 60f) Fly(only, 1f / 60f); }
        public void Clear() { Count = CloudCount = 0; }

        public void Step(float dt)
        {
            for (int i = Count - 1; i >= 0; i--) Fly(i, dt);
            for (int i = CloudCount - 1; i >= 0; i--)
            {
                ref var c = ref Clouds[i]; c.Age += dt; c.Radius = SmokeRadius * Mathf.Clamp01(c.Age / 1.2f) * Mathf.Clamp01((c.Life - c.Age) / 2f);
                if (c.Age >= c.Life) Clouds[i] = Clouds[--CloudCount];
            }
        }

        void Fly(int i, float dt)
        {
            {
                ref var g = ref Live[i]; g.Velocity += Vector3.down * (Gravity * dt); var move = g.Velocity * dt; float d = move.magnitude;
                if (d > 1e-4f && Physics.SphereCast(g.Position, 0.035f, move / d, out var hit, d, mask, QueryTriggerInteraction.Ignore))
                {
                    float hard = -Vector3.Dot(g.Velocity, hit.normal); g.Position += move / d * Mathf.Max(0f, hit.distance - 0.002f);
                    g.Velocity = Vector3.Reflect(g.Velocity, hit.normal) * 0.42f; if (hit.normal.y > 0.7f && g.Velocity.magnitude < 0.9f) g.Velocity = Vector3.zero; if (hard > 1.2f) Bounced?.Invoke(g.Position, hard);
                }
                else g.Position += move;
                g.Fuse -= dt; if (g.Fuse > 0f) return;
                var done = g; Live[i] = Live[--Count];
                if (done.Kind == Throwable.Smoke && CloudCount < Clouds.Length) Clouds[CloudCount++] = new Cloud { Centre = done.Position + Vector3.up * 1.4f, Life = SmokeLife };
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
