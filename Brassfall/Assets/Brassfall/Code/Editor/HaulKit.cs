using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Brassfall.Editor
{
    /// <summary>The loaded cart of Convoy and the crate of Recovery, put together from scanned things.</summary>
    public static class HaulKit
    {
        static Bounds Size(GameObject g) => g.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
        /// <summary>A scanned thing, scaled to a length and set down with its middle at a place.</summary>
        static GameObject Put(string id, Transform root, Vector3 at, float yaw, float length)
        {
            var g = Kit.Prop(id, Vector3.zero, yaw, 1f, root); foreach (var r in g.GetComponentsInChildren<MeshRenderer>()) if (r.name.EndsWith("_b") || r.name.Contains("_b_")) UnityEngine.Object.DestroyImmediate(r.gameObject); /* of a pair only the closed one */ var b = Size(g); g.transform.localScale *= length / Mathf.Max(b.size.x, b.size.z); b = Size(g); g.transform.position += at - new Vector3(b.center.x, b.min.y, b.center.z); foreach (var c in g.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c); Debug.Log($"HAUL {id} size {Size(g).size:F2}"); return g;
        }
        static void Loose(GameObject g) { foreach (var t in g.GetComponentsInChildren<Transform>(true)) { t.gameObject.isStatic = false; t.gameObject.layer = 0; } }

        public static void Build()
        {
            int code = 0;
            try
            {
                AssetDatabase.Refresh(); var g = new GameObject("Hauler"); var cart = Put("industrial_storage_cart", g.transform, Vector3.zero, 0f, 1.85f); var b = Size(cart); if (b.size.x > b.size.z) { cart.transform.RotateAround(Vector3.zero, Vector3.up, 90f); b = Size(cart); } float top = Deck(cart, b); Debug.Log($"HAUL deck {top:F2} of {b.size.y:F2}");
                Put("portable_generator", g.transform, new Vector3(0.03f, top, 0.40f), 4f, 0.84f); var box = Put("old_military_crate", g.transform, new Vector3(-0.02f, top, -0.40f), 3f, 0.86f); Put("old_military_crate", g.transform, new Vector3(0.03f, top + Size(box).size.y, -0.38f), -6f, 0.86f); Loose(g); var whole = Size(g); var solid = g.AddComponent<BoxCollider>(); solid.center = whole.center; solid.size = whole.size - new Vector3(0.1f, 0f, 0.1f); g.AddComponent<Brassfall.World.Surface>().Kind = Brassfall.Sim.SurfaceKind.Metal; PrefabUtility.SaveAsPrefabAsset(g, "Assets/Brassfall/Resources/Hauler.prefab"); UnityEngine.Object.DestroyImmediate(g);
                g = new GameObject("Crate"); Put("old_military_crate", g.transform, Vector3.zero, 0f, 0.80f); Loose(g); PrefabUtility.SaveAsPrefabAsset(g, "Assets/Brassfall/Resources/Crate.prefab"); UnityEngine.Object.DestroyImmediate(g); Target(); AssetDatabase.SaveAssets(); Debug.Log("HAUL_OK");
            }
            catch (Exception e) { Debug.LogException(e); code = 3; }
            Batch.Exit(code);
        }
        /// <summary>A plate of steel in the shape of a person, painted, chipped and hung on a hinge.</summary>
        static void Target()
        {
            var g = new GameObject("SteelTarget"); var iron = Kit.Mat("Rust"); var paint = Kit.Mat("White"); var red = Kit.Mat("Red");
            GameObject Part(string n, Transform p, Vector2[] shape, float thick, Vector3 at, Quaternion turn, Material m) { string path = "Assets/Brassfall/Art/Weapons/Throwables/Target" + n + ".asset"; var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path); bool fresh = mesh == null; if (fresh) mesh = new Mesh(); Cut(mesh, shape, thick); if (fresh) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh); var o = new GameObject(n); o.transform.SetParent(p, false); o.transform.localPosition = at; o.transform.localRotation = turn; o.AddComponent<MeshFilter>().sharedMesh = mesh; o.AddComponent<MeshRenderer>().sharedMaterial = m; return o; }
            Vector2[] Box(float w, float h) => new[] { new Vector2(-w, -h), new Vector2(w, -h), new Vector2(w, h), new Vector2(-w, h) }; var flat = Quaternion.Euler(90f, 0f, 0f);
            Part("Foot", g.transform, Box(0.26f, 0.24f), 0.02f, new Vector3(0f, 0.01f, 0f), flat, iron); foreach (int s in new[] { -1, 1 }) Part("Ear" + (s < 0 ? "L" : "R"), g.transform, new[] { new Vector2(-0.05f, 0f), new Vector2(0.05f, 0f), new Vector2(0.03f, 0.12f), new Vector2(-0.03f, 0.12f) }, 0.012f, new Vector3(s * 0.09f, 0.02f, 0f), Quaternion.Euler(0f, 90f, 0f), iron); Part("Pin", g.transform, Box(0.115f, 0.011f), 0.022f, new Vector3(0f, 0.09f, 0f), Quaternion.identity, iron);
            var pivot = new GameObject("Pivot").transform; pivot.SetParent(g.transform, false); pivot.localPosition = new Vector3(0f, 0.09f, 0f); pivot.gameObject.AddComponent<Brassfall.World.SteelTarget>(); Part("Post", pivot, Box(0.03f, 0.36f), 0.03f, new Vector3(0f, 0.34f, -0.022f), Quaternion.identity, iron);
            var body = Part("Plate", pivot, new[] { new Vector2(-0.15f, 0f), new Vector2(0.15f, 0f), new Vector2(0.225f, 0.12f), new Vector2(0.225f, 0.60f), new Vector2(0.16f, 0.72f), new Vector2(0.075f, 0.76f), new Vector2(0.075f, 0.79f), new Vector2(0.095f, 0.83f), new Vector2(0.095f, 0.96f), new Vector2(0.055f, 1.01f), new Vector2(-0.055f, 1.01f), new Vector2(-0.095f, 0.96f), new Vector2(-0.095f, 0.83f), new Vector2(-0.075f, 0.79f), new Vector2(-0.075f, 0.76f), new Vector2(-0.16f, 0.72f), new Vector2(-0.225f, 0.60f), new Vector2(-0.225f, 0.12f) }, 0.012f, new Vector3(0f, 0.62f, 0f), Quaternion.identity, paint);
            var ring = new Vector2[24]; for (int i = 0; i < 24; i++) ring[i] = new Vector2(Mathf.Cos(i / 24f * Mathf.PI * 2f), Mathf.Sin(i / 24f * Mathf.PI * 2f)) * 0.085f; Part("Mark", pivot, ring, 0.002f, new Vector3(0f, 1.04f, 0.0068f), Quaternion.identity, red);
            foreach (var (zone, y, w, h) in new[] { (Brassfall.Sim.HitZone.Chest, 0.38f, 0.44f, 0.74f), (Brassfall.Sim.HitZone.Head, 0.90f, 0.19f, 0.22f) }) { var b = new GameObject(zone.ToString()); b.transform.SetParent(body.transform, false); var c = b.AddComponent<BoxCollider>(); c.center = new Vector3(0f, y, 0f); c.size = new Vector3(w, h, 0.03f); b.AddComponent<Brassfall.World.Surface>().Kind = Brassfall.Sim.SurfaceKind.Metal; b.AddComponent<Brassfall.World.Hitbox>().Zone = zone; }
            PrefabUtility.SaveAsPrefabAsset(g, "Assets/Brassfall/Resources/SteelTarget.prefab"); UnityEngine.Object.DestroyImmediate(g); Debug.Log("TARGET_OK");
        }
        /// <summary>Cuts a shape out of sheet steel. The shape runs anticlockwise and every corner is seen from the first two.</summary>
        static void Cut(Mesh m, Vector2[] s, float thick)
        {
            var at = new System.Collections.Generic.List<Vector3>(); var uv = new System.Collections.Generic.List<Vector2>(); var tris = new System.Collections.Generic.List<int>(); float z = thick * 0.5f; int n = s.Length; var middle = Vector2.zero; foreach (var p in s) middle += p / n;
            foreach (int f in new[] { 1, -1 }) { int o = at.Count; at.Add(new Vector3(middle.x, middle.y, z * f)); uv.Add(middle * 0.6f); foreach (var p in s) { at.Add(new Vector3(p.x, p.y, z * f)); uv.Add(p * 0.6f); } for (int i = 0; i < n; i++) { int a = o + 1 + i, b = o + 1 + (i + 1) % n; tris.AddRange(f > 0 ? new[] { o, a, b } : new[] { o, b, a }); } }
            for (int i = 0; i < n; i++) { Vector2 a = s[i], b = s[(i + 1) % n]; int o = at.Count; at.AddRange(new[] { new Vector3(a.x, a.y, z), new Vector3(a.x, a.y, -z), new Vector3(b.x, b.y, -z), new Vector3(b.x, b.y, z) }); uv.AddRange(new[] { a * 0.6f, a * 0.6f + Vector2.one * thick, b * 0.6f + Vector2.one * thick, b * 0.6f }); tris.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 }); }
            m.Clear(); m.SetVertices(at); m.SetUVs(0, uv); m.SetTriangles(tris, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
        }
        /// <summary>The height of the plate in the middle of the cart.</summary>
        static float Deck(GameObject g, Bounds b)
        {
            foreach (var f in g.GetComponentsInChildren<MeshFilter>()) f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh; Physics.SyncTransforms(); float y = b.max.y; if (Physics.Raycast(new Vector3(0f, b.max.y + 1f, 0f), Vector3.down, out var h, 5f)) y = h.point.y; foreach (var c in g.GetComponentsInChildren<MeshCollider>()) UnityEngine.Object.DestroyImmediate(c); return y;
        }
    }
}
