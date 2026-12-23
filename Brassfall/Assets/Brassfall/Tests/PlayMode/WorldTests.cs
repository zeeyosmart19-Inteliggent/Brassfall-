using System.Collections;
using Brassfall.Core;
using Brassfall.Sim;
using Brassfall.Weapons;
using Brassfall.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Brassfall.Tests
{
    public class WorldTests
    {
        GameObject root;
        [SetUp] public void Up() => root = new GameObject("root");
        [TearDown] public void Down() => Object.DestroyImmediate(root);
        GameObject Box(Vector3 p, Vector3 s, SurfaceKind k = SurfaceKind.Concrete, Quaternion? r = null)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.transform.SetParent(root.transform); g.transform.SetPositionAndRotation(p, r ?? Quaternion.identity); g.transform.localScale = s; g.AddComponent<Surface>().Kind = k; return g;
        }

        [UnityTest] public IEnumerator WalksUpStairsButNotWalls()
        {
            Box(new Vector3(0, -0.5f, 0), new Vector3(60, 1, 60));
            for (int i = 0; i < 6; i++) Box(new Vector3(0, 0.125f * (i + 1), 4f + i * 0.4f), new Vector3(4, 0.25f * (i + 1), 0.4f));
            Box(new Vector3(0, 0.75f, 9f), new Vector3(4, 1.5f, 5.2f)); Box(new Vector3(0, 3f, 11f), new Vector3(10, 6, 0.5f));
            Physics.SyncTransforms(); yield return null;
            var c = new MoveConfig(); var w = new PhysicsCollisionWorld(1); var s = new PlayerState { Position = new Vector3(0, 0.02f, 0), Height = 1.8f };
            for (int n = 0; n < 420; n++) s = PlayerSim.Step(s, new PlayerInput { Move = Vector2.up }, GameInfo.TickDelta, c, w);
            Assert.AreEqual(1.5f, s.Position.y, 0.05f, "climbed the stairs"); Assert.Less(s.Position.z, 10.75f, "stopped by the wall"); Assert.Greater(s.Position.z, 10.2f, "reached the wall");
        }

        [UnityTest] public IEnumerator WalksDownStairsWithoutLeavingTheGround()
        {
            Box(new Vector3(0, -0.5f, 0), new Vector3(60, 1, 60));
            for (int i = 0; i < 6; i++) Box(new Vector3(0, 0.125f * (i + 1), -i * 0.4f), new Vector3(4, 0.25f * (i + 1), 0.4f));
            Box(new Vector3(0, 0.75f, -4.2f), new Vector3(4, 1.5f, 4f)); Physics.SyncTransforms(); yield return null;
            var c = new MoveConfig(); var w = new PhysicsCollisionWorld(1); var s = new PlayerState { Position = new Vector3(0, 1.52f, -4f), Height = 1.8f }; int air = 0;
            for (int n = 0; n < 240; n++) { s = PlayerSim.Step(s, new PlayerInput { Move = Vector2.up }, GameInfo.TickDelta, c, w); if (n > 20 && !s.Grounded) air++; }
            Assert.Less(s.Position.y, 0.05f); Assert.Greater(s.Position.z, 3f); Assert.AreEqual(0, air, "ticks spent in the air");
        }

        [UnityTest] public IEnumerator ClimbsGentleSlopeAndNotSteepOne()
        {
            foreach (var (angle, climbs) in new[] { (30f, true), (62f, false) })
            {
                Box(new Vector3(0, -0.5f, 0), new Vector3(60, 1, 60));
                var ramp = Box(Vector3.zero, new Vector3(6, 0.4f, 12), SurfaceKind.Dirt, Quaternion.Euler(-angle, 0, 0)); ramp.transform.position = new Vector3(0, 0, 3f) + ramp.transform.forward * 5f; Physics.SyncTransforms(); yield return null;
                var c = new MoveConfig(); var w = new PhysicsCollisionWorld(1); var s = new PlayerState { Position = new Vector3(0, 0.02f, 0), Height = 1.8f }; float top = 0;
                for (int n = 0; n < 120; n++) { s = PlayerSim.Step(s, new PlayerInput { Move = Vector2.up }, GameInfo.TickDelta, c, w); top = Mathf.Max(top, s.Position.y); }
                if (climbs) Assert.Greater(top, 1.5f, "30 degrees"); else Assert.Less(top, 0.6f, "62 degrees");
                Object.DestroyImmediate(root); root = new GameObject("root"); yield return null;
            }
        }

        [UnityTest] public IEnumerator TenMinutesOfRandomPlayNeverEscapes()
        {
            Box(new Vector3(0, -0.5f, 0), new Vector3(24, 1, 24)); Box(new Vector3(0, 4.5f, 0), new Vector3(24, 1, 24));
            foreach (var z in new[] { -11f, 11f }) { Box(new Vector3(0, 2, z), new Vector3(24, 5, 2)); Box(new Vector3(z, 2, 0), new Vector3(2, 5, 24)); }
            var rng = new System.Random(3);
            for (int i = 0; i < 24; i++) Box(new Vector3(rng.Next(-8, 9), 0.4f, rng.Next(-8, 9)), new Vector3(1.5f, 0.3f + (float)rng.NextDouble() * 2f, 1.2f), SurfaceKind.Wood, Quaternion.Euler(i % 4 == 0 ? 25 : 0, rng.Next(360), 0));
            Physics.SyncTransforms(); yield return null;
            var c = new MoveConfig(); var w = new PhysicsCollisionWorld(1); var s = new PlayerState { Position = new Vector3(0, 3f, 0), Height = 1.8f };
            var input = new PlayerInput(); float distance = 0;
            for (int n = 0; n < 36000; n++)
            {
                if (n % 25 == 0) input = new PlayerInput { Move = new Vector2(rng.Next(-1, 2), 1), Yaw = rng.Next(360), Buttons = (Buttons)rng.Next(64) };
                var old = s.Position; s = PlayerSim.Step(s, input, GameInfo.TickDelta, c, w); distance += Vector3.Distance(old, s.Position);
                Assert.IsTrue(s.Position.y > -0.1f && s.Position.y < 4f && Mathf.Abs(s.Position.x) < 10f && Mathf.Abs(s.Position.z) < 10f, $"escaped at tick {n}: {s.Position}");
                if (n % 6000 == 0) yield return null;
            }
            Assert.Greater(distance, 300f, "kept moving and did not get stuck");
        }

        /// <summary>A body that touches the floor or a wall, or is slightly inside it, must neither drop through nor get stuck.</summary>
        [UnityTest] public IEnumerator TouchingOrSlightlyInsideNeverFallsThrough()
        {
            Box(new Vector3(0, -0.1f, 0), new Vector3(60, 0.2f, 60)); Box(new Vector3(0, 2f, 5.2f), new Vector3(30, 4, 0.4f)); Physics.SyncTransforms(); yield return null; var c = new MoveConfig(); var w = new PhysicsCollisionWorld(1);
            foreach (float depth in new[] { 0f, 0.001f, 0.01f, 0.03f }) foreach (float toWall in new[] { 3f, 0f, -0.01f, -0.03f }) foreach (bool grounded in new[] { true, false })
            {
                var s = new PlayerState { Position = new Vector3(0, -depth, 5f - c.Radius - toWall), Height = 1.8f, Grounded = grounded }; string at = $"depth {depth} wall {toWall} grounded {grounded}";
                for (int n = 0; n < 60; n++) s = PlayerSim.Step(s, new PlayerInput { Move = Vector2.up }, GameInfo.TickDelta, c, w); Assert.AreEqual(0f, s.Position.y, 0.05f, at); Assert.Less(s.Position.z, 5f, at + " went through the wall");
                for (int n = 0; n < 60; n++) s = PlayerSim.Step(s, new PlayerInput { Move = Vector2.down }, GameInfo.TickDelta, c, w); Assert.Less(s.Position.z, 3.2f, at + " is stuck at the wall"); Assert.AreEqual(0f, s.Position.y, 0.05f, at);
            }
        }

        [UnityTest] public IEnumerator BulletGoesThroughWoodAndStopsInSteel()
        {
            Box(new Vector3(0, 0, 10), new Vector3(4, 4, 0.04f), SurfaceKind.Wood); Box(new Vector3(0, 0, 20), new Vector3(4, 4, 0.3f), SurfaceKind.Metal); Physics.SyncTransforms(); yield return null;
            var sys = new BulletSystem(32, 1) { SurfaceOf = Surface.Of }; int wood = 0, steel = 0, exits = 0;
            sys.OnImpact = (_, _, i) => { if (i.Exit) exits++; else if (Surface.Of(i.Collider) == SurfaceKind.Wood) wood++; else steel++; };
            sys.Fire(1, new WeaponStats(), Vector3.zero, Vector3.forward); for (int n = 0; n < 10; n++) sys.Step(GameInfo.TickDelta);
            Assert.AreEqual(1, wood); Assert.AreEqual(1, exits); Assert.AreEqual(1, steel); Assert.AreEqual(0, sys.Count);
        }
    }
}
