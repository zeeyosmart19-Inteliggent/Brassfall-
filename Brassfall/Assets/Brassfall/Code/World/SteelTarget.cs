using Brassfall.Sim;
using UnityEngine;

namespace Brassfall.World
{
    /// <summary>A plate that falls when it has taken enough damage, then stands up again.</summary>
    public sealed class SteelTarget : MonoBehaviour, IDamageable
    {
        public float Health = 40f, ResetAfter = 2.5f;
        public int Knockdowns { get; private set; }
        float taken, downFor = -1f, angle;
        public bool Down => downFor >= 0f;
        public void Stand() { downFor = -1f; taken = 0f; angle = 0f; transform.localRotation = Quaternion.identity; }
        public void TakeHit(in HitInfo hit)
        {
            if (Down) return;
            float noArmor = 0f;
            taken += Ballistics.Damage(hit.Weapon, hit.Zone, hit.Speed, ref noArmor);
            if (taken >= Health) { downFor = 0f; Knockdowns++; }
        }
        void Update()
        {
            if (Down && (downFor += Time.deltaTime) > ResetAfter) { downFor = -1f; taken = 0f; }
            angle = Mathf.MoveTowards(angle, Down ? 86f : 0f, Time.deltaTime * (Down ? 420f : 160f));
            transform.localRotation = Quaternion.Euler(angle, 0f, 0f);
        }
    }
}
