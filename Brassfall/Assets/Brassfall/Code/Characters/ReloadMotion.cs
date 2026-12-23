using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Brassfall.Characters
{
    /// <summary>A real person reloading a rifle, recorded: what both hands and every finger do around the gun. Built by ArtSource/Motion/build_motion.py.</summary>
    public sealed class ReloadMotion
    {
        /// <summary>
        /// One moment. Gun = its turn, and At = its place from the head, both seen by somebody who aims straight ahead. Wrist, Hand and Fore (the way
        /// from the wrist to the elbow) are the left arm seen from the gun. Elbow = the right one, seen from the middle of that arm.
        /// Hand looks along the fingers with the palm up.
        /// </summary>
        public struct Moment
        {
            public Quaternion Gun, Hand; public Vector3 At, Wrist, Fore, Elbow;
            public static Moment Lerp(in Moment a, in Moment b, float k) => k <= 0f ? a : k >= 1f ? b : new Moment { Gun = Quaternion.Slerp(a.Gun, b.Gun, k), Hand = Quaternion.Slerp(a.Hand, b.Hand, k), At = Vector3.Lerp(a.At, b.At, k), Wrist = Vector3.Lerp(a.Wrist, b.Wrist, k), Fore = Vector3.Slerp(a.Fore, b.Fore, k), Elbow = Vector3.Lerp(a.Elbow, b.Elbow, k) };
        }

        public const int Fingers = 15;
        /// <summary>Wrist of the right hand in the space of the recorded gun.</summary>
        public static readonly Vector3 Grip = new(0.016f, -0.062f, -0.128f);
        /// <summary>By how much the recorded person has to turn so that the gun points straight ahead at the start.</summary>
        public float Face { get; private set; }
        float[] data; int count, wide; float hz;

        static ReloadMotion one;
        public static ReloadMotion Get() => one ??= Load();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Fresh() => one = null;

        static ReloadMotion Load()
        {
            var file = Resources.Load<TextAsset>("Reload"); if (file == null) throw new MissingReferenceException("Resources/Reload.bytes is missing. Build it with ArtSource/Motion/build_motion.py"); var d = file.bytes; if (d[3] != 'L' || BitConverter.ToInt32(d, 8) != 35) throw new InvalidOperationException("Reload.bytes has another format");
            var m = new ReloadMotion { count = BitConverter.ToInt32(d, 4), wide = BitConverter.ToInt32(d, 8), hz = BitConverter.ToSingle(d, 12), Face = BitConverter.ToSingle(d, 16) }; m.data = MemoryMarshal.Cast<byte, float>(d.AsSpan(20))[..(m.count * m.wide)].ToArray(); Resources.UnloadAsset(file); return m;
        }

        public Moment At(float seconds)
        {
            float f = Mathf.Clamp(seconds * hz, 0f, count - 1.001f); int i = (int)f; return Moment.Lerp(Read(i), Read(i + 1), f - i);
        }
        Moment Read(int i)
        {
            int o = i * wide; Vector3 V(int k) => new(data[o + k], data[o + k + 1], data[o + k + 2]); Quaternion Q(int k) => new(data[o + k], data[o + k + 1], data[o + k + 2], data[o + k + 3]);
            return new Moment { Gun = Q(0), At = V(4), Wrist = V(7), Hand = Q(10), Fore = V(14), Elbow = V(17) };
        }
        /// <summary>How far a finger joint of the left hand is bent at a moment, in degrees. Joints: three each for thumb, index, middle, ring and little finger.</summary>
        public float Bend(float seconds, int joint) { float f = Mathf.Clamp(seconds * hz, 0f, count - 1.001f); int i = (int)f, o = i * wide + 20 + joint; return Mathf.Lerp(data[o], data[o + wide], f - i); }
    }
}
