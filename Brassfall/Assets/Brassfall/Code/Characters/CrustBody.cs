using Brassfall.Sim;
using UnityEngine;

namespace Brassfall.Characters
{
    /// <summary>The salt crystals on a crusted soldier. Each kind has its own, so that you can tell them apart from afar.</summary>
    public sealed class CrustBody : MonoBehaviour
    {
        /// <summary>One for each kind, in the order of the list.</summary>
        public SkinnedMeshRenderer[] Crystals = System.Array.Empty<SkinnedMeshRenderer>();
        public void Show(Crust kind) { for (int i = 0; i < Crystals.Length; i++) { bool on = i == (int)kind - 1; if (Crystals[i].gameObject.activeSelf != on) Crystals[i].gameObject.SetActive(on); } }
    }
}
