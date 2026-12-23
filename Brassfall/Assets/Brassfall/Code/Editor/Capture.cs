using System; using System.IO; using System.Linq; using Brassfall.Core; using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.Rendering.HighDefinition;
namespace Brassfall.Editor
{
    /// <summary>Photographs every CaptureViewpoint. Batch: -executeMethod Brassfall.Editor.Capture.Run [-captureScene path] [-captureOut dir] [-captureSize WxH]</summary>
    public static class Capture
    {
        const int SettleFrames = 32;
        public static string Arg(string name, string fallback) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : fallback; }
        public static void Run()
        {
            int code = 0;
            try
            {
                var size = Arg("-captureSize", "3840x2160").Split('x'); int w = int.Parse(size[0]), h = int.Parse(size[1]);
                string output = Path.GetFullPath(Arg("-captureOut", "../captures/latest")); Directory.CreateDirectory(output);
                string only = Arg("-captureScene", null);
                var scenes = only != null ? only.Split(',') : AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Brassfall/Maps" }).Select(AssetDatabase.GUIDToAssetPath).ToArray();
                int count = 0;
                foreach (var path in scenes)
                {
                    EditorSceneManager.OpenScene(path); InstantExposure();
                    foreach (var v in UnityEngine.Object.FindObjectsByType<CaptureViewpoint>().OrderBy(x => x.Label)) { Shoot(v, w, h, Path.Combine(output, Path.GetFileNameWithoutExtension(path) + "_" + v.Label + ".png")); count++; }
                }
                Debug.Log("CAPTURE_OK " + count + " images -> " + output);
                if (count == 0) { Debug.LogError("CAPTURE_EMPTY no viewpoints found"); code = 2; }
            }
            catch (Exception e) { Debug.LogException(e); code = 3; }
            Batch.Exit(code);
        }
        /// <summary>One picture per changed setting, to find what causes a lighting fault. Uses -captureScene, -captureView, -captureOut.</summary>
        public static void Variants()
        {
            string path = Arg("-captureScene", ""), view = Arg("-captureView", ""), output = Path.GetFullPath(Arg("-captureOut", "../captures/variants")); Directory.CreateDirectory(output);
            void Try(string name, Action change) { EditorSceneManager.OpenScene(path); InstantExposure(); change(); foreach (var v in UnityEngine.Object.FindObjectsByType<CaptureViewpoint>().Where(x => view.Split(',').Contains(x.Label))) Shoot(v, 960, 540, Path.Combine(output, v.Label + "_" + name + ".png")); }
            T Over<T>() where T : UnityEngine.Rendering.VolumeComponent { var v = new GameObject("Variant").AddComponent<UnityEngine.Rendering.Volume>(); v.isGlobal = true; v.priority = 101f; return v.profile.Add<T>(false); }
            void NoMirrors() { foreach (var p in UnityEngine.Object.FindObjectsByType<ReflectionProbe>()) UnityEngine.Object.DestroyImmediate(p.gameObject); }
            Try("0base", () => { }); Try("1nomirror", NoMirrors); Try("2noleak", () => Over<UnityEngine.Rendering.ProbeVolumesOptions>().leakReductionMode.Override(UnityEngine.Rendering.APVLeakReductionMode.None)); Try("3noao", () => Over<ScreenSpaceAmbientOcclusion>().intensity.Override(0f)); Try("4bright", () => Over<IndirectLightingController>().indirectDiffuseLightingMultiplier.Override(12f)); Try("5nospec", () => { NoMirrors(); Over<IndirectLightingController>().reflectionLightingMultiplier.Override(0f); });
            Debug.Log("CAPTURE_OK variants"); Batch.Exit(0);
        }
        /// <summary>The same view with stronger and stronger lamps. -captureScene A,B -captureView viewOfA,viewOfB</summary>
        public static void Lamps()
        {
            string[] scenes = Arg("-captureScene", "").Split(','), views = Arg("-captureView", "").Split(','); string output = Path.GetFullPath(Arg("-captureOut", "../captures/variants")); Directory.CreateDirectory(output);
            for (int i = 0; i < scenes.Length; i++) foreach (float k in new[] { 3f, 8f, 20f })
            {
                EditorSceneManager.OpenScene(scenes[i]); InstantExposure(); foreach (var l in UnityEngine.Object.FindObjectsByType<Light>()) if (l.name == "Lamp") l.intensity *= k;
                foreach (var r in UnityEngine.Object.FindObjectsByType<HDAdditionalReflectionData>()) r.RequestRenderNextUpdate();
                Shoot(UnityEngine.Object.FindObjectsByType<CaptureViewpoint>().First(x => x.Label == views[i]), 960, 540, Path.Combine(output, $"{i}_{(int)k:00}.png"));
            }
            Debug.Log("CAPTURE_OK lamps"); Batch.Exit(0);
        }
        /// <summary>Photos must not depend on how long the eye had to adapt.</summary>
        internal static void InstantExposure() { var v = new GameObject("CaptureExposure").AddComponent<UnityEngine.Rendering.Volume>(); v.isGlobal = true; v.priority = 100f; v.profile.Add<Exposure>(false).adaptationMode.Override(AdaptationMode.Fixed); }
        internal static void Shoot(CaptureViewpoint v, int w, int h, string file)
        {
            var go = new GameObject("CaptureCamera"); go.transform.SetPositionAndRotation(v.transform.position, v.transform.rotation);
            var cam = go.AddComponent<Camera>(); cam.fieldOfView = v.FieldOfView; cam.nearClipPlane = 0.02f; cam.farClipPlane = 2000f;
            go.AddComponent<HDAdditionalCameraData>().antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); cam.targetTexture = rt;
            // Sky light is read back from the GPU. Without waiting for it, a batch capture has black shadows.
            for (int i = 0; i < SettleFrames; i++) { cam.Render(); UnityEngine.Rendering.AsyncGPUReadback.WaitAllRequests(); }
            var old = RenderTexture.active; RenderTexture.active = rt; var tex = new Texture2D(w, h, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            File.WriteAllBytes(file, tex.EncodeToPNG()); RenderTexture.active = old; cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(tex); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
