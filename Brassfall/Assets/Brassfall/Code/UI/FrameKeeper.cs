using System;
using Brassfall.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Brassfall.UI
{
    /// <summary>Keeps play at 60 frames a second. The game times its frames itself, because screen sync on a Mac in Low Power Mode drops to 30 even when every frame is ready in time (measured: 12 ms frames shown every 33 ms).
    /// If the graphics are too slow for 60 it trims the inner picture size a little and gives it back when there is room. Test runs that set their own pace are left alone.</summary>
    public sealed class FrameKeeper : MonoBehaviour
    {
        static float full = 100f, percent = 100f; readonly FrameTiming[] timing = new FrameTiming[1]; FrameBudget budget = new(); int level = -1; float lowest = 1f; bool tell, steady;
        /// <summary>Share of the full size in use now, and the smallest since the start.</summary>
        public static float Share { get; private set; } = 1f; public static float Lowest { get; private set; } = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || Application.isEditor || Array.IndexOf(Environment.GetCommandLineArgs(), "-bfNoKeeper") >= 0 || OwnPace(Environment.GetCommandLineArgs())) return;
            FramePace.Install(); DontDestroyOnLoad(new GameObject("FrameKeeper", typeof(FrameKeeper))); DynamicResolutionHandler.SetDynamicResScaler(() => percent, DynamicResScalePolicyType.ReturnsPercentage);
        }

        /// <summary>Runs that take pictures or time things choose their own pace, except a timing "as in play".</summary>
        static bool OwnPace(string[] a) { bool Has(string s) => Array.IndexOf(a, s) >= 0; return Has("-bfTour") || Has("-bfDemo") || Has("-bfCosts") || Has("-bfTrial") || Has("-bfProbe") || Has("-bfSmoke") && !Has("-bfSync"); }
        void Start() => tell = Array.IndexOf(Environment.GetCommandLineArgs(), "-bfSmoke") >= 0;
        void Update()
        {
            int now = QualitySettings.GetQualityLevel(); if (now != level) { level = now; budget = new FrameBudget(); full = GraphicsSettings.currentRenderPipeline is HDRenderPipelineAsset a ? a.currentPlatformRenderPipelineSettings.dynamicResolutionSettings.maxPercentage : 100f; Use(); }
            bool want = GameOptions.SteadyFrames; if (want) { if (QualitySettings.vSyncCount != 0) QualitySettings.vSyncCount = 0; if (Application.targetFrameRate != -1) Application.targetFrameRate = -1; FramePace.On = true; } else if (steady) { FramePace.On = false; QualitySettings.vSyncCount = 1; Application.targetFrameRate = -1; budget = new FrameBudget(); Use(); } steady = want; if (!want) return;
            if (!Application.isFocused && !tell) return; FrameTimingManager.CaptureFrameTimings(); float gpu = FrameTimingManager.GetLatestTimings(1, timing) > 0 ? (float)timing[0].gpuFrameTime : 0f;
            if (budget.Add(Time.unscaledDeltaTime * 1000f, gpu)) { Use(); if (tell) Debug.Log($"KEEPER {Time.realtimeSinceStartup:F1}s size {percent:F1}% graphics {gpu:F1}ms"); }
        }
        void Use() { Share = budget.Share; Lowest = lowest = Mathf.Min(lowest, Share); percent = full * Share; }
    }
}
