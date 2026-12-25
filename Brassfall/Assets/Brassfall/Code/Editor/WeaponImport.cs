using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Brassfall.Editor
{
    /// <summary>Applies the right import settings to baked weapon textures. Runs automatically for every weapon.</summary>
    public sealed class WeaponTextureRules : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/Art/Weapons/")) return;
            var t = (TextureImporter)assetImporter;
            t.maxTextureSize = assetPath.Contains("_Sleeve_") && !assetPath.Contains("VarrowP12") ? 2048 : 4096; t.streamingMipmaps = true; t.anisoLevel = 8; t.mipmapEnabled = true; t.textureCompression = TextureImporterCompression.CompressedHQ;
            if (assetPath.EndsWith("_Normal.png")) t.textureType = TextureImporterType.NormalMap;
            else { t.sRGBTexture = assetPath.EndsWith("_BaseColor.png"); t.alphaSource = TextureImporterAlphaSource.FromInput; t.alphaIsTransparency = false; }
        }
        void OnPreprocessModel()
        {
            if (!assetPath.Contains("/Art/Weapons/")) return;
            var m = (ModelImporter)assetImporter;
            m.materialImportMode = assetPath.Contains("/Throwables/") ? ModelImporterMaterialImportMode.ImportViaMaterialDescription : ModelImporterMaterialImportMode.None; m.importNormals = ModelImporterNormals.Import; m.importTangents = ModelImporterTangents.CalculateMikk; m.importAnimation = false; m.isReadable = false;
        }
    }

    public static class WeaponImport
    {
        const string Art = "Assets/Brassfall/Art/Weapons/";

        /// <summary>Batch: -executeMethod Brassfall.Editor.WeaponImport.HeroScene</summary>
        public static void HeroScene()
        {
            int code = 0;
            try
            {
                AssetDatabase.Refresh();
                BuildPrefab("Shell12"); BuildPrefab("VarrowP12");
                BuildHero();
                AssetDatabase.SaveAssets();
                Debug.Log("HERO_OK");
            }
            catch (Exception e) { Debug.LogException(e); code = 3; }
            Batch.Exit(code);
        }

        static Material WeaponMaterial(string weapon, string set, string file = null)
        {
            string dir = Art + weapon + "/", path = dir + (file ?? weapon) + "_" + set + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("HDRP/Lit")); AssetDatabase.CreateAsset(m, path); }
            Texture2D Load(string kind) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}{file ?? weapon}_{set}_{kind}.png") ?? throw new FileNotFoundException(weapon + " " + set + " " + kind);
            m.SetTexture("_BaseColorMap", Load("BaseColor")); m.SetTexture("_NormalMap", Load("Normal")); m.SetTexture("_MaskMap", Load("Mask"));
            m.SetColor("_BaseColor", Color.white); m.SetFloat("_NormalScale", 1f); m.SetFloat("_MetallicRemapMin", 0f); m.SetFloat("_MetallicRemapMax", 1f); m.SetFloat("_SmoothnessRemapMin", 0f); m.SetFloat("_SmoothnessRemapMax", 1f);
            HDMaterial.ValidateMaterial(m); EditorUtility.SetDirty(m);
            return m;
        }

        public static GameObject BuildPrefab(string weapon)
        {
            string dir = Art + weapon + "/";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(dir + weapon + ".fbx");
            // Weapon root: barrel points along +Z, ejection port on the right. The exported model faces the other way.
            var go = new GameObject(weapon); if (model != null) { var inner = (GameObject)PrefabUtility.InstantiatePrefab(model); inner.name = "Model"; inner.transform.SetParent(go.transform, false); inner.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * inner.transform.localRotation; } else if (!Brassfall.Characters.GunRig.All.Any(r => r.Model == weapon && r.Bare)) throw new FileNotFoundException(weapon);
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
                r.sharedMaterials = Enumerable.Repeat(WeaponMaterial(weapon, r.name.EndsWith("_B") ? "B" : "A"), r.sharedMaterials.Length).ToArray();
            var b = go.GetComponentsInChildren<Renderer>().Select(r => r.bounds).DefaultIfEmpty().Aggregate((x, y) => { x.Encapsulate(y); return x; });
            Debug.Log($"WEAPON_OK {weapon} size={b.size:F3} centre={b.center:F3} parts={string.Join(",", go.GetComponentsInChildren<MeshRenderer>().Select(r => r.name))}");
            var rig = Array.Find(Brassfall.Characters.GunRig.All, r => r.Model == weapon); AddArms(go, rig?.Arms ?? weapon, rig?.Arms == null ? 0f : rig.Hold.Left.z + 0.075f - (rig.Arms == "VarrowP12" ? 0.262f : Array.Find(Brassfall.Characters.GunRig.All, r => r.Model == rig.Arms).Hold.Left.z + 0.075f));
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, dir + weapon + ".prefab");
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        /// <summary>Adds the matching gloved arms if they were built for this weapon. Borrowed arms reach further or less far with the left hand.</summary>
        static void AddArms(GameObject go, string weapon, float reach)
        {
            string dir = Art + weapon + "/";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(dir + weapon + "_ArmL.fbx") == null) return;
            var arms = go.AddComponent<Brassfall.Characters.WeaponArms>();
            Transform Side(string side)
            {
                string name = weapon + "_Arm" + side; var holder = new GameObject("Arm" + side).transform; holder.SetParent(go.transform, false);
                var a = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(dir + name + ".fbx")); a.transform.SetParent(holder, false); a.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * a.transform.localRotation; if (side == "L") a.transform.localPosition += Vector3.forward * reach;
                foreach (var r in a.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    r.updateWhenOffscreen = true; r.quality = SkinQuality.Bone4; string set = r.name.StartsWith("Glove") ? "Glove" : "Sleeve";
                    r.sharedMaterials = Enumerable.Repeat(WeaponMaterial(weapon, set, name), r.sharedMaterials.Length).ToArray();
                    Debug.Log($"ARM_OK {name} {r.name} bones={r.bones.Length} centre={r.bounds.center:F3} size={r.bounds.size:F3}");
                }
                var salt = AssetDatabase.LoadAssetAtPath<GameObject>($"{dir}crystals_{side}.fbx"); if (salt != null) CrustImport.Grow(salt, "Crystal", a.transform, a.GetComponentsInChildren<SkinnedMeshRenderer>().OrderBy(r => r.name).ToArray(), n => n.StartsWith("Hand") && n.Length > 4 ? "Fore" : n, $"{dir}Crystals_{side}.asset", CrustImport.Crystal()).updateWhenOffscreen = true;
                return holder;
            }
            arms.Left = Side("L"); arms.Right = Side("R");
            var shell = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Shell12/Shell12.prefab")); shell.name = "ShellInHand"; shell.transform.SetParent(go.transform, false); shell.SetActive(false); arms.Shell = shell.transform;
        }

        /// <summary>The quality reference: the P12 held up in the finished dockyard, against the light.</summary>
        static void BuildHero()
        {
            var scene = EditorSceneManager.OpenScene(DrydockScene.Path); foreach (var root in scene.GetRootGameObjects()) if (root.name is "Player" or "PlayerCamera" or "Match" || root.GetComponentInChildren<Camera>(true) != null) UnityEngine.Object.DestroyImmediate(root);
            foreach (var old in UnityEngine.Object.FindObjectsByType<Brassfall.Core.CaptureViewpoint>()) UnityEngine.Object.DestroyImmediate(old.gameObject);
            const string path = "Assets/Brassfall/Settings/Look_HeroFocus.asset"; AssetDatabase.DeleteAsset(path); var look = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(look, path);
            var dof = look.Add<DepthOfField>(false); dof.name = "DepthOfField"; AssetDatabase.AddObjectToAsset(dof, look); dof.focusMode.Override(DepthOfFieldMode.Manual); dof.nearFocusStart.Override(0f); dof.nearFocusEnd.Override(0.08f); dof.farFocusStart.Override(1.6f); dof.farFocusEnd.Override(30f); EditorUtility.SetDirty(look);
            var focus = new GameObject("HeroFocus").AddComponent<Volume>(); focus.isGlobal = true; focus.priority = 5f; focus.sharedProfile = look; var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "VarrowP12/VarrowP12.prefab");
            // The sun travels along yaw 24, so looking along about 174 puts it ahead and to the right.
            foreach (var (label, x, z, yaw) in new[] { ("west", -30f, 9f, 172f), ("quay", 9f, -11f, 168f), ("east", 33f, 13f, 200f), ("ship", -22f, 10.5f, 150f) })
            {
                var turn = Quaternion.Euler(0f, yaw, 0f); var at = new Vector3(x, 1.6f, z); var gun = (GameObject)PrefabUtility.InstantiatePrefab(prefab); gun.name = "Hero_" + label; gun.transform.SetPositionAndRotation(at, turn);
                RenderSetup.Viewpoint(label, at + turn * new Vector3(-0.17f, 0.21f, -0.42f), at + turn * new Vector3(0f, 0.045f, 0.16f), 50f);
            }
            EditorSceneManager.SaveScene(scene, "Assets/Brassfall/Maps/HeroShot.unity", true);
        }
    }
}
