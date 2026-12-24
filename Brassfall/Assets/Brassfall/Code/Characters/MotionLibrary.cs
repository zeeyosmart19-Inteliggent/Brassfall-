using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace Brassfall.Characters
{
    /// <summary>What a stretch of recorded motion is good for. The first three are searched, the others are started by the game.</summary>
    public enum MotionKind { Stand, Crouch, Prone, Air, Fall, Hit, Throw, Slide, Reload, Strike, Ready }

    public struct MotionClip
    {
        public string Name; public int Start, Count; public MotionKind Kind; public bool Loop, NoFlip, OnlyFlip;
        /// <summary>One of the recordings that come first wherever they fit, and how much faster than recorded it is meant to be played.</summary>
        public bool First; public float Pace;
        /// <summary>Moments in seconds from the start: take-off and landing, start and end of a fall, or the release of a throw.</summary>
        public float MarkA, MarkB;
        /// <summary>How far a looping clip carries the body in one round.</summary>
        public float2 Round;
    }

    /// <summary>A moment in the recordings: which clip, how many frames in, and whether left and right are swapped.</summary>
    public struct MotionMoment { public int Clip; public float Frame; public bool Flip; }

    /// <summary>
    /// Recorded human motion, already fitted to our soldier (see ArtSource/Motion), and a search for the recorded moment that best continues
    /// what a body is doing and where it is about to go. Bone turns are "away from the rest pose", relative to where the hips face.
    /// </summary>
    public sealed class MotionLibrary
    {
        public const int Bones = 22; public const float Hz = 30f; const int Wide = 7;
        public static readonly string[] Names = { "pelvis", "spine_01", "spine_02", "spine_03", "neck_01", "head", "clavicle_l", "upperarm_l", "lowerarm_l", "hand_l", "clavicle_r", "upperarm_r", "lowerarm_r", "hand_r", "thigh_l", "calf_l", "foot_l", "ball_l", "thigh_r", "calf_r", "foot_r", "ball_r" };
        public static readonly int[] Parent = { -1, 0, 1, 2, 3, 4, 3, 6, 7, 8, 3, 10, 11, 12, 0, 14, 15, 16, 0, 18, 19, 20 };
        public static readonly int[] Mirror = { 0, 1, 2, 3, 4, 5, 10, 11, 12, 13, 6, 7, 8, 9, 18, 19, 20, 21, 14, 15, 16, 17 };
        /// <summary>Seconds ahead at which the search compares where the body will be.</summary>
        public static readonly float3 Ahead = new(0.2f, 0.4f, 0.65f);

        public MotionClip[] Clips { get; private set; }
        float2[] root, speed; float[] yaw, spin; short[] hips, turns; float3[] ballL, ballR; byte[] down;
        NativeArray<float4> features; NativeArray<float> bias; int[] owner; readonly int[] from = new int[3], count = new int[3]; NativeArray<float2> answer; readonly float4[][] scale = new float4[3][];

        static MotionLibrary one;
        public static MotionLibrary Get() => one ??= Load();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Fresh() => one = null;

        static MotionLibrary Load()
        {
            var file = Resources.Load<TextAsset>("Motion"); if (file == null) throw new MissingReferenceException("Resources/Motion.bytes is missing. Build it with ArtSource/Motion/build_motion.py"); var m = new MotionLibrary(); m.Read(file.bytes); m.Prepare(); Resources.UnloadAsset(file); return m;
        }

        void Read(byte[] d)
        {
            if (Encoding.ASCII.GetString(d, 0, 4) != "BFMO" || BitConverter.ToInt32(d, 4) != 4 || BitConverter.ToInt32(d, 8) != Bones) throw new InvalidOperationException("Motion.bytes has another format");
            int clips = BitConverter.ToInt32(d, 12), n = BitConverter.ToInt32(d, 16), o = 20; Clips = new MotionClip[clips];
            for (int i = 0; i < clips; i++, o += 60) { int f = BitConverter.ToInt32(d, o + 44); Clips[i] = new MotionClip { Name = Encoding.ASCII.GetString(d, o, 32).TrimEnd('\0'), Start = BitConverter.ToInt32(d, o + 32), Count = BitConverter.ToInt32(d, o + 36), Kind = (MotionKind)BitConverter.ToInt32(d, o + 40), Loop = (f & 1) != 0, NoFlip = (f & 2) != 0, OnlyFlip = (f & 4) != 0, First = (f & 8) != 0, Pace = BitConverter.ToSingle(d, o + 56), MarkA = BitConverter.ToSingle(d, o + 48), MarkB = BitConverter.ToSingle(d, o + 52) }; }
            T[] Take<T>(int k) where T : struct { var a = MemoryMarshal.Cast<byte, T>(d.AsSpan(o))[..k].ToArray(); o += k * Marshal.SizeOf<T>(); return a; }
            root = Take<float2>(n); yaw = Take<float>(n); hips = Take<short>(n * 3); var balls = Take<short>(n * 6); down = Take<byte>(n); turns = Take<short>(n * Bones * 4); ballL = new float3[n]; ballR = new float3[n];
            for (int i = 0; i < n; i++) { int k = i * 6; ballL[i] = new float3(balls[k], balls[k + 1], balls[k + 2]) * 1e-4f; ballR[i] = new float3(balls[k + 3], balls[k + 4], balls[k + 5]) * 1e-4f; }
            speed = new float2[n]; spin = new float[n];
            for (int i = 0; i < clips; i++)
            {
                ref var c = ref Clips[i]; if (c.Loop) c.Round = root[c.Start + c.Count - 1] - root[c.Start] + (root[c.Start + 1] - root[c.Start]);
                for (int f = 0; f < c.Count; f++) { Place(c, f - 1, out var a, out var ya); Place(c, f + 1, out var b, out var yb); Place(c, f, out _, out var y); float span = (c.Loop ? 2 : math.min(f + 1, c.Count - 1) - math.max(f - 1, 0)) / Hz; speed[c.Start + f] = Turn((b - a) / math.max(span, 1e-3f), -y); spin[c.Start + f] = Mathf.DeltaAngle(ya, yb) / math.max(span, 1e-3f); }
            }
        }

        /// <summary>Turns a flat vector (x right, y forward) to the right by some degrees.</summary>
        public static float2 Turn(float2 v, float degrees) { math.sincos(math.radians(degrees), out float s, out float c); return new float2(v.x * c + v.y * s, v.y * c - v.x * s); }

        /// <summary>Where the recorded body stands at a frame that may lie before the start or after the end.</summary>
        void Place(in MotionClip c, int f, out float2 at, out float face)
        {
            if (c.Loop) { int round = (int)math.floor(f / (float)c.Count), k = f - round * c.Count; at = root[c.Start + k] + c.Round * round; face = yaw[c.Start + k]; return; }
            int i = math.clamp(f, 0, c.Count - 1); at = root[c.Start + i]; face = yaw[c.Start + i]; if (f > i && c.Count > 3) at += (root[c.Start + i] - root[c.Start + i - 2]) * 0.5f * (f - i);
        }

        // ---------------------------------------------------------------- playing

        int Index(in MotionClip c, int f) => c.Start + (c.Loop ? (f % c.Count + c.Count) % c.Count : math.clamp(f, 0, c.Count - 1));

        /// <summary>Reads the whole body at one moment, between two recorded frames.</summary>
        public void Sample(in MotionMoment m, Quaternion[] into, out Vector3 hip)
        {
            ref var c = ref Clips[m.Clip]; int f = (int)math.floor(m.Frame), a = Index(c, f), b = Index(c, f + 1); float k = m.Frame - f; const float Q = 1f / 32767f;
            var h = math.lerp(new float3(hips[a * 3], hips[a * 3 + 1], hips[a * 3 + 2]), new float3(hips[b * 3], hips[b * 3 + 1], hips[b * 3 + 2]), k) * 1e-4f; hip = new Vector3(m.Flip ? -h.x : h.x, h.y, h.z);
            for (int i = 0; i < Bones; i++)
            {
                int s = m.Flip ? Mirror[i] : i, x = (a * Bones + s) * 4, y = (b * Bones + s) * 4; var p = new float4(turns[x], turns[x + 1], turns[x + 2], turns[x + 3]) * Q; var q = new float4(turns[y], turns[y + 1], turns[y + 2], turns[y + 3]) * Q; if (math.dot(p, q) < 0f) q = -q;
                var r = math.normalizesafe(math.lerp(p, q, k), new float4(0f, 0f, 0f, 1f)); into[i] = m.Flip ? new Quaternion(r.x, -r.y, -r.z, r.w) : new Quaternion(r.x, r.y, r.z, r.w);
            }
        }

        /// <summary>Speed over the ground (right, forward) and turning speed at a moment.</summary>
        public Vector2 Speed(in MotionMoment m, out float turning) { ref var c = ref Clips[m.Clip]; int i = Index(c, Mathf.RoundToInt(m.Frame)); turning = m.Flip ? -spin[i] : spin[i]; return new Vector2(m.Flip ? -speed[i].x : speed[i].x, speed[i].y); }
        /// <summary>Where the hips face at a moment, in degrees from the direction in which the recording was made.</summary>
        public float Face(in MotionMoment m) { ref var c = ref Clips[m.Clip]; int f = (int)math.floor(m.Frame); float y = Mathf.LerpAngle(yaw[Index(c, f)], yaw[Index(c, f + 1)], m.Frame - f); return m.Flip ? -y : y; }
        public bool Down(in MotionMoment m, bool left) { ref var c = ref Clips[m.Clip]; int i = Index(c, Mathf.RoundToInt(m.Frame)); return (down[i] & (left != m.Flip ? 1 : 2)) != 0; }
        /// <summary>Seconds of recording left, or plenty for one that repeats.</summary>
        public float Left(in MotionMoment m) => Clips[m.Clip].Loop ? 99f : (Clips[m.Clip].Count - 1 - m.Frame) / Hz;
        /// <summary>Height of the hips above the ground some seconds later in the same recording.</summary>
        public float HipAt(in MotionMoment m, float seconds) { ref var c = ref Clips[m.Clip]; return hips[Index(c, Mathf.RoundToInt(m.Frame + seconds * Hz)) * 3 + 1] * 1e-4f; }
        public int Find(string name) => Array.FindIndex(Clips, c => c.Name == name);
        public int Find(string name, bool loop) => Array.FindIndex(Clips, c => c.Name == name && c.Loop == loop);

        // ---------------------------------------------------------------- searching

        /// <summary>What the body does now and where it is going, seen from the hips. x = right, y = forward.</summary>
        public struct Query
        {
            public float3 BallL, BallR, SpeedL, SpeedR; public float Hip, HipSoon; public float2 Speed, At1, At2, At3, Face1, Face2, Face3;
            internal readonly void Write(Span<float4> o, float4[] k)
            {
                o[0] = new float4(BallL, Hip) * k[0]; o[1] = new float4(BallR, HipSoon) * k[1]; o[2] = new float4(SpeedL, SpeedR.x) * k[2]; o[3] = new float4(SpeedR.yz, Speed) * k[3]; o[4] = new float4(At1, At2) * k[4]; o[5] = new float4(At3, Face1) * k[5]; o[6] = new float4(Face2, Face3) * k[6];
            }
        }

        static float2 Flat(float2 v, bool flip) => flip ? new float2(-v.x, v.y) : v;
        static float3 Flat(float3 v, bool flip) => flip ? new float3(-v.x, v.y, v.z) : v;

        /// <summary>The same description for a recorded frame.</summary>
        public Query Describe(in MotionMoment m)
        {
            var c = Clips[m.Clip]; int f = Mathf.RoundToInt(m.Frame), i = Index(c, f), a = Index(c, f - 1), b = Index(c, f + 1); bool x = m.Flip; Place(c, f, out var at, out var y); float span = (c.Loop ? 2 : math.min(f + 1, c.Count - 1) - math.max(f - 1, 0)) / Hz; span = math.max(span, 1f / Hz);
            Place(c, f - 1, out var pa, out var ya); Place(c, f + 1, out var pb, out var yb); if (!c.Loop) { if (f < 1) { pa = at; ya = y; } if (f > c.Count - 2) { pb = at; yb = y; } }
            float3 World(float3 v, float2 p, float face) { var t = Turn(v.xz, face); return new float3(t.x + p.x, v.y, t.y + p.y); }
            float3 Rate(float3[] ball) { var v = (World(ball[b], pb, yb) - World(ball[a], pa, ya)) / span; var t = Turn(v.xz, -y); return new float3(t.x, v.y, t.y); }
            float pace = c.Pace; float2 Ahead2(float s, out float2 face) { int k = f + (int)math.round(s * pace * Hz); Place(c, k, out var p, out var py); face = Turn(new float2(0f, 1f), py - y); return Turn(p - at, -y); }
            var q = new Query { Hip = hips[i * 3 + 1] * 1e-4f, HipSoon = hips[Index(c, f + (int)math.round(9f * pace)) * 3 + 1] * 1e-4f, Speed = Flat(speed[i] * pace, x) };
            q.BallL = Flat(x ? ballR[i] : ballL[i], x); q.BallR = Flat(x ? ballL[i] : ballR[i], x); q.SpeedL = Flat(Rate(x ? ballR : ballL) * pace, x); q.SpeedR = Flat(Rate(x ? ballL : ballR) * pace, x);
            q.At1 = Flat(Ahead2(Ahead.x, out var f1), x); q.At2 = Flat(Ahead2(Ahead.y, out var f2), x); q.At3 = Flat(Ahead2(Ahead.z, out var f3), x); q.Face1 = Flat(f1, x); q.Face2 = Flat(f2, x); q.Face3 = Flat(f3, x); return q;
        }

        void Prepare()
        {
            // One unit of difference in each column costs about the same, then the more important things count more.
            float3 foot = 2.6f; float3 footSpeed = 0.42f; float hip = 5.5f, soon = 7f, going = 0.75f; float2 a1 = 2.2f, a2 = 1.5f, a3 = 1.05f, face = 1.5f;
            // Somebody who crawls covers little ground, so there every bit of it counts more.
            for (int k = 0; k < 3; k++) { float m = k == 0 ? 1f : k == 1 ? 1.9f : 4.2f; scale[k] = new[] { new float4(foot, hip), new float4(foot, soon), new float4(footSpeed, footSpeed.x), new float4(footSpeed.yz, new float2(going * m)), new float4(a1 * m, a2 * m), new float4(a3 * m, face), new float4(face, face) }; }
            var all = new List<float4>(); var who = new List<int>(); var extra = new List<float>(); Span<float4> row = stackalloc float4[Wide];
            for (int kind = 0; kind < 3; kind++)
            {
                from[kind] = who.Count;
                for (int i = 0; i < Clips.Length; i++)
                {
                    ref var c = ref Clips[i]; if ((int)c.Kind != kind) continue;
                    for (int flip = 0; flip < 2; flip++)
                    {
                        if (flip == 1 && c.NoFlip || flip == 0 && c.OnlyFlip) continue;
                        for (int f = 0; f < c.Count; f++)
                        {
                            // Too close to the end there is nothing left to play, unless the body has come to rest by then.
                            if (!c.Loop && c.Count - 1 - f < 16) break; var m = new MotionMoment { Clip = i, Frame = f, Flip = flip == 1 }; Describe(m).Write(row, scale[kind]); foreach (var v in row) all.Add(v); who.Add((c.Start + f) * 2 + flip); extra.Add(Liked(c));
                        }
                    }
                }
                count[kind] = who.Count - from[kind];
            }
            owner = who.ToArray(); features = new NativeArray<float4>(all.ToArray(), Allocator.Domain); bias = new NativeArray<float>(extra.ToArray(), Allocator.Domain); answer = new NativeArray<float2>(1, Allocator.Domain); clipOf = new int[yaw.Length]; for (int i = 0; i < Clips.Length; i++) for (int f = 0; f < Clips[i].Count; f++) clipOf[Clips[i].Start + f] = i;
        }
        static float Liked(in MotionClip c) => (c.Loop ? 0f : 0.05f) - (c.First ? 0.9f : 0f);
        int[] clipOf;
        public int Candidates(MotionKind kind) => count[(int)kind];

        public float Cost(in Query q, in MotionMoment m)
        {
            var k = scale[math.min((int)Clips[m.Clip].Kind, 2)]; Span<float4> a = stackalloc float4[Wide], b = stackalloc float4[Wide]; q.Write(a, k); Describe(m).Write(b, k); float c = Liked(Clips[m.Clip]); for (int i = 0; i < Wide; i++) c += math.lengthsq(a[i] - b[i]); return c;
        }

        /// <summary>Finds the best moment of a kind that costs less than <paramref name="limit"/>. Returns false if nothing beats it.</summary>
        public bool Search(in Query q, MotionKind kind, float limit, out MotionMoment best, out float cost)
        {
            int k = (int)kind; Span<float4> w = stackalloc float4[Wide]; q.Write(w, scale[k]);
            new Scan { Features = features, Bias = bias, Answer = answer, From = from[k], Count = count[k], Limit = limit, Q0 = w[0], Q1 = w[1], Q2 = w[2], Q3 = w[3], Q4 = w[4], Q5 = w[5], Q6 = w[6] }.Run();
            int at = (int)answer[0].x; cost = answer[0].y; best = default; if (at < 0) return false; int frame = owner[at] >> 1; best.Clip = clipOf[frame]; best.Frame = frame - Clips[best.Clip].Start; best.Flip = (owner[at] & 1) != 0; return true;
        }

        [BurstCompile(FloatMode = FloatMode.Fast)] struct Scan : IJob
        {
            [ReadOnly] public NativeArray<float4> Features; [ReadOnly] public NativeArray<float> Bias; public NativeArray<float2> Answer; public int From, Count; public float Limit; public float4 Q0, Q1, Q2, Q3, Q4, Q5, Q6;
            public void Execute()
            {
                float best = Limit; int at = -1;
                for (int i = From, k = From * Wide; i < From + Count; i++, k += Wide)
                {
                    var d = Features[k + 4] - Q4; float c = Bias[i] + math.dot(d, d); d = Features[k + 5] - Q5; c += math.dot(d, d); d = Features[k + 6] - Q6; c += math.dot(d, d); if (c >= best) continue;
                    d = Features[k] - Q0; c += math.dot(d, d); d = Features[k + 1] - Q1; c += math.dot(d, d); d = Features[k + 2] - Q2; c += math.dot(d, d); d = Features[k + 3] - Q3; c += math.dot(d, d); if (c < best) { best = c; at = i; }
                }
                Answer[0] = new float2(at, best);
            }
        }
    }
}
