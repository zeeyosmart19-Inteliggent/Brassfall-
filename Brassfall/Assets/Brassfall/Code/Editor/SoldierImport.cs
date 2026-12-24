using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Brassfall.Characters;
using Brassfall.Core;
using Brassfall.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Brassfall.Editor
{
    public sealed class SoldierRules : AssetPostprocessor
    {
        public override uint GetVersion() => 3;
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/Art/Characters/")) return; var t = (TextureImporter)assetImporter; t.maxTextureSize = 4096; t.streamingMipmaps = true; t.anisoLevel = 4; t.mipmapEnabled = true; t.textureCompression = TextureImporterCompression.CompressedHQ;
            if (assetPath.EndsWith("_Normal.png")) t.textureType = TextureImporterType.NormalMap; else { t.sRGBTexture = assetPath.EndsWith("_BaseColor.png"); t.alphaSource = TextureImporterAlphaSource.FromInput; t.alphaIsTransparency = false; }
        }
        void OnPreprocessModel()
        {
            if (!assetPath.Contains("/Art/Characters/")) return; var m = (ModelImporter)assetImporter; m.materialImportMode = ModelImporterMaterialImportMode.None; m.importNormals = ModelImporterNormals.Import; m.importTangents = ModelImporterTangents.CalculateMikk; m.importAnimation = false; m.animationType = ModelImporterAnimationType.Generic; m.avatarSetup = ModelImporterAvatarSetup.NoAvatar; m.isReadable = false; m.optimizeGameObjects = false;
        }
    }

    /// <summary>Turns the exported fighters into prefabs with materials, LODs and a gun, and photographs them.</summary>
    public static class SoldierImport
    {
        public const string Dir = "Assets/Brassfall/Art/Characters/Fighters/"; public static readonly string[] Teams = { "stillwater", "ferrymen" };

        static Material Skin(string team, string set)
        {
            string path = $"{Dir}{team}_{set}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(Shader.Find("HDRP/Lit")); AssetDatabase.CreateAsset(m, path); }
            Texture2D T(string k) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}{team}_{set}_{k}.png") ?? throw new FileNotFoundException(team + set + k); m.SetTexture("_BaseColorMap", T("BaseColor")); m.SetTexture("_NormalMap", T("Normal")); m.SetTexture("_MaskMap", T("Mask")); m.SetColor("_BaseColor", Color.white); m.SetFloat("_NormalScale", 1f); m.SetFloat("_MetallicRemapMax", 1f); m.SetFloat("_SmoothnessRemapMin", 0f); m.SetFloat("_SmoothnessRemapMax", 1f); HDMaterial.ValidateMaterial(m); EditorUtility.SetDirty(m); return m;
        }

        /// <summary>A light gun for other players' hands. It reuses the materials of the full first-person gun.</summary>
        public static GameObject WorldGun(string weapon)
        {
            string d = $"Assets/Brassfall/Art/Weapons/{weapon}/"; if (Brassfall.Characters.GunRig.All.Any(r => r.Model == weapon && r.Bare)) { var none = new GameObject(weapon + "_World"); var empty = PrefabUtility.SaveAsPrefabAsset(none, d + weapon + "_World.prefab"); UnityEngine.Object.DestroyImmediate(none); return empty; } var model = AssetDatabase.LoadAssetAtPath<GameObject>(d + weapon + "_World.fbx") ?? throw new FileNotFoundException(weapon + "_World"); var g = new GameObject(weapon + "_World"); var inner = (GameObject)PrefabUtility.InstantiatePrefab(model); inner.transform.SetParent(g.transform, false); inner.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * inner.transform.localRotation;
            var all = g.GetComponentsInChildren<MeshRenderer>(); foreach (var r in all) r.sharedMaterials = Enumerable.Repeat(AssetDatabase.LoadAssetAtPath<Material>($"{d}{weapon}_{(r.name.EndsWith("_B") ? "B" : "A")}.mat"), r.sharedMaterials.Length).ToArray();
            Levels(g, all, 0.10f, 0.03f, 0.004f); var p = PrefabUtility.SaveAsPrefabAsset(g, d + weapon + "_World.prefab"); UnityEngine.Object.DestroyImmediate(g); return p;
        }

        /// <summary>Batch step: builds the light version of every gun again.</summary>
        public static void WorldGuns() { AssetDatabase.Refresh(); foreach (var n in Brassfall.Characters.GunRig.All.Select(r => r.Model).Distinct()) WorldGun(n); AssetDatabase.SaveAssets(); Debug.Log("WORLD_GUNS_OK " + Brassfall.Characters.GunRig.All.Length); }

        static void Levels(GameObject g, Renderer[] all, float a, float b, float c)
        {
            foreach (var own in g.GetComponentsInChildren<LODGroup>(true)) UnityEngine.Object.DestroyImmediate(own); // the importer adds its own group because of the _LOD names
            var group = g.AddComponent<LODGroup>(); Renderer[] Of(int i) => all.Where(r => r.name.Contains("LOD" + i)).ToArray(); group.SetLODs(new[] { new LOD(a, Of(0)), new LOD(b, Of(1)), new LOD(c, Of(2)) }); group.RecalculateBounds(); group.fadeMode = LODFadeMode.None;
        }

        public static void Build()
        {
            int code = 0;
            try
            {
                AssetDatabase.Refresh(); var gun = WorldGun("VarrowP12");
                foreach (var team in Teams)
                {
                    var g = new GameObject(team); var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Dir + team + ".fbx")); model.name = "Model"; model.transform.SetParent(g.transform, false);
                    // Turn the model so that it looks along +Z, whatever the exporter did.
                    Transform B(string n) => g.GetComponentsInChildren<Transform>().First(t => t.name == n); var toe = B("ball_l").position - B("foot_l").position; toe.y = 0f; model.transform.rotation = Quaternion.FromToRotation(toe.normalized, Vector3.forward) * model.transform.rotation; float straighten = Mathf.Atan2((B("foot_l").position - B("foot_r").position).z, -(B("foot_l").position - B("foot_r").position).x) * Mathf.Rad2Deg; model.transform.rotation = Quaternion.Euler(0f, -straighten, 0f) * model.transform.rotation;
                    var all = g.GetComponentsInChildren<SkinnedMeshRenderer>(true); if (all.Length != 6) throw new InvalidOperationException(team + " has " + all.Length + " skinned parts: " + string.Join(",", g.GetComponentsInChildren<Component>(true).Select(c => c.name + ":" + c.GetType().Name).Take(12))); foreach (var r in all) { r.sharedMaterials = Enumerable.Repeat(Skin(team, r.name.StartsWith("Body") ? "Body" : "Gear"), r.sharedMaterials.Length).ToArray(); r.quality = r.name.Contains("LOD0") ? SkinQuality.Bone4 : SkinQuality.Bone2; r.updateWhenOffscreen = false; r.localBounds = new Bounds(r.localBounds.center, r.localBounds.size * 1.5f); r.skinnedMotionVectors = true; }
                    Levels(g, all, 0.30f, 0.09f, 0.008f); var rig = g.AddComponent<SoldierRig>(); var held = (GameObject)PrefabUtility.InstantiatePrefab(gun); held.transform.SetParent(g.transform, false); rig.Gun = held.transform;
                    Debug.Log($"SOLDIER_OK {team} tris={string.Join(",", all.Select(r => r.name + ":" + r.sharedMesh.triangles.Length / 3))} height={all[0].bounds.max.y:F2} left={B("hand_l").position:F2} nose={toe:F2} bones={all[0].bones.Length}");
                    PrefabUtility.SaveAsPrefabAsset(g, Dir + team + ".prefab"); UnityEngine.Object.DestroyImmediate(g);
                }
                AssetDatabase.SaveAssets();
            }
            catch (Exception e) { Debug.LogException(e); code = 3; }
            Batch.Exit(code);
        }

        /// <summary>Photographs both fighters standing, running, crouching and aiming inside the map.</summary>
        public static void Show()
        {
            int code = 0;
            try
            {
                string output = Path.GetFullPath("../captures/soldiers"); Directory.CreateDirectory(output); EditorSceneManager.OpenScene(DrydockScene.Path); Capture.InstantExposure(); var spot = new Vector3(-34f, 0.02f, -15f); Physics.SyncTransforms();
                SoldierRig Stand(string team, Vector3 at, float yaw, float pitch, Vector3 velocity, float height, float seconds) { var r = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Dir + team + ".prefab"))).GetComponent<SoldierRig>(); r.Init(); const float dt = 1f / 60f; int n = Mathf.RoundToInt(seconds / dt); var p = at - velocity * (n * dt); r.Place(new PlayerState { Position = p, Yaw = yaw }); for (int i = 0; i < n; i++) { p += velocity * dt; r.Pose(p, velocity, yaw, pitch, height, 0f, true, dt); } return r; }
                CaptureViewpoint View(Vector3 from, Vector3 to, float fov) { var v = new GameObject("v").AddComponent<CaptureViewpoint>(); v.FieldOfView = fov; v.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from)); return v; }
                Stand("stillwater", spot + new Vector3(-0.9f, 0, 0), 160f, 0f, default, 1.8f, 1f); Stand("ferrymen", spot + new Vector3(0.9f, 0, 0.2f), 200f, 0f, default, 1.8f, 1f); Stand("stillwater", spot + new Vector3(-3.4f, 0, 2.2f), 130f, 0f, Quaternion.Euler(0, 130, 0) * Vector3.forward * 4.4f, 1.8f, 1.23f); Stand("ferrymen", spot + new Vector3(3.6f, 0, 2.0f), 215f, -4f, default, 1.25f, 1f);
                Capture.Shoot(View(spot + new Vector3(0, 1.5f, -4.2f), spot + new Vector3(0, 0.98f, 0.6f), 50f), 2400, 1350, output + "/group.png"); Capture.Shoot(View(spot + new Vector3(-1.5f, 1.62f, -1.35f), spot + new Vector3(-0.85f, 1.38f, 0), 42f), 1600, 1200, output + "/still_close.png"); Capture.Shoot(View(spot + new Vector3(2.3f, 1.6f, -0.8f), spot + new Vector3(0.85f, 1.2f, 0.15f), 46f), 1600, 1200, output + "/ferry_side.png"); Capture.Shoot(View(spot + new Vector3(-5f, 1.2f, -0.5f), spot + new Vector3(-3.4f, 0.95f, 2.2f), 46f), 1600, 1200, output + "/run.png"); Capture.Shoot(View(spot + new Vector3(0f, 1.6f, -40f + 0.8f), spot + new Vector3(0f, 1f, 0f), 12f), 1600, 900, output + "/forty.png");
                Capture.Shoot(View(spot + new Vector3(0.3f, 0.9f, -1.3f), spot + new Vector3(0.9f, 0.75f, 0.2f), 50f), 1400, 1400, output + "/legs.png"); Capture.Shoot(View(spot + new Vector3(0.1f, 1.45f, -0.75f), spot + new Vector3(0.75f, 1.35f, -0.15f), 40f), 1400, 1400, output + "/hands.png");
                Debug.Log("SOLDIER_SHOW_OK");
            }
            catch (Exception e) { Debug.LogException(e); code = 3; }
            Batch.Exit(code);
        }
    }
}
