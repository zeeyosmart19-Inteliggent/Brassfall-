using System.Collections.Generic;
using System.Linq;
using Brassfall.World;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace Brassfall.Tests
{
    /// <summary>The guide's layout rules, measured on every real map.</summary>
    [TestFixtureSource(nameof(Maps))]
    public class MapTests
    {
        static IEnumerable<string> Maps => Brassfall.Core.MapList.All.Select(m => m.Scene);
        readonly string map; public MapTests(string map) => this.map = map;
        const float Pace = 5.3f;   // average of running and sprinting, metres per second
        [OneTimeSetUp] public void Open() { EditorSceneManager.OpenScene($"Assets/Brassfall/Maps/{map}.unity"); Physics.SyncTransforms(); }
        [OneTimeTearDown] public void Close() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);

        static float Walk(Vector3 a, Vector3 b)
        {
            Assert.IsTrue(NavMesh.SamplePosition(a, out var ha, 1.2f, NavMesh.AllAreas), "not on the walkable area: " + a); Assert.IsTrue(NavMesh.SamplePosition(b, out var hb, 1.2f, NavMesh.AllAreas), "not on the walkable area: " + b);
            var p = new NavMeshPath(); NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, p); if (p.status != NavMeshPathStatus.PathComplete) return float.PositiveInfinity;
            float d = 0; for (int i = 1; i < p.corners.Length; i++) d += Vector3.Distance(p.corners[i - 1], p.corners[i]); return d;
        }
        static SpawnPoint[] Spawns(int team, bool forward = false) => Object.FindObjectsByType<SpawnPoint>().Where(s => s.Team == team && s.Forward == forward).ToArray();

        [Test] public void EightSpawnsPerTeamAndThreeZones() { Assert.AreEqual(8, Spawns(0).Length); Assert.AreEqual(8, Spawns(1).Length); Assert.AreEqual(3, Object.FindObjectsByType<ObjectiveZone>().Length); }

        [Test] public void DefendersStartOnFreeGroundAndReachEverySiteFirst()
        {
            foreach (int t in new[] { 0, 1 })
            {
                var ahead = Spawns(t, true); Assert.AreEqual(8, ahead.Length);
                foreach (var s in ahead) Assert.IsFalse(Physics.CheckCapsule(s.transform.position + Vector3.up * 0.5f, s.transform.position + Vector3.up * 1.5f, 0.35f, 1, QueryTriggerInteraction.Ignore), s.name + " stands inside something");
                foreach (var z in Object.FindObjectsByType<ObjectiveZone>().Where(z => z.Label != "B")) { float mine = ahead.Average(s => Walk(s.transform.position, z.transform.position)), theirs = Spawns(1 - t).Average(s => Walk(s.transform.position, z.transform.position)); Debug.Log($"MAP defend {t} {z.Label} {mine:F1} m against {theirs:F1} m"); Assert.Less(mine, theirs - 5.3f, $"team {t} defending {z.Label}"); }
            }
        }

        [Test] public void EverySpawnReachesEveryZone()
        {
            foreach (var z in Object.FindObjectsByType<ObjectiveZone>()) foreach (int t in new[] { 0, 1 }) foreach (var s in Spawns(t)) Assert.Less(Walk(s.transform.position, z.transform.position), 90f, s.name + " to " + z.Label);
        }

        [Test] public void FirstContactIsEightToTwelveSeconds()
        {
            float shortest = Spawns(0).SelectMany(a => Spawns(1).Select(b => Walk(a.transform.position, b.transform.position))).Min();
            Debug.Log($"MAP contact {shortest / 2 / Pace:F1}s path {shortest:F0}m"); Assert.That(shortest / 2 / Pace, Is.InRange(8f, 12f));
        }

        [Test] public void BothTeamsAreEquallyFarFromEveryZone()
        {
            foreach (var z in Object.FindObjectsByType<ObjectiveZone>())
            {
                float w = Spawns(0).Average(s => Walk(s.transform.position, z.transform.position)), e = Spawns(1).Average(s => Walk(s.transform.position, z.transform.position));
                Debug.Log($"MAP zone {z.Label} west {w:F1}m east {e:F1}m"); Assert.Less(Mathf.Abs(w - e) / Pace, 1.5f, $"zone {z.Label}: west {w:F1} m, east {e:F1} m");
            }
        }

        [Test] public void NoSightLineOverSixtyMetres()
        {
            var eyes = new List<Vector3>();
            for (float x = -47; x <= 47; x += 2.5f) for (float z = -26; z <= 27.5f; z += 2.5f) foreach (float y in new[] { 1.5f, -1.5f }) if (NavMesh.SamplePosition(new Vector3(x, y - 1.5f, z), out var h, 0.5f, NavMesh.AllAreas)) eyes.Add(h.position + Vector3.up * 1.55f);
            Assert.Greater(eyes.Count, 300); int bad = 0; var seen = new List<string>(); float longest = 0;
            for (int i = 0; i < eyes.Count; i++) for (int j = i + 1; j < eyes.Count; j++)
            {
                float d = Vector3.Distance(eyes[i], eyes[j]); if (d <= 60f || Physics.Linecast(eyes[i], eyes[j], ~0, QueryTriggerInteraction.Ignore)) continue;
                bad++; if (d > longest) { longest = d; } seen.Add($"{eyes[i]:F1} -> {eyes[j]:F1} {d:F0}m");
            }
            System.IO.Directory.CreateDirectory("../captures");
            System.IO.File.WriteAllLines($"../captures/sightlines_{map}.txt", seen);
            Debug.Log($"MAP eyes {eyes.Count} long sight lines {bad} longest {longest:F0}m"); Assert.AreEqual(0, bad, $"{bad} too long, longest {longest:F0} m:\n" + string.Join("\n", seen.Where((_, k) => k % 40 == 0)));
        }

        [Test] public void IsInTheBuildAndHasItsOwnBakedLight()
        {
            Assert.IsTrue(UnityEditor.EditorBuildSettings.scenes.Any(s => s.enabled && s.path.EndsWith($"/{map}.unity")), "not in the build list");
            var data = UnityEditor.Lightmapping.lightingDataAsset; Assert.IsNotNull(data, "no baked light"); StringAssert.Contains(map, UnityEditor.AssetDatabase.GetAssetPath(data));
        }

        [Test] public void NoPropHasAnOversizedInvisibleCollider()
        {
            var bad = Object.FindObjectsByType<Surface>().Where(s => s.TryGetComponent(out Collider c) && s.TryGetComponent(out Renderer r) && c.bounds.size.magnitude > r.bounds.size.magnitude * 1.8f + 0.1f).Select(s => s.name).ToArray();
            Assert.IsEmpty(bad, string.Join(", ", bad));
        }
    }
}
