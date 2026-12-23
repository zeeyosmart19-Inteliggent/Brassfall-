using System;
using Brassfall.Core;
using Brassfall.Sim;
using UnityEngine;

namespace Brassfall.Weapons
{
    public struct Impact { public Vector3 Point, Normal, Direction; public Collider Collider; public float Speed; public bool Exit, Ricochet; }

    /// <summary>Every live bullet, stored in one fixed array so firing never allocates memory.</summary>
    public sealed class BulletSystem
    {
        struct Live { public BulletState B; public WeaponStats W; public int Owner, Lag; public float Life; }
        readonly Live[] live;
        readonly RaycastHit[] hits = new RaycastHit[16];
        readonly int mask;
        int count;
        public int Count => count;
        /// <summary>Attacker, weapon and impact. The listener applies damage and effects.</summary>
        public Action<int, WeaponStats, Impact> OnImpact;
        /// <summary>Material lookup is supplied by the world layer.</summary>
        public Func<Collider, SurfaceKind> SurfaceOf = _ => SurfaceKind.Concrete;
        /// <summary>Returns true for colliders this attacker must not hit, such as their own body.</summary>
        public Func<int, Collider, bool> Ignore = (_, _) => false;

        /// <summary>Ticks the shooter saw everyone else in the past. Bullets fired now are checked against where people were then.</summary>
        public int Lag;
        /// <summary>Moves every hit zone to where it was this many ticks ago. Called with 0 to put them back.</summary>
        public Action<int> Rewind;

        public BulletSystem(int capacity, int layerMask) { live = new Live[capacity]; mask = layerMask; }

        public void Fire(int owner, WeaponStats w, Vector3 origin, Vector3 direction)
        {
            if (count == live.Length) RemoveAt(0);
            live[count++] = new Live { Owner = owner, Lag = Lag, W = w, Life = 3f, B = new BulletState { Position = origin, Velocity = direction * w.MuzzleVelocity, Power = w.Penetration } };
        }

        public void Step(float dt)
        {
            int most = 0; if (Rewind != null) for (int i = 0; i < count; i++) if (live[i].Lag > most) most = live[i].Lag;
            bool moved = false;
            for (int lag = most; lag >= 0; lag--)
            {
                bool any = false; for (int i = 0; i < count && !any; i++) any = live[i].Lag == lag || Rewind == null; if (!any) continue;
                if (lag > 0) { Rewind(lag); moved = true; } else if (moved) { Rewind(0); moved = false; }
                Pass(dt, lag);
            }
            if (moved) Rewind(0);
        }

        void Pass(float dt, int lag)
        {
            for (int i = count - 1; i >= 0; i--)
            {
                ref var l = ref live[i];
                if (Rewind != null && l.Lag != lag) continue;
                l.Life -= dt;
                if (l.Life <= 0f || !Advance(ref l, dt)) RemoveAt(i);
            }
        }

        void RemoveAt(int i) { live[i] = live[--count]; live[count] = default; }

        bool Advance(ref Live l, float dt)
        {
            var from = l.B.Position;
            l.B = Ballistics.Step(l.B, l.W.Drag, dt);
            Vector3 dir = l.B.Position - from;
            float left = dir.magnitude;
            dir /= Mathf.Max(left, 1e-6f);
            for (int guard = 0; guard < 8 && left > 1e-4f; guard++)
            {
                if (!Nearest(l.Owner, from, dir, left, out var hit)) { l.B.Position = from + dir * left; return true; }
                float speed = l.B.Velocity.magnitude;
                var kind = SurfaceOf(hit.collider);
                var impact = new Impact { Point = hit.point, Normal = hit.normal, Direction = dir, Collider = hit.collider, Speed = speed };
                left -= hit.distance;
                if (Ballistics.TryRicochet(ref l.B, kind, hit.normal))
                {
                    impact.Ricochet = true;
                    OnImpact?.Invoke(l.Owner, l.W, impact);
                    dir = l.B.Velocity.normalized;
                    from = hit.point + hit.normal * 0.002f;
                    continue;
                }
                OnImpact?.Invoke(l.Owner, l.W, impact);
                float thickness = Thickness(hit, dir);
                if (!Ballistics.Penetrate(ref l.B, kind, thickness)) return false;
                from = hit.point + dir * (thickness + 0.002f);
                left -= thickness;
                OnImpact?.Invoke(l.Owner, l.W, new Impact { Point = from, Normal = dir, Direction = dir, Collider = hit.collider, Speed = l.B.Velocity.magnitude, Exit = true });
            }
            l.B.Position = from;
            return true;
        }

        bool Nearest(int owner, Vector3 from, Vector3 dir, float dist, out RaycastHit best)
        {
            int n = Physics.RaycastNonAlloc(from, dir, hits, dist, mask, QueryTriggerInteraction.Ignore);
            best = default;
            float d = float.MaxValue;
            for (int i = 0; i < n; i++) if (hits[i].distance < d && !Ignore(owner, hits[i].collider)) { best = hits[i]; d = hits[i].distance; }
            return d < float.MaxValue;
        }

        /// <summary>Casts back from behind the object to find where the bullet would come out.</summary>
        static float Thickness(in RaycastHit hit, Vector3 dir)
        {
            const float Reach = 2f;
            return hit.collider.Raycast(new Ray(hit.point + dir * Reach, -dir), out var back, Reach) ? Mathf.Max(0.001f, Reach - back.distance) : Reach;
        }
    }
}
