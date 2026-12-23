using Brassfall.Sim;
using UnityEngine;

namespace Brassfall.World
{
    /// <summary>Links one body-part collider to its owner.</summary>
    public sealed class Hitbox : MonoBehaviour
    {
        public HitZone Zone = HitZone.Chest;
        public int OwnerId;
        IDamageable owner;
        public IDamageable Owner => owner ??= GetComponentInParent<IDamageable>();
    }
}
