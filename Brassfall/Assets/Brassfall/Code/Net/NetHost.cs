using System;
using System.Collections.Generic;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Brassfall.Characters;using Brassfall.Core;
using Brassfall.Modes;
using Brassfall.Sim;
using Brassfall.World;
using UnityEngine;

namespace Brassfall.Net
{
    /// <summary>The authority. It takes only button presses from other players and works out everything else itself, so an altered client gains nothing.</summary>
    public sealed class NetHost : IDisposable
    {
        public sealed class Guest
        {
            public int Id; public ulong TokenA, TokenB; public string Name; public uint Key; public IPEndPoint At; public readonly NetLink Link = new();
            internal readonly InputGate Gate = new(); internal float Talk = 4f, Orders = 20f; internal int Lag; internal bool Started;
            /// <summary>Packets that broke a rule. Too many ends the connection.</summary>
            public int Faults;
        }
        public readonly List<Guest> Guests = new(); public readonly Match Match; readonly UdpHub hub; readonly byte[] secret = new byte[32], buffer = new byte[2048]; readonly ByteWriter packet = new(NetLink.MaxPacket), body = new(NetLink.MaxPacket), note = new(600); readonly List<byte[]> mail = new(); readonly Dictionary<(ulong, ulong), int> seats; readonly HashSet<(ulong, ulong)> kicked = new(); readonly byte[] shots = new byte[32]; int boardHash; double now; float boardWait; bool rosterDue;
        /// <summary>Name, team only, text, and the speaker's seat.</summary>
        public event Action<int, bool, string> Talked; public event Action<string> Noted; public string HostName = "Host"; public bool Silent;
        public UdpHub Hub => hub;

        /// <param name="kept">Seats from the match before, so everyone returns to their own team.</param>
        public NetHost(Match match, UdpHub hub, Dictionary<(ulong, ulong), int> kept)
        {
            Match = match; this.hub = hub; seats = kept; using (var r = RandomNumberGenerator.Create()) r.GetBytes(secret); match.Drive = Drive; match.LagOf = id => Find(id)?.Lag ?? 0; match.Ticked += AfterTick;
            match.CrustDid += (who, at, kind) => { if (who >= 0) ToAll(w => { w.U8(Wire.CrustDid); w.U8(who); w.Place(at); w.U8((int)kind); }); };
            match.Spawned += f => ToAll(w => PutSpawn(w, f)); match.Killed += (k, v, info, head) => ToAll(w => { w.U8(Wire.Kill); w.U8(k != null ? k.Id : 255); w.U8(v.Id); w.U8(Wire.IndexOf(info?.Id)); w.U8(head ? 1 : 0); var d = v.LastHit.Direction; w.I8(Mathf.RoundToInt(d.x * 127f)); w.I8(Mathf.RoundToInt(d.y * 127f)); w.I8(Mathf.RoundToInt(d.z * 127f)); });
            match.Hurt += (f, h, d) => { SendHurt(Find(f.Id), f, h, d); if (h.Attacker != f.Id) SendHurt(Find(h.Attacker), f, h, d); };
            match.Winding += f => ToAll(w => { w.U8(Wire.Wind); w.U8(f.Id); w.U8((int)f.Shooter.ThrowKind); });
            match.Thrown += g => ToAll(w => { w.U8(Wire.Thrown); w.U8((int)g.Kind); w.U8(g.Owner); w.Place(g.Position); w.V3(g.Velocity); });
            foreach (var f in match.All) { int id = f.Id; f.Shooter.Fired += () => shots[id]++; }
        }

        Guest Find(int id) { foreach (var g in Guests) if (g.Id == id) return g; return null; }
        void ToAll(Action<ByteWriter> write) { if (Guests.Count == 0) return; note.Clear(); write(note); foreach (var g in Guests) g.Link.Send(note); }
        void To(Guest g, Action<ByteWriter> write) { if (g == null) return; note.Clear(); write(note); g.Link.Send(note); }
        static void PutSpawn(ByteWriter w, Fighter f) { w.U8(Wire.Spawn); w.U8(f.Id); w.V3(f.State.Position); w.Angle(f.State.Yaw); }
        void SendHurt(Guest g, Fighter f, HitInfo h, float d) => To(g, w => { w.U8(Wire.Hurt); w.U8(f.Id); w.U8(h.Attacker < 0 ? 255 : h.Attacker); w.U8(Mathf.Clamp(Mathf.CeilToInt(d), 1, 255)); w.U8((int)h.Zone | (f.Health <= 0.01f ? 128 : 0)); });

        byte[] Cookie(IPEndPoint p, ulong a, ulong b) { using var h = new HMACSHA256(secret); return h.ComputeHash(Encoding.ASCII.GetBytes($"{p}|{a}|{b}")); }

        public void Update(double time)
        {
            now = time; hub.Flush(now); for (int k = 0; k < 2000; k++) { int n = hub.Receive(buffer, out var from); if (n < 0) break; if (n < 5) continue; var r = new ByteReader(buffer, 0, n); uint key = r.U32(); if (key == Wire.Magic) Stranger(ref r, n, from); else Known(key, ref r, from); }
            for (int i = Guests.Count - 1; i >= 0; i--) { var g = Guests[i]; g.Talk = Mathf.Min(4f, g.Talk + Time.unscaledDeltaTime); g.Orders = Mathf.Min(20f, g.Orders + Time.unscaledDeltaTime * 8f); if (now - g.Link.LastHeard > 6.0) Drop(g, "lost the connection"); else if (g.Faults > 40) { kicked.Add((g.TokenA, g.TokenB)); Drop(g, "was removed for sending invalid data"); } else if (g.Link.Choked) Drop(g, "fell too far behind"); }
            if (rosterDue) { rosterDue = false; ToAll(PutRoster); }
        }

        /// <summary>A newcomer must first prove that packets really reach the address it claims, so this host cannot be used to flood someone else.</summary>
        void Stranger(ref ByteReader r, int size, IPEndPoint from)
        {
            int type = r.U8(); if (type == Wire.Bye) { uint key = r.U32(); foreach (var g in Guests) if (g.Key == key && g.At.Equals(from)) { Drop(g, "left"); return; } return; }
            if (type != Wire.Hello || size < 64) return; int version = r.U16(); ulong a = r.U64(), b = r.U64(); string name = r.Text(); int cookie = r.U8(); if (r.Bad) return; var real = Cookie(from, a, b);
            if (cookie != 16) { packet.Clear(); packet.U32(Wire.Magic); packet.U8(Wire.Challenge); packet.Bytes(real, 0, 16); hub.Send(packet.Data, packet.Length, from, now); return; }
            int wrong = 0; for (int i = 0; i < 16; i++) wrong |= r.U8() ^ real[i]; if (r.Bad || wrong != 0) return;
            if (version != Wire.Version) { Refuse(from, Wire.RefusedVersion); return; } if (kicked.Contains((a, b))) { Refuse(from, Wire.RefusedKicked); return; }
            foreach (var g in Guests) if (g.TokenA == a && g.TokenB == b) { if (g.At.Equals(from)) { if (!g.Started) SendWelcome(g); return; } Drop(g, null); break; }
            int seat = SeatFor(a, b); if (seat < 0) { Refuse(from, Wire.RefusedFull); return; } Admit(a, b, name, from, seat);
        }
        void Refuse(IPEndPoint to, byte why) { packet.Clear(); packet.U32(Wire.Magic); packet.U8(Wire.Refused); packet.U8(why); hub.Send(packet.Data, packet.Length, to, now); }

        int SeatFor(ulong a, ulong b)
        {
            bool Free(int i) => !Match.Human[i] && (Match.Me == null || Match.Me.Id != i); if (seats.TryGetValue((a, b), out int own) && own < Match.All.Count && Free(own)) return own;
            if (Match.Config.Solo) { foreach (var f in Match.All) if (Free(f.Id)) return f.Id; return -1; }
            int best = -1, fewest = 99; for (int t = 0; t < (Match.Config.Waves || Match.Config.Infects ? 1 : 2); t++) { int people = 0, open = -1; foreach (var f in Match.All) if (f.Team == t) { if (Free(f.Id)) { if (open < 0) open = f.Id; } else people++; } if (open >= 0 && people < fewest) { fewest = people; best = open; } } return best;
        }

        void Admit(ulong a, ulong b, string name, IPEndPoint from, int seat)
        {
            var k = new byte[4]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(k); name = Wire.Clean(name, 16); if (name.Length == 0) name = "Player"; var g = new Guest { Id = seat, TokenA = a, TokenB = b, Name = name, At = from, Key = BitConverter.ToUInt32(k, 0) | 1u }; if (g.Key == Wire.Magic) g.Key += 2; g.Link.LastHeard = now; seats[(a, b)] = seat;
            Match.Seat(seat, name); Guests.Add(g); SendWelcome(g); foreach (var f in Match.All) if (f.Alive) To(g, w => PutSpawn(w, f)); rosterDue = true; boardHash = 0; Noted?.Invoke(name + " joined");
        }
        void SendWelcome(Guest g)
        {
            var c = Match.Config; packet.Clear(); packet.U32(Wire.Magic); packet.U8(Wire.Welcome); packet.U32(g.Key); packet.U8(g.Id); packet.U8(Match.PerTeam); packet.U8(MapList.Now); packet.U8((int)c.Mode); packet.U8(c.RoundsToWin); packet.U8(c.SwapAfter); packet.U16(c.KillsToWin); packet.F32(c.BuyTime); packet.F32(c.RoundTime); packet.F32(c.Respawn); packet.U8(c.Defenders); packet.U32(Match.TickNow); hub.Send(packet.Data, packet.Length, g.At, now);
        }

        public void Drop(Guest g, string why) { Guests.Remove(g); Match.Seat(g.Id, null); rosterDue = true; if (why != null) Noted?.Invoke(g.Name + " " + why); }
        public void Kick(int id) { var g = Find(id); if (g == null) return; kicked.Add((g.TokenA, g.TokenB)); Refuse(g.At, Wire.RefusedKicked); Drop(g, "was removed by the host"); }

        void Known(uint key, ref ByteReader r, IPEndPoint from)
        {
            Guest g = null; foreach (var x in Guests) if (x.Key == key && x.At.Equals(from)) { g = x; break; } if (g == null) return; mail.Clear(); if (!g.Link.Open(ref r, now, mail)) { g.Faults++; return; } g.Started = true;
            foreach (var m in mail) Order(g, m); if (r.Left == 0) return; uint view = r.U32(), first = r.U32(); int n = r.U8(); if (n > 16) { g.Faults++; return; }
            g.Lag = (int)Mathf.Clamp((long)Match.TickNow - view, 0, Wire.MaxLag);
            for (int i = 0; i < n; i++) { var input = Wire.Input(ref r); if (r.Bad) { g.Faults++; return; } g.Gate.Add(first + (uint)i, input); }
        }

        void Order(Guest g, byte[] m)
        {
            var r = new ByteReader(m, 0, m.Length); int type = r.U8();
            if (type == Wire.Buy) { int kind = r.U8(), arg = r.U8(); if (r.Bad || (g.Orders -= 1f) < 0f) { g.Faults++; return; } Match.Shop(g.Id, kind, arg); }
            else if (type == Wire.Say) { bool team = r.U8() != 0; var text = Wire.Clean(r.Text(), 120); if (r.Bad || text.Length == 0 || (g.Talk -= 1f) < 0f) return; Broadcast(g.Id, team, text); }
            else if (type == Wire.Report) { int who = r.U8(); if (!r.Bad && who < Match.All.Count && (g.Talk -= 2f) > -1f) Noted?.Invoke($"{g.Name} reported {Match.All[who].DisplayName}"); }
            else g.Faults++;
        }
        public void Broadcast(int from, bool team, string text)
        {
            foreach (var g in Guests) if (!team || Match.TeamOf(g.Id) == Match.TeamOf(from)) To(g, w => { w.U8(Wire.Chat); w.U8(from); w.U8(team ? 1 : 0); w.Text(text, 250); }); if (!team || Match.Me == null || Match.Me.Team == Match.TeamOf(from)) Talked?.Invoke(from, team, text);
        }
        public void Restarting() { ToAll(w => w.U8(Wire.Restart)); for (int i = 0; i < 3; i++) foreach (var g in Guests) { g.Link.Pack(packet, g.Key, null, now + i); hub.Send(packet.Data, packet.Length, g.At, now); } }

        /// <summary>Hands the match at most as many ticks of input as real time has passed, so sending faster never makes anyone faster.</summary>
        int Drive(Fighter f, PlayerInput[] into)
        {
            var g = Find(f.Id); return g == null ? 0 : g.Gate.Take(into, f.Input.Yaw, f.Input.Pitch, Match.FixedStep);
        }

        void AfterTick()
        {
            if (Guests.Count == 0 || Silent) return; boardWait -= Match.FixedStep; if (boardWait <= 0f) { boardWait = 0.5f; int h = 17; foreach (var c in Match.Rules.Cards) h = h * 31 + c.Kills * 7 + c.Deaths * 13 + c.Assists * 3 + c.Money + c.Heads; if (h != boardHash) { boardHash = h; ToAll(PutBoard); } }
            if (Match.TickNow % Wire.SnapshotEvery != 0) return; foreach (var g in Guests) { PutSnapshot(body, g); g.Link.Pack(packet, g.Key, body, now); hub.Send(packet.Data, packet.Length, g.At, now); }
        }
        void PutRoster(ByteWriter w) { w.U8(Wire.Roster); w.U8(Match.All.Count); foreach (var f in Match.All) { bool host = f == Match.Me; w.U8(f.Id | (host || Match.Human[f.Id] ? 128 : 0)); w.Text(host ? HostName : f.DisplayName, 32); } }
        void PutBoard(ByteWriter w) { w.U8(Wire.Board); foreach (var c in Match.Rules.Cards) { w.U8(Mathf.Min(255, c.Kills)); w.U8(Mathf.Min(255, c.Deaths)); w.U8(Mathf.Min(255, c.Assists)); w.U8(Mathf.Min(255, c.Heads)); w.U16(c.Money); } }

        void PutSnapshot(ByteWriter w, Guest g)
        {
            var r = Match.Rules; w.Clear(); w.U32(Match.TickNow); w.U32(g.Gate.Last);
            w.U8((int)r.Phase | (r.Swapped ? 4 : 0) | (r.Planted ? 8 : 0) | (Match.ChargeLoose ? 16 : 0) | (r.Site != null && Match.Sites.Count > 1 && r.Site == Match.Sites[1].Label ? 32 : 0)); w.U16(Mathf.Clamp(Mathf.RoundToInt(r.Clock * 100f), 0, 65535)); w.U8(r.Round); w.U8(r.Score[0]); w.U8(r.Score[1]); w.I8(r.LastWinner); w.U8((int)r.LastEnd); w.I8(r.Winner);
            int team = Match.TeamOf(g.Id); w.I8(team == r.Attackers ? r.Carrier : -1); w.I8(r.Worker); w.U8(Mathf.RoundToInt(r.WorkDone * 25f)); if (r.Planted || Match.ChargeLoose) { w.Place(Match.Charge); w.U8(Mathf.CeilToInt(r.ChargeLeft * 5f)); }
            if (Match.Config.Mode == GameMode.Colours) for (int t = 0; t < 2; t++) { bool down = !r.FlagHome[t] && r.FlagBy[t] < 0; w.U8(r.FlagHome[t] ? 255 : down ? 254 : r.FlagBy[t]); if (down) w.Place(Match.FlagAt(t)); }
            if (Match.Config.Mode == GameMode.Holdpoints) for (int z = 0; z < 3; z++) { w.I8(r.Owner[z]); w.I8(Mathf.RoundToInt(r.Turned[z] * 100f)); }
            if (Match.Config.Infects) foreach (var p in r.Cards) w.U8((int)p.Crust);
            if (Match.Config.Mode == GameMode.Convoy) { w.U16(Mathf.RoundToInt(r.Progress * 65535f)); w.U8(r.Rolling + 1 | (r.Blocked ? 4 : 0)); }
            if (Match.Config.Mode == GameMode.Recovery) { w.U8((r.CrateOut ? 1 : 0) | (r.CrateMovedYet ? 2 : 0) | Mathf.Max(0, r.CrateSpot) << 2); w.I8(r.CrateBy); if (r.CrateOut && r.CrateBy < 0) w.Place(Match.CrateAt); }
            var me = Match.All[g.Id]; var c = r.Cards[g.Id]; w.U8((me.Alive ? 1 : 0) | (me.Helmet ? 2 : 0) | (c.Kit ? 4 : 0) | (c.Helmet ? 8 : 0) | (me.Shooter.Active << 4)); w.U16(c.Money); w.U8(Wire.IndexOf(c.Primary)); foreach (var id in c.Guns()) w.U8(Wire.IndexOf(id)); for (int i = 0; i < WeaponInfo.Places; i++) w.U8(Wire.IndexOf(me.Shooter.Slot(i)?.Id)); ulong bought = 0; foreach (var id in c.Bought) bought |= 1ul << Wire.IndexOf(id); w.U32((uint)bought); w.U32((uint)(bought >> 32)); w.U8(c.Armor); int carried = 0; for (int i = 0; i < Economy.Kinds; i++) carried |= c.Throwables[i] << 2 * i; w.U16(carried);
            if (me.Alive) { w.U16(Mathf.CeilToInt(me.Health * 100f)); w.U8(Mathf.CeilToInt(me.Armor)); Wire.Put(w, me.State); Wire.Put(w, me.Shooter.State); for (int i = 0; i < WeaponInfo.Places; i++) { var other = me.Shooter.Stored(i); w.U16(other.Ammo); w.U16(other.Reserve); } } else w.U8(Mathf.Clamp(Mathf.CeilToInt(c.RespawnIn * 10f), 0, 255));
            foreach (var f in Match.All)
            {
                if (f.Id == g.Id) continue; var s = f.State; w.U8((f.Alive ? 1 : 0) | (s.Grounded ? 2 : 0) | (f.Shooter.Aim01 > 0.5f ? 4 : 0) | (f.Shooter.State.Phase == WeaponPhase.Reloading ? 8 : 0) | (Mathf.Clamp(Wire.IndexOf(f.Shooter.Info.Id), 0, 15) << 4)); if (!f.Alive) continue;
                w.Place(s.Position); w.Angle(f.Input.Yaw); w.I8(Mathf.RoundToInt(f.Input.Pitch * 1.4f)); w.U8(Mathf.RoundToInt(s.Height * 100f)); w.I8(Mathf.RoundToInt(s.Lean * 100f)); w.U8(shots[f.Id]); if (f.Team == team) { w.U8(Mathf.Min(255, Mathf.CeilToInt(f.Health))); w.U8(Mathf.CeilToInt(f.Armor)); }
            }
        }
        public void Dispose() { foreach (var g in Guests) { packet.Clear(); packet.U32(Wire.Magic); packet.U8(Wire.Bye); packet.U32(g.Key); hub.Send(packet.Data, packet.Length, g.At, now); } hub.Dispose(); }
    }
}
