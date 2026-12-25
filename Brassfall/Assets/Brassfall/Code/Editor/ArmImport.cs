using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace Brassfall.Editor
{
    /// <summary>The arms are built as one hand with fingers. This gives them a forearm of its own, so that the wrist can bend: the sleeve and the cuff of the glove follow it.</summary>
    public sealed class ArmImport : AssetPostprocessor
    {
        const string Dir = "Assets/Brassfall/Art/Weapons/";

        void OnPostprocessModel(GameObject g)
        {
            if (!assetPath.StartsWith(Dir) || !assetPath.EndsWith("_ArmL.fbx") && !assetPath.EndsWith("_ArmR.fbx")) return;
            var skins = g.GetComponentsInChildren<SkinnedMeshRenderer>(); var sleeve = skins.First(r => r.name.StartsWith("Sleeve")); var hand = sleeve.bones.First(b => b.name == "Hand"); var wrist = hand.position;
            // Places in the pose the arm was built in.
            Matrix4x4 Built(SkinnedMeshRenderer r) => hand.localToWorldMatrix * r.sharedMesh.bindposes[Array.IndexOf(r.bones, hand)];
            var at = Built(sleeve); var sum = Vector3.zero; foreach (var v in sleeve.sharedMesh.vertices) { var p = at.MultiplyPoint3x4(v) - wrist; sum += p * p.magnitude; } var way = sum.normalized;
            var fore = new GameObject("Fore").transform; fore.SetParent(hand.parent, false); fore.SetPositionAndRotation(wrist, Quaternion.LookRotation(way, Mathf.Abs(way.y) > 0.9f ? Vector3.forward : Vector3.up));
            foreach (var r in skins)
            {
                var m = r.sharedMesh; var built = Built(r); int from = Array.IndexOf(r.bones, hand), to = r.bones.Length; var v = m.vertices; var old = m.GetAllBoneWeights(); var many = m.GetBonesPerVertex(); var count = new byte[many.Length]; var all = new List<BoneWeight1>(old.Length * 2); var here = new List<BoneWeight1>(); int o = 0;
                for (int i = 0; i < many.Length; i++)
                {
                    // The part that the hand held is divided between the hand and the forearm.
                    float share = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.012f, 0.050f, Vector3.Dot(built.MultiplyPoint3x4(v[i]) - wrist, way))); here.Clear();
                    for (int k = 0; k < many[i]; k++, o++) { var x = old[o]; if (x.boneIndex != from || share <= 0f) { here.Add(x); continue; } if (share < 0.999f) here.Add(new BoneWeight1 { boneIndex = from, weight = x.weight * (1f - share) }); here.Add(new BoneWeight1 { boneIndex = to, weight = x.weight * share }); }
                    here.Sort((a, b) => b.weight.CompareTo(a.weight)); if (here.Count > 4) here.RemoveRange(4, here.Count - 4); float whole = here.Sum(x => x.weight); foreach (var x in here) all.Add(new BoneWeight1 { boneIndex = x.boneIndex, weight = x.weight / whole }); count[i] = (byte)here.Count;
                }
                m.bindposes = m.bindposes.Append(fore.worldToLocalMatrix * built).ToArray(); r.bones = r.bones.Append(fore).ToArray(); using var counts = new NativeArray<byte>(count, Allocator.Temp); using var weights = new NativeArray<BoneWeight1>(all.ToArray(), Allocator.Temp); m.SetBoneWeights(counts, weights);
            }
        }

        /// <summary>Imports all first-person arms again. Batch: ArmImport.Run</summary>
        public static void Run()
        {
            foreach (var g in Brassfall.Characters.GunRig.All.Where(x => x.Arms == null).GroupBy(x => x.Model).Select(x => x.First())) foreach (var side in new[] { "L", "R" })
            {
                string p = $"{Dir}{g.Model}/{g.Model}_Arm{side}.fbx"; AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate); var a = AssetDatabase.LoadAssetAtPath<GameObject>(p); var fore = a != null ? a.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Fore") : null;
                Debug.Log($"FOREARM {g.Model} {side} {(fore == null ? "MISSING" : "ok " + string.Join(" ", a.GetComponentsInChildren<SkinnedMeshRenderer>().Select(r => $"{r.name} {r.sharedMesh.boneWeights.Count(w => w.boneIndex0 == r.bones.Length - 1 || w.boneIndex1 == r.bones.Length - 1 && w.weight1 > 0f)}/{r.sharedMesh.vertexCount}")))}");
            }
            Batch.Exit(0);
        }
    }
}
