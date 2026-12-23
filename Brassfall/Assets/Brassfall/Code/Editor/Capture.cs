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
                var scenes = only != null ? new[] { only } : AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Brassfall/Maps" }).Select(AssetDatabase.GUIDToAssetPath).ToArray();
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
        /// <summary>Photographs the shell-loading and pump motion step by step. Batch: Capture.Motion</summary>
        public static void Motion()
        {
            int code = 0;
            try
            {
                string output = Path.GetFullPath(Arg("-captureOut", "../captures/motion")); Directory.CreateDirectory(output);
                EditorSceneManager.OpenScene("Assets/Brassfall/Maps/ProvingGround.unity");
                var arms = UnityEngine.Object.FindAnyObjectByType<Brassfall.Characters.WeaponArms>(); var gun = arms.transform; var eye = gun.parent; var rest = gun.localPosition;
                var v = new GameObject("v").AddComponent<CaptureViewpoint>(); v.FieldOfView = 58f; v.transform.SetPositionAndRotation(eye.position, eye.rotation);
                (string, float, float, float)[] steps = { ("0_grip", 0, 0, 0), ("1_pump", 0.085f, 0, 0), ("2_leave", 0, 0.5f, 0.05f), ("3_belt", 0, 1, 0.32f), ("4_rise", 0, 1, 0.5f), ("5_port", 0, 1, 0.68f), ("6_push", 0, 1, 0.86f), ("7_done", 0, 1, 0.98f) };
                foreach (var (name, pump, load, shell) in steps)
                {
                    gun.localPosition = rest + new Vector3(0f, 0.02f, -0.03f) * load; gun.localRotation = Quaternion.Euler(new Vector3(-9f, -14f, 24f) * load + new Vector3(0f, -2.5f, 0f));
                    arms.Pose(pump, load, shell); Shoot(v, 1280, 720, Path.Combine(output, name + ".png"));
                }
                Debug.Log("CAPTURE_OK motion");
            }
            catch (Exception e) { Debug.LogException(e); code = 3; }
            Batch.Exit(code);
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
