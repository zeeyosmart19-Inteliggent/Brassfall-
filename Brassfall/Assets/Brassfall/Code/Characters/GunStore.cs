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

        /// <summary>The App Store copy keeps one maker's guns in a second file, because its installer cannot carry a single file of 8 GB or more. Other builds have no such file.</summary>
        public const string SecondFile = "Guns/more";
        static AssetBundle second; static bool looked;
        static AssetBundle Second()
        {
            if (looked) return second; looked = true; string file = System.IO.Path.Combine(Application.streamingAssetsPath, SecondFile);
            if (!Application.isEditor && System.IO.File.Exists(file)) second = AssetBundle.LoadFromFile(file);
            return second;
        }

        /// <summary>Starts loading without waiting: the gun in front of the eyes, or the lighter one that others carry.</summary>
        public static void Want(string id, bool world) { if (Application.isPlaying) Ask(id, world); }
        static ResourceRequest Ask(string id, bool world) { string name = id + (world ? "_World" : ""); if (!asked.TryGetValue(name, out var r)) asked[name] = r = Second() is { } more && more.Contains(name) ? more.LoadAssetAsync<GameObject>(name) : Resources.LoadAsync<GameObject>("Guns/" + name); return r; }
        /// <summary>The gun, or null while it is still on its way.</summary>
        public static GameObject Get(string id, bool world)
        {
            if (!Application.isPlaying) return Resources.Load<GameObject>("Guns/" + id + (world ? "_World" : "")); var r = Ask(id, world); if (!r.isDone) return null; if (r.asset == null) Debug.LogError("No gun " + id); return r.asset as GameObject;
        }
    }
}
