using System;
using System.IO;
using System.Linq;
using Brassfall.Characters;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Brassfall.Editor
{
    /// <summary>Import rules for sounds: short effects stay ready in memory, music and ambience stream.</summary>
    public sealed class AudioRules : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.Contains("/Brassfall/Audio/")) return; var a = (AudioImporter)assetImporter; bool bed = assetPath.Contains("/music_") || assetPath.Contains("/ambience"), stereo = bed || assetPath.Contains("/sting_") || assetPath.Contains("/own_"); a.forceToMono = !stereo; var s = a.defaultSampleSettings; s.loadType = bed ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad; s.compressionFormat = bed ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM; s.quality = 0.8f; a.defaultSampleSettings = s;
        }
    }

    /// <summary>Builds every gun, grenade and font the game needs from the exported art.</summary>
    public static class GameAssets
    {
        public static void Fonts()
        {
            if (Resources.Load("TMP Settings") == null) { TMPro.TMP_PackageResourceImporter.ImportResources(true, false, false); int frames = 0; Batch.Waiting = () => { AssetDatabase.Refresh(); return ++frames > 5 && Resources.Load("TMP Settings") != null || frames > 400; }; }
            Debug.Log("FONTS_OK " + (Resources.Load("TMP Settings") != null)); Batch.Exit(0);
        }

        public static void Guns()
        {
            int code = 0;
            try
            {
                AssetDatabase.Refresh(); WeaponImport.BuildPrefab("Shell12");
                foreach (var r in GunRig.All.GroupBy(x => x.Model).Select(x => x.First())) { if (!r.Bare && !File.Exists($"Assets/Brassfall/Art/Weapons/{r.Model}/{r.Model}_World.fbx")) { Debug.LogWarning("GUN_MISSING " + r.Model); continue; } WeaponImport.BuildPrefab(r.Model); SoldierImport.WorldGun(r.Model); }
                foreach (var n in new[] { "Frag", "Flash", "Smoke", "Fire", "Stun", "Decoy", "Sensor", "Breach", "Shell", "Charge" }) Small(n); AssetDatabase.SaveAssets(); Debug.Log("GUNS_OK");
            }
            catch (Exception e) { Debug.LogException(e); code = 3; }
            Batch.Exit(code);
        }

        /// <summary>Only the things that are thrown.</summary>
        public static void Throwables() { AssetDatabase.Refresh(); foreach (var n in new[] { "Fire", "Stun", "Decoy", "Sensor", "Breach", "Shell" }) Small(n); AssetDatabase.SaveAssets(); Debug.Log("THROWABLES_OK"); }

        static void Small(string name)
        {
            const string dir = "Assets/Brassfall/Art/Weapons/Throwables/"; var model = AssetDatabase.LoadAssetAtPath<GameObject>(dir + name + ".fbx") ?? throw new FileNotFoundException(name); var g = new GameObject(name); var inner = (GameObject)PrefabUtility.InstantiatePrefab(model); inner.transform.SetParent(g.transform, false);
            foreach (var r in g.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterials = r.sharedMaterials.Select(m => Look(m != null ? m.name : "")).ToArray();
            if (name == "Charge") { var l = new GameObject("Light").AddComponent<Light>(); l.transform.SetParent(g.transform, false); l.transform.localPosition = new Vector3(-0.07f, 0.17f, 0.05f); l.type = LightType.Point; l.gameObject.AddComponent<HDAdditionalLightData>(); l.lightUnit = UnityEngine.Rendering.LightUnit.Lumen; l.intensity = 9000f; l.range = 5f; l.color = new Color(1f, 0.12f, 0.06f); l.enabled = false; }
            PrefabUtility.SaveAsPrefabAsset(g, dir + name + ".prefab"); UnityEngine.Object.DestroyImmediate(g);
        }
        static Material Look(string n) => n switch { "Olive" => RenderSetup.Lit("GrenadeOlive", new Color(0.13f, 0.15f, 0.08f), 0f, 0.42f), "Red" => RenderSetup.Lit("GrenadeRed", new Color(0.42f, 0.05f, 0.03f), 0f, 0.45f), "Yellow" => RenderSetup.Lit("GrenadeYellow", new Color(0.72f, 0.50f, 0.05f), 0f, 0.45f), "Slate" => RenderSetup.Lit("GrenadeSlate", new Color(0.17f, 0.18f, 0.19f), 0.4f, 0.5f), "Black" => RenderSetup.Lit("GrenadeBlack", new Color(0.03f, 0.03f, 0.03f), 0f, 0.4f), "White" => RenderSetup.Lit("GrenadeWhite", new Color(0.66f, 0.66f, 0.62f), 0f, 0.4f), "Tan" => RenderSetup.Lit("ChargeTan", new Color(0.44f, 0.35f, 0.22f), 0f, 0.35f), _ => RenderSetup.Lit("GrenadeSteel", new Color(0.52f, 0.52f, 0.5f), 1f, 0.62f) };
    }
}
