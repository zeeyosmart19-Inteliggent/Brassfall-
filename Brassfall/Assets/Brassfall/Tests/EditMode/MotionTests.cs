using System.Collections.Generic;
using System.Linq;
using Brassfall.Characters;
using Brassfall.Sim;
using Brassfall.Weapons;
using Brassfall.World;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Brassfall.Tests
{
    /// <summary>The recordings that move bodies and hands, and the zones that follow them.</summary>
    public sealed class MotionTests
    {
        const string Art = "Assets/Brassfall/Art/";
        sealed class Flat : ICollisionWorld
        {
            public bool Sweep(Vector3 feet, float radius, float height, Vector3 d, float distance, out SweepHit hit) { hit = default; if (d.y > -0.01f) return false; float far = feet.y / -d.y; if (far > distance) return false; hit = new SweepHit { Distance = Mathf.Max(0f, far), Normal = Vector3.up }; return true; }
            public bool Overlaps(Vector3 feet, float radius, float height) => false;
        }
        static SoldierRig Actor(string team, string gun, out Fighter f)
        {
            f = new GameObject("Actor").AddComponent<Fighter>(); f.Setup(1, 0, "Actor", false); f.Shooter.Shared = true; f.Shooter.Bullets = new BulletSystem(64, 0); f.Shooter.Equip(gun, null); f.Spawn(new Vector3(300f, 0.015f, 300f), 0f, new MoveConfig());
            var r = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"{Art}Characters/Fighters/{team}.prefab")).GetComponent<SoldierRig>(); if (r.Gun != null) { r.Gun.gameObject.SetActive(false); r.Gun = null; } r.Init(); r.Bind(f); var g = GunRig.Of(gun);
            r.Carry(Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"{Art}Weapons/{g.Model}/{g.Model}_World.prefab"), r.transform).transform, g.Hold); r.Place(f.State); return r;
        }
        static void Clear(SoldierRig r, Fighter f) { Object.DestroyImmediate(r.gameObject); Object.DestroyImmediate(f.gameObject); }

        [TestCase("stillwater")] [TestCase("ferrymen")] public void TheGivenRecordingsAreUsed(string team)
        {
            var r = Actor(team, "corvane_ar1", out var f); try
            {
                HashSet<string> Seen(Vector2 way, Buttons keys, int ticks) { var s = new HashSet<string>(); for (int i = 0; i < ticks; i++) { f.Step(new PlayerInput { Move = way, Buttons = keys }, 1f / 60f, new MoveConfig(), new Flat()); r.Show(1f / 60f); s.Add(r.Playing.TrimStart().Split('@')[0].TrimEnd('*')); } return s; }
                Assert.IsTrue(Seen(new Vector2(0f, 1f), Buttons.None, 200).Contains("Given_Running"), "running"); Seen(default, Buttons.None, 60);
                Assert.IsTrue(Seen(new Vector2(-1f, 0f), Buttons.Aim, 200).Contains("Given_Strafe"), "to the left"); Seen(default, Buttons.None, 60); Assert.IsTrue(Seen(new Vector2(1f, 0f), Buttons.Aim, 200).Contains("Given_Strafe_Back"), "to the right");
            }
            finally { Clear(r, f); }
        }

        [Test] public void EveryReloadTouchesTheMagazineAndTheBolt()
        {
            var rec = ReloadMotion.Get();
            foreach (var g in GunRig.All)
            {
                var t = new HandWork.Touch { Hold = g.Hold.Left, Magazine = new Vector3(0f, -0.15f, 0.05f), Bolt = g.Charge, Palm = new Vector3(0f, 0.032f, 0.085f), Tips = new Vector3(0f, 0.03f, 0.10f), Stroke = HandWork.Stroke(g.Action == GunAction.Slide) };
                float Off(float when, Vector3 palm, Vector3 goal) { var m = HandWork.At(rec, when, t); return Vector3.Distance(m.Wrist + m.Hand * palm, goal); }
                Assert.Less(Off(HandWork.Grab, t.Palm, t.Magazine), 0.002f, g.Id); Assert.Less(Off(HandWork.Pull, t.Palm, t.Magazine), 0.002f, g.Id); Assert.Less(Off(HandWork.Seat, t.Palm, t.Magazine), 0.002f, g.Id); Assert.Less(Off(HandWork.Grasp, t.Tips, t.Bolt), 0.002f, g.Id); Assert.Less(Off(HandWork.Racked, t.Tips, t.Bolt + Vector3.back * t.Stroke), 0.002f, g.Id);
                Assert.Less(Vector3.Distance(HandWork.At(rec, HandWork.Begin, t).Wrist, t.Hold), 0.002f, g.Id); Assert.Less(Vector3.Distance(HandWork.At(rec, HandWork.End, t).Wrist, t.Hold), 0.002f, g.Id);
                for (float s = HandWork.Begin; s < HandWork.End; s += 1f / 120f) Assert.Less(Vector3.Distance(HandWork.At(rec, s, t).Wrist, HandWork.At(rec, s + 1f / 120f, t).Wrist), 0.045f, $"{g.Id}: the hand jumps at {s:F2}");
            }
        }

        [Test] public void EveryArmHasAForearmThatBendsAndHoldsTheSleeve()
        {
            foreach (var g in GunRig.All) foreach (var side in new[] { "L", "R" })
            {
                var a = AssetDatabase.LoadAssetAtPath<GameObject>($"{Art}Weapons/{g.Arms ?? g.Model}/{g.Arms ?? g.Model}_Arm{side}.fbx"); Assert.NotNull(a, g.Model); var fore = a.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Fore"); Assert.NotNull(fore, g.Model + side);
                foreach (var r in a.GetComponentsInChildren<SkinnedMeshRenderer>()) { int k = System.Array.IndexOf(r.bones, fore); Assert.GreaterOrEqual(k, 0); Assert.AreEqual(r.bones.Length, r.sharedMesh.bindposes.Length); float held = r.sharedMesh.GetAllBoneWeights().Where(w => w.boneIndex == k).Sum(w => w.weight) / r.sharedMesh.vertexCount; Assert.Greater(held, r.name.StartsWith("Sleeve") ? 0.85f : 0.05f, $"{g.Model}{side} {r.name}"); }
            }
        }

        [Test] public void BulletsHitWhatLiesOnTheGround()
        {
            var f = new GameObject("Lying").AddComponent<Fighter>(); f.Setup(1, 0, "Lying", false); f.Shooter.Shared = true; f.Shooter.Bullets = new BulletSystem(8, 0); f.Shooter.Equip("corvane_ar1", null); try
            {
                var at = new Vector3(300f, 0f, 300f); f.Spawn(at, 0f, new MoveConfig()); for (int i = 0; i < 200; i++) f.Step(new PlayerInput { Buttons = Buttons.Prone }, 1f / 60f, new MoveConfig(), new Flat()); Assert.Less(f.State.Height, 0.7f); Physics.SyncTransforms();
                HitZone? Hit(Vector3 from, Vector3 to) { foreach (var h in Physics.RaycastAll(at + from, (to - from).normalized, 6f, ~0, QueryTriggerInteraction.Collide).OrderBy(h => h.distance)) if (h.collider.TryGetComponent(out Hitbox b) && b.OwnerId == 1) return b.Zone; return null; }
                Assert.AreEqual(HitZone.Head, Hit(new Vector3(0f, 0.52f, 4f), new Vector3(0f, 0.52f, 0.05f)), "head, from the front"); Assert.AreEqual(HitZone.Chest, Hit(new Vector3(0.1f, 3f, -0.28f), new Vector3(0f, 0.2f, -0.28f)), "back, from above");
                Assert.AreEqual(HitZone.Leg, Hit(new Vector3(3f, 0.6f, -1f), new Vector3(0.24f, 0.09f, -1f)), "legs, from the side"); Assert.IsNull(Hit(new Vector3(3f, 1f, -0.4f), new Vector3(-3f, 1f, -0.4f)), "air above the back");
                // The place bots aim at has to be a place that can be hit, from every side.
                var aim = new Vector3(0f, 0.24f, -0.26f); for (int k = 0; k < 8; k++) { var from = Quaternion.Euler(0f, k * 45f, 0f) * new Vector3(0f, 1.6f, 5f); Assert.NotNull(Hit(from, aim), "bot aim from " + k * 45); }
            }
            finally { Object.DestroyImmediate(f.gameObject); }
        }

        [TestCase(0, "stillwater")] [TestCase(1, "ferrymen")] public void MenuSoldiersKeepTheirFeetTogether(int i, string team)
        {
            for (int seed = 0; seed < 6; seed++)
            {
                Random.InitState(seed + 1); var r = Soldier(team); try
                {
                    var at = Brassfall.Modes.MatchView.MenuPlace(i, new Vector3(300f, 0f, 300f), 180f); r.Place(at);
                    for (int n = 0; n < 600; n++) { r.Pose(at.Position, default, at.Yaw, 16f, 1.8f, 0f, true, 1f / 60f); var d = r.FootAt(0) - r.FootAt(1); d.y = 0f; Assert.Less(d.magnitude, 0.75f, $"feet apart after {n / 60f:F2} s, seed {seed}, {r.Playing}"); }
                }
                finally { Object.DestroyImmediate(r.gameObject); }
            }
        }
        static SoldierRig Soldier(string team) { var r = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"{Art}Characters/Fighters/{team}.prefab")).GetComponent<SoldierRig>(); r.Init(); return r; }

        [Test] public void AGrenadeLeavesTheHandWhenTheArmIsForward()
        {
            var f = new GameObject("Thrower").AddComponent<Fighter>(); f.Setup(1, 0, "Thrower", false); try
            {
                var s = f.Shooter; s.Shared = true; s.Bullets = new BulletSystem(8, 0); s.Equip("corvane_ar1", null); f.Spawn(Vector3.zero, 0f, new MoveConfig()); Assert.IsTrue(s.BeginThrow(Throwable.Frag)); Assert.IsFalse(s.BeginThrow(Throwable.Frag), "one at a time"); int due = 0; float when = 0f;
                for (int i = 1; i < 90; i++) { f.Step(new PlayerInput { Buttons = Buttons.Fire }, 1f / 60f, new MoveConfig(), new Flat()); if (s.ThrowDue) { due++; when = i / 60f; } if (i / 60f < 0.9f) Assert.AreEqual(s.Weapon.Magazine, s.State.Ammo, "no shots while throwing"); }
                Assert.AreEqual(1, due); Assert.AreEqual(Shooter.ThrowRelease, when, 0.02f); Assert.Less(s.ThrowTime, 0f); Assert.Less(s.State.Ammo, s.Weapon.Magazine, "and then the gun works again");
            }
            finally { Object.DestroyImmediate(f.gameObject); }
        }
    }
}
