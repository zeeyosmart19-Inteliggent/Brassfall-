using UnityEngine;
using UnityEngine.AI;

namespace Brassfall.World
{
    /// <summary>Loads the baked walkable area of a map. Bots and layout tests use it.</summary>
    [ExecuteAlways]
    public sealed class NavArea : MonoBehaviour
    {
        public NavMeshData Data;
        NavMeshDataInstance instance;
        void OnEnable() { if (Data != null) instance = NavMesh.AddNavMeshData(Data); }
        void OnDisable() => instance.Remove();
    }
}
