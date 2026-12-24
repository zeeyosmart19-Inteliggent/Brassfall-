using System;
using Brassfall.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Brassfall.World
{
    /// <summary>The first scene of a build. Opens the map named with "-bfMap", or the one played last.</summary>
    public sealed class MapBoot : MonoBehaviour
    {
        void Start()
        {
            var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-bfMap"), n = i >= 0 && i + 1 < a.Length ? MapList.Find(a[i + 1]) : MapList.Chosen; if (n < 0) { Debug.LogError("Unknown map " + a[i + 1]); n = 0; } MapList.Now = n; if (!Application.isBatchMode) { Warmup.Pictures(); Warmup.Run(); } SceneManager.LoadScene(MapList.All[n].Scene);
        }
    }
}
