using Brassfall.Sim;
using UnityEngine;

namespace Brassfall.World
{
    /// <summary>What a collider is made of. Drives bullets, impacts, footsteps and sound.</summary>
    public sealed class Surface : MonoBehaviour
    {
        public SurfaceKind Kind = SurfaceKind.Concrete;
        public static SurfaceKind Of(Collider c) => c != null && c.TryGetComponent(out Surface s) ? s.Kind : SurfaceKind.Concrete;
    }

    public interface IDamageable { void TakeHit(in HitInfo hit); }

    public struct HitInfo { public WeaponStats Weapon; public HitZone Zone; public Vector3 Point, Direction; public float Speed; public int Attacker; }

    /// <summary>Links one body-part collider to its owner.</summary>
    public sealed class Hitbox : MonoBehaviour
    {
        public HitZone Zone = HitZone.Chest;
        public int OwnerId;
        IDamageable owner;
        public IDamageable Owner => owner ??= GetComponentInParent<IDamageable>();
    }
}
