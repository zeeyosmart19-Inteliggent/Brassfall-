using System.Collections.Generic;
using System.Linq;
using Brassfall.World;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace Brassfall.Editor
{
    /// <summary>Lists the separate walkable islands of a map, and where each spawn's route to each zone stops.</summary>
    public static class NavReport
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene(Capture.Arg("-bfScene", DrydockScene.Path));
            var t = NavMesh.CalculateTriangulation(); int n = t.indices.Length / 3; var parent = Enumerable.Range(0, n).ToArray();
            int Find(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
            var byPoint = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < n; i++) for (int k = 0; k < 3; k++) { var key = Vector3Int.RoundToInt(t.vertices[t.indices[i * 3 + k]] * 50f); if (byPoint.TryGetValue(key, out int o)) parent[Find(i)] = Find(o); else byPoint[key] = i; }
            foreach (var g in Enumerable.Range(0, n).GroupBy(Find).Select(g => { float area = 0; var b = new Bounds(t.vertices[t.indices[g.First() * 3]], Vector3.zero); foreach (int i in g) { Vector3 p = t.vertices[t.indices[i * 3]], q = t.vertices[t.indices[i * 3 + 1]], r = t.vertices[t.indices[i * 3 + 2]]; area += Vector3.Cross(q - p, r - p).magnitude / 2; b.Encapsulate(p); b.Encapsulate(q); b.Encapsulate(r); } return (area, b); }).OrderByDescending(x => x.area).Take(14)) Debug.Log($"MAP island {g.area:F0}m2 min {g.b.min:F1} max {g.b.max:F1}");
            foreach (var z in Object.FindObjectsByType<ObjectiveZone>()) foreach (var s in Object.FindObjectsByType<SpawnPoint>().Where(s => s.name.EndsWith("_0") || s.name.EndsWith("_5")))
            {
                bool a = NavMesh.SamplePosition(s.transform.position, out var ha, 1.2f, -1), b = NavMesh.SamplePosition(z.transform.position, out var hb, 1.2f, -1); var p = new NavMeshPath(); if (a && b) NavMesh.CalculatePath(ha.position, hb.position, -1, p);
                Debug.Log($"MAP {s.name}->{z.Label} {p.status} from {ha.position:F1} to {hb.position:F1} ends {(p.corners.Length > 0 ? p.corners[^1] : Vector3.zero):F1}");
            }
            Physics.SyncTransforms();
            foreach (float x in new[] { -20.5f, 20.5f }) foreach (float z in new[] { -19f, -5.5f, 5f, 10f, 27f }) Debug.Log($"MAP touching ({x},{z}): " + string.Join(", ", Physics.OverlapBox(new Vector3(x, 1.2f, z), new Vector3(0.7f, 1f, 0.3f)).Select(c => c.transform.root.name + "/" + c.name + " " + c.GetType().Name + " " + c.bounds)));
            var src = new List<NavMeshBuildSource>(); NavMeshBuilder.CollectSources(new Bounds(new Vector3(20.5f, 1.4f, 27f), new Vector3(0.8f, 1.6f, 0.4f)), ~0, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), src);
            foreach (var s in src) Debug.Log($"MAP source {s.shape} {s.component} size {s.size} at {s.transform.GetPosition()}");
            Batch.Exit(0);
        }
    }
}
