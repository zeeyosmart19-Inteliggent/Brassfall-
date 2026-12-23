using System;
using System.Text;
using UnityEngine;

namespace Brassfall.Net
{
    /// <summary>Writes one packet into a fixed buffer. Running out of room sets Full instead of throwing.</summary>
    public sealed class ByteWriter
    {
        public readonly byte[] Data; public int Length { get; private set; } public bool Full { get; private set; }
        public ByteWriter(int size) => Data = new byte[size];
        public void Clear() { Length = 0; Full = false; }
        public int Room => Data.Length - Length;
        bool Take(int n) { if (Length + n > Data.Length) { Full = true; return false; } return true; }
        public void U8(int v) { if (Take(1)) Data[Length++] = (byte)v; }
        public void I8(int v) => U8((byte)(sbyte)Mathf.Clamp(v, -128, 127));
        public void U16(int v) { if (!Take(2)) return; Data[Length++] = (byte)v; Data[Length++] = (byte)(v >> 8); }
        public void I16(int v) => U16((ushort)(short)Mathf.Clamp(v, short.MinValue, short.MaxValue));
        public void U32(uint v) { if (!Take(4)) return; for (int i = 0; i < 4; i++) Data[Length++] = (byte)(v >> (8 * i)); }
        public void U64(ulong v) { U32((uint)v); U32((uint)(v >> 32)); }
        public void F32(float v) => U32((uint)BitConverter.SingleToInt32Bits(v));
        public void V3(Vector3 v) { F32(v.x); F32(v.y); F32(v.z); }
        /// <summary>Position to 4 mm, in six bytes. Covers 128 m in every direction.</summary>
        public void Place(Vector3 v) { I16(Mathf.RoundToInt(v.x * 256f)); I16(Mathf.RoundToInt(v.y * 256f)); I16(Mathf.RoundToInt(v.z * 256f)); }
        public void Angle(float degrees) => U16(Mathf.RoundToInt(Mathf.Repeat(degrees, 360f) * (65536f / 360f)) & 0xFFFF);
        public void Bytes(byte[] b, int from, int n) { if (!Take(n)) return; Buffer.BlockCopy(b, from, Data, Length, n); Length += n; }
        public void Text(string s, int most) { var b = Encoding.UTF8.GetBytes(s ?? ""); int n = Mathf.Min(b.Length, Mathf.Min(most, 255)); while (n > 0 && n < b.Length && (b[n] & 0xC0) == 0x80) n--; U8(n); Bytes(b, 0, n); }
    }

    /// <summary>Reads a packet that may be cut short or hostile. Any overrun sets Bad and returns zeros from then on.</summary>
    public struct ByteReader
    {
        readonly byte[] data; readonly int end; int at; public bool Bad { get; private set; }
        public ByteReader(byte[] d, int from, int length) { data = d; at = from; end = from + length; Bad = length < 0 || end > d.Length; }
        public readonly int Left => end - at; public readonly int At => at; public readonly byte[] Data => data;
        bool Take(int n) { if (Bad || n < 0 || at + n > end) { Bad = true; return false; } return true; }
        public int U8() => Take(1) ? data[at++] : 0;
        public int I8() => (sbyte)U8();
        public int U16() { if (!Take(2)) return 0; int v = data[at] | data[at + 1] << 8; at += 2; return v; }
        public int I16() => (short)U16();
        public uint U32() { if (!Take(4)) return 0; uint v = (uint)(data[at] | data[at + 1] << 8 | data[at + 2] << 16 | data[at + 3] << 24); at += 4; return v; }
        public ulong U64() => U32() | (ulong)U32() << 32;
        /// <summary>Never returns NaN or infinity, which could otherwise poison the simulation.</summary>
        public float F32() { float f = BitConverter.Int32BitsToSingle((int)U32()); if (float.IsNaN(f) || float.IsInfinity(f)) { Bad = true; return 0f; } return f; }
        public Vector3 V3() => new(F32(), F32(), F32());
        public Vector3 Place() => new(I16() / 256f, I16() / 256f, I16() / 256f);
        public float Angle() => U16() * (360f / 65536f);
        public string Text() { int n = U8(); if (!Take(n)) return ""; var s = Encoding.UTF8.GetString(data, at, n); at += n; return s; }
        public ByteReader Slice(int n) { if (!Take(n)) return new ByteReader(data, 0, 0); var r = new ByteReader(data, at, n); at += n; return r; }
    }
}
