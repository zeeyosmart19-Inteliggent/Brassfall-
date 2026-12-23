using System.IO;
using System.Linq;
using Brassfall.Characters;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Brassfall.Editor
{
    /// <summary>Import rules and materials for decals and effect sprites, and the effects object every playable scene needs.</summary>
    public sealed class Fx : AssetPostprocessor
    {
        const string Dir = "Assets/Brassfall/Art/Environment/Decals/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Dir)) return;
            var t = (TextureImporter)assetImporter; bool fx = assetPath.Contains("/fx_"), normal = assetPath.EndsWith("_Normal.png");
            t.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; t.sRGBTexture = assetPath.EndsWith("_BaseColor.png"); t.wrapMode = TextureWrapMode.Clamp; t.mipmapEnabled = true; t.anisoLevel = 8; t.alphaIsTransparency = assetPath.EndsWith("_BaseColor.png"); t.maxTextureSize = 2048; t.textureCompression = fx ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
        }

        public static Material DecalMaterial(string name)
        {
            string path = Dir + "M_" + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("HDRP/Decal")); AssetDatabase.CreateAsset(m, path); }
            Texture2D Map(string k) => AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + name + "_" + k + ".png"); var n = Map("Normal");
            m.SetTexture("_BaseColorMap", Map("BaseColor") ?? throw new FileNotFoundException(name)); m.SetTexture("_MaskMap", Map("Mask")); m.SetTexture("_NormalMap", n);
            m.SetFloat("_DecalBlend", 1f); m.SetFloat("_NormalBlendSrc", 1f); m.SetFloat("_MaskBlendSrc", 1f); m.SetFloat("_AffectAlbedo", 1f); m.SetFloat("_AffectNormal", n != null ? 1f : 0f); m.SetFloat("_AffectMetal", name.Contains("metal") ? 1f : 0f); m.SetFloat("_AffectAO", 0f); m.SetFloat("_AffectSmoothness", 1f); m.enableInstancing = true;
            HDMaterial.ValidateMaterial(m); EditorUtility.SetDirty(m); return m;
        }

        static Material Sprite(string name, string texture, float glow, float soft)
        {
            string path = Dir + "M_" + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(Shader.Find("Brassfall/Particle")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + texture + ".png") ?? throw new FileNotFoundException(texture)); m.SetFloat("_Glow", glow); m.SetFloat("_Soft", soft); EditorUtility.SetDirty(m); return m;
        }

        static Mesh Shard()
        {
            const string path = Dir + "Shard.asset"; var m = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (m != null) return m;
            Vector3[] p = { new(-0.5f, -0.3f, -0.4f), new(0.45f, -0.4f, -0.3f), new(0.1f, -0.35f, 0.55f), new(0.05f, 0.5f, 0.05f), new(-0.3f, 0.2f, 0.4f) }; int[] f = { 0, 1, 2, 0, 3, 1, 1, 3, 2, 0, 2, 4, 0, 4, 3, 2, 3, 4 };
            m = new Mesh { vertices = f.Select(i => p[i]).ToArray(), triangles = Enumerable.Range(0, f.Length).ToArray() }; m.RecalculateNormals(); m.RecalculateBounds(); AssetDatabase.CreateAsset(m, path); return m;
        }

        public static CombatEffects Create()
        {
            var e = new GameObject("CombatEffects").AddComponent<CombatEffects>(); Material[] Set(string n) => Enumerable.Range(0, 3).Select(i => DecalMaterial(n + "_" + i)).ToArray();
            e.Smoke = Sprite("fx_smoke", "fx_smoke", 0f, 0.3f); e.Flash = Sprite("fx_flash", "fx_flash", 1f, 0.05f); e.Streak = Sprite("fx_streak", "fx_streak", 1f, 0.01f);
            e.Chip = RenderSetup.Lit("ConcreteChip", new Color(0.33f, 0.32f, 0.30f), 0f, 0.1f); e.WoodChip = RenderSetup.Lit("WoodChip", new Color(0.36f, 0.24f, 0.13f), 0f, 0.15f); e.ChipMesh = Shard();
            e.ConcreteHoles = Set("hole_concrete"); e.MetalHoles = Set("hole_metal"); e.WoodHoles = Set("hole_wood"); e.BloodMarks = Set("blood"); e.Casing = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Brassfall/Art/Weapons/Shell12/Shell12.prefab");
            e.Sun = Object.FindObjectsByType<Light>().FirstOrDefault(l => l.type == LightType.Directional); return e;
        }
    }
}
