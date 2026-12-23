using UnityEngine;
namespace Brassfall.Core
{
    /// <summary>Marks a fixed camera position that the capture tool photographs in every build.</summary>
    public sealed class CaptureViewpoint : MonoBehaviour
    {
        public string Label = "view";
        [Range(20f, 100f)] public float FieldOfView = 60f;
        void OnDrawGizmos() { Gizmos.color = Color.cyan; Gizmos.DrawRay(transform.position, transform.forward * 2f); Gizmos.DrawWireSphere(transform.position, 0.15f); }
    }
}
