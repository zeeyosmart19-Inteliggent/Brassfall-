using System.Collections.Generic;
using Brassfall.Characters;
using Brassfall.Sim;
using Brassfall.World;
using UnityEngine;

namespace Brassfall.AI
{
    /// <summary>Everything a bot may ask about the match. It never gets an enemy position from here except through sight tests.</summary>
    public interface IBotWorld
    {
        IReadOnlyList<Fighter> Fighters { get; }
        IReadOnlyList<ObjectiveZone> Zones { get; }
        IReadOnlyList<ObjectiveZone> Sites { get; }
        MatchRules Rules { get; }
        float Now { get; }
        /// <summary>No wall and no smoke between two points.</summary>
        bool Clear(Vector3 a, Vector3 b);
        Vector3 SpawnCentre(int team);
        Vector3 Charge { get; }
        bool ChargeLoose { get; }
        /// <summary>Where a team's flag belongs, and where a flag lies that nobody carries.</summary>
        Vector3 FlagPost(int team); Vector3 FlagAt(int team);
        /// <summary>The crate, the hauler now, and the hauler this many metres further on.</summary>
        Vector3 CrateAt { get; } Vector3 HaulNow { get; } Vector3 HaulAhead(float metres);
        void Say(int speaker, int enemy, Vector3 at);
    }
}
