using UnityEngine;

namespace Brassfall.World
{
    /// <summary>Where one player of a team starts a round.</summary>
    public sealed class SpawnPoint : MonoBehaviour { public int Team;
        /// <summary>Where a defending team starts in Breach Charge, so it can reach the sites first.</summary>
        public bool Forward; }
}
