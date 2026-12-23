using UnityEngine;

namespace Brassfall.World
{
    /// <summary>A circle used by capture, breach and hold modes.</summary>
    public sealed class ObjectiveZone : MonoBehaviour
    {
        public string Label = "A"; public float Radius = 4f;
        public bool Contains(Vector3 p) => Mathf.Abs(p.y - transform.position.y) < 2.5f && new Vector2(p.x - transform.position.x, p.z - transform.position.z).sqrMagnitude < Radius * Radius;
    }
}
