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
            Application.runInBackground = true; bool sync = Array.IndexOf(args, "-bfSync") >= 0, bare = Array.IndexOf(args, "-bfNoGuns") >= 0; if (!sync) QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; int pace = Array.IndexOf(args, "-bfPace"), queue = Array.IndexOf(args, "-bfQueue"); if (pace >= 0) { QualitySettings.vSyncCount = 0; Application.targetFrameRate = int.Parse(args[pace + 1]); } if (queue >= 0) QualitySettings.maxQueuedFrames = int.Parse(args[queue + 1]); Debug.Log($"PACE screen {Screen.currentResolution.refreshRateRatio.value:F0} Hz, queue {QualitySettings.maxQueuedFrames}, {Screen.fullScreenMode}"); // with -bfSync frames follow the screen, as in play
            float length = 8f; int l = Array.IndexOf(args, "-bfSmokeTime"); if (l >= 0 && l + 1 < args.Length) length = float.Parse(args[l + 1], System.Globalization.CultureInfo.InvariantCulture);
            var early = new System.Text.StringBuilder(); float first = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup < first + 6f) { yield return null; float ms = Time.unscaledDeltaTime * 1000f; if (ms > 33f) early.Append($"\nSMOKE early {Time.realtimeSinceStartup - first:F2}s {ms:F0}ms"); }
            if (bare) foreach (var x in FindObjectsByType<Renderer>(FindObjectsInactive.Include)) { var m = x.sharedMaterial; if (m != null && Array.Exists(Brassfall.Characters.GunRig.All, g => m.name.StartsWith(g.Model))) x.forceRenderingOff = true; }
            // What the engine was busy with in a slow frame. Works in development builds.
            var names = new HashSet<string> { "Shader.CreateGPUProgram", "CreateGraphicsPipelineImpl", "CreateGraphicsGraphicsPipelineImpl", "CreateComputePipelineImpl", "Gfx.WaitForPresentOnGfxThread", "Gfx.WaitForGfxCommandsFromMainThread", "Gfx.WaitForRenderThread", "BehaviourUpdate", "LateBehaviourUpdate", "FixedBehaviourUpdate", "Main Thread", "Render Thread", "Loading.ReadObject", "Texture.AwakeFromLoad", "WaitForTargetFPS", "TimeUpdate.WaitForLastPresentationAndUpdateTime", "PostLateUpdate.FinishFrameRendering", "PostLateUpdate.PresentAfterDraw", "PostLateUpdate.UpdateAllRenderers", "PostLateUpdate.UpdateAllSkinnedMeshes", "PostLateUpdate.PlayerUpdateCanvases", "Physics.Simulate", "Physics.SyncColliderTransform", "RenderPipelineManager.DoRenderLoop_Internal()", "UGUI.Rendering.UpdateBatches", "MeshSkinning.Update", "Animators.Update", "PreLateUpdate.DirectorUpdateAnimationBegin", "EarlyUpdate.UpdateStreamingManager", "Initialization.AsyncUploadTimeSlicedUpdate", "EarlyUpdate.UpdatePreloading", "UpdateRendererBoundingVolumes", "Semaphore.WaitForSignal", "AudioManager.Update", "NavMeshManager", "Culling" };
            var handles = new List<Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle>(); Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetAvailable(handles); var busy = new List<(string name, Unity.Profiling.ProfilerRecorder r)>(); foreach (var h in handles) { var d = Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetDescription(h); if (names.Contains(d.Name)) busy.Add((d.Name, Unity.Profiling.ProfilerRecorder.StartNew(d.Category, d.Name, 1, Unity.Profiling.ProfilerRecorderOptions.Default))); } Debug.Log("SMOKE timers " + busy.Count + ", programs ready " + Brassfall.World.Warmup.State);
            string Doing() { var t = new System.Text.StringBuilder(); foreach (var (n, r) in busy) if (r.Valid && r.LastValue > 1500000) t.Append($" {n}={r.LastValue / 1e6f:F0}ms"); return t.ToString(); }
            var graphics = new List<float>(); var main = new List<float>(); var stats = new FrameTiming[1]; var times = new List<float>(); var slow = new System.Text.StringBuilder(); int collected = GC.CollectionCount(0); float began = Time.realtimeSinceStartup; float end = Time.realtimeSinceStartup + length;
            while (Time.realtimeSinceStartup < end) { float ms = Time.unscaledDeltaTime * 1000f; times.Add(ms); int gc = GC.CollectionCount(0); if (ms > 33f) slow.Append($"\nSMOKE slow {Time.realtimeSinceStartup - began:F2}s {ms:F0}ms collections={gc - collected}{Doing()}"); collected = gc; FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, stats) > 0) { graphics.Add((float)stats[0].gpuFrameTime); main.Add((float)(stats[0].cpuMainThreadFrameTime - stats[0].cpuMainThreadPresentWaitTime)); } yield return null; }
            string Of(List<float> t) { if (t.Count == 0) return "none"; t.Sort(); return $"{t[t.Count / 2]:F1}/{t[(int)(t.Count * 0.99f)]:F1}ms"; }
            string share = $"graphics={Of(graphics)} processor={Of(main)} sync={sync} guns={!bare} size={FrameKeeper.Share:F2} smallest={FrameKeeper.Lowest:F2}"; float mean = length * 1000f / times.Count; times.Sort();
            Debug.Log($"SMOKE preset={QualitySettings.names[QualitySettings.GetQualityLevel()]} {Screen.width}x{Screen.height} frames={times.Count} median={times[times.Count / 2]:F1}ms p99={times[(int)(times.Count * 0.99f)]:F1}ms mean={mean:F1}ms p90={times[(int)(times.Count * 0.9f)]:F1}ms {share} gpu={SystemInfo.graphicsDeviceName} textures={Texture.currentTextureMemory >> 20}MB wanted={Texture.desiredTextureMemory >> 20}MB fixed={Texture.nonStreamingTextureMemory >> 20}MB budget={QualitySettings.streamingMipmapsMemoryBudget:F0}MB{slow}{early}");
            ScreenCapture.CaptureScreenshot(args[i + 1]);
            yield return new WaitForSecondsRealtime(2f);
            Application.Quit();
        }
    }
}
