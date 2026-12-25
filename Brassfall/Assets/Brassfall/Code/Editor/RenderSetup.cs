using System;
using System.IO;
using System.Linq;
using Brassfall.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Brassfall.Editor
{
    /// <summary>Builds the quality presets and the calibration scene. Safe to run again at any time.</summary>
    public static class RenderSetup
    {
        const string Dir = "Assets/Brassfall/Settings/";
        const string Root = "m_RenderPipelineSettings.";

        sealed class Preset { public string Name; public float Scale; public bool Ssgi; public int Shadow; public int Atlas; }
        static readonly Preset[] Presets =
        {
            new() { Name = "Performance", Scale = 65, Shadow = 1024, Atlas = 2048 },
            new() { Name = "High", Scale = 50, Shadow = 2048, Atlas = 4096 },
            new() { Name = "Cinematic", Scale = 58, Ssgi = true, Shadow = 4096, Atlas = 8192 },
            new() { Name = "Photo", Scale = 100, Ssgi = true, Shadow = 4096, Atlas = 8192 },
        };

        /// <summary>Batch: -executeMethod Brassfall.Editor.RenderSetup.Run</summary>
        public static void Run()
        {
            try { CreatePresets(); CreateCalibrationScene(); AssetDatabase.SaveAssets(); Debug.Log("RENDER_SETUP_OK"); Batch.Exit(0); }
            catch (Exception e) { Debug.LogException(e); Batch.Exit(3); }
        }

        static void Set(SerializedObject so, string path, object value)
        {
            var p = so.FindProperty(Root + path) ?? throw new InvalidOperationException("HDRP setting not found: " + path);
            switch (value) { case bool b: p.boolValue = b; break; case int i: p.intValue = i; break; case float f: p.floatValue = f; break; }
        }

        static void CreatePresets()
        {
            Directory.CreateDirectory(Dir);
            foreach (var p in Presets)
            {
                string path = Dir + "HDRP_" + p.Name + ".asset";
                if (AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>(path) == null) AssetDatabase.CopyAsset("Assets/Settings/HDRP Balanced.asset", path);
                var so = new SerializedObject(AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>(path));
                foreach (var name in new[] { "supportSSR", "supportSSAO", "supportVolumetrics", "supportSubsurfaceScattering", "supportDecals", "supportDecalLayers", "supportMotionVectors" }) Set(so, name, true);
                Set(so, "supportSSGI", p.Ssgi);
                Set(so, "lightProbeSystem", 1);                 // Adaptive Probe Volumes: baked indirect light everywhere
                Set(so, "supportProbeVolumeScenarios", true);   // one bake per time of day
                Set(so, "supportProbeVolumeGPUStreaming", false);   // light data exchanged while playing turned into green stripes when the memory ran full
                Set(so, "probeVolumeSHBands", 2);
                Set(so, "hdShadowInitParams.supportContactShadows", true);
                Set(so, "hdShadowInitParams.maxDirectionalShadowMapResolution", p.Shadow * 2);
                Set(so, "hdShadowInitParams.punctualLightShadowAtlas.shadowAtlasResolution", p.Atlas);
                Set(so, "decalSettings.atlasWidth", 4096); Set(so, "decalSettings.atlasHeight", 4096);
                Set(so, "dynamicResolutionSettings.enabled", p.Scale < 100f);
                Set(so, "dynamicResolutionSettings.forceResolution", false); // the size may shrink a little while frames are slow, see FrameKeeper
                Set(so, "dynamicResolutionSettings.maxPercentage", p.Scale); Set(so, "dynamicResolutionSettings.minPercentage", p.Scale < 100f ? p.Scale * Core.FrameBudget.Least : 100f); Set(so, "dynamicResolutionSettings.lowResVolumetricCloudsMinimumThreshold", 30f); Set(so, "dynamicResolutionSettings.rayTracingHalfResThreshold", 30f);
                Set(so, "dynamicResolutionSettings.forcedPercentage", p.Scale);
                Set(so, "dynamicResolutionSettings.useMipBias", true);   // sharper textures while upscaling
                var up = so.FindProperty(Root + "dynamicResolutionSettings.advancedUpscalersByPriority");
                up.arraySize = 1; up.GetArrayElementAtIndex(0).intValue = (int)AdvancedUpscalers.STP;
                Set(so, "gpuResidentDrawerSettings.mode", 0); // Off on purpose. 1 keeps all still objects in one list on the graphics chip. When the chip loses it (seen after hours in the background) the whole map is gone and never comes back. See SwitchRun.Wipe.
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            var assets = Presets.Select(p => AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>(Dir + "HDRP_" + p.Name + ".asset")).ToArray();

            var quality = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var levels = quality.FindProperty("m_QualitySettings");
            levels.arraySize = Presets.Length;
            for (int i = 0; i < Presets.Length; i++)
            {
                var l = levels.GetArrayElementAtIndex(i);
                l.FindPropertyRelative("name").stringValue = Presets[i].Name;
                l.FindPropertyRelative("customRenderPipeline").objectReferenceValue = assets[i];
                l.FindPropertyRelative("anisotropicTextures").intValue = 2;
                l.FindPropertyRelative("streamingMipmapsActive").boolValue = true;
                l.FindPropertyRelative("streamingMipmapsMemoryBudget").floatValue = 6144f;
                l.FindPropertyRelative("vSyncCount").intValue = 1;
                l.FindPropertyRelative("lodBias").floatValue = i == 0 ? 1.2f : 2f;
            }
            quality.FindProperty("m_CurrentQuality").intValue = 1;
            quality.ApplyModifiedPropertiesWithoutUndo();
            GraphicsSettings.defaultRenderPipeline = assets[1];
            QualitySettings.SetQualityLevel(1, true);

            // GPU Resident Drawer needs these shader variants kept in builds.
            var graphics = new SerializedObject(GraphicsSettings.GetGraphicsSettings());
            var brg = graphics.FindProperty("m_BrgStripping");
            if (brg != null) { brg.intValue = 2; graphics.ApplyModifiedPropertiesWithoutUndo(); } else Debug.LogWarning("BatchRendererGroup stripping setting not found; set it to Keep All by hand");
        }

        /// <summary>Creates a sky, sun and post-processing volume shared by every scene.</summary>
        public static VolumeProfile CreateLook(string name, Vector3 sunAngles, float lux, float kelvin, float exposure, float fogDistance, float adapt = 0f, float ambient = 1f)
        {
            string path = Dir + "Look_" + name + ".asset";
            AssetDatabase.DeleteAsset(path);
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
            T Add<T>() where T : VolumeComponent { var c = p.Add<T>(false); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, p); return c; }
            var env = Add<VisualEnvironment>(); env.skyType.Override((int)SkyType.PhysicallyBased); env.skyAmbientMode.Override(SkyAmbientMode.Dynamic); env.cloudType.Override((int)CloudType.CloudLayer);
            var cl = Add<CloudLayer>(); cl.opacity.Override(0.75f); cl.resolution.Override(CloudResolution.CloudResolution2048); cl.layerA.opacityR.Override(0.55f); cl.layerA.opacityG.Override(0.35f); cl.layerA.opacityB.Override(0.75f); cl.layerA.altitude.Override(2600f); cl.layerA.rotation.Override(140f); cl.layerA.lighting.Override(true); cl.layerA.steps.Override(10);
            Add<PhysicallyBasedSky>().groundTint.Override(new Color(0.27f, 0.27f, 0.26f));   // the default is brown and tints every ceiling orange
            var fog = Add<Fog>(); fog.enabled.Override(true); fog.meanFreePath.Override(fogDistance); fog.enableVolumetricFog.Override(true); fog.quality.Override(0); fog.baseHeight.Override(0f); fog.maximumHeight.Override(40f); fog.albedo.Override(new Color(0.93f, 0.95f, 1f));
            var ex = Add<Exposure>(); ex.mode.Override(ExposureMode.Fixed); ex.fixedExposure.Override(exposure);
            // adapt = how many stops the eye may open up in dark rooms
            if (adapt > 0f) { ex.mode.Override(ExposureMode.AutomaticHistogram); ex.limitMin.Override(exposure - adapt); ex.limitMax.Override(exposure + 0.4f); ex.compensation.Override(0.1f); ex.meteringMode.Override(MeteringMode.CenterWeighted); ex.adaptationSpeedDarkToLight.Override(4f); ex.adaptationSpeedLightToDark.Override(2f); var po = Add<ProbeVolumesOptions>(); po.leakReductionMode.Override(APVLeakReductionMode.Quality); }
            Add<IndirectLightingController>().indirectDiffuseLightingMultiplier.Override(ambient);
            // 64 steps and a thicker depth test. With the default tier puddle reflections break into stripes.
            var ssr = Add<ScreenSpaceReflection>(); ssr.enabled.Override(true); ssr.enabledTransparent.Override(false); ssr.quality.levelAndOverride = (0, true); ssr.quality.overrideState = true; ssr.rayMaxIterations = 64; ssr.depthBufferThickness.Override(0.08f);
            var ao = Add<ScreenSpaceAmbientOcclusion>(); ao.intensity.Override(1f); ao.radius.Override(1.2f);
            Add<ContactShadows>().enable.Override(true); Add<MicroShadowing>().enable.Override(true);
            var sh = Add<HDShadowSettings>(); sh.maxShadowDistance.Override(120f); sh.cascadeShadowSplitCount.Override(4);
            Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var bloom = Add<Bloom>(); bloom.intensity.Override(0.12f); bloom.scatter.Override(0.65f);
            var grain = Add<FilmGrain>(); grain.type.Override(FilmGrainLookup.Thin2); grain.intensity.Override(0.18f);
            var vig = Add<Vignette>(); vig.intensity.Override(0.2f); vig.smoothness.Override(0.5f);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.gameObject.AddComponent<HDAdditionalLightData>().angularDiameter = 0.6f;
            sun.lightUnit = LightUnit.Lux; sun.intensity = lux; sun.useColorTemperature = true; sun.colorTemperature = kelvin; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(sunAngles);
            var v = new GameObject("Look").AddComponent<Volume>(); v.isGlobal = true; v.sharedProfile = p;
            EditorUtility.SetDirty(p);
            return p;
        }

        public static Material Lit(string name, Color color, float metallic, float smoothness)
        {
            string path = Dir + "M_" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("HDRP/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", color); m.SetFloat("_Metallic", metallic); m.SetFloat("_Smoothness", smoothness); m.enableInstancing = true;
            HDMaterial.ValidateMaterial(m); EditorUtility.SetDirty(m);
            return m;
        }

        public static GameObject Shape(PrimitiveType t, string name, Vector3 pos, Vector3 scale, Material m)
        {
            var g = GameObject.CreatePrimitive(t); g.name = name; g.transform.position = pos; g.transform.localScale = scale; g.GetComponent<Renderer>().sharedMaterial = m; return g;
        }

        public static void Viewpoint(string label, Vector3 pos, Vector3 target, float fov)
        {
            var v = new GameObject("View_" + label).AddComponent<CaptureViewpoint>(); v.Label = label; v.FieldOfView = fov; v.transform.position = pos; v.transform.rotation = Quaternion.LookRotation(target - pos);
        }

        static void CreateCalibrationScene()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateLook("GoldenHour", new Vector3(14f, -55f, 0f), 100000f, 5900f, 11.2f, 320f);
            Shape(PrimitiveType.Plane, "Ground", Vector3.zero, Vector3.one * 10f, Lit("Asphalt", new Color(0.12f, 0.12f, 0.125f), 0f, 0.28f));
            Shape(PrimitiveType.Sphere, "Grey18", new Vector3(-1.5f, 1f, 4f), Vector3.one, Lit("Grey18", new Color(0.46f, 0.46f, 0.46f), 0f, 0.3f));
            Shape(PrimitiveType.Sphere, "Chrome", new Vector3(0f, 1f, 4f), Vector3.one, Lit("Chrome", new Color(0.9f, 0.9f, 0.9f), 1f, 0.96f));
            Shape(PrimitiveType.Sphere, "RoughSteel", new Vector3(1.5f, 1f, 4f), Vector3.one, Lit("RoughSteel", new Color(0.55f, 0.55f, 0.56f), 1f, 0.55f));
            Color[] chart = { new(0.45f, 0.32f, 0.27f), new(0.76f, 0.58f, 0.51f), new(0.37f, 0.48f, 0.61f), new(0.34f, 0.42f, 0.26f), new(0.69f, 0.19f, 0.22f), new(0.93f, 0.78f, 0.13f), new(0.95f, 0.95f, 0.94f), new(0.2f, 0.2f, 0.2f) };
            for (int i = 0; i < chart.Length; i++) Shape(PrimitiveType.Cube, "Chart" + i, new Vector3(-1.75f + i * 0.5f, 0.2f, 3.1f), new Vector3(0.44f, 0.4f, 0.05f), Lit("Chart" + i, chart[i], 0f, 0.2f));
            Shape(PrimitiveType.Cube, "Wall", new Vector3(0f, 2f, 7f), new Vector3(9f, 4f, 0.3f), Lit("Plaster", new Color(0.62f, 0.58f, 0.52f), 0f, 0.15f));
            Viewpoint("front", new Vector3(0f, 1.5f, -0.4f), new Vector3(0f, 0.95f, 4f), 50f);
            Directory.CreateDirectory("Assets/Brassfall/Maps");
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), "Assets/Brassfall/Maps/Calibration.unity");
            MapScenes.List();
        }
    }
}
