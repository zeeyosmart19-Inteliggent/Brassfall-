using System.Collections.Generic;
using Brassfall.Sim;
using UnityEngine;

namespace Brassfall.Characters
{
    /// <summary>A soldier without a gun: a blade in the hand, or the hands of the Crusted. Trunk, arms and hands are recorded all the time.</summary>
    public sealed partial class SoldierRig
    {
        /// <summary>How a weapon is held between strokes and which recorded strokes it has. Flip: the other hand strikes.</summary>
        sealed class Style { public string Ready; public (string clip, bool flip)[] Strokes; public float Open; public bool Whole; }
        static readonly Dictionary<string, Style> styles = new()
        {
            [WeaponCatalog.Knife] = new() { Ready = "Guard", Strokes = new[] { ("Slash1", false), ("Slash2", false), ("Stab", false) } },
            ["tallis_talon"] = new() { Ready = "Guard", Strokes = new[] { ("Slash2", false), ("Slash1", false), ("Slash2", false) } },
            ["merrow_stiletto"] = new() { Ready = "Guard", Strokes = new[] { ("Stab", false), ("Slash1", false), ("Stab", false) } },
            ["corvane_hatchet"] = new() { Ready = "Guard", Strokes = new[] { ("Slash1", false), ("Slash2", false), ("Slash1", false) } },
            ["varrow_spade"] = new() { Ready = "Guard", Strokes = new[] { ("Slash1", false), ("Stab", false), ("Slash2", false) } },
            ["varrow_pry"] = new() { Ready = "Guard", Strokes = new[] { ("Slash2", false), ("Slash1", false), ("Slash1", false) } },
            ["crust_claws"] = new() { Ready = "Runner", Strokes = new[] { ("Claw", false), ("Claw", true), ("Rip", false) }, Open = 0.55f, Whole = true },
            ["crust_fists"] = new() { Ready = "Brute", Strokes = new[] { ("Slam1", false), ("Slam2", true), ("Slam2", false) }, Open = 0.2f, Whole = true },
            ["crust_spit"] = new() { Ready = "Spitter", Strokes = new[] { ("111_33", false) }, Open = 0.5f, Whole = true },
            ["crust_burst"] = new() { Ready = "Burster", Strokes = new[] { ("Burst", false) }, Open = 0.7f, Whole = true },
            ["crust_howl"] = new() { Ready = "Howler", Strokes = new[] { ("Howl", false), ("Howl", true) }, Open = 0.6f, Whole = true },
        };
        /// <summary>Every recording a weapon asks for. The tests make sure that they are all there.</summary>
        public static IEnumerable<(string weapon, string clip)> Recordings() { foreach (var s in styles) { yield return (s.Key, s.Value.Ready); foreach (var c in s.Value.Strokes) yield return (s.Key, c.clip); } }

        Style style; int readyClip; float bare, readyAt; readonly Quaternion[] bared = new Quaternion[N], blow = new Quaternion[N];
        static readonly int[] upper = { Spine1, 2, Spine3, Neck, Head, ClavL, ClavR, UpperL, UpperR, LowerL, LowerR, HandL, HandR };
        /// <summary>0 while the arms are at the ready, 1 in the middle of a stroke. The hands in front of the camera use it too.</summary>
        public float Blow { get; private set; }
        public bool Bare => style != null;
        /// <summary>How far the fingers are open.</summary>
        public float Open => style?.Open ?? 0f;

        /// <summary>Trunk and arms for this frame, in the world. Called when the trunk is already turned the way it should look.</summary>
        void BareTrunk(float yaw, float pitch, float speed, float dt)
        {
            var shooter = Fighter != null ? Fighter.Shooter : null; string id = shooter != null ? shooter.Info.Id : null; if (id == null || !styles.TryGetValue(id, out var s)) { style = null; bare = 0f; Blow = 0f; return; }
            if (style != s) { style = s; readyClip = lib.Find(s.Ready); readyAt = taste * 20f + 20f; bare = 0f; }
            bare = Mathf.MoveTowards(bare, 1f, dt * 6f); readyAt += dt * MotionLibrary.Hz * (s.Whole ? Mathf.Clamp(speed / 1.3f, 0.65f, 1.9f) : 0.8f);
            var hips = Quaternion.Euler(0f, rootYaw, 0f); var right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right; var ahead = Quaternion.Euler(0f, yaw, 0f); var lookArms = Quaternion.AngleAxis(pitch * 0.8f, right); var lookTrunk = Quaternion.AngleAxis(pitch * 0.42f, right);
            // A knife fighter who runs flat out swings the arms like any runner. The Crusted always reach out.
            float w = Mathf.SmoothStep(0f, 1f, bare) * (1f - prone) * (s.Whole ? 1f : 1f - Mathf.InverseLerp(4.4f, 5.6f, speed)); lib.Sample(new MotionMoment { Clip = readyClip, Frame = readyAt }, other, out _);
            float t = shooter.StrikeTime, hit = shooter.Info.Strike; Blow = t < 0f ? 0f : Mathf.SmoothStep(0f, 1f, t / Mathf.Min(0.13f, hit * 0.6f)) * (1f - Mathf.SmoothStep(0f, 1f, (t - hit - 0.24f) / 0.34f)); var turn = ahead;
            if (Blow > 0f)
            {
                var (clip, flip) = s.Strokes[shooter.StrikeKind % s.Strokes.Length]; int c = lib.Find(clip); float mark = lib.Clips[c].MarkA; var m = new MotionMoment { Clip = c, Flip = flip, Frame = (mark + (t - hit) * (t < hit ? Mathf.Clamp(mark / hit * 0.7f, 1f, 1.5f) : 1f)) * MotionLibrary.Hz };
                lib.Sample(m, blow, out _); turn = Quaternion.Euler(0f, yaw + Mathf.DeltaAngle(lib.Face(new MotionMoment { Clip = c, Flip = flip, Frame = mark * MotionLibrary.Hz }), lib.Face(m)), 0f);
            }
            foreach (int i in upper)
            {
                bool trunk = i <= Head; var look = trunk ? lookTrunk : lookArms; var r = Quaternion.Slerp(hips * shown[i], look * ahead * other[i], w); if (Blow > 0f) r = Quaternion.Slerp(r, look * turn * blow[i], Blow * (1f - prone * 0.7f)); bared[i] = r;
                if (trunk) q[i] = Quaternion.Slerp(q[i], r, i >= Neck ? (s.Whole ? 0.6f : 0.15f) * w : Mathf.Max(w * (s.Whole ? 0.9f : 0.55f), Blow * 0.92f));
            }
        }

        void BareArms()
        {
            for (int side = 0; side < 2; side++)
            {
                int clav = side == 0 ? ClavL : ClavR, up = side == 0 ? UpperL : UpperR, low = side == 0 ? LowerL : LowerR, hand = side == 0 ? HandL : HandR; q[clav] = bared[clav]; q[up] = bared[up]; q[low] = bared[low]; q[hand] = bared[hand];
                p[up] = p[clav] + q[clav] * (body[up].At - body[clav].At); p[low] = p[up] + q[up] * (body[low].At - body[up].At); p[hand] = p[low] + q[low] * (body[hand].At - body[low].At);
            }
            Fingers(1f - style.Open * 0.9f, 1f - style.Open * 0.9f); if (grenade != null && grenade.gameObject.activeSelf) grenade.gameObject.SetActive(false); if (Gun == null) return;
            // The blade sits in the fist the way every pistol grip does.
            var look = q[HandR] * Quaternion.LookRotation(bones["middle_01_r"].At - body[HandR].At, PalmOf(false)); var turn = look * Quaternion.Inverse(gripLook); Gun.SetPositionAndRotation(p[HandR] - turn * Hold.Right, turn);
        }
        static readonly Quaternion gripLook = Quaternion.LookRotation(new Vector3(-0.10f, -0.42f, 0.90f), new Vector3(-0.96f, 0f, -0.1f));
    }
}
