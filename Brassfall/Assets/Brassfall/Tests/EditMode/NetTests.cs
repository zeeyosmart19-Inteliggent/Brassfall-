using System;
using System.Collections.Generic;
using System.Linq;
using Brassfall.Net;
using Brassfall.Sim;
using NUnit.Framework;
using UnityEngine;

namespace Brassfall.Tests.EditMode
{
    public sealed class NetTests
    {
        static byte[] Copy(ByteWriter w) => w.Data.Take(w.Length).ToArray();
        static bool Deliver(NetLink to, byte[] packet, double now, List<byte[]> mail) { var r = new ByteReader(packet, 0, packet.Length); r.U32(); return to.Open(ref r, now, mail); }

        /// <summary>Two ends talk over a line that loses, repeats and reorders packets.</summary>
        static List<int> Talk(int messages, float loss, int perTick)
        {
            var rng = new System.Random(5); NetLink a = new(), b = new(); var w = new ByteWriter(NetLink.MaxPacket); var note = new ByteWriter(64); var air = new List<(double at, bool toB, byte[] p)>(); var got = new List<int>(); var mail = new List<byte[]>(); int sent = 0; double now = 1;
            for (int tick = 0; tick < 200000 && got.Count < messages; tick++, now += 1 / 60.0)
            {
                for (int i = 0; i < perTick && sent < messages && !a.Choked; i++) { note.Clear(); note.U32((uint)sent++); a.Send(note); }
                a.Pack(w, 7, null, now); Put(true); b.Pack(w, 7, null, now); Put(false);
                foreach (var x in air.Where(x => x.at <= now).ToArray()) { air.Remove(x); mail.Clear(); Assert.IsTrue(Deliver(x.toB ? b : a, x.p, now, mail)); if (x.toB) got.AddRange(mail.Select(m => BitConverter.ToInt32(m, 0))); }
            }
            return got;
            void Put(bool toB) { for (int copies = rng.NextDouble() < 0.05 ? 2 : 1; copies > 0; copies--) if (rng.NextDouble() >= loss) air.Add((now + 0.03 + rng.NextDouble() * 0.04, toB, Copy(w))); }
        }

        [Test] public void MessagesArriveOnceAndInOrderOverABadLine() => CollectionAssert.AreEqual(Enumerable.Range(0, 1500), Talk(1500, 0.2f, 1));
        [Test] public void MessageNumbersMayWrapAround() => CollectionAssert.AreEqual(Enumerable.Range(0, 70000), Talk(70000, 0f, 40));

        [Test]
        public void EveryLayoutSurvivesTheTrip()
        {
            var rng = new System.Random(3); float F(float a, float b) => a + (float)rng.NextDouble() * (b - a); Vector3 V() => new(F(-60, 60), F(-9, 9), F(-60, 60)); var w = new ByteWriter(400);
            for (int i = 0; i < 300; i++)
            {
                var input = Wire.Rounded(new PlayerInput { Move = new Vector2(F(-1, 1), F(-1, 1)), Yaw = F(-400, 400), Pitch = F(-89, 89), Buttons = (Buttons)rng.Next(1 << 8) }); w.Clear(); Wire.Put(w, input); var r = new ByteReader(w.Data, 0, w.Length); var back = Wire.Input(ref r); Assert.AreEqual(input.Move, back.Move); Assert.AreEqual(input.Yaw, back.Yaw); Assert.AreEqual(input.Pitch, back.Pitch); Assert.AreEqual(input.Buttons, back.Buttons); Assert.AreEqual(0, r.Left);
                var s = new PlayerState { Position = V(), Velocity = V(), Yaw = F(0, 360), Pitch = F(-89, 89), Height = F(1, 1.8f), Lean = F(-1, 1), SlideTime = F(0, 1), AirTime = F(0, 1), Stance = (Stance)rng.Next(3), Grounded = i % 2 == 0, JumpHeld = i % 3 == 0, CrouchHeld = i % 5 == 0 }; w.Clear(); Wire.Put(w, s); r = new ByteReader(w.Data, 0, w.Length); Assert.AreEqual(s, Wire.Player(ref r)); Assert.AreEqual(0, r.Left); Assert.IsFalse(r.Bad);
                var g = new WeaponState { Ammo = rng.Next(200), Reserve = rng.Next(300), ShotIndex = rng.Next(200), BurstLeft = rng.Next(3), Cooldown = F(0, 1), PhaseTime = F(0, 3), Heat = F(0, 4), SinceShot = F(0, 9), Phase = (WeaponPhase)rng.Next(2), TriggerHeld = i % 2 == 0, Shots = (uint)rng.Next() }; w.Clear(); Wire.Put(w, g); r = new ByteReader(w.Data, 0, w.Length); Assert.AreEqual(g, Wire.Gun(ref r)); Assert.AreEqual(0, r.Left);
            }
        }

        [Test]
        public void BrokenPacketsNeverThrowOrGetIn()
        {
            var a = new NetLink(); var w = new ByteWriter(NetLink.MaxPacket); var note = new ByteWriter(64); note.Text("hello", 60); a.Send(note); a.Pack(w, 7, null, 1); var whole = Copy(w);
            for (int cut = 4; cut < whole.Length; cut++) { var mail = new List<byte[]>(); Assert.IsFalse(Deliver(new NetLink(), whole.Take(cut).ToArray(), 1, mail), "cut at " + cut); Assert.IsEmpty(mail); }
            var rng = new System.Random(9); var link = new NetLink(); for (int i = 0; i < 20000; i++) { var junk = new byte[rng.Next(4, 90)]; rng.NextBytes(junk); Assert.DoesNotThrow(() => Deliver(link, junk, 1 + i * 0.01, new List<byte[]>())); var r = new ByteReader(junk, 0, junk.Length); Wire.Player(ref r); Wire.Gun(ref r); Wire.Input(ref r); r.Text(); }
            w.Clear(); w.F32(float.NaN); var n = new ByteReader(w.Data, 0, w.Length); Assert.AreEqual(0f, n.F32()); Assert.IsTrue(n.Bad);
        }

        /// <summary>A guest sends five times as many ticks as time allows and gains nothing.</summary>
        [Test]
        public void SendingFasterNeverMakesAnyoneFaster()
        {
            var gate = new InputGate(); var into = new PlayerInput[4]; uint tick = 1; int played = 0; const int ticks = 1200; for (int i = 0; i < ticks; i++) { for (int k = 0; k < 5; k++) gate.Add(tick++, default); played += gate.Take(into, 0f, 0f, 1f / 60f); } Assert.LessOrEqual(played, ticks + 8); Assert.LessOrEqual(gate.Waiting, 65);
        }

        /// <summary>Inputs held back and sent all at once give at most the short burst that a bad connection needs.</summary>
        [Test]
        public void HoldingInputsBackGivesOnlyAShortBurst()
        {
            var gate = new InputGate(); var into = new PlayerInput[4]; uint tick = 1; for (int i = 0; i < 60; i++) { gate.Add(tick++, default); gate.Take(into, 0f, 0f, 1f / 60f); }
            for (int i = 0; i < 300; i++) gate.Take(into, 0f, 0f, 1f / 60f); for (int i = 0; i < 300; i++) gate.Add(tick++, default); int burst = 0; for (int i = 0; i < 30; i++) burst += gate.Take(into, 0f, 0f, 1f / 60f); Assert.LessOrEqual(burst, 30 + 8);
        }

        [Test]
        public void OldOrRepeatedInputIsPlayedOnce()
        {
            var gate = new InputGate(); var into = new PlayerInput[4]; int played = 0; for (uint t = 1; t <= 200; t++) { for (uint back = 0; back < 4 && back < t; back++) gate.Add(t - back, default); played += gate.Take(into, 0f, 0f, 1f / 60f); } Assert.AreEqual(200, played); Assert.AreEqual(200u, gate.Last);
        }

        [Test]
        public void TypedTextIsCleaned()
        {
            Assert.AreEqual("bhi/b", Wire.Clean("<b>hi\n</b>\u202E", 40)); Assert.AreEqual("Zoë", Wire.Clean("  Zoë ", 16)); Assert.AreEqual(16, Wire.Clean(new string('x', 99), 16).Length); Assert.AreEqual("", Wire.Clean(null, 16));
        }

        /// <summary>A guest asks for things it cannot pay for, and for things that do not exist.</summary>
        [Test]
        public void NobodyBuysWithoutTheMoney()
        {
            var rules = new MatchRules(new MatchConfig { Mode = GameMode.BreachCharge }, new[] { 0, 1 }); rules.Begin(); var card = rules.Cards[0]; card.Money = 100; Assert.IsFalse(rules.Buy(0, "corvane_ar1")); Assert.IsFalse(rules.BuyArmor(0)); Assert.IsFalse(rules.Buy(0, Throwable.Frag)); Assert.IsFalse(rules.BuyKit(0)); Assert.IsFalse(rules.Buy(0, "no_such_gun")); Assert.AreEqual(100, card.Money); Assert.IsNull(card.Primary);
        }
    }
}
