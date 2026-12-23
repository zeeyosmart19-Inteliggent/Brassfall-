using Brassfall.Sim;
using UnityEngine;

namespace Brassfall.World
{
    /// <summary>Lets the movement simulation see the real level through Unity physics.</summary>
    public sealed class PhysicsCollisionWorld : ICollisionWorld
    {
        readonly RaycastHit[] hits = new RaycastHit[16];
        readonly Collider[] overlaps = new Collider[8];
        readonly int mask;
        const float Back = 0.08f;
        public PhysicsCollisionWorld(int layerMask) => mask = layerMask;

        static void Capsule(Vector3 feet, float r, float h, out Vector3 a, out Vector3 b)
        {
            a = feet + Vector3.up * r;
            b = feet + Vector3.up * Mathf.Max(h - r, r + 0.001f);
        }

        public bool Sweep(Vector3 feet, float radius, float height, Vector3 direction, float distance, out SweepHit hit)
        {
            Capsule(feet, radius, height, out var a, out var b);
            int n = Physics.CapsuleCastNonAlloc(a, b, radius, direction, hits, distance, mask, QueryTriggerInteraction.Ignore);
            hit = default;
            float best = float.MaxValue;
            bool inside = false;
            for (int i = 0; i < n; i++)
            {
                // Distance 0 with a zero point means the capsule started inside. Sliding out of it must stay possible.
                if (hits[i].distance <= 0f && hits[i].point == Vector3.zero) { inside = true; continue; }
                if (hits[i].distance >= best || Vector3.Dot(hits[i].normal, direction) >= 0f) continue;
                best = hits[i].distance;
                hit = new SweepHit { Distance = best, Normal = hits[i].normal };
            }
            if (inside)
            {
                // Touching or slightly inside something. Look again from a little further back, so moving deeper is blocked and nobody drops through a floor.
                var back = direction * Back; n = Physics.CapsuleCastNonAlloc(a - back, b - back, radius, direction, hits, Back + distance, mask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    if (hits[i].distance <= 0f && hits[i].point == Vector3.zero) continue;
                    float d = Mathf.Max(0f, hits[i].distance - Back); if (d >= best || Vector3.Dot(hits[i].normal, direction) >= 0f) continue;
                    best = d; hit = new SweepHit { Distance = d, Normal = hits[i].normal };
                }
            }
            return best < float.MaxValue;
        }

        public bool Overlaps(Vector3 feet, float radius, float height)
        {
            Capsule(feet, radius, height, out var a, out var b);
            return Physics.OverlapCapsuleNonAlloc(a, b, radius, overlaps, mask, QueryTriggerInteraction.Ignore) > 0;
        }
    }
}
