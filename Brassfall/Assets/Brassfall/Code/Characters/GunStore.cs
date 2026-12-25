using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Brassfall.Characters
{
    /// <summary>Forty-eight guns with 4K surfaces are too much to keep ready at once. A gun is loaded in the background the first time somebody holds it, and stays until the map is left.</summary>
    public static class GunStore
    {
        static readonly Dictionary<string, ResourceRequest> asked = new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Fresh() { asked.Clear(); SceneManager.sceneUnloaded -= Left; SceneManager.sceneUnloaded += Left; }
        static void Left(Scene s) => asked.Clear();

        /// <summary>Starts loading without waiting: the gun in front of the eyes, or the lighter one that others carry.</summary>
        public static void Want(string id, bool world) { if (Application.isPlaying) Ask(id, world); }
        static ResourceRequest Ask(string id, bool world) { string path = "Guns/" + id + (world ? "_World" : ""); if (!asked.TryGetValue(path, out var r)) asked[path] = r = Resources.LoadAsync<GameObject>(path); return r; }
        /// <summary>The gun, or null while it is still on its way.</summary>
        public static GameObject Get(string id, bool world)
        {
            if (!Application.isPlaying) return Resources.Load<GameObject>("Guns/" + id + (world ? "_World" : "")); var r = Ask(id, world); if (!r.isDone) return null; if (r.asset == null) Debug.LogError("No gun " + id); return r.asset as GameObject;
        }
    }
}
