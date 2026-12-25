using System;
using System.Collections.Generic;
using Brassfall.Sim;
using UnityEngine;

namespace Brassfall.Editor
{
    // The open-air maps: no rooms, long sky, rock ridges and trees. Each is mirrored from west to east so both teams meet the same ground.
    public static partial class MapScenes
    {
        static IEnumerable<Plan> OpenPlans()
        {
            yield return new Plan { Name = "FernwoodVale", Make = FernwoodVale, Sun = V(46, 28, 0), Lux = 88000, Kelvin = 5500, Exposure = 12.4f, Fog = 330, Adapt = 0.6f, Ambient = 1.9f, Probe = 1.5f, Menu = V(-33f, 0.02f, 12f), MenuYaw = 120, A = V(0, 0.05f, 16f), B = V(0, 0.05f, 0), C = V(0, 0.05f, -16f), Clouds = 0.4f, Views = new[] { ("1_vale", V(-30f, 1.7f, 2f), V(0, 2f, 0f), 68f), ("2_north", V(-28f, 1.7f, 16f), V(0, 2f, 15f), 66f), ("3_south", V(-28f, 1.7f, -16f), V(0, 2f, -15f), 66f), ("4_spawn", V(-44f, 1.7f, -4f), V(-20, 2.5f, 2), 64f) } };
            yield return new Plan { Name = "FrostpinePass", Make = FrostpinePass, Sun = V(34, -34, 0), Lux = 70000, Kelvin = 6400, Exposure = 11.6f, Fog = 260, Adapt = 0.4f, Ambient = 1.6f, Probe = 1.5f, Menu = V(-33f, 0.02f, 12f), MenuYaw = 120, A = V(0, 0.05f, 16f), B = V(0, 0.05f, 0), C = V(0, 0.05f, -16f), Clouds = 0.65f, Views = new[] { ("1_pass", V(-30f, 1.7f, 2f), V(0, 2f, 0f), 68f), ("2_north", V(-28f, 1.7f, 16f), V(0, 2f, 15f), 66f), ("3_south", V(-28f, 1.7f, -16f), V(0, 2f, -15f), 66f), ("4_spawn", V(-44f, 1.7f, -4f), V(-20, 2.5f, 2), 64f) } };
        }

        /// <summary>A rock ridge between two points: a chain of big stones, high enough that nobody sees or climbs over.</summary>
        static void Ridge(float x0, float z0, float x1, float z1, float high = 3.4f, float wide = 2.4f)
        {
            var a = V(x0, 0, z0); var b = V(x1, 0, z1); float len = Vector3.Distance(a, b), turn = Mathf.Atan2(z0 - z1, x1 - x0) * Mathf.Rad2Deg; int n = Mathf.Max(1, Mathf.RoundToInt(len / 2.1f));
            for (int i = 0; i <= n; i++)
            {
                var at = Vector3.Lerp(a, b, i / (float)n) + V(m.R(-0.25f, 0.25f), -0.45f, m.R(-0.25f, 0.25f));
                Block(at, turn + (m.Rng.Next(2) == 0 ? 0f : 180f) + m.R(-16, 16), m.R(5f, 6f), high * m.R(1f, 1.12f), wide * m.R(1.4f, 1.7f));
                // a broken stone at the foot hides where the scan ends
                Nature.Stone("nat_rocks", at + V(m.R(-0.8f, 0.8f), 0.2f, m.R(-0.6f, 0.6f)), m.R(0, 360), m.R(0.55f, 0.85f), props, "nat_rocks_" + "abcdef"[m.Rng.Next(6)]);
            }
            m.Solid((a + b) / 2f + Vector3.up * high * 0.45f, V(len + 2.6f, high * 0.9f, wide * 0.78f), Quaternion.Euler(0, turn, 0), SurfaceKind.Concrete);
        }

        /// <summary>A whole boulder, closed on every side, brought to this width, height and depth and stood on the given point.</summary>
        static void Block(Vector3 at, float turn, float width, float height, float depth)
        {
            var g = Nature.Stone("nat_boulder", Vector3.zero, 0f, 1f, props); var all = g.GetComponentsInChildren<MeshRenderer>(); var b = all[0].bounds; foreach (var r in all) b.Encapsulate(r.bounds);
            // the lower part is sunk into the ground, which hides the pointed foot and rounds off the shape
            var fit = new Vector3(width / b.size.x, height * 1.3f / b.size.y, depth / b.size.z); var foot = Vector3.Scale(new Vector3(b.center.x, b.min.y, b.center.z), fit);
            g.transform.localScale = Vector3.Scale(g.transform.localScale, fit); var rot = Quaternion.Euler(0f, turn, 0f); g.transform.SetPositionAndRotation(at + Vector3.down * height * 0.3f - rot * foot, rot * g.transform.rotation);
        }

        /// <summary>A worn path with ragged edges that wander.</summary>
        static void Trail(string mat, float z)
        {
            float Edge(float x, int side) => z + side * (0.9f + 1.1f * Mathf.PerlinNoise(x * 0.21f + z + side * 40f, 3.7f) + 0.35f * Mathf.PerlinNoise(x * 1.3f, z + side * 9f));
            for (float x = -46f; x < 46f; x += 0.5f) m.Face(mat, Vector3.up, V(x, 0.006f, Edge(x, -1)), V(x + 0.5f, 0.006f, Edge(x + 0.5f, -1)), V(x + 0.5f, 0.006f, Edge(x + 0.5f, 1)), V(x, 0.006f, Edge(x, 1)));
        }

        /// <summary>True where nothing may grow that would get in the way: goals, both bases and the walking lanes.</summary>
        static bool Kept(float x, float z)
        {
            float ax = Mathf.Abs(x);
            if (ax > 39f && Mathf.Abs(z) < 11f || ax > 25.5f && ax < 32f && z > -11f && z < 5f) return true;
            foreach (float goal in new[] { -16f, 0f, 16f }) if (x * x + (z - goal) * (z - goal) < 36f) return true;
            return Mathf.Abs(z) < 2.2f || Mathf.Abs(Mathf.Abs(z) - 16f) < 2f;
        }

        /// <summary>The ground, the ridges both open maps share, scanned boulders for cover and a ring of mountains.</summary>
        static void Land(string ground, string path, string far, string cap)
        {
            Floor(ground, -48, -27, 48, 27, SurfaceKind.Dirt);
            foreach (float z in new[] { -16f, 0f, 16f }) Trail(path, z);
            m.Box(ground, V(-420, -1.2f, 27), V(420, -0.4f, 420), SurfaceKind.Dirt, false); m.Box(ground, V(-420, -1.2f, -420), V(420, -0.4f, -27), SurfaceKind.Dirt, false); m.Box(ground, V(-420, -1.2f, -27), V(-48, -0.4f, 27), SurfaceKind.Dirt, false); m.Box(ground, V(48, -1.2f, -27), V(420, -0.4f, 27), SurfaceKind.Dirt, false);
            Pair(s =>
            {
                // between base and middle: three ridges with a way through at each path, set off against each other so no view runs the length of the map
                Ridge(s * 20f, -12.6f, s * 20f, -3.4f, 4.2f); Ridge(s * 20f, 3.4f, s * 20f, 12.6f, 4.2f); Ridge(s * 20f, 19.6f, s * 20f, 26f, 4.2f); Ridge(s * 20f, -26f, s * 20f, -19.6f, 4.2f);
                Ridge(s * 34f, -4.5f, s * 34f, 4.5f, 3.6f); Ridge(s * 34f, 11.5f, s * 34f, 21f, 3.6f); Ridge(s * 34f, -21f, s * 34f, -11.5f, 3.6f);
                Ridge(s * 9f, -9.5f, s * 9f, -5f, 3.4f); Ridge(s * 9f, 5f, s * 9f, 9.5f, 3.4f); Ridge(s * 4f, 22f, s * 4f, 26f, 3.6f); Ridge(s * 4f, -26f, s * 4f, -22f, 3.6f);
                // screens standing in the paths themselves, walked around on either side
                Ridge(s * 11f, 13.8f, s * 11f, 18.2f, 3.2f); Ridge(s * 11f, -18.2f, s * 11f, -13.8f, 3.2f); Ridge(s * 13.5f, -2.2f, s * 13.5f, 2.2f, 3.2f);
                Ridge(s * 23.5f, 6.8f, s * 23.5f, 9.8f, 3.2f); Ridge(s * 23.5f, -9.8f, s * 23.5f, -6.8f, 3.2f);
            });
            Ridge(0, -12f, 0, -5.5f, 3.6f); Ridge(0, 5.5f, 0, 12f, 3.6f);
            Pair(s => { int i = 0; foreach (var (x, z) in new[] { (26f, 16f), (26f, -16f), (16f, 8.5f), (16f, -8.5f), (7f, 19f), (7f, -13f), (30f, 8f), (39f, 17f), (39f, -17f), (15f, 22f), (15f, -22f), (4f, 3.4f) }) { string part = "nat_rocks_" + "abcdef"[i++ % 6]; Nature.Stone("nat_rocks", V(s * x, -0.2f, z), s * (i * 67f), 0.85f, props, part); } });
            foreach (int side in new[] { -1, 1 }) for (float x = -46f; x <= 46f; x += 6.5f) Block(V(x + m.R(-1f, 1f), -0.8f, side * m.R(30f, 31f)), side > 0 ? 180 + m.R(-12, 12) : m.R(-12, 12), m.R(10f, 12f), m.R(4.5f, 5.5f), m.R(5f, 6f));
            foreach (int side in new[] { -1, 1 }) for (float z = -24f; z <= 24f; z += 6.5f) Block(V(side * m.R(51f, 52f), -0.8f, z), side > 0 ? -90 + m.R(-12, 12) : 90 + m.R(-12, 12), m.R(10f, 12f), m.R(4.5f, 5.5f), m.R(5f, 6f));
            Range(far, cap, 22, 170, 320, 45, 120);
        }

        /// <summary>Spots on a loose grid, outside the kept ground, at least this far from every ridge and rock.</summary>
        static void Grow(float step, float clear, Action<Vector3> at)
        {
            Physics.SyncTransforms();
            for (float x = -46f; x <= 46f; x += step) for (float z = -25.5f; z <= 25.5f; z += step)
            {
                var p = V(x + m.R(-0.45f, 0.45f) * step, 0f, z + m.R(-0.45f, 0.45f) * step); if (Kept(p.x, p.z)) continue;
                if (clear > 0f && Physics.CheckBox(p + Vector3.up * 1.2f, V(clear, 0.9f, clear), Quaternion.identity, 1, QueryTriggerInteraction.Ignore)) continue; at(p);
            }
        }

        static void FernwoodVale()
        {
            Land("Grass", "Mud", "FarGrass", "FarGrass");
            Grow(7.5f, 1.1f, p => { if (m.R(0, 1) < 0.75f) Tree(p, 0f, 0.72f); });
            Grow(6f, 0.7f, p => { float r = m.R(0, 1); if (r < 0.3f) Nature.Plant("nat_shrub", p, m.R(0, 360), m.R(0.8f, 1.2f), props, m, 0f, m.R(0, 1) < 0.5f ? "nat_shrub_a" : "nat_shrub_b"); else if (r < 0.45f) Nature.Plant("nat_sapling", p, m.R(0, 360), m.R(1f, 1.7f), props, m, 0f); else if (r < 0.52f) Nature.Stone("nat_stump", p, m.R(0, 360), m.R(0.8f, 1.1f), props); else if (r < 0.58f) Nature.Stone("nat_log", p, m.R(0, 360), m.R(1f, 1.5f), props); });
            // the forest beyond the edge
            foreach (int side in new[] { -1, 1 }) for (float x = -70f; x <= 70f; x += 5.5f) for (int row = 0; row < 3; row++) Far(V(x + m.R(-2, 2), -0.6f, side * (35f + row * 7f + m.R(-2, 2))), 0.2f);
            foreach (int side in new[] { -1, 1 }) for (float z = -28f; z <= 28f; z += 5.5f) for (int row = 0; row < 3; row++) Far(V(side * (57f + row * 7f + m.R(-2, 2)), -0.6f, z + m.R(-2, 2)), 0f);
            Cover(3600, 650, 1.35f);
        }

        static void FrostpinePass()
        {
            Weather(true, 0.55f, V(0.5f, 0, 0.2f));
            Land("FreshSnow", "Mud", "FarSnow", "FarSnow");
            Grow(8f, 1.1f, p => { if (m.R(0, 1) < 0.65f) Tree(p, 0f, 0.2f); });
            Grow(7f, 0.7f, p => { float r = m.R(0, 1); if (r < 0.2f) Nature.Plant("nat_sapling", p, m.R(0, 360), m.R(1f, 1.8f), props, m, 0f); else if (r < 0.3f) Nature.Stone("nat_boulder", p, m.R(0, 360), m.R(0.8f, 1.3f), props); else if (r < 0.37f) Nature.Stone("nat_stump", p, m.R(0, 360), m.R(0.8f, 1.1f), props); else if (r < 0.43f) Nature.Stone("nat_log", p, m.R(0, 360), m.R(1f, 1.5f), props); });
            foreach (int side in new[] { -1, 1 }) for (float x = -70f; x <= 70f; x += 6.5f) for (int row = 0; row < 3; row++) Far(V(x + m.R(-2, 2), -0.6f, side * (35f + row * 8f + m.R(-2, 2))), 0f);
            foreach (int side in new[] { -1, 1 }) for (float z = -28f; z <= 28f; z += 6.5f) for (int row = 0; row < 2; row++) Far(V(side * (57f + row * 8f + m.R(-2, 2)), -0.6f, z + m.R(-2, 2)), 0f);
            Cover(350, 0, 1f);
        }

        /// <summary>A tree among the fighting. Most are full young firs; old ones have high crowns and bare stems.</summary>
        static void Tree(Vector3 at, float old, float bushy)
        {
            float r = m.R(0, 1);
            if (r < old) Nature.Plant("nat_fir", at, m.R(0, 360), m.R(0.6f, 0.95f), props, m, 0.55f);
            else if (r < old + bushy) Nature.Plant("nat_bushtree", at, m.R(0, 360), m.R(0.9f, 1.3f), props, m, 0.55f);
            else Nature.Plant("nat_sapling", at, m.R(0, 360), m.R(3.2f, 4.8f), props, m, 0.4f);
        }

        /// <summary>A tree of the forest round the edge.</summary>
        static void Far(Vector3 at, float broad)
        {
            float r = m.R(0, 1);
            if (r < broad) Nature.Plant("nat_broad", at, m.R(0, 360), m.R(0.6f, 0.9f), props, m, 0f);
            else if (r < 0.55f) Nature.Plant("nat_fir", at, m.R(0, 360), m.R(0.8f, 1.2f), props, m, 0f);
            else Nature.Plant("nat_sapling", at, m.R(0, 360), m.R(5f, 8f), props, m, 0f);
        }

        /// <summary>Grass clumps and ferns. Thin on the paths.</summary>
        static void Cover(int grass, int ferns, float size)
        {
            for (int i = 0; i < grass; i++) { float x = m.R(-47, 47), z = m.R(-26.5f, 26.5f); if (Mathf.Abs(z) < 1.7f || Mathf.Abs(Mathf.Abs(z) - 16f) < 1.7f) continue; Nature.Clump("nat_grass", "nat_grass_" + "abcd"[m.Rng.Next(4)], V(x, -0.01f, z), m.R(0, 360), m.R(0.8f, 1.5f) * size); }
            for (int i = 0; i < ferns; i++) { float x = m.R(-47, 47), z = m.R(-26.5f, 26.5f); if (Kept(x, z)) continue; Nature.Clump("nat_fern", m.R(0, 1) < 0.5f ? "nat_fern_a" : "nat_fern_b", V(x, -0.01f, z), m.R(0, 360), m.R(0.7f, 1.2f)); }
        }
    }
}
