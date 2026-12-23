using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;

namespace Brassfall.Net
{
    /// <summary>A UDP socket read on the main thread. It can also pretend to be a bad connection, for testing.</summary>
    public sealed class UdpHub : IDisposable
    {
        struct Held { public double At; public byte[] Data; public EndPoint To; }
        readonly Socket socket; readonly List<Held> held = new(); readonly Random rng = new(7); EndPoint from = new IPEndPoint(IPAddress.Any, 0);
        /// <summary>Test settings: extra one-way delay and its variation in seconds, and the share of packets thrown away.</summary>
        public double Delay, Jitter, Loss;
        public int Port => ((IPEndPoint)socket.LocalEndPoint).Port;

        public UdpHub(IPAddress bind, int port, bool broadcast = false)
        {
            socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false, ReceiveBufferSize = 1 << 20, SendBufferSize = 1 << 20, EnableBroadcast = broadcast };
            if (broadcast) socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true); socket.Bind(new IPEndPoint(bind, port));
        }

        public void Send(byte[] data, int length, EndPoint to, double now)
        {
            if (Loss > 0 && rng.NextDouble() < Loss) return;
            if (Delay > 0 || Jitter > 0) { var b = new byte[length]; Buffer.BlockCopy(data, 0, b, 0, length); held.Add(new Held { At = now + Delay + rng.NextDouble() * Jitter, Data = b, To = to }); return; }
            Out(data, length, to);
        }
        void Out(byte[] data, int length, EndPoint to) { try { socket.SendTo(data, 0, length, SocketFlags.None, to); } catch (SocketException) { } }
        public void Flush(double now) { for (int i = 0; i < held.Count; i++) if (held[i].At <= now) { Out(held[i].Data, held[i].Data.Length, held[i].To); held.RemoveAt(i--); } }

        /// <summary>Returns the next waiting packet, or -1.</summary>
        public int Receive(byte[] into, out IPEndPoint sender)
        {
            sender = null; for (int tries = 0; tries < 8; tries++)
            {
                try { if (socket.Available <= 0) return -1; int n = socket.ReceiveFrom(into, 0, into.Length, SocketFlags.None, ref from); sender = (IPEndPoint)from; from = new IPEndPoint(IPAddress.Any, 0); return n; }
                catch (SocketException e) when (e.SocketErrorCode is SocketError.ConnectionReset or SocketError.MessageSize) { }   // the other side is gone, or sent something oversized
                catch (SocketException) { return -1; }
            }
            return -1;
        }
        public void Dispose() => socket.Close();
    }
}
