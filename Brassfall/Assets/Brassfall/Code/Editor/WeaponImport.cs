using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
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
            t.maxTextureSize = 4096; t.streamingMipmaps = true; t.anisoLevel = 8; t.mipmapEnabled = true; t.textureCompression = TextureImporterCompression.CompressedHQ;
            if (assetPath.EndsWith("_Normal.png")) t.textureType = TextureImporterType.NormalMap;
            else { t.sRGBTexture = assetPath.EndsWith("_BaseColor.png"); t.alphaSource = TextureImporterAlphaSource.FromInput; t.alphaIsTransparency = false; }
        }
        void OnPreprocessModel()
        {
            if (!assetPath.Contains("/Art/Weapons/")) return;
            var m = (ModelImporter)assetImporter;
            m.materialImportMode = ModelImporterMaterialImportMode.None; m.importNormals = ModelImporterNormals.Import; m.importTangents = ModelImporterTangents.CalculateMikk; m.importAnimation = false; m.isReadable = false;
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
                RangeScene.Build();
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
            var go = new GameObject(weapon); var inner = (GameObject)PrefabUtility.InstantiatePrefab(model); inner.name = "Model"; inner.transform.SetParent(go.transform, false); inner.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * inner.transform.localRotation;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
                r.sharedMaterials = Enumerable.Repeat(WeaponMaterial(weapon, r.name.EndsWith("_B") ? "B" : "A"), r.sharedMaterials.Length).ToArray();
            var b = go.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((x, y) => { x.Encapsulate(y); return x; });
            Debug.Log($"WEAPON_OK {weapon} size={b.size:F3} centre={b.center:F3} parts={string.Join(",", go.GetComponentsInChildren<MeshRenderer>().Select(r => r.name))}");
            AddArms(go, weapon);
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, dir + weapon + ".prefab");
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        /// <summary>Adds the matching gloved arms if they were built for this weapon.</summary>
        static void AddArms(GameObject go, string weapon)
        {
            string dir = Art + weapon + "/";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(dir + weapon + "_ArmL.fbx") == null) return;
            var arms = go.AddComponent<Brassfall.Characters.WeaponArms>();
            Transform Side(string side)
            {
                string name = weapon + "_Arm" + side; var holder = new GameObject("Arm" + side).transform; holder.SetParent(go.transform, false);
                var a = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(dir + name + ".fbx")); a.transform.SetParent(holder, false); a.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * a.transform.localRotation;
                foreach (var r in a.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    r.updateWhenOffscreen = true; r.quality = SkinQuality.Bone4; string set = r.name.StartsWith("Glove") ? "Glove" : "Sleeve";
                    r.sharedMaterials = Enumerable.Repeat(WeaponMaterial(weapon, set, name), r.sharedMaterials.Length).ToArray();
                    Debug.Log($"ARM_OK {name} {r.name} bones={r.bones.Length} centre={r.bounds.center:F3} size={r.bounds.size:F3}");
                }
                return holder;
            }
            arms.Left = Side("L"); arms.Right = Side("R");
            var shell = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Shell12/Shell12.prefab")); shell.name = "ShellInHand"; shell.transform.SetParent(go.transform, false); shell.SetActive(false); arms.Shell = shell.transform;
        }

        static void BuildHero()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var look = RenderSetup.CreateLook("Hero", new Vector3(11f, -150f, 0f), 100000f, 5900f, 10.7f, 320f);
            var dof = look.Add<DepthOfField>(false); dof.name = "DepthOfField"; AssetDatabase.AddObjectToAsset(dof, look);
            dof.focusMode.Override(DepthOfFieldMode.Manual); dof.nearFocusStart.Override(0f); dof.nearFocusEnd.Override(0.08f); dof.farFocusStart.Override(1.1f); dof.farFocusEnd.Override(9f); EditorUtility.SetDirty(look);
            RenderSetup.Shape(PrimitiveType.Plane, "Ground", Vector3.zero, Vector3.one * 40f, Surfaces.Get("asphalt_02", 3f));
            var wall = Surfaces.Get("concrete_block_wall", 2f); var sheet = Surfaces.Get("box_profile_metal_sheet", 2f); var plate = Surfaces.Get("blue_metal_plate", 2f);
            RenderSetup.Shape(PrimitiveType.Cube, "YardWall", new Vector3(6f, 1.6f, 24f), new Vector3(46f, 3.2f, 0.4f), wall);
            RenderSetup.Shape(PrimitiveType.Cube, "SideWall", new Vector3(9f, 1.6f, 6f), new Vector3(0.4f, 3.2f, 36f), wall);
            RenderSetup.Shape(PrimitiveType.Cube, "ContainerA", new Vector3(4.6f, 1.3f, 13f), new Vector3(2.44f, 2.6f, 6.1f), plate);
            RenderSetup.Shape(PrimitiveType.Cube, "ContainerB", new Vector3(-5.4f, 1.3f, 17f), new Vector3(6.1f, 2.6f, 2.44f), sheet);
            RenderSetup.Shape(PrimitiveType.Cube, "ContainerC", new Vector3(-5f, 3.9f, 17.1f), new Vector3(6.1f, 2.6f, 2.44f), plate);
            RenderSetup.Shape(PrimitiveType.Cube, "Barrier", new Vector3(1.2f, 0.45f, 9f), new Vector3(3f, 0.9f, 0.5f), wall);
            var gun = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Art + "VarrowP12/VarrowP12.prefab"));
            gun.transform.position = new Vector3(0f, 1.6f, 0f);
            RenderSetup.Viewpoint("side", new Vector3(-0.95f, 1.72f, 0.06f), new Vector3(0f, 1.6f, 0.05f), 40f);
            RenderSetup.Viewpoint("firstperson", new Vector3(-0.17f, 1.81f, -0.42f), new Vector3(0f, 1.62f, 0.16f), 50f);
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), "Assets/Brassfall/Maps/HeroShot.unity");
        }
    }
}
