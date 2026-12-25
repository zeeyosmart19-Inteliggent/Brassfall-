using Brassfall.Core;
using Brassfall.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Brassfall.Tests
{
    /// <summary>Flat floor at y = 0 and an optional wall facing -Z.</summary>
    sealed class FlatWorld : ICollisionWorld
    {
        public float WallZ = float.PositiveInfinity, Ceiling = float.PositiveInfinity;
        public bool Sweep(Vector3 p, float r, float h, Vector3 d, float dist, out SweepHit hit)
        {
            hit = default; float best = float.MaxValue;
            if (d.y < -1e-5f) { float t = Mathf.Max(0, p.y / -d.y); if (t <= dist) { best = t; hit = new SweepHit { Distance = t, Normal = Vector3.up }; } }
            if (d.y > 1e-5f) { float t = Mathf.Max(0, (Ceiling - p.y - h) / d.y); if (t <= dist && t < best) { best = t; hit = new SweepHit { Distance = t, Normal = Vector3.down }; } }
            if (d.z > 1e-5f) { float t = Mathf.Max(0, (WallZ - r - p.z) / d.z); if (t <= dist && t < best) { best = t; hit = new SweepHit { Distance = t, Normal = Vector3.back }; } }
            return best < float.MaxValue;
        }
        public bool Overlaps(Vector3 p, float r, float h) => p.y + h > Ceiling || p.z + r > WallZ;
    }

    public class SimTests
    {
        const float Dt = GameInfo.TickDelta;
        static readonly MoveConfig C = new();
        static PlayerState Run(PlayerState s, PlayerInput i, int ticks, ICollisionWorld w) { for (int n = 0; n < ticks; n++) s = PlayerSim.Step(s, i, Dt, C, w); return s; }
        static PlayerState Settled(ICollisionWorld w) => Run(new PlayerState { Position = Vector3.up * 0.05f, Height = 1.8f }, default, 30, w);

        [TestCase(Buttons.None, 4.4f)] [TestCase(Buttons.Sprint, 6.2f)] [TestCase(Buttons.Walk, 1.9f)] [TestCase(Buttons.Crouch, 1.6f)] [TestCase(Buttons.Prone, 0.8f)]
        public void SpeedMatchesDesign(Buttons b, float expected)
        {
            var w = new FlatWorld(); var s = Run(Settled(w), new PlayerInput { Move = Vector2.up, Buttons = b }, 60, w);
            Assert.AreEqual(expected, s.Velocity.magnitude, 0.02f); Assert.IsTrue(s.Grounded);
        }

        [Test] public void JumpReachesDesignedHeight()
        {
            var w = new FlatWorld(); var s = Settled(w); float ground = s.Position.y, top = ground;
            for (int n = 0; n < 90; n++) { s = PlayerSim.Step(s, new PlayerInput { Buttons = Buttons.Jump }, Dt, C, w); top = Mathf.Max(top, s.Position.y); }
            Assert.AreEqual(C.JumpHeight, top - ground, 0.02f); Assert.IsTrue(s.Grounded, "lands, and holding jump does not repeat it");
        }

        [Test] public void WallStopsPlayer()
        {
            var w = new FlatWorld { WallZ = 3f }; var s = Run(Settled(w), new PlayerInput { Move = Vector2.up, Buttons = Buttons.Sprint }, 120, w);
            Assert.LessOrEqual(s.Position.z, 3f - C.Radius + 0.001f); Assert.Greater(s.Position.z, 2.6f);
        }

        [Test] public void CannotStandUnderLowCeiling()
        {
            var w = new FlatWorld(); var s = Run(Settled(w), new PlayerInput { Buttons = Buttons.Crouch }, 40, w); w.Ceiling = 1.4f;
            s = Run(s, default, 40, w); Assert.AreEqual(Stance.Crouch, s.Stance);
        }

        [Test] public void SameInputsGiveIdenticalResult()
        {
            PlayerState Play()
            {
                var rng = new System.Random(7); var w = new FlatWorld { WallZ = 6f }; var s = Settled(w);
                for (int n = 0; n < 3600; n++) s = PlayerSim.Step(s, new PlayerInput { Move = new Vector2((float)rng.NextDouble() * 2 - 1, (float)rng.NextDouble() * 2 - 1), Yaw = rng.Next(360), Buttons = (Buttons)rng.Next(64) }, Dt, C, w);
                return s;
            }
            Assert.AreEqual(Play(), Play());
        }

        [TestCase(65f)] [TestCase(700f)] [TestCase(1000f)]
        public void FireRateIsExactAtAnyTickLength(float rpm)
        {
            foreach (int rate in new[] { 30, 60, 120 })
            {
                var w = new WeaponStats { RoundsPerMinute = rpm, Magazine = 9999 }; var s = new WeaponState { Ammo = 9999 }; int shots = 0;
                for (int n = 0; n < rate * 30; n++) shots += WeaponSim.Step(ref s, w, true, false, 1f / rate);
                Assert.AreEqual(rpm / 2f, shots, 1.01f, $"{rate} Hz");
            }
        }

        [Test] public void SemiFiresOncePerPull()
        {
            var w = new WeaponStats { Mode = FireMode.Semi }; var s = new WeaponState { Ammo = 10 }; int n = 0;
            for (int t = 0; t < 120; t++) n += WeaponSim.Step(ref s, w, true, false, Dt);
            Assert.AreEqual(1, n);
        }

        [Test] public void ShellReloadCanBeInterrupted()
        {
            var w = new WeaponStats { Mode = FireMode.Pump, ShellByShell = true, Magazine = 7, RoundsPerMinute = 70 }; var s = new WeaponState { Ammo = 1, Reserve = 20 };
            WeaponSim.Step(ref s, w, false, true, Dt); for (int t = 0; t < 75; t++) WeaponSim.Step(ref s, w, false, false, Dt);
            Assert.AreEqual(3, s.Ammo); Assert.AreEqual(18, s.Reserve);
            Assert.AreEqual(1, WeaponSim.Step(ref s, w, true, false, Dt)); Assert.AreEqual(WeaponPhase.Ready, s.Phase);
        }

        [Test] public void MagazineReloadConservesAmmo()
        {
            var w = new WeaponStats(); var s = new WeaponState { Ammo = 12, Reserve = 10 }; WeaponSim.Step(ref s, w, false, true, Dt);
            for (int t = 0; t < 180; t++) WeaponSim.Step(ref s, w, false, false, Dt);
            Assert.AreEqual(22, s.Ammo); Assert.AreEqual(0, s.Reserve);
        }

        [Test] public void BulletDropsAndSlows()
        {
            var b = new BulletState { Velocity = Vector3.forward * 800f }; for (int n = 0; n < 30; n++) b = Ballistics.Step(b, 0f, Dt);
            Assert.AreEqual(-0.5f * 9.81f * 0.25f, b.Position.y, 0.02f); Assert.AreEqual(400f, b.Position.z, 0.5f);
            var d = Ballistics.Step(new BulletState { Velocity = Vector3.forward * 800f }, 0.0007f, Dt); Assert.Less(d.Velocity.z, 800f);
        }

        [Test] public void WoodIsPenetratedAndSteelIsNot()
        {
            var b = new BulletState { Velocity = Vector3.forward * 800f, Power = 20f }; Assert.IsTrue(Ballistics.Penetrate(ref b, SurfaceKind.Wood, 0.05f)); Assert.Less(b.Velocity.z, 800f);
            Assert.IsFalse(Ballistics.Penetrate(ref b, SurfaceKind.Metal, 0.03f));
        }

        [Test] public void OnlyGrazingHitsRicochet()
        {
            var b = new BulletState { Velocity = new Vector3(0, -50, 800), Power = 20 }; Assert.IsTrue(Ballistics.TryRicochet(ref b, SurfaceKind.Metal, Vector3.up)); Assert.Greater(b.Velocity.y, 0f);
            var c = new BulletState { Velocity = Vector3.down * 800f, Power = 20 }; Assert.IsFalse(Ballistics.TryRicochet(ref c, SurfaceKind.Metal, Vector3.up));
        }

        [Test] public void ArmorAbsorbsItsShare()
        {
            var w = new WeaponStats { Damage = 40, ArmorPierce = 0.5f }; float armor = 100; Assert.AreEqual(20f, Ballistics.Damage(w, HitZone.Chest, 800f, ref armor), 0.01f); Assert.AreEqual(80f, armor, 0.01f);
            Assert.AreEqual(32f, Ballistics.Damage(w, HitZone.Leg, 800f, ref armor), 0.01f);
        }

        [Test] public void PelletsRepeatForTheSameSeedAndStayInCone()
        {
            for (int p = 0; p < 200; p++) { var a = WeaponSim.PelletDirection(Quaternion.identity, 3f, 5, 9, p); Assert.AreEqual(a, WeaponSim.PelletDirection(Quaternion.identity, 3f, 5, 9, p)); Assert.LessOrEqual(Vector3.Angle(a, Vector3.forward), 3.01f); }
        }

        [Test] public void FiringAllocatesNothing()
        {
            var w = new WeaponStats { Magazine = 5000 }; var s = new WeaponState { Ammo = 5000 }; WeaponSim.Step(ref s, w, true, false, Dt);
            Assert.That(() => { for (int n = 0; n < 500; n++) WeaponSim.Step(ref s, w, true, false, Dt); }, Is.Not.AllocatingGCMemory());
        }

        /// <summary>The guide's list: how many guns of each kind, and what they may be like.</summary>
        [Test] public void TheArsenalIsCompleteAndWithinItsLimits()
        {
            var limits = new System.Collections.Generic.Dictionary<WeaponClass, (int Count, float DamageLow, float DamageHigh, float RateLow, float RateHigh, int RoundsLow, int RoundsHigh)> { [WeaponClass.Pistol] = (10, 26, 48, 300, 450, 7, 20), [WeaponClass.Smg] = (8, 21, 27, 750, 1000, 25, 40), [WeaponClass.Shotgun] = (6, 9, 14, 65, 240, 5, 10), [WeaponClass.Rifle] = (13, 27, 38, 550, 850, 20, 35), [WeaponClass.Sniper] = (6, 55, 120, 40, 280, 5, 15), [WeaponClass.MachineGun] = (5, 28, 34, 600, 800, 75, 120) };
            foreach (var (kind, l) in limits)
            {
                int n = 0; foreach (var w in WeaponCatalog.All) if (w.Class == kind) { n++; Assert.That(w.Stats.Damage, Is.InRange(l.DamageLow, l.DamageHigh), w.Id); Assert.That(w.Stats.RoundsPerMinute, Is.InRange(l.RateLow, l.RateHigh), w.Id); Assert.That(w.Stats.Magazine, Is.InRange(l.RoundsLow, l.RoundsHigh), w.Id); }
                Assert.AreEqual(l.Count, n, kind.ToString());
            }
            // Four machine guns are on the list, the Tallis Perch is one more. The launcher makes the 48 full.
            var tube = WeaponCatalog.Get("varrow_thumper"); Assert.AreEqual(WeaponClass.Launcher, tube.Class); Assert.AreEqual(30f, tube.Stats.RoundsPerMinute); Assert.AreEqual(1, tube.Stats.Magazine); int guns = 0; foreach (var w in WeaponCatalog.All) if (!w.Melee) guns++; Assert.AreEqual(49, guns);
        }

        [Test] public void ABurstEndsAndCannotBeHammered()
        {
            var w = WeaponCatalog.Get("corvane_burst").Stats; var s = new WeaponState { Ammo = 18, Reserve = 0 }; int first = 0, all = 0; for (int i = 0; i < 120; i++) { int f = WeaponSim.Step(ref s, w, i % 2 == 0, false, 1f / 60f); all += f; if (i < 30) first += f; }
            Assert.AreEqual(3, first, "one pull, three shots"); Assert.That(all, Is.InRange(8, 12), "two seconds of hammering");
        }
    }
}
