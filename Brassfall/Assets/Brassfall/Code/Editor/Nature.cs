using System.Collections.Generic;
using System.Linq;
using Brassfall.Sim;
using Brassfall.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Brassfall.Editor
{
    /// <summary>Trees, ground plants and rocks from scans. Trees are placed one by one with a far version; grass and ferns are merged into patches.</summary>
    public static class Nature
    {
        /// <summary>A tree or shrub. Only the trunk is solid, so leaves never stop a player or a bullet. Trunk 0: nothing is solid.</summary>
        public static GameObject Plant(string id, Vector3 at, float yaw, float scale, Transform parent, Mason m, float trunk, string only = null)
        {
            var g = Kit.Prop(id, at, yaw, scale, parent, only);
            foreach (var c in g.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            foreach (var s in g.GetComponentsInChildren<Surface>()) Object.DestroyImmediate(s);
            Detail(g);
            if (trunk > 0f) m.Solid(at + Vector3.up * 2f, new Vector3(trunk * scale, 4f, trunk * scale), Quaternion.Euler(0f, yaw, 0f), SurfaceKind.Wood);
            return g;
        }

        /// <summary>The near version while it fills an eighth of the screen, the far one beyond, and nothing when it is a speck.</summary>
        static void Detail(GameObject g)
        {
            var all = g.GetComponentsInChildren<MeshRenderer>(); var near = all.Where(r => !r.name.EndsWith("_LOD1")).ToArray(); var far = all.Where(r => r.name.EndsWith("_LOD1")).ToArray(); if (far.Length == 0) return;
            foreach (var old in g.GetComponentsInChildren<LODGroup>()) Object.DestroyImmediate(old);
            var group = g.transform.GetChild(0).gameObject.AddComponent<LODGroup>(); group.SetLODs(new[] { new LOD(0.32f, near), new LOD(0.012f, far) }); group.RecalculateBounds();
        }

        /// <summary>A scanned rock. It is as solid as it looks.</summary>
        public static GameObject Stone(string id, Vector3 at, float yaw, float scale, Transform parent, string only = null) { var g = Kit.Prop(id, at, yaw, scale, parent, only); foreach (var s in g.GetComponentsInChildren<Surface>()) s.Kind = SurfaceKind.Concrete; Detail(g); return g; }

        sealed class Kind { public readonly List<(Mesh mesh, Matrix4x4 at)> Parts = new(); public Material Material; }
        static readonly Dictionary<string, Kind> kinds = new(); static readonly Dictionary<(string, int, int), List<CombineInstance>> patches = new();

        /// <summary>One clump of grass or one fern, walked through, drawn as part of a patch.</summary>
        public static void Clump(string id, string only, Vector3 at, float yaw, float scale)
        {
            if (!kinds.TryGetValue(only, out var k))
            {
                kinds[only] = k = new Kind(); var proto = Kit.Prop(id, Vector3.zero, 0f, 1f, null, only);
                foreach (var r in proto.GetComponentsInChildren<MeshRenderer>().Where(r => !r.name.EndsWith("_LOD1"))) { k.Parts.Add((r.GetComponent<MeshFilter>().sharedMesh, r.transform.localToWorldMatrix)); k.Material = r.sharedMaterial; }
                Object.DestroyImmediate(proto);
            }
            var key = (only, Mathf.FloorToInt(at.x / 16f), Mathf.FloorToInt(at.z / 16f)); if (!patches.TryGetValue(key, out var list)) patches[key] = list = new List<CombineInstance>();
            foreach (var (mesh, local) in k.Parts) list.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(at, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale) * local });
        }

        /// <summary>Writes the patches beside the scene.</summary>
        public static void Finish(string map)
        {
            string path = $"Assets/Brassfall/Maps/{map}_Cover.asset"; AssetDatabase.DeleteAsset(path); if (patches.Count == 0) return; var root = new GameObject("Cover").transform; bool first = true;
            foreach (var (key, list) in patches.OrderBy(p => p.Key))
            {
                var mesh = new Mesh { name = $"{key.Item1}_{key.Item2}_{key.Item3}", indexFormat = IndexFormat.UInt32 }; mesh.CombineMeshes(list.ToArray(), true, true);
                if (first) AssetDatabase.CreateAsset(mesh, path); else AssetDatabase.AddObjectToAsset(mesh, path); first = false;
                var g = new GameObject(mesh.name); g.transform.SetParent(root, false); g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = kinds[key.Item1].Material; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveGI = ReceiveGI.LightProbes; g.isStatic = true;
            }
            patches.Clear(); kinds.Clear();
        }
    }
}
