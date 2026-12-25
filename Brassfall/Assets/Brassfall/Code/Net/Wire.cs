using System;
using Brassfall.Sim;
using UnityEngine;

namespace Brassfall.Net
{
    /// <summary>Message numbers and the exact layout of everything that is sent.</summary>
    public static class Wire
    {
        public const uint Magic = 0x42524631; public const int Version = 9, Port = 47780, BeaconPort = 47781, SnapshotEvery = 2, MaxLag = 12;
        // Before a connection exists. These start with Magic instead of a key.
        public const byte Hello = 1, Challenge = 2, Welcome = 3, Refused = 4, Beacon = 5, Bye = 6;
        // Reliable, host to client
        public const byte Spawn = 20, Kill = 21, Hurt = 22, Thrown = 23, Roster = 24, Chat = 25, Restart = 26, Board = 27, Wind = 28, CrustDid = 29;
        // Reliable, client to host
        public const byte Buy = 40, Say = 41, Report = 42;
        public const byte RefusedFull = 1, RefusedVersion = 2, RefusedKicked = 3;

        public static void Put(ByteWriter w, in PlayerInput i) { w.I8(Mathf.RoundToInt(i.Move.x * 127f)); w.I8(Mathf.RoundToInt(i.Move.y * 127f)); w.Angle(i.Yaw); w.I16(Mathf.RoundToInt(i.Pitch * 300f)); w.U32((uint)i.Buttons); }
        public static PlayerInput Input(ref ByteReader r) { var i = new PlayerInput { Move = Vector2.ClampMagnitude(new Vector2(r.I8() / 127f, r.I8() / 127f), 1.415f), Yaw = r.Angle(), Pitch = Mathf.Clamp(r.I16() / 300f, -89f, 89f), Buttons = (Buttons)r.U32() }; return i; }
        /// <summary>The prediction must use exactly what the host will read, so the client rounds its own input the same way.</summary>
        public static PlayerInput Rounded(in PlayerInput i) => new() { Tick = i.Tick, Slow = i.Slow, Buttons = i.Buttons, Move = Vector2.ClampMagnitude(new Vector2(Mathf.Clamp(Mathf.RoundToInt(i.Move.x * 127f), -128, 127) / 127f, Mathf.Clamp(Mathf.RoundToInt(i.Move.y * 127f), -128, 127) / 127f), 1.415f), Yaw = (Mathf.RoundToInt(Mathf.Repeat(i.Yaw, 360f) * (65536f / 360f)) & 0xFFFF) * (360f / 65536f), Pitch = Mathf.Clamp(Mathf.RoundToInt(i.Pitch * 300f) / 300f, -89f, 89f) };

        public static void Put(ByteWriter w, in PlayerState s) { w.V3(s.Position); w.V3(s.Velocity); w.F32(s.Yaw); w.F32(s.Pitch); w.F32(s.Height); w.F32(s.Lean); w.F32(s.SlideTime); w.F32(s.AirTime); w.U8((int)s.Stance | (s.Grounded ? 4 : 0) | (s.JumpHeld ? 8 : 0) | (s.CrouchHeld ? 16 : 0)); }
        public static PlayerState Player(ref ByteReader r) { var s = new PlayerState { Position = r.V3(), Velocity = r.V3(), Yaw = r.F32(), Pitch = r.F32(), Height = r.F32(), Lean = r.F32(), SlideTime = r.F32(), AirTime = r.F32() }; int b = r.U8(); s.Stance = (Stance)Mathf.Min(b & 3, 2); s.Grounded = (b & 4) != 0; s.JumpHeld = (b & 8) != 0; s.CrouchHeld = (b & 16) != 0; return s; }

        public static void Put(ByteWriter w, in WeaponState s) { w.U16(s.Ammo); w.U16(s.Reserve); w.U8(Mathf.Min(255, s.ShotIndex)); w.U8(s.BurstLeft); w.F32(s.Cooldown); w.F32(s.PhaseTime); w.F32(s.Heat); w.F32(s.SinceShot); w.U8((int)s.Phase | (s.TriggerHeld ? 2 : 0)); w.U32(s.Shots); }
        public static WeaponState Gun(ref ByteReader r) { var s = new WeaponState { Ammo = r.U16(), Reserve = r.U16(), ShotIndex = r.U8(), BurstLeft = r.U8(), Cooldown = r.F32(), PhaseTime = r.F32(), Heat = r.F32(), SinceShot = r.F32() }; int b = r.U8(); s.Phase = (WeaponPhase)(b & 1); s.TriggerHeld = (b & 2) != 0; s.Shots = r.U32(); return s; }

        public static int IndexOf(string weapon) => weapon == null ? 255 : Array.FindIndex(WeaponCatalog.All, w => w.Id == weapon) is var i && i >= 0 ? i : 255;
        public static WeaponInfo Weapon(int i) => i >= 0 && i < WeaponCatalog.All.Length ? WeaponCatalog.All[i] : null;

        /// <summary>Strips control characters and markup from anything another player typed.</summary>
        public static string Clean(string s, int most)
        {
            var b = new System.Text.StringBuilder(); foreach (char c in s ?? "") { if (char.IsControl(c) || c is '<' or '>' || char.IsSurrogate(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format) continue; b.Append(c); if (b.Length >= most) break; } return b.ToString().Trim();
        }
    }
}
