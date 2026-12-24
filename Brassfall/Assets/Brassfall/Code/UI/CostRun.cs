using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Brassfall.Core;

namespace Brassfall.UI
{
    /// <summary>With "-bfCosts" a build holds one picture still, switches off one effect at a time and logs what each one takes.</summary>
    public sealed class CostRun : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (Array.IndexOf(Environment.GetCommandLineArgs(), "-bfCosts") < 0 || FindAnyObjectByType<CostRun>() != null) return; var g = new GameObject("CostRun"); DontDestroyOnLoad(g); g.AddComponent<CostRun>(); }

        float mean;
        IEnumerator Measure() { yield return new WaitForSecondsRealtime(0.35f); float from = Time.realtimeSinceStartup; int n = Time.frameCount; while (Time.realtimeSinceStartup < from + 1.3f) yield return null; mean = (Time.realtimeSinceStartup - from) * 1000f / (Time.frameCount - n); }

        IEnumerator Start()
        {
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; Application.runInBackground = true; yield return new WaitForSecondsRealtime(9f);
            Time.timeScale = 0f; var v = new GameObject("Costs").AddComponent<Volume>(); v.isGlobal = true; v.priority = 1000f; var p = ScriptableObject.CreateInstance<VolumeProfile>(); v.sharedProfile = p; v.enabled = false;
            var cam = Camera.main; var hd = cam.GetComponent<HDAdditionalCameraData>(); var lamps = FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.type != LightType.Directional && l.enabled).ToArray(); var shadowed = lamps.Where(l => l.shadows != LightShadows.None).ToArray(); var sun = FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional); var decals = FindObjectsByType<DecalProjector>(FindObjectsSortMode.None).Where(d => d.enabled).ToArray(); var people = FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None).Where(r => r.enabled).ToArray(); int mask = cam.cullingMask; float bias = QualitySettings.lodBias; var ui = FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.enabled).ToArray();
            void Vol<T>(Action<T> set) where T : VolumeComponent { var c = p.Add<T>(false); set(c); v.enabled = true; }
            void Frame(FrameSettingsField f, bool on) { hd.customRenderingSettings = on; hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)f] = on; hd.renderingPathCustomFrameSettings.SetEnabled(f, false); }
            (string, Action, Action)[] tries =
            {
                ("fog", () => Vol<Fog>(c => c.enableVolumetricFog.Override(false)), null),
                ("reflections", () => Vol<ScreenSpaceReflection>(c => c.enabled.Override(false)), null),
                ("occlusion", () => Vol<ScreenSpaceAmbientOcclusion>(c => c.intensity.Override(0f)), null),
                ("contact shadows", () => Vol<ContactShadows>(c => c.enable.Override(false)), null),
                ("bloom", () => Vol<Bloom>(c => c.intensity.Override(0f)), null),
                ("clouds", () => Vol<VisualEnvironment>(c => c.cloudType.Override(0)), null),
                ("sun shadow to 60 m", () => Vol<HDShadowSettings>(c => c.maxShadowDistance.Override(60f)), null),
                ("sun shadow 2 steps", () => Vol<HDShadowSettings>(c => c.cascadeShadowSplitCount.Override(2)), null),
                ("sun shadow", () => { if (sun != null) sun.shadows = LightShadows.None; }, () => { if (sun != null) sun.shadows = LightShadows.Soft; }),
                ("lamp shadows " + shadowed.Length, () => { foreach (var l in shadowed) l.shadows = LightShadows.None; }, () => { foreach (var l in shadowed) l.shadows = LightShadows.Soft; }),
                ("lamps " + lamps.Length, () => { foreach (var l in lamps) l.enabled = false; }, () => { foreach (var l in lamps) l.enabled = true; }),
                ("decals " + decals.Length, () => { foreach (var d in decals) d.enabled = false; }, () => { foreach (var d in decals) d.enabled = true; }),
                ("people " + people.Length, () => { foreach (var r in people) r.forceRenderingOff = true; }, () => { foreach (var r in people) r.forceRenderingOff = false; }),
                ("indirect light", () => Frame(FrameSettingsField.AdaptiveProbeVolume, true), () => Frame(FrameSettingsField.AdaptiveProbeVolume, false)),
                ("skin and leaves", () => Frame(FrameSettingsField.SubsurfaceScattering, true), () => Frame(FrameSettingsField.SubsurfaceScattering, false)),
                ("after effects", () => Frame(FrameSettingsField.Postprocess, true), () => Frame(FrameSettingsField.Postprocess, false)),
                ("simpler far models", () => QualitySettings.lodBias = bias * 0.5f, () => QualitySettings.lodBias = bias),
                ("interface", () => { foreach (var c in ui) c.enabled = false; }, () => { foreach (var c in ui) c.enabled = true; }),
                ("whole world", () => cam.cullingMask = 0, () => cam.cullingMask = mask),
            };
            yield return Measure(); float with = mean; var log = new System.Text.StringBuilder($"COST {MapList.All[MapList.Now].Scene} {Screen.width}x{Screen.height} {QualitySettings.names[QualitySettings.GetQualityLevel()]} all={with:F1}ms");
            foreach (var (name, off, on) in tries)
            {
                off(); yield return Measure(); float without = mean; on?.Invoke(); v.enabled = false; foreach (var c in p.components.ToArray()) { p.components.Remove(c); Destroy(c); } p.isDirty = true;
                yield return Measure(); float after = mean; log.Append($"\nCOST {(with + after) / 2f - without,6:F2} ms  {name}   ({with:F1} {without:F1} {after:F1})"); with = after;
            }
            Debug.Log(log); yield return null; Application.Quit();
        }
    }
}
