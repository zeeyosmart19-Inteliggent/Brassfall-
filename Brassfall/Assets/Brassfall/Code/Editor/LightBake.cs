using System;
using System.Collections.Generic;
using System.Reflection;
using Brassfall.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Brassfall.Editor
{
    /// <summary>Bakes bounced light into probes for the scene given with -bfScene. Runs over many editor frames.</summary>
    public static class LightBake
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        /// <summary>Call while building a scene: marks what gives and receives baked light, and adds the probe volume.</summary>
        public static void Prepare(Bounds area, float probeSpacing)
        {
            foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>()) r.receiveGI = ReceiveGI.LightProbes;
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>()) if (l.type == LightType.Directional) l.lightmapBakeType = LightmapBakeType.Mixed;
            var v = new GameObject("ProbeVolume").AddComponent<ProbeVolume>(); v.mode = ProbeVolume.Mode.Local; v.transform.position = area.center; v.size = area.size; v.fillEmptySpaces = true;
            // Even grid: the compiler crashes on the shader that normally places probes around geometry (Unity 6000.6 on macOS), so nothing is voxelized.
            v.overridesSubdivLevels = true; v.lowestSubdivLevelOverride = v.highestSubdivLevelOverride = 0; v.overrideRendererFilters = true; v.objectLayerMask = 0;
            // The baker needs to be told which sky lights the scene.
            var look = UnityEngine.Object.FindAnyObjectByType<Volume>(); var type = typeof(HDAdditionalLightData).Assembly.GetType("UnityEngine.Rendering.HighDefinition.StaticLightingSky", true);
            var sky = new GameObject("StaticLightingSky").AddComponent(type); type.GetProperty("profile", Any).SetValue(sky, look.sharedProfile); type.GetProperty("staticLightingSkyUniqueID", Any).SetValue(sky, (int)SkyType.PhysicallyBased);
            var s = new LightingSettings { name = "BrassfallLighting", bakedGI = true, realtimeGI = false, mixedBakeMode = MixedLightingMode.IndirectOnly, lightmapper = LightingSettings.Lightmapper.ProgressiveGPU, indirectSampleCount = 512, directSampleCount = 32, environmentSampleCount = 256, maxBounces = 4 };
            const string path = "Assets/Brassfall/Settings/BrassfallLighting.lighting"; if (AssetDatabase.LoadAssetAtPath<LightingSettings>(path) == null) AssetDatabase.CreateAsset(s, path);
            Lightmapping.lightingSettings = AssetDatabase.LoadAssetAtPath<LightingSettings>(path); spacing = probeSpacing;
        }
        static float spacing = 1f;

        public static void Run()
        {
            string scene = Capture.Arg("-bfScene", DrydockScene.Path), setPath = scene.Replace(".unity", "_Probes.asset");
            EditorSceneManager.OpenScene(scene);
            var set = AssetDatabase.LoadAssetAtPath<ProbeVolumeBakingSet>(setPath);
            if (set == null) { set = ScriptableObject.CreateInstance<ProbeVolumeBakingSet>(); typeof(ProbeVolumeBakingSet).GetMethod("SetDefaults", Any).Invoke(set, null); AssetDatabase.CreateAsset(set, setPath); }
            set.minDistanceBetweenProbes = spacing; set.simplificationLevels = 3; set.minRendererVolumeSize = 0.6f;
            set.TryAddScene(AssetDatabase.AssetPathToGUID(scene)); EditorUtility.SetDirty(set); AssetDatabase.SaveAssets();
            ProbeReferenceVolume.instance.SetActiveBakingSet(set);
            // One rendered frame starts the render pipeline and with it the probe system.
            var cam = new GameObject("tmp").AddComponent<Camera>(); cam.targetTexture = new RenderTexture(64, 64, 24); cam.Render();
            // The baker takes its sky from the pipeline, which needs a while to draw it. Starting at once bakes a black sky.
            int frames = 0; bool begun = false; var stand = Mason.Stand(); var set2 = Lightmapping.lightingSettings; set2.lightmapResolution = 1f; set2.indirectResolution = 0.5f; EditorUtility.SetDirty(set2);
            Batch.Waiting = () =>
            {
                if (!begun)
                {
                    cam.Render(); if (++frames < 60) return false;
                    UnityEngine.Object.DestroyImmediate(cam.gameObject); begun = true; Debug.Log($"LIGHT_SKY {RenderSettings.ambientProbe[0, 0]:F3} {RenderSettings.ambientProbe[1, 0]:F3} {RenderSettings.ambientProbe[2, 0]:F3} box {RenderSettings.skybox}");
                    if (!AdaptiveProbeVolumes.BakeAsync()) { Debug.LogError("LIGHT_BAKE did not start"); Batch.Exit(6); return true; }
                    return false;
                }
                if (AdaptiveProbeVolumes.isRunning) return false;
                if (stand != null) UnityEngine.Object.DestroyImmediate(stand);
                EditorSceneManager.SaveOpenScenes(); AssetDatabase.SaveAssets();
                // Unity gives every scene in a folder the same file name, so the next bake would overwrite this one.
                var data = Lightmapping.lightingDataAsset; string own = scene.Replace(".unity", "_LightingData.asset"), was = data == null ? own : AssetDatabase.GetAssetPath(data); if (was != own) { AssetDatabase.DeleteAsset(own); string e = AssetDatabase.MoveAsset(was, own); if (e != "") { Debug.LogError("LIGHT_BAD " + e); Batch.Exit(6); } }
                // 16 bytes per brick. A handful of bricks means the baker did not see the geometry (a crashed shader compiler does this).
                long bricks = new System.IO.FileInfo(setPath.Replace(".asset", ".CellBricksData.bytes")).Length / 16;
                if (bricks < 100) { Debug.LogError($"LIGHT_BAD only {bricks} probe bricks"); Batch.Exit(6); } else Debug.Log($"LIGHT_OK {scene} bricks={bricks}");
                return true;
            };
        }

        /// <summary>Finds where a player-sized body can walk, from the real colliders.</summary>
        public static void Walkable(Bounds area, string assetPath)
        {
            Physics.SyncTransforms();
            var sources = new List<NavMeshBuildSource>(); NavMeshBuilder.CollectSources(area, 1, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            var s = NavMesh.GetSettingsByID(0); s.agentRadius = 0.32f; s.agentHeight = 1.8f; s.agentClimb = 0.34f; s.agentSlope = 46f; s.overrideVoxelSize = true; s.voxelSize = 0.1f; s.overrideTileSize = true; s.tileSize = 1024; s.minRegionArea = 2f;
            var data = NavMeshBuilder.BuildNavMeshData(s, sources, area, Vector3.zero, Quaternion.identity) ?? throw new InvalidOperationException("no walkable area");
            AssetDatabase.DeleteAsset(assetPath); AssetDatabase.CreateAsset(data, assetPath);
            var n = new GameObject("NavArea"); n.SetActive(false); n.AddComponent<NavArea>().Data = data; n.SetActive(true); Debug.Log($"NAV_OK sources={sources.Count}");
        }

        public static void Mirror(string name, Vector3 centre, Vector3 size, float yaw = 0f, float blend = 0.8f)
        {
            var g = new GameObject("Reflection_" + name); g.transform.SetPositionAndRotation(centre, Quaternion.Euler(0, yaw, 0)); var p = g.AddComponent<ReflectionProbe>(); p.size = size; var h = g.AddComponent<HDAdditionalReflectionData>();
            h.mode = ProbeSettings.Mode.Realtime; h.realtimeMode = ProbeSettings.RealtimeMode.OnEnable; h.influenceVolume.shape = InfluenceShape.Box; h.influenceVolume.boxSize = size; h.influenceVolume.boxBlendDistancePositive = h.influenceVolume.boxBlendDistanceNegative = Vector3.one * blend;
        }
    }
}
