using System;
using System.Collections.Generic;

namespace Brassfall.Net
{
    /// <summary>One conversation over UDP. State goes out once and may be lost; messages are repeated until they arrive, and are delivered in order.</summary>
    public sealed class NetLink
    {
        public const int MaxPacket = 1200; const int Header = 11;
        sealed class Letter { public ushort Id; public byte[] Data; public double Sent = -1; }
        readonly List<Letter> waiting = new(); readonly SortedDictionary<int, byte[]> early = new(); ushort nextOut = 1, lastIn; ushort echo; bool haveEcho; double echoAt;
        public double Rtt { get; private set; } = 0.1; public double LastHeard; public long BytesIn, BytesOut; public int Waiting => waiting.Count;
        /// <summary>A peer that never confirms anything must not make this side store without limit.</summary>
        public bool Choked => waiting.Count > 512;

        public void Send(ByteWriter w) { var b = new byte[w.Length]; Buffer.BlockCopy(w.Data, 0, b, 0, w.Length); waiting.Add(new Letter { Id = nextOut++, Data = b }); }

        /// <summary>Builds one packet: confirmations, due messages, then the unreliable body.</summary>
        public void Pack(ByteWriter to, uint key, ByteWriter body, double now)
        {
            to.Clear(); to.U32(key); to.U16((int)((long)(now * 1000) & 0xFFFF)); to.U16(haveEcho ? (int)((echo + (long)((now - echoAt) * 1000)) & 0xFFFF) : 0); to.U16(lastIn); int countAt = to.Length; to.U8(0); int n = 0, room = Math.Min(to.Room, MaxPacket - to.Length) - (body?.Length ?? 0);
            foreach (var l in waiting)
            {
                if (l.Sent >= 0 && now - l.Sent < Rtt * 1.25 + 0.04) continue; if (l.Data.Length + 4 > room || n == 255) break;
                to.U16(l.Id); to.U16(l.Data.Length); to.Bytes(l.Data, 0, l.Data.Length); room -= l.Data.Length + 4; l.Sent = now; n++;
            }
            to.Data[countAt] = (byte)n; if (body != null) to.Bytes(body.Data, 0, body.Length); BytesOut += to.Length + 28;
        }
        static bool Newer(ushort a, ushort b) => (short)(a - b) > 0;

        /// <summary>Reads a packet whose key was already checked. Returns false when it is malformed.</summary>
        public bool Open(ref ByteReader r, double now, List<byte[]> messages)
        {
            BytesIn += r.Left + 32; int stamp = r.U16(), back = r.U16(); ushort acked = (ushort)r.U16(); int n = r.U8(); if (r.Bad) return false; echo = (ushort)stamp; echoAt = now; LastHeard = now;
            if (back != 0) { int ms = (int)(((long)(now * 1000) - back) & 0xFFFF); if (ms < 3000) Rtt += (ms / 1000.0 - Rtt) * 0.1; }
            haveEcho = true;
            for (int i = waiting.Count - 1; i >= 0; i--) if (!Newer(waiting[i].Id, acked)) waiting.RemoveAt(i);
            for (int i = 0; i < n; i++)
            {
                ushort id = (ushort)r.U16(); int len = r.U16(); var part = r.Slice(len); if (r.Bad) return false; if (!Newer(id, lastIn) || (ushort)(id - lastIn) > 1024) continue;
                if (!early.ContainsKey(id)) { var b = new byte[len]; Buffer.BlockCopy(part.Data, part.At, b, 0, len); early[id] = b; }
            }
            while (early.TryGetValue((ushort)(lastIn + 1), out var next)) { lastIn++; early.Remove(lastIn); messages.Add(next); }
            return true;
        }
    }
}
