using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Brassfall.UI
{
    /// <summary>With "-bfSmoke path.png" a build measures its own frame time, saves a screenshot and quits.</summary>
    public sealed class SmokeRun : MonoBehaviour
    {
        IEnumerator Start()
        {
            var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, "-bfSmoke");
            if (i < 0 || i + 1 >= args.Length) yield break;
            Application.runInBackground = true; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            yield return new WaitForSecondsRealtime(6f);
            var times = new List<float>(); var slow = new System.Text.StringBuilder(); int collected = GC.CollectionCount(0); float began = Time.realtimeSinceStartup; float end = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < end) { float ms = Time.unscaledDeltaTime * 1000f; times.Add(ms); int gc = GC.CollectionCount(0); if (ms > 33f) slow.Append($"\nSMOKE slow {Time.realtimeSinceStartup - began:F2}s {ms:F0}ms collections={gc - collected}"); collected = gc; yield return null; }
            times.Sort();
            Debug.Log($"SMOKE preset={QualitySettings.names[QualitySettings.GetQualityLevel()]} {Screen.width}x{Screen.height} frames={times.Count} median={times[times.Count / 2]:F1}ms p99={times[(int)(times.Count * 0.99f)]:F1}ms gpu={SystemInfo.graphicsDeviceName} textures={Texture.currentTextureMemory >> 20}MB wanted={Texture.desiredTextureMemory >> 20}MB fixed={Texture.nonStreamingTextureMemory >> 20}MB budget={QualitySettings.streamingMipmapsMemoryBudget:F0}MB{slow}");
            ScreenCapture.CaptureScreenshot(args[i + 1]);
            yield return new WaitForSecondsRealtime(2f);
            Application.Quit();
        }
    }
}
