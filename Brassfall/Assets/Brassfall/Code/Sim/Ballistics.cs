using UnityEngine;

namespace Brassfall.Sim
{
    public enum SurfaceKind : byte { Concrete, Metal, Wood, Plaster, Glass, Dirt, Sand, Water, Fabric, Flesh, Tile, Snow }
    public enum HitZone : byte { Head, Chest, Stomach, Arm, Leg }

    public struct BulletState { public Vector3 Position, Velocity; public float Power, Travelled; public int Ricochets; }

    public static class Ballistics
    {
        public const float Gravity = 9.81f;

        public static BulletState Step(BulletState b, float drag, float dt)
        {
            float speed = b.Velocity.magnitude;
            // Closed-form drag stays stable at any speed or tick length.
            Vector3 next = b.Velocity / (1f + drag * speed * dt) + Vector3.down * (Gravity * dt);
            Vector3 move = (b.Velocity + next) * (0.5f * dt);
            b.Position += move; b.Travelled += move.magnitude; b.Velocity = next;
            return b;
        }

        /// <summary>Penetration power used per centimetre of material.</summary>
        public static float Resistance(SurfaceKind k) => k switch
        {
            SurfaceKind.Metal => 14f, SurfaceKind.Concrete => 5f, SurfaceKind.Tile => 4f, SurfaceKind.Dirt => 2.5f, SurfaceKind.Sand => 3f,
            SurfaceKind.Wood => 1.2f, SurfaceKind.Plaster => 0.9f, SurfaceKind.Flesh => 0.5f, SurfaceKind.Water => 0.8f, SurfaceKind.Snow => 0.6f,
            SurfaceKind.Glass => 0.4f, _ => 0.3f
        };

        /// <summary>Returns false when the bullet stops inside. Otherwise it leaves slower and weaker.</summary>
        public static bool Penetrate(ref BulletState b, SurfaceKind kind, float thicknessMetres)
        {
            float cost = Resistance(kind) * thicknessMetres * 100f;
            if (cost >= b.Power) { b.Power = 0f; return false; }
            float keep = 1f - cost / b.Power;
            b.Power -= cost; b.Velocity *= Mathf.Sqrt(keep);
            return true;
        }

        public static bool TryRicochet(ref BulletState b, SurfaceKind kind, Vector3 normal)
        {
            if (b.Ricochets >= 1 || (kind != SurfaceKind.Metal && kind != SurfaceKind.Concrete && kind != SurfaceKind.Tile)) return false;
            float grazing = 90f - Vector3.Angle(-b.Velocity, normal);
            if (grazing > (kind == SurfaceKind.Metal ? 20f : 12f)) return false;
            b.Velocity = Vector3.Reflect(b.Velocity, normal) * 0.55f; b.Power *= 0.4f; b.Ricochets++;
            return true;
        }

        /// <summary>Health lost, with armour taking its share. Damage scales with remaining impact speed.</summary>
        public static float Damage(WeaponStats w, HitZone zone, float impactSpeed, ref float armor)
        {
            float speed01 = Mathf.Clamp01(impactSpeed / w.MuzzleVelocity);
            float d = w.Damage * Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(0.25f, 0.85f, speed01));
            d *= zone == HitZone.Head ? w.HeadMultiplier : zone is HitZone.Arm or HitZone.Leg ? w.LimbMultiplier : 1f;
            if (armor <= 0f || zone is HitZone.Arm or HitZone.Leg) return d;
            float blocked = Mathf.Min(d * (1f - w.ArmorPierce), armor);
            armor -= blocked;
            return d - blocked;
        }
    }
}
