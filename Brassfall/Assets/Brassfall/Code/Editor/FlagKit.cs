using System.IO; using Brassfall.Modes; using UnityEditor; using UnityEngine; using UnityEngine.Rendering;
namespace Brassfall.Editor
{
    /// <summary>Makes the two flags of Colours: woven cloth with an own emblem, a steel pole and a heavy stand.</summary>
    public static class FlagKit
    {
        const string Dir = "Assets/Brassfall/Art/Flags/"; const int W = 2048, H = 1280;
        public static void Build()
        {
            Directory.CreateDirectory(Dir); Directory.CreateDirectory("Assets/Brassfall/Resources"); string weave = Weave();
            for (int t = 0; t < 2; t++)
            {
                string name = t == 0 ? "Stillwater" : "Ferrymen", path = Dir + name + ".png"; File.WriteAllBytes(path, Picture(t)); AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate); var ti = (TextureImporter)AssetImporter.GetAtPath(path); ti.maxTextureSize = 2048; ti.anisoLevel = 8; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport();
                string mp = Dir + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(mp); if (m == null) { m = new Material(Shader.Find("HDRP/Lit")); AssetDatabase.CreateAsset(m, mp); }
                m.SetTexture("_BaseColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path)); m.SetColor("_BaseColor", Color.white); m.SetTexture("_NormalMap", AssetDatabase.LoadAssetAtPath<Texture2D>(weave)); m.SetFloat("_NormalScale", 0.8f); m.SetFloat("_Smoothness", 0.18f); m.SetFloat("_Metallic", 0f); m.SetFloat("_DoubleSidedEnable", 1f); m.SetFloat("_DoubleSidedNormalMode", 0f); m.doubleSidedGI = true; m.SetFloat("_CullMode", (float)CullMode.Off); UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(m); EditorUtility.SetDirty(m);
                Prefab(name, m);
            }
            AssetDatabase.SaveAssets(); Debug.Log("FLAGS_OK");
        }

        static void Prefab(string name, Material cloth)
        {
            var root = new GameObject("Flag" + name); var steel = RenderSetup.Lit("FlagSteel", new Color(0.46f, 0.47f, 0.48f), 1f, 0.58f); var iron = RenderSetup.Lit("FlagStand", new Color(0.10f, 0.105f, 0.11f), 0.6f, 0.38f);
            GameObject Round(string n, Transform p, float radius, float from, float to, Material m) { var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.DestroyImmediate(g.GetComponent<Collider>()); g.name = n; g.transform.SetParent(p, false); g.transform.localPosition = Vector3.up * ((from + to) * 0.5f); g.transform.localScale = new Vector3(radius * 2f, (to - from) * 0.5f, radius * 2f); g.GetComponent<Renderer>().sharedMaterial = m; return g; }
            var stand = new GameObject("Stand").transform; stand.SetParent(root.transform, false); Round("Plate", stand, 0.36f, 0f, 0.035f, iron); Round("Rim", stand, 0.25f, 0.035f, 0.075f, iron); Round("Socket", stand, 0.05f, 0.075f, 0.34f, iron); Round("Collar", stand, 0.062f, 0.31f, 0.35f, steel);
            Round("Pole", root.transform, 0.019f, 0.05f, 2.62f, steel); var knob = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.DestroyImmediate(knob.GetComponent<Collider>()); knob.name = "Knob"; knob.transform.SetParent(root.transform, false); knob.transform.localPosition = Vector3.up * 2.65f; knob.transform.localScale = Vector3.one * 0.075f; knob.GetComponent<Renderer>().sharedMaterial = steel;
            string mp = Dir + "Cloth.asset"; var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(mp); if (mesh == null) { mesh = FlagCloth.Flat(); AssetDatabase.CreateAsset(mesh, mp); }
            var c = new GameObject("Cloth"); c.transform.SetParent(root.transform, false); c.transform.localPosition = new Vector3(0.018f, 2.56f, 0f); var f = c.AddComponent<MeshFilter>(); f.sharedMesh = mesh; c.AddComponent<MeshRenderer>().sharedMaterial = cloth; var w = root.AddComponent<FlagCloth>(); w.Cloth = f; w.Stand = stand;
            PrefabUtility.SaveAsPrefabAsset(root, $"Assets/Brassfall/Resources/Flag{name}.prefab"); Object.DestroyImmediate(root);
        }

        /// <summary>Woven threads as a normal map with soft creases.</summary>
        static string Weave()
        {
            const int n = 1024; var h = new float[n * n]; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { bool over = (x / 8 + y / 8) % 2 == 0; float a = Mathf.Sin((x % 8 + 0.5f) / 8f * Mathf.PI), b = Mathf.Sin((y % 8 + 0.5f) / 8f * Mathf.PI); float u = x / (float)n, v = y / (float)n; h[y * n + x] = (over ? a : b) * 0.75f + (Mathf.PerlinNoise(u * 5f + v * 2f, v * 3f) + Mathf.PerlinNoise(u * 11f, v * 9f + 4f) * 0.5f) * 26f; }
            var c = new Color32[n * n]; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float dx = h[y * n + Mathf.Min(x + 1, n - 1)] - h[y * n + Mathf.Max(x - 1, 0)], dy = h[Mathf.Min(y + 1, n - 1) * n + x] - h[Mathf.Max(y - 1, 0) * n + x]; var v = new Vector3(-dx, -dy, 2.4f).normalized; c[y * n + x] = new Color32((byte)((v.x * 0.5f + 0.5f) * 255f), (byte)((v.y * 0.5f + 0.5f) * 255f), (byte)((v.z * 0.5f + 0.5f) * 255f), 255); }
            string p = Dir + "Weave.png"; var t = new Texture2D(n, n, TextureFormat.RGBA32, false, true); t.SetPixels32(c); File.WriteAllBytes(p, t.EncodeToPNG()); Object.DestroyImmediate(t); AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate); var ti = (TextureImporter)AssetImporter.GetAtPath(p); ti.textureType = TextureImporterType.NormalMap; ti.anisoLevel = 8; ti.SaveAndReimport(); return p;
        }

        /// <summary>Stillwater: three quiet waves under a pale sun. Ferrymen: a long pole across a lantern.</summary>
        static byte[] Picture(int team)
        {
            var px = new Color32[W * H]; Color field = team == 0 ? new Color(0.085f, 0.235f, 0.375f) : new Color(0.60f, 0.205f, 0.055f), mark = team == 0 ? new Color(0.80f, 0.84f, 0.82f) : new Color(0.86f, 0.78f, 0.58f), hem = field * 0.55f; const float Edge = 0.0035f;
            float Fill(float d) => Mathf.Clamp01(0.5f - d / Edge);
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                float u = (x + 0.5f) / H - W / (float)H * 0.5f, v = (y + 0.5f) / H - 0.5f, m;
                if (team == 0) { m = Fill(new Vector2(u, v - 0.13f).magnitude - 0.13f); for (int k = 0; k < 3; k++) { float line = -0.075f - k * 0.095f + Mathf.Sin(u * 14f + k * 1.1f) * 0.020f; m = Mathf.Max(m * (k == 0 ? Fill(line + 0.036f - v) : 1f), Fill(Mathf.Max(Mathf.Abs(v - line) - 0.017f, Mathf.Abs(u) - 0.40f + k * 0.07f))); } }
                else { float diamond = (Mathf.Abs(u) * 1.25f + Mathf.Abs(v)) - 0.31f; m = Mathf.Max(Fill(Mathf.Abs(diamond + 0.03f) - 0.022f), Fill(new Vector2(u, v).magnitude - 0.085f)); float across = Mathf.Abs(u * 0.5f - v * 0.866f) - 0.017f, along = Mathf.Abs(u * 0.866f + v * 0.5f) - 0.50f; m = Mathf.Max(m * (1f - Fill(across - 0.022f)), Fill(Mathf.Max(across, along))); }
                float side = Mathf.Min(Mathf.Min(x, W - 1 - x), Mathf.Min(y, H - 1 - y)) / (float)H, grime = Mathf.PerlinNoise(x * 0.0021f + team * 9f, y * 0.0024f) * 0.6f + Mathf.PerlinNoise(x * 0.011f, y * 0.013f + team * 5f) * 0.4f, thread = ((x / 2 + y / 2) % 2 == 0 ? 0.97f : 1.03f) * (0.985f + 0.03f * Mathf.PerlinNoise(x * 0.9f, y * 0.02f));
                var c = Color.Lerp(field, mark * Mathf.Lerp(0.86f, 1f, grime), m * Mathf.Lerp(0.90f, 1f, Mathf.PerlinNoise(x * 0.06f, y * 0.06f))); if (side < 0.022f) c = Color.Lerp(c, hem, 0.75f); if (Mathf.Abs(side - 0.022f) < 0.0016f && (x + y) / 9 % 2 == 0) c = Color.Lerp(c, mark, 0.45f);
                c = Color.Lerp(c, new Color(0.20f, 0.17f, 0.13f), Mathf.Clamp01((0.50f - grime) * 1.5f) * 0.42f + Mathf.Clamp01(0.20f - y / (float)H) * 1.1f * grime) * thread; c.a = 1f; px[y * W + x] = c;
            }
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false); t.SetPixels32(px); var b = t.EncodeToPNG(); Object.DestroyImmediate(t); return b;
        }
    }
}
