using System;
using System.Collections.Generic;
using System.Net;
using Brassfall.Characters;
using Brassfall.Core;
using Brassfall.Modes;
using Brassfall.Sim;
using Brassfall.Weapons;
using Brassfall.World;
using UnityEngine;

namespace Brassfall.Net
{
    /// <summary>Plays on someone else's computer. Your own movement and gun answer at once and are corrected if the host disagrees; everyone else is shown a moment in the past, always smooth.</summary>
    public sealed class NetClient : IDisposable
    {
        public enum Stage { Calling, Playing, Lost, Refused }
        public sealed class Terms { public int Seat, PerTeam, Map; public MatchConfig Config; public uint Tick; }
        struct Look { public bool Alive, Grounded, Aim, Reload; public int Gun, Shots, Health, Armor; public Vector3 At; public float Yaw, Pitch, Height, Lean; }
        sealed class Shot { public uint Tick; public readonly Look[] Of = new Look[32]; }

        public Stage State { get; private set; } = Stage.Calling; public int Reason { get; private set; } public Terms Deal { get; private set; } public readonly NetLink Link = new(); public Match Match { get; private set; }
        /// <summary>Largest and average correction of your own position, in metres, and how often one was needed.</summary>
        public float WorstError { get; private set; } public int Corrections { get; private set; } public int GunFixes { get; private set; } public int Snapshots { get; private set; } public bool[] Person { get; } = new bool[32];
        public event Action<int, bool, string> Talked; public event Action Restart;
        readonly UdpHub hub; readonly IPEndPoint host; readonly ulong a, b; readonly string name; readonly byte[] buffer = new byte[2048], cookie = new byte[16]; bool haveCookie; readonly ByteWriter packet = new(NetLink.MaxPacket), body = new(NetLink.MaxPacket), note = new(600); readonly List<byte[]> mail = new(), early = new(); uint key; double now, nextCall, begun, lastSent;
        readonly LinkedList<Shot> shots = new(); readonly Stack<Shot> spare = new(); double newestAt, jitter; float render = -1f; readonly int[] shown = new int[32];
        const int Ring = 256; readonly PlayerInput[] inputs = new PlayerInput[Ring]; readonly PlayerState[] states = new PlayerState[Ring]; readonly WeaponState[] guns = new WeaponState[Ring]; readonly int[] slots = new int[Ring]; uint newest, unsent; readonly ICollisionWorld world = new PhysicsCollisionWorld(1); readonly MoveConfig move = new(); byte[] latest; bool prime;

        public NetClient(UdpHub hub, IPEndPoint host, ulong a, ulong b, string name, double time) { this.hub = hub; this.host = host; this.a = a; this.b = b; this.name = name; begun = time; }
        public UdpHub Hub => hub;

        public void Update(double time)
        {
            now = time; hub.Flush(now); for (int k = 0; k < 2000; k++) { int n = hub.Receive(buffer, out var from); if (n < 0) break; if (n < 5 || !from.Equals(host)) continue; var r = new ByteReader(buffer, 0, n); uint head = r.U32(); if (head == Wire.Magic) Doorstep(ref r); else if (head == key && key != 0) Inside(ref r); }
            if (State == Stage.Calling) { if (now >= nextCall) { nextCall = now + 0.3; Call(); } if (now - begun > 12) State = Stage.Lost; return; }
            if (State != Stage.Playing) return; if (now - Link.LastHeard > 6.0) { State = Stage.Lost; return; } if (now - lastSent > 0.05) SendInputs();
        }

        void Call()
        {
            packet.Clear(); packet.U32(Wire.Magic); packet.U8(Wire.Hello); packet.U16(Wire.Version); packet.U64(a); packet.U64(b); packet.Text(name, 40); packet.U8(haveCookie ? 16 : 0); packet.Bytes(cookie, 0, 16); while (packet.Length < 64) packet.U8(0); hub.Send(packet.Data, packet.Length, host, now);
        }

        void Doorstep(ref ByteReader r)
        {
            int type = r.U8(); if (type == Wire.Challenge && State == Stage.Calling) { for (int i = 0; i < 16; i++) cookie[i] = (byte)r.U8(); haveCookie = !r.Bad; nextCall = now; }
            else if (type == Wire.Refused) { Reason = r.U8(); State = Stage.Refused; } else if (type == Wire.Bye) { if (r.U32() == key) State = Stage.Lost; }
            else if (type == Wire.Welcome && State == Stage.Calling)
            {
                uint k = r.U32(); var d = new Terms { Seat = r.U8(), PerTeam = r.U8(), Map = r.U8() }; d.Config = new MatchConfig { Mode = (GameMode)Mathf.Min(r.U8(), (int)GameMode.Recovery), RoundsToWin = r.U8(), SwapAfter = r.U8(), KillsToWin = r.U16(), BuyTime = r.F32(), RoundTime = r.F32(), Respawn = r.F32(), Defenders = r.U8() }; d.Tick = r.U32(); if (r.Bad || d.Map >= MapList.All.Length || d.PerTeam is < 1 or > 8 || d.Seat >= d.PerTeam * 2) return; key = k; Deal = d; Link.LastHeard = now; State = Stage.Playing;
            }
        }

        /// <summary>Connects to a match that was begun as a copy with the terms of the deal.</summary>
        public void Attach(Match m)
        {
            Match = m; m.Mirror = MoveOthers; m.Ordered += (kind, arg) => { note.Clear(); note.U8(Wire.Buy); note.U8(kind); note.U8(arg); Link.Send(note); }; var p = m.Player; p.Filter = i => { i = Wire.Rounded(i); return i; }; p.Ticked += AfterTick; foreach (var f in m.All) if (f != m.Me) f.Puppet = true; m.Me.Puppet = true;
            m.Me.Gone(); foreach (var f in m.All) f.Gone(); foreach (var e in early) Letter(e); early.Clear(); prime = true;
        }
        public void Say(string text, bool team) { note.Clear(); note.U8(Wire.Say); note.U8(team ? 1 : 0); note.Text(text, 250); Link.Send(note); }
        public void Report(int who) { note.Clear(); note.U8(Wire.Report); note.U8(who); Link.Send(note); }

        void AfterTick(PlayerInput input, float dt)
        {
            if (!Match.Me.Alive) return; newest = input.Tick; int i = (int)(newest % Ring); inputs[i] = input; states[i] = Match.Player.State; guns[i] = Match.Me.Shooter.State; slots[i] = Match.Me.Shooter.Active; unsent++; SendInputs();
        }

        void SendInputs()
        {
            lastSent = now; body.Clear(); body.U32((uint)Mathf.Max(0, Mathf.RoundToInt(render))); int n = Match != null && Match.Me != null && Match.Me.Alive && newest > 0 ? (int)Math.Min(Math.Min(newest, 5), 5 + unsent) : 0; n = Mathf.Min(n, 14); uint first = newest - (uint)n + 1; body.U32(n > 0 ? first : 0); body.U8(n); for (int i = 0; i < n; i++) Wire.Put(body, inputs[(first + (uint)i) % Ring]); unsent = 0; Link.Pack(packet, key, body, now); hub.Send(packet.Data, packet.Length, host, now);
        }

        void Inside(ref ByteReader r)
        {
            mail.Clear(); if (!Link.Open(ref r, now, mail)) return; foreach (var m in mail) if (Match == null) early.Add(m); else Letter(m); if (r.Left == 0) return;
            if (Match != null) Snapshot(ref r);
        }

        void Letter(byte[] m)
        {
            var r = new ByteReader(m, 0, m.Length); int type = r.U8(), most = Match.All.Count; Fighter Who(int id) => id < most ? Match.All[id] : null;
            switch (type)
            {
                case Wire.Spawn: { var f = Who(r.U8()); var at = r.V3(); float yaw = r.Angle(); if (r.Bad || f == null) return; Match.MirrorSpawn(f, at, yaw); break; }
                case Wire.Kill: { int k = r.U8(); var v = Who(r.U8()); var w = Wire.Weapon(r.U8()); bool head = r.U8() != 0; var d = new Vector3(r.I8(), r.I8(), r.I8()) / 127f; if (r.Bad || v == null) return; v.Fall(new HitInfo { Attacker = k < most ? k : -1, Weapon = w != null ? w.Stats : Match.Blast, Zone = head ? HitZone.Head : HitZone.Chest, Direction = d.sqrMagnitude > 0.1f ? d.normalized : Vector3.down, Point = v.Chest, Speed = 400f }); break; }
                case Wire.Hurt: { var v = Who(r.U8()); int k = r.U8(); float d = r.U8(); int z = r.U8(); if (r.Bad || v == null) return; if (v != Match.Me) v.Health = (z & 128) != 0 ? 0f : Mathf.Max(1f, v.Health - d); else if ((z & 128) != 0) v.Health = 0f; Match.MirrorHurt(v, new HitInfo { Attacker = k < most ? k : -1, Zone = (HitZone)(z & 127), Point = v.Chest, Direction = Vector3.forward }, d); break; }
                case Wire.Wind: { var f = Who(r.U8()); var kind = (Throwable)Mathf.Min(r.U8(), (int)Throwable.Shell); if (!r.Bad && f != null && f != Match.Me) Match.MirrorWind(f, kind); break; }
                case Wire.Thrown: { var kind = (Throwable)Mathf.Min(r.U8(), (int)Throwable.Shell); int owner = r.U8(); var at = r.Place(); var v = r.V3(); if (r.Bad) return; Match.MirrorThrow(owner, kind, at, Vector3.ClampMagnitude(v, 60f), Mathf.Min(0.3f, (float)Link.Rtt * 0.5f)); break; }
                case Wire.Roster: { int n = r.U8(); for (int i = 0; i < n && i < most; i++) { int id = r.U8(); string s = Wire.Clean(r.Text(), 24); if (r.Bad) return; var f = Who(id & 127); if (f == null) continue; Person[f.Id] = (id & 128) != 0; f.DisplayName = s; } break; }
                case Wire.Board: foreach (var c in Match.Rules.Cards) { c.Kills = r.U8(); c.Deaths = r.U8(); c.Assists = r.U8(); c.Heads = r.U8(); c.Money = r.U16(); } break;
                case Wire.CrustDid: { int who = r.U8(); var at = r.Place(); var kind = (Crust)Mathf.Min(r.U8(), 5); if (!r.Bad && who < most) Match.MirrorCrustDid(who, at, kind); break; }
                case Wire.Chat: { int from = r.U8(); bool team = r.U8() != 0; var s = Wire.Clean(r.Text(), 120); if (!r.Bad && from < most) Talked?.Invoke(from, team, s); break; }
                case Wire.Restart: Restart?.Invoke(); break;
            }
        }

        readonly Crust[] crusts = new Crust[32]; readonly int[] flagBy = new int[2]; readonly Vector3[] flagAt = new Vector3[2]; readonly int[] owners = new int[3]; readonly float[] turned = new float[3];
        void Snapshot(ref ByteReader r)
        {
            uint tick = r.U32(), ack = r.U32(); if (shots.Last != null && tick <= shots.Last.Value.Tick) return; var rules = Match.Rules; int flags = r.U8(); var m = new MatchRules.Copy { Phase = (MatchPhase)(flags & 3), Swapped = (flags & 4) != 0, Planted = (flags & 8) != 0, Clock = r.U16() / 100f, Round = r.U8(), West = r.U8(), East = r.U8(), LastWinner = r.I8(), LastEnd = (RoundEnd)Mathf.Min(r.U8(), (int)RoundEnd.Delivered), Winner = r.I8(), Carrier = r.I8(), Worker = r.I8(), WorkDone = r.U8() / 25f }; bool loose = (flags & 16) != 0; int site = (flags & 32) != 0 ? 1 : 0; Vector3 charge = Match.Charge; if (m.Planted || loose) { charge = r.Place(); m.ChargeLeft = r.U8() / 5f; if (m.Planted && site < Match.Sites.Count) m.Site = Match.Sites[site].Label; }
            bool flags_ = Match.Config.Mode == GameMode.Colours; if (flags_) for (int f = 0; f < 2; f++) { flagBy[f] = r.U8(); if (flagBy[f] == 254) flagAt[f] = r.Place(); }
            bool areas = Match.Config.Mode == GameMode.Holdpoints; if (areas) for (int z = 0; z < 3; z++) { owners[z] = Mathf.Clamp(r.I8(), -1, 1); turned[z] = Mathf.Clamp(r.I8() / 100f, -1f, 1f); }
            var mode = Match.Config.Mode; bool infects = Match.Config.Infects; if (infects) for (int i = 0; i < Match.All.Count; i++) crusts[i] = (Crust)Mathf.Min(r.U8(), 5);
            float haul = 0f; int rolls = 0; bool blocked = false; if (mode == GameMode.Convoy) { haul = r.U16() / 65535f; int b = r.U8(); rolls = (b & 3) - 1; blocked = (b & 4) != 0; }
            int crateBy = -1, spot = 0; bool crateOut = false, crateMoved = false; Vector3 crateAt = default; if (mode == GameMode.Recovery) { int b = r.U8(); crateOut = (b & 1) != 0; crateMoved = (b & 2) != 0; spot = b >> 2; crateBy = r.I8(); if (crateBy >= rules.Cards.Length) crateBy = -1; if (crateOut && crateBy < 0) crateAt = r.Place(); }
            var me = Match.Me; var card = rules.Cards[me.Id]; int own = r.U8(); bool alive = (own & 1) != 0; card.Money = r.U16(); string primary = Wire.Weapon(r.U8())?.Id; var owned = new string[WeaponInfo.Places]; var held = new string[WeaponInfo.Places]; for (int i = 0; i < owned.Length; i++) owned[i] = Wire.Weapon(r.U8())?.Id; for (int i = 0; i < held.Length; i++) held[i] = Wire.Weapon(r.U8())?.Id; ulong bought = r.U32(); bought |= (ulong)r.U32() << 32; card.Armor = r.U8(); int t = r.U16(); PlayerState body = default; WeaponState gun = default; var spares = new (int ammo, int reserve)[WeaponInfo.Places]; float health = 0f, armor = 0f, respawn = 0f;
            if (alive) { health = r.U16() / 100f; armor = r.U8(); body = Wire.Player(ref r); gun = Wire.Gun(ref r); for (int i = 0; i < spares.Length; i++) spares[i] = (r.U16(), r.U16()); } else respawn = r.U8() / 10f;
            var s = spare.Count > 0 ? spare.Pop() : new Shot(); s.Tick = tick;
            foreach (var f in Match.All)
            {
                if (f == me) continue; int b = r.U8(); var l = new Look { Alive = (b & 1) != 0, Grounded = (b & 2) != 0, Aim = (b & 4) != 0, Reload = (b & 8) != 0, Gun = b >> 4, Health = -1 }; if (l.Alive) { l.At = r.Place(); l.Yaw = r.Angle(); l.Pitch = r.I8() / 1.4f; l.Height = Mathf.Clamp(r.U8() / 100f, 0.4f, 2f); l.Lean = r.I8() / 100f; l.Shots = r.U8(); if (infects ? (crusts[f.Id] == Crust.None) == (crusts[me.Id] == Crust.None) : f.Team == me.Team) { l.Health = r.U8(); l.Armor = r.U8(); } } s.Of[f.Id] = l;
            }
            if (r.Bad) { spare.Push(s); return; }   // nothing below runs on half a packet
            Snapshots++; shots.AddLast(s); while (shots.Count > 40) { spare.Push(shots.First.Value); shots.RemoveFirst(); } double gap = now - newestAt; if (newestAt > 0) jitter += (Math.Abs(gap - Wire.SnapshotEvery / 60.0) - jitter) * 0.05; newestAt = now;

            card.Primary = null; for (int i = 1; i < owned.Length; i++) card.Long[i] = owned[i]; if (primary != null) card.Primary = primary; card.Sidearm = owned[0]; card.Bought.Clear(); for (int i = 0; i < 64 && i < WeaponCatalog.All.Length; i++) if ((bought >> i & 1) != 0) card.Bought.Add(WeaponCatalog.All[i].Id); card.Kit = (own & 4) != 0; card.Helmet = (own & 8) != 0; card.RespawnIn = respawn; for (int i = 0; i < Economy.Kinds; i++) card.Throwables[i] = t >> (2 * i) & 3; Match.MirrorCharge(charge, loose); foreach (var f in Match.All) if (f != me) rules.Cards[f.Id].Alive = s.Of[f.Id].Alive; card.Alive = alive; int west = rules.Score[0], east = rules.Score[1]; if (infects) for (int i = 0; i < Match.All.Count; i++) { rules.MirrorCrust(i, crusts[i]); Match.All[i].Team = rules.Cards[i].Team; } rules.Apply(m); if (mode == GameMode.Convoy) rules.MirrorHaul(haul, rolls, blocked); if (mode == GameMode.Recovery) { if (crateOut && crateBy < 0) Match.MirrorCrateAt(crateAt); rules.MirrorCrate(crateBy, crateOut, crateMoved, spot, rules.Score[0] > west || rules.Score[1] > east); } if (flags_) for (int f = 0; f < 2; f++) { int by = flagBy[f] < rules.Cards.Length ? flagBy[f] : -1; if (flagBy[f] == 254) Match.MirrorLoose(f, flagAt[f]); rules.MirrorFlag(f, by, flagBy[f] == 255, f == 0 ? rules.Score[1] > east : rules.Score[0] > west); } if (areas) for (int z = 0; z < 3; z++) rules.MirrorArea(z, owners[z], turned[z]); if (!alive || !me.Alive) return;
            me.Health = health; me.Armor = armor; me.Helmet = (own & 2) != 0; var g = me.Shooter; for (int i = 0; i < held.Length; i++) if (g.Slot(i)?.Id != held[i]) { g.Hand(held); break; } Reconcile(ack, body, gun, own >> 4 & 7, spares);
        }

        /// <summary>Compares what the host got for one of my inputs with what I predicted, and replays everything since if they differ.</summary>
        void Reconcile(uint ack, PlayerState body, WeaponState gun, int slot, (int ammo, int reserve)[] spares)
        {
            if (ack == 0 || ack > newest || newest - ack >= Ring - 2) return; int at = (int)(ack % Ring); if (inputs[at].Tick != ack) return; var p = Match.Player; var g = Match.Me.Shooter;
            float error = Vector3.Distance(states[at].Position, body.Position) + Vector3.Distance(states[at].Velocity, body.Velocity) * 0.02f;
            if (error > 0.004f || states[at].Stance != body.Stance)
            {
                if (!prime && error < 3f) { Corrections++; WorstError = Mathf.Max(WorstError, error); } prime = false; states[at] = body; var s = body; for (uint t = ack + 1; t <= newest; t++) { s = PlayerSim.Step(s, inputs[t % Ring], GameInfo.TickDelta, move, world); states[t % Ring] = s; } p.Correct(s);
            }
            if (slots[at] != slot) { if (newest - ack < 30 && g.Active == slots[at] && slots[(newest) % Ring] == slots[at]) { g.Select(slot); GunFixes++; for (uint t = ack; t <= newest; t++) slots[t % Ring] = slot; } return; }
            if (g.Active != slot) return; var had = guns[at]; if (had.Ammo == gun.Ammo && had.Reserve == gun.Reserve && had.Phase == gun.Phase && had.Shots == gun.Shots) return;
            GunFixes++; var w = gun; guns[at] = w; for (uint t = ack + 1; t <= newest; t++) { var i = inputs[t % Ring]; if (slots[t % Ring] != slot) break; WeaponSim.Step(ref w, g.Weapon, i.Has(Buttons.Fire), i.Has(Buttons.Reload), GameInfo.TickDelta); guns[t % Ring] = w; } g.State = w; for (int i = 0; i < spares.Length; i++) g.Stow(i, spares[i].ammo, spares[i].reserve);
        }

        /// <summary>One tick of everyone else, placed between the two snapshots around the moment being shown.</summary>
        void MoveOthers(float dt)
        {
            if (shots.Last == null) return; float back = Mathf.Clamp(4f + (float)jitter * 60f * 2.5f, 4f, 9f), target = shots.Last.Value.Tick + (float)(now - newestAt) * 60f - back; if (render < 0f || Mathf.Abs(target - render) > 30f) render = target; else render += 1f + Mathf.Clamp((target - render) * 0.06f, -0.15f, 0.15f);
            Shot before = null, after = null; for (var n = shots.Last; n != null; n = n.Previous) { if (n.Value.Tick <= render) { before = n.Value; break; } after = n.Value; } before ??= after; after ??= before; float span = after.Tick - before.Tick, k = span > 0f ? Mathf.Clamp01((render - before.Tick) / span) : 0f, late = span > 0f ? 0f : Mathf.Clamp(render - before.Tick, 0f, 6f);
            Shot old = null; if (span <= 0f) for (var n = shots.Last?.Previous; n != null; n = n.Previous) if (n.Value.Tick < before.Tick) { old = n.Value; break; }
            foreach (var f in Match.All)
            {
                if (f == Match.Me || !f.Alive) continue; var x = before.Of[f.Id]; var y = after.Of[f.Id]; if (!x.Alive || !y.Alive) { if (!y.Alive && x.Alive) y = x; else if (y.Alive) x = y; else continue; }
                bool jump = (x.At - y.At).sqrMagnitude > 9f; Vector3 v = span > 0f && !jump ? (y.At - x.At) * (60f / span) : old != null && old.Of[f.Id].Alive && (old.Of[f.Id].At - x.At).sqrMagnitude < 9f ? (x.At - old.Of[f.Id].At) * (60f / (before.Tick - old.Tick)) : default;
                var s = new PlayerState { Position = jump ? y.At : Vector3.Lerp(x.At, y.At, k) + v * (late / 60f), Velocity = v, Yaw = Mathf.LerpAngle(x.Yaw, y.Yaw, k), Pitch = Mathf.Lerp(x.Pitch, y.Pitch, k), Height = Mathf.Lerp(x.Height, y.Height, k), Lean = Mathf.Lerp(x.Lean, y.Lean, k), Grounded = y.Grounded, AirTime = y.Grounded ? 0f : f.State.AirTime + dt }; s.Stance = s.Height > 1.5f ? Stance.Stand : s.Height > 0.95f ? Stance.Crouch : Stance.Prone;
                f.Show(s, (y.Aim ? Buttons.Aim : 0) | (y.Reload ? Buttons.Reload : 0)); f.Shooter.Show(Wire.Weapon(y.Gun), y.Reload, y.Aim, dt); if (y.Health >= 0) { f.Health = y.Health; f.Armor = y.Armor; }
                int due = (x.Shots - shown[f.Id]) & 0xFF; shown[f.Id] = x.Shots; for (int i = 0; i < Mathf.Min(due, 3) && due < 40; i++) f.Shooter.ShowShot(f.State.Eye, f.Input);
            }
        }

        public void Dispose() { if (key != 0) for (int i = 0; i < 3; i++) { packet.Clear(); packet.U32(Wire.Magic); packet.U8(Wire.Bye); packet.U32(key); hub.Send(packet.Data, packet.Length, host, now); } if (hub.Delay > 0) hub.Flush(now + 10); hub.Dispose(); }
    }
}
