using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Brassfall.UI
{
    /// <summary>Draws only a few pictures a second while another app is in front, so an open game does not slow the computer down. The match itself goes on. Also keeps the engine's red error box off the screen; errors still go to the log.</summary>
    public sealed class Background : MonoBehaviour
    {
        const int Every = 8; bool test;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin() { var g = new GameObject("Background"); DontDestroyOnLoad(g); g.AddComponent<Background>(); }
        void Awake() { Debug.developerConsoleEnabled = false; Debug.developerConsoleVisible = false; test = Application.isBatchMode || Array.Exists(Environment.GetCommandLineArgs(), a => a.StartsWith("-bf")); }
        void Start() => OnApplicationFocus(Application.isFocused);
        void OnApplicationFocus(bool front) { if (!test) OnDemandRendering.renderFrameInterval = front ? 1 : Every; }
    }
}
