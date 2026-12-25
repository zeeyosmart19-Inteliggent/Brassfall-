using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Brassfall.Editor
{
    public sealed class SurfaceTextureRules : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/Art/Environment/")) return;
            var t = (TextureImporter)assetImporter;
            t.maxTextureSize = 4096; t.streamingMipmaps = !assetPath.Contains("/Surfaces/");   // streaming cannot see world-space mapping and would pick blurry levels
            t.anisoLevel = 12; t.textureCompression = TextureImporterCompression.CompressedHQ; t.wrapMode = TextureWrapMode.Repeat;
            // Leaves are cut out of their pictures. Without this they thin away in the distance.
            if (assetPath.Contains("/Props/nat_") && assetPath.Contains("_BaseColor.")) { t.alphaIsTransparency = true; t.mipMapsPreserveCoverage = true; t.alphaTestReferenceValue = 0.4f; t.wrapMode = TextureWrapMode.Clamp; }
            if (assetPath.Contains("_Normal.")) t.textureType = TextureImporterType.NormalMap;
            else { t.sRGBTexture = assetPath.Contains("_BaseColor."); t.alphaSource = TextureImporterAlphaSource.FromInput; }
        }
    }

    public static class Surfaces
    {
        /// <summary>Keeps every wall and floor scan at its full 4K in memory.</summary>
        public static void Sharpen()
        {
            int n = 0; AssetDatabase.StartAssetEditing(); try { foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { Dir.TrimEnd('/') })) { var t = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(g)); if (!t.streamingMipmaps) continue; t.streamingMipmaps = false; t.SaveAndReimport(); n++; } } finally { AssetDatabase.StopAssetEditing(); }
            Debug.Log("SHARPEN_OK " + n); Batch.Exit(0);
        }

        const string Dir = "Assets/Brassfall/Art/Environment/Surfaces/";

        /// <summary>The same scan covered with paint: colour hides the metal.</summary>
        public static Material Painted(string id, float metres, Color paint, string variant) { var m = Get(id, metres, paint, 0.85f, variant); m.SetFloat("_MetallicRemapMax", 0.05f); m.SetFloat("_SmoothnessRemapMin", 0.34f); EditorUtility.SetDirty(m); return m; }
        /// <summary>The same scan with shallower relief, for sawn or worn faces.</summary>
        public static Material Flat(Material m, float relief) { m.SetFloat("_NormalScale", relief); m.SetFloat("_AORemapMin", 1f - relief); EditorUtility.SetDirty(m); return m; }
        /// <summary>Scanned 4K material mapped in world space, so any block gets the right real-world scale without unwrapping.</summary>
        /// <param name="metres">Real width covered by one repeat of the scan.</param>
        public static Material Get(string id, float metres, Color? tint = null, float smoothMax = 1f, string variant = "")
        {
            string path = Dir + id + "/M_" + id + variant + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("HDRP/Lit")); AssetDatabase.CreateAsset(m, path); }
            Texture2D Load(string kind)
            {
                foreach (var ext in new[] { "png", "jpg" }) { var t = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}{id}/{id}_{kind}.{ext}"); if (t != null) return t; }
                throw new FileNotFoundException(id + " " + kind);
            }
            m.SetTexture("_BaseColorMap", Load("BaseColor")); m.SetTexture("_NormalMap", Load("Normal")); m.SetTexture("_MaskMap", Load("Mask"));
            m.SetColor("_BaseColor", tint ?? Color.white); m.SetFloat("_MetallicRemapMax", 1f); m.SetFloat("_SmoothnessRemapMin", 0f); m.SetFloat("_SmoothnessRemapMax", smoothMax);
            m.SetFloat("_UVBase", 5f);                       // 5 = triplanar
            m.SetFloat("_TexWorldScale", 1f / metres); m.SetFloat("_InvTilingScale", metres); m.enableInstancing = true;
            HDMaterial.ValidateMaterial(m); EditorUtility.SetDirty(m);
            return m;
        }
    }
}
