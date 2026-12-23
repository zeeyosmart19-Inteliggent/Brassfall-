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
            var times = new List<float>(); float end = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < end) { times.Add(Time.unscaledDeltaTime * 1000f); yield return null; }
            times.Sort();
            Debug.Log($"SMOKE preset={QualitySettings.names[QualitySettings.GetQualityLevel()]} {Screen.width}x{Screen.height} frames={times.Count} median={times[times.Count / 2]:F1}ms p99={times[(int)(times.Count * 0.99f)]:F1}ms gpu={SystemInfo.graphicsDeviceName}");
            ScreenCapture.CaptureScreenshot(args[i + 1]);
            yield return new WaitForSecondsRealtime(2f);
            Application.Quit();
        }
    }
}
