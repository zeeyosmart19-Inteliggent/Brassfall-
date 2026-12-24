using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Brassfall.Characters;
using Brassfall.Sim;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Brassfall.Editor
{
    /// <summary>Builds the Crusted: the body of a soldier with the salt skin, and the crystals of every kind grown onto its bones.</summary>
    public static class CrustImport
    {
        const string Dir = "Assets/Brassfall/Art/Characters/Crusted/";

        static Material Skin(string set)
        {
            string path = Dir + set + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(Shader.Find("HDRP/Lit")); AssetDatabase.CreateAsset(m, path); }
            Texture2D T(string k) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}{set}_{k}.png") ?? throw new FileNotFoundException(set + k); m.SetTexture("_BaseColorMap", T("BaseColor")); m.SetTexture("_NormalMap", T("Normal")); m.SetTexture("_MaskMap", T("Mask")); m.SetColor("_BaseColor", Color.white); m.SetFloat("_NormalScale", 1f); m.SetFloat("_MetallicRemapMax", 1f); m.SetFloat("_SmoothnessRemapMin", 0f); m.SetFloat("_SmoothnessRemapMax", 1f); HDMaterial.ValidateMaterial(m); EditorUtility.SetDirty(m); return m;
        }

        /// <summary>Makes one skinned mesh out of all crystals of a kind. The file names the bone of each cluster. The crystals are laid onto the skin the way they were grown, and it is measured whether they really touch it.</summary>
        public static SkinnedMeshRenderer Grow(GameObject file, string kind, Transform root, SkinnedMeshRenderer[] skins, Func<string, string> rename, string save, Material look)
        {
            var parts = file.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name.StartsWith(kind + "__")).ToArray(); if (parts.Length == 0) throw new InvalidOperationException("No crystals for " + kind);
            var skin = skins[0]; var near = skins.SelectMany(s => s.sharedMesh.vertices).ToArray(); var there = (root.worldToLocalMatrix * skin.transform.localToWorldMatrix).inverse; float best = float.MaxValue; bool world = false;
            Matrix4x4 Lay(MeshFilter f, bool w) => w ? there * (file.transform.worldToLocalMatrix * f.transform.localToWorldMatrix) : Matrix4x4.identity;
            // A body is nearly the same on both sides, so the distance to the skin alone would not notice a mirrored one. The bones do.
            Vector3 Joint(MeshFilter f) { string n = rename(f.name[(kind.Length + 2)..]); var o = skins.First(s => s.bones.Any(b => b.name == n)); return o.sharedMesh.bindposes[Array.FindIndex(o.bones, b => b.name == n)].inverse.GetColumn(3); } var ways = new float[2];
            foreach (bool w in new[] { false, true }) { float sum = 0f; foreach (var f in parts) sum += (Lay(f, w).MultiplyPoint3x4(f.sharedMesh.bounds.center) - Joint(f)).magnitude; ways[w ? 1 : 0] = sum / parts.Length; if (sum / parts.Length < best) { best = sum / parts.Length; world = w; } }
            best = 0f; int looked = 0; foreach (var f in parts) { var v = f.sharedMesh.vertices; var lay = Lay(f, world); for (int k = 0; k < 6; k++) { var c = lay.MultiplyPoint3x4(v[k * (v.Length - 1) / 5]); best += near.Min(x => (x - c).magnitude); looked++; } } best /= looked;
            var at = new List<Vector3>(); var normals = new List<Vector3>(); var tangents = new List<Vector4>(); var uv = new List<Vector2>(); var tris = new List<int>(); var weights = new List<BoneWeight>(); var bones = new List<Transform>(); var binds = new List<Matrix4x4>();
            foreach (var f in parts)
            {
                string name = rename(f.name[(kind.Length + 2)..]); var owner = skins.First(s => s.bones.Any(b => b.name == name)); int bone = bones.FindIndex(b => b.name == name); if (bone < 0) { bone = bones.Count; int i = Array.FindIndex(owner.bones, b => b.name == name); bones.Add(owner.bones[i]); binds.Add(owner.sharedMesh.bindposes[i]); }
                var m = f.sharedMesh; var lay = Lay(f, world); int from = at.Count; at.AddRange(m.vertices.Select(lay.MultiplyPoint3x4)); normals.AddRange(m.normals.Select(v => lay.MultiplyVector(v).normalized)); tangents.AddRange(m.tangents.Select(t => { var v = lay.MultiplyVector(t).normalized; return new Vector4(v.x, v.y, v.z, t.w); })); uv.AddRange(m.uv); tris.AddRange(m.triangles.Select(i => i + from)); weights.AddRange(Enumerable.Repeat(new BoneWeight { boneIndex0 = bone, weight0 = 1f }, m.vertexCount));
            }
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(save); bool fresh = mesh == null; if (fresh) mesh = new Mesh(); mesh.Clear(); mesh.indexFormat = at.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16; mesh.SetVertices(at); mesh.SetNormals(normals); mesh.SetTangents(tangents); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0); mesh.boneWeights = weights.ToArray(); mesh.bindposes = binds.ToArray(); mesh.RecalculateBounds(); if (fresh) AssetDatabase.CreateAsset(mesh, save); else EditorUtility.SetDirty(mesh);
            var g = new GameObject("Crystals_" + kind); g.transform.SetParent(skin.transform.parent, false); g.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation); g.transform.localScale = skin.transform.localScale; var r = g.AddComponent<SkinnedMeshRenderer>(); r.sharedMesh = mesh; r.bones = bones.ToArray(); r.rootBone = skin.rootBone; r.sharedMaterial = look; r.quality = SkinQuality.Bone1; r.localBounds = skin.localBounds; r.skinnedMotionVectors = true;
            Debug.Log($"CRYSTALS {kind} {tris.Count / 3} triangles on {bones.Count} bones, {best * 100f:F1} cm from the skin, from the bones {ways[0] * 100f:F0} cm as built and {ways[1] * 100f:F0} cm placed"); if (best > 0.08f) throw new InvalidOperationException($"The crystals of {kind} float {best * 100f:F0} cm away from the body"); return r;
        }

        public static Material Crystal() => Skin("crystal");

        /// <summary>Batch step. Needs the finished soldiers.</summary>
        public static void Build()
        {
            int code = 0; GameObject g = null;
            try
            {
                AssetDatabase.Refresh(); g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(SoldierImport.Dir + "ferrymen.prefab")); PrefabUtility.UnpackPrefabInstance(g, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction); g.name = "Crusted"; var rig = g.GetComponent<SoldierRig>(); if (rig.Gun != null) { UnityEngine.Object.DestroyImmediate(rig.Gun.gameObject); rig.Gun = null; }
                var all = g.GetComponentsInChildren<SkinnedMeshRenderer>(true); foreach (var r in all) r.sharedMaterials = Enumerable.Repeat(Skin("crusted_" + (r.name.StartsWith("Body") ? "Body" : "Gear")), r.sharedMaterials.Length).ToArray();
                var skins = all.Where(r => r.name.Contains("LOD0")).ToArray(); var file = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "crystals.fbx"); var body = g.AddComponent<CrustBody>(); var model = g.transform.Find("Model"); var glass = Crystal();
                body.Crystals = Enum.GetValues(typeof(Crust)).Cast<Crust>().Where(k => k != Crust.None).Select(k => Grow(file, k.ToString(), model, skins, n => n, $"{Dir}Crystals_{k}.asset", glass)).ToArray();
                var group = g.GetComponent<LODGroup>(); var lods = group.GetLODs(); for (int i = 0; i < lods.Length; i++) lods[i].renderers = lods[i].renderers.Concat(body.Crystals).ToArray(); group.SetLODs(lods); body.Show(Crust.None);
                PrefabUtility.SaveAsPrefabAsset(g, "Assets/Brassfall/Resources/Crusted.prefab"); AssetDatabase.SaveAssets(); Debug.Log("CRUSTED_OK");
            }
            catch (Exception e) { Debug.LogException(e); code = 3; }
            if (g != null) UnityEngine.Object.DestroyImmediate(g); Batch.Exit(code);
        }
    }
}
