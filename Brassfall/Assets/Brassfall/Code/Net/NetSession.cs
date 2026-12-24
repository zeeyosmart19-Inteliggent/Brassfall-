using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Brassfall.Core;
using Brassfall.Modes;
using UnityEngine;

namespace Brassfall.Net
{
    /// <summary>Keeps the connection alive while scenes reload, finds games on the local network and carries the chat.</summary>
    [DefaultExecutionOrder(-60)]
    public sealed class NetSession : MonoBehaviour
    {
        public enum Role { None, Host, Client }
        public sealed class Found { public IPEndPoint At; public string Name; public int Mode, Map, People, Seats; public double Seen; }
        public struct Line { public int From; public string Name, Text; public bool Team, System; public int Side; public float At; }
        static NetSession one; public static NetSession Get { get { if (one == null) { one = new GameObject("NetSession").AddComponent<NetSession>(); DontDestroyOnLoad(one.gameObject); } return one; } }
        public static bool Online => one != null && one.Now != Role.None;
        public Role Now { get; private set; } public NetHost Host { get; private set; } public NetClient Client { get; private set; } public readonly List<Found> Games = new(); public readonly List<Line> Chat = new(); public readonly HashSet<string> Muted = new();
        /// <summary>Set before a reload when this client should call the same host again.</summary>
        public bool Rejoin; public event Action<Line> Spoken;
        readonly Dictionary<(ulong, ulong), int> seats = new(); UdpHub hub, ear, beacon; IPEndPoint target; double beaconAt; readonly byte[] buffer = new byte[512]; readonly ByteWriter note = new(200); Match match; ulong a, b; float mark; long markIn, markOut;
        /// <summary>Kilobits per second, measured over the last second. For a host this is per guest.</summary>
        public float KbpsIn { get; private set; } public float KbpsOut { get; private set; }
        public double Clock => Time.realtimeSinceStartupAsDouble;
        static string Arg(string key) { var x = Environment.GetCommandLineArgs(); int i = Array.IndexOf(x, key); return i >= 0 && i + 1 < x.Length ? x[i + 1] : null; }

        void Awake()
        {
            // A random number that lets a host give you your old seat back. It says nothing about you or this computer.
            string s = Arg("-bfToken") ?? PlayerPrefs.GetString("bf.seat", ""); if (s.Length != 32 || !ulong.TryParse(s[..16], NumberStyles.HexNumber, null, out a) || !ulong.TryParse(s[16..], NumberStyles.HexNumber, null, out b)) { var r = new byte[16]; using (var g = RandomNumberGenerator.Create()) g.GetBytes(r); a = BitConverter.ToUInt64(r, 0); b = BitConverter.ToUInt64(r, 8); PlayerPrefs.SetString("bf.seat", a.ToString("x16") + b.ToString("x16")); }
        }
        UdpHub Rough(UdpHub h) { if (double.TryParse(Arg("-bfNetDelay"), NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) h.Delay = d / 1000.0; if (double.TryParse(Arg("-bfNetLoss"), NumberStyles.Float, CultureInfo.InvariantCulture, out double l)) h.Loss = l / 100.0; if (h.Delay > 0) h.Jitter = 0.008; return h; }

        public bool Open(Match m, bool local = false)
        {
            match = m; if (Now != Role.Host) { Close(); try { hub = Rough(new UdpHub(local ? IPAddress.Loopback : IPAddress.Any, int.TryParse(Arg("-bfPort"), out int p) ? p : Wire.Port)); if (!local) beacon = new UdpHub(IPAddress.Any, 0, true); } catch (SocketException e) { Debug.LogWarning("Could not open the game port: " + e.SocketErrorCode); hub?.Dispose(); hub = null; return false; } Now = Role.Host; }
            Host = new NetHost(m, hub, seats) { HostName = GameOptions.PlayerName }; if (m.Me != null) m.Me.DisplayName = GameOptions.PlayerName; Host.Talked += Hear; Host.Noted += Note; return true;
        }

        public static bool Parse(string text, out IPEndPoint at)
        {
            at = null; text = (text ?? "").Trim(); int port = Wire.Port, c = text.LastIndexOf(':'); if (c > 0) { if (!int.TryParse(text[(c + 1)..], out port) || port is < 1 or > 65535) return false; text = text[..c]; } if (text.Split('.').Length != 4 || !IPAddress.TryParse(text, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork) return false; at = new IPEndPoint(ip, port); return true;
        }
        public void Call(IPEndPoint at) { var keep = at; Close(); target = keep; hub = Rough(new UdpHub(IPAddress.Equals(at.Address, IPAddress.Loopback) ? IPAddress.Loopback : IPAddress.Any, 0)); Client = new NetClient(hub, at, a, b, GameOptions.PlayerName, Clock); Client.Talked += Hear; Now = Role.Client; Rejoin = false; }
        public void CallAgain() { if (target != null) Call(target); }
        public void Close() { if (Host != null) Host.Dispose(); else if (Client != null) Client.Dispose(); else hub?.Dispose(); beacon?.Dispose(); Host = null; Client = null; hub = beacon = null; Now = Role.None; markIn = markOut = 0; if (!Rejoin) { seats.Clear(); Chat.Clear(); } }

        public void Search(bool on)
        {
            if (!on) { ear?.Dispose(); ear = null; Games.Clear(); return; } if (ear != null) return; try { ear = new UdpHub(IPAddress.Any, Wire.BeaconPort, true); } catch (SocketException) { ear = null; }
        }

        public void Say(string text, bool team) { text = Wire.Clean(text, 120); if (text.Length == 0) return; if (Client != null) Client.Say(text, team); else if (Host != null && match != null && match.Me != null) Host.Broadcast(match.Me.Id, team, text); }
        void Hear(int from, bool team, string text)
        {
            var m = Client != null ? Client.Match : match; if (m == null || from >= m.All.Count) return; var f = m.All[from]; if (Muted.Contains(f.DisplayName)) return; Add(new Line { From = from, Name = f.DisplayName, Text = text, Team = team, Side = f.Team });
        }
        void Note(string text) => Add(new Line { From = -1, Name = "", Text = text, System = true });
        void Add(Line l) { l.At = Time.unscaledTime; Chat.Add(l); if (Chat.Count > 60) Chat.RemoveAt(0); Spoken?.Invoke(l); }

        void Update()
        {
            Host?.Update(Clock); Client?.Update(Clock);
            if (Host != null && beacon != null && Clock - beaconAt > 1.0) { beaconAt = Clock; int people = Host.Guests.Count + (match.Me != null ? 1 : 0); note.Clear(); note.U32(Wire.Magic); note.U8(Wire.Beacon); note.U16(Wire.Version); note.U16(hub.Port); note.U8((int)match.Config.Mode); note.U8(MapList.Now); note.U8(people); note.U8(match.Config.Waves ? match.Config.Defenders : match.PerTeam * 2); note.Text(GameOptions.PlayerName, 40); beacon.Send(note.Data, note.Length, new IPEndPoint(IPAddress.Broadcast, Wire.BeaconPort), Clock); }
            if (ear != null)
            {
                for (int k = 0; k < 50; k++)
                {
                    int n = ear.Receive(buffer, out var from); if (n < 0) break; var r = new ByteReader(buffer, 0, n); if (r.U32() != Wire.Magic || r.U8() != Wire.Beacon || r.U16() != Wire.Version) continue; int port = r.U16(), mode = r.U8(), map = r.U8(), people = r.U8(), all = r.U8(); string name = Wire.Clean(r.Text(), 16); if (r.Bad || port == 0) continue; var at = new IPEndPoint(from.Address, port);
                    var f = Games.Find(g => g.At.Equals(at)); if (f == null) { if (Games.Count >= 20) continue; Games.Add(f = new Found { At = at }); } f.Name = name; f.Mode = Mathf.Min(mode, (int)Sim.GameMode.Recovery); f.Map = Mathf.Min(map, MapList.All.Length - 1); f.People = people; f.Seats = all; f.Seen = Clock;
                }
                Games.RemoveAll(g => Clock - g.Seen > 4);
            }
            if (Time.unscaledTime - mark < 1f) return; float s = Time.unscaledTime - mark; mark = Time.unscaledTime; long i = 0, o = 0; int peers = 1; if (Client != null) { i = Client.Link.BytesIn; o = Client.Link.BytesOut; } else if (Host != null) { foreach (var g in Host.Guests) { i += g.Link.BytesIn; o += g.Link.BytesOut; } peers = Mathf.Max(1, Host.Guests.Count); } KbpsIn = Mathf.Max(0, (i - markIn) * 0.008f / s / peers); KbpsOut = Mathf.Max(0, (o - markOut) * 0.008f / s / peers); markIn = i; markOut = o;
        }
        void OnApplicationQuit() { Rejoin = false; Close(); ear?.Dispose(); }
    }
}
