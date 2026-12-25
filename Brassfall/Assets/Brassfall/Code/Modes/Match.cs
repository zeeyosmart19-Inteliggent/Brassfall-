using System;
using System.Collections.Generic;
using System.Linq;
using Brassfall.AI;
using Brassfall.Characters;
using Brassfall.Core;
using Brassfall.Sim;
using Brassfall.Weapons;
using Brassfall.World;
using UnityEngine;
using UnityEngine.AI;

namespace Brassfall.Modes
{
    /// <summary>Runs one match on the loaded map: spawns fighters, advances everyone at the fixed tick and applies the rules.</summary>
    public sealed partial class Match : MonoBehaviour, IBotWorld
    {
        public MatchConfig Config = new(); public BotLevel Level = BotLevel.Regular; public int PerTeam = 8, Seed = 1, PlayerTeam;
        public MatchRules Rules { get; private set; }
        public readonly List<Fighter> All = new(); public readonly List<BotBrain> Bots = new();
        public ThrowableSystem Grenades { get; private set; } public BulletSystem Bullets { get; private set; } public CombatEffects Effects;
        public LocalPlayer Player; public Fighter Me { get; private set; }
        /// <summary>Whose eyes the camera looks through: mine, or a friend's after I died.</summary>
        [NonSerialized] public Fighter Eyes;
        public float Now { get; private set; }
        public Vector3 Charge { get; private set; } public bool ChargeLoose { get; private set; }
        /// <summary>Milliseconds the bots needed in the last tick.</summary>
        public double BotMs { get; private set; }
        public event Action<Fighter, Fighter, WeaponInfo, bool> Killed; public event Action<Fighter> Spawned; public event Action<ThrowableSystem.Flying> Thrown, Burst; public event Action<Fighter> Winding; public event Action<Fighter, Vector3, float> FriendCalled;
        /// <summary>Anything audible: place, how far it carries, who made it, what it is.</summary>
        public event Action<Vector3, float, int, string> Noise; public event Action<Fighter, HitInfo, float> Hurt;
        // Playing with others
        /// <summary>This is a copy of a match that runs on another computer.</summary>
        public bool Replica;
        /// <summary>For balance tests: the teams start at each other's end.</summary>
        [NonSerialized] public bool Flip; public int MySeat = -1; public uint TickNow { get; private set; } public readonly bool[] Human = new bool[32];
        /// <summary>Fills in the waiting inputs of a remote player and returns how many. LagOf tells how many ticks behind that player sees the others.</summary>
        public Func<Fighter, PlayerInput[], int> Drive; public Func<int, int> LagOf; public Action<float> Mirror; public event Action Ticked; public event Action<int, int> Ordered;
        readonly PlayerInput[] drive = new PlayerInput[4]; const int Kept = 32; readonly (PlayerState s, float pitch)[,] past = new (PlayerState, float)[32, Kept];
        IReadOnlyList<Fighter> IBotWorld.Fighters => All; public IReadOnlyList<ObjectiveZone> Zones => zones; public IReadOnlyList<ObjectiveZone> Sites => sites;
        ObjectiveZone[] zones = Array.Empty<ObjectiveZone>(), sites = Array.Empty<ObjectiveZone>(); SpawnPoint[] spawns; ICollisionWorld collision; readonly MoveConfig move = new(); System.Random rng; float accumulator; readonly float[] stepped = new float[32]; readonly bool[] throwHeld = new bool[32]; readonly List<(float at, int team, int enemy, Vector3 where, int speaker)> calls = new(); readonly Vector3[] centre = new Vector3[2]; readonly System.Diagnostics.Stopwatch watch = new();
        static readonly string[] names = { "Osk", "Brannel", "Tove", "Kesh", "Marrow", "Ilsa", "Dunmore", "Vig", "Pell", "Corrin", "Hask", "Yara", "Stent", "Quill", "Rook", "Odda" };
        public static float FixedStep => GameInfo.TickDelta;
        /// <summary>The lesson and the timed course of the Proving Ground, otherwise null.</summary>
        public Drill Drill { get; private set; }
        public bool Running { get; private set; }
        /// <summary>0 to 1 between two ticks, for smooth drawing.</summary>
        public float Blend => accumulator / GameInfo.TickDelta;

        public void Begin()
        {
            rng = new System.Random(Seed); collision = new PhysicsCollisionWorld(1); zones = FindObjectsByType<ObjectiveZone>().OrderBy(z => z.Label).ToArray(); sites = zones.Length > 2 ? new[] { zones[0], zones[^1] } : zones; spawns = FindObjectsByType<SpawnPoint>().OrderBy(s => s.name, StringComparer.Ordinal).ToArray();
            for (int t = 0; t < 2; t++) { var own = spawns.Where(s => s.Team == t && !s.Forward).ToArray(); centre[t] = own.Length > 0 ? own.Aggregate(Vector3.zero, (a, s) => a + s.transform.position) / own.Length : new Vector3(t == 0 ? -20 : 20, 0, 0); }
            if (Config.Waves) { PerTeam = 8; PlayerTeam = 0; Config.Defenders = Mathf.Clamp(Config.Defenders, 1, 4); } int ours = Config.Waves ? Config.Defenders : PerTeam; var teams = Enumerable.Range(0, PerTeam * 2).Select(i => Config.Solo ? i : i < ours || Config.Infects ? 0 : 1).ToArray(); if (Config.Practice) { teams = new[] { 0 }; PlayerTeam = 0; } if (Config.Mode is GameMode.Recovery) { Scatter(); FindHidingPlaces(); for (int t = 0; t < 2; t++) posts[t] = FindPost(t); } if (Config.Mode == GameMode.Convoy) FindRoute(); if (!Replica) Config.Seed = Seed; if (Config.Solo) Scatter(); if (Config.Mode == GameMode.Colours) for (int t = 0; t < 2; t++) posts[t] = FindPost(t); Rules = new MatchRules(Config, teams); Grenades = new ThrowableSystem(1) { Burst = OnBurst, Acted = OnActed, Burned = OnBurned, Bounced = (p, v) => MakeNoise(p, 9f, -1, "bounce") };
            Bullets = new BulletSystem(512, 1 | 1 << Fighter.BodyLayer) { SurfaceOf = Surface.Of, OnImpact = OnImpact, Rewind = Rewind, Ignore = (owner, c) => c.TryGetComponent(out Hitbox h) && (h.OwnerId == owner || TeamOf(h.OwnerId) == TeamOf(owner)) };
            Physics.IgnoreLayerCollision(Fighter.BodyLayer, 0, true);
            int mine = Player != null ? MySeat >= 0 ? MySeat : Config.Practice ? 0 : PlayerTeam * PerTeam : -1;
            for (int i = 0; i < teams.Length; i++)
            {
                bool local = i == mine; var g = local ? Player.gameObject : new GameObject("Fighter"); if (!local) g.transform.SetParent(transform, false); var f = g.GetComponent<Fighter>(); if (f == null) f = g.AddComponent<Fighter>(); f.Setup(i, teams[i], local ? "You" : names[i % names.Length], local); f.TeamOf = TeamOf; if (Config.Waves) f.PowerOf = id => TeamOf(id) == 1 ? MatchRules.RaiderPower(Rules.Round) : 1f; f.Shooter.Bullets = Bullets; f.Shooter.Shared = true; f.Shooter.Launched = (eye, dir) => Launch(f, eye, dir);
                f.Shooter.Fired += () => MakeNoise(f.Eye, f.Shooter.Info.Quiet ? 22f : 65f, f.Id, "shot"); f.Shooter.Swung += () => MakeNoise(f.Eye, 12f, f.Id, !f.Shooter.Info.Id.StartsWith("crust_") ? "swing" : "crust"); f.Died += OnDied; f.Hurt += (a, b, c) => Hurt?.Invoke(a, b, c); All.Add(f);
                if (local) { Me = f; Player.Ticked += (input, dt) => { if (Running) AfterStep(f, input, dt); }; } else if (!Replica) Bots.Add(new BotBrain(f, this, Level, Seed * 1000 + i));
            }
            Rules.Climbed += id => { if (All[id].Alive) Arm(All[id]); }; Rules.FlagMoved += (t, what, who) => { if (Replica) return; if (what == FlagEvent.Dropped) { if (NavMesh.SamplePosition(All[who].State.Position, out var h, 3f, -1)) loose[t] = h.position; else Rules.SendHome(t, -1); } }; Rules.RoundBegan += StartRound; Rules.RoundLive += GoLive; Rules.Respawn += id => { Shop(id); SpawnOne(All[id]); }; Rules.ChargePlanted += () => { ChargeLoose = false; }; Rules.RoundEnded += (_, how) => { if (how == RoundEnd.ChargeBlown) { if (!Replica) Explode(Charge + Vector3.up * 0.3f, -1, 16f, 260f); Burst?.Invoke(new ThrowableSystem.Flying { Kind = Throwable.Frag, Position = Charge, Owner = -1 }); } };
            Rules.Returns = id => Human[id] || Me != null && id == Me.Id; Rules.Infected += OnTurned; Rules.CrateChanged += OnCrate;
            Rules.WaveCleared += _ => { foreach (var f in All) if (f.Alive && f.Team == 0) { f.Health = GameInfo.MaxHealth; if (!Human[f.Id]) Shop(f.Id); Arm(f); } }; // wounds, ammunition and better guns for the bots
            Rules.Withdrawn += () => { foreach (var f in All) if (f.Alive && f.Team == 1) f.Fall(new HitInfo { Weapon = blast, Attacker = -1, Point = f.Chest, Direction = Vector3.down }); };
            if (Config.Practice) { Scatter(); Drill = new Drill(this, places.Select(p => p.at)); }
            Running = true; Rules.Begin();
        }

        public int TeamOf(int id) => id >= 0 && id < Rules.Cards.Length ? Rules.Cards[id].Team : -1;
        public Vector3 SpawnCentre(int team) => centre[End(team)];
        /// <summary>Which end of the map a team starts at now. Ends trade at half-time.</summary>
        public int End(int team) => Flip != (Rules != null && Rules.Swapped) ? 1 - (team & 1) : team & 1;

        // Colours
        readonly Vector3[] posts = new Vector3[2], loose = new Vector3[2];
        public Vector3 FlagPost(int team) => posts[team & 1];
        /// <summary>Where a flag is now: at its post, on its carrier, or on the ground.</summary>
        public Vector3 FlagAt(int team) => Rules.FlagHome[team] ? posts[team] : Rules.FlagBy[team] >= 0 ? All[Rules.FlagBy[team]].State.Position : loose[team];
        public void MirrorLoose(int team, Vector3 at) => loose[team] = at;
        /// <summary>An open spot a few steps in front of a team's start.</summary>
        Vector3 FindPost(int team)
        {
            var from = centre[End(team)]; var to = centre[1 - End(team)]; var best = from; float most = float.MinValue; var path = new NavMeshPath(); NavMesh.SamplePosition(from, out var start, 4f, -1);
            for (float d = 3f; d <= 14f; d += 1f) for (float s = -9f; s <= 9f; s += 1f)
            {
                var ahead = (to - from).normalized; var p = from + ahead * d + new Vector3(-ahead.z, 0f, ahead.x) * s; if (!NavMesh.SamplePosition(p, out var h, 0.6f, -1) || !NavMesh.CalculatePath(start.position, h.position, -1, path) || path.status != NavMeshPathStatus.PathComplete) continue; if (!Physics.Raycast(h.position + Vector3.up, Vector3.down, out var g, 2f, 1) || g.normal.y < 0.99f) continue;
                float open = 4f; for (int a = 0; a < 12; a++) if (Physics.Raycast(g.point + Vector3.up * 0.8f, Quaternion.Euler(0f, a * 30f, 0f) * Vector3.forward, out var w, 4f, 1)) open = Mathf.Min(open, w.distance); if (open < 1.5f) continue; float score = open * 2f - Mathf.Abs(d - 9f) - Mathf.Abs(s) * 0.4f; if (score > most) { most = score; best = g.point; }
            }
            return best;
        }
        void TouchFlags(Fighter f)
        {
            for (int t = 0; t < 2; t++) if (Rules.FlagBy[t] < 0 && Near(f, FlagAt(t), 1.1f)) Rules.TouchFlag(t, f.Id); if (Near(f, posts[f.Team], 1.3f)) Rules.ReachPost(f.Id);
        }
        static bool Near(Fighter f, Vector3 p, float r) { var d = f.State.Position - p; return Mathf.Abs(d.y) < 1.5f && d.x * d.x + d.z * d.z < r * r; }

        // Lone Wolf
        readonly List<(Vector3 at, float yaw)> places = new(); readonly bool[] placed = new bool[32];
        /// <summary>Collects starting places all over the map, each on free ground that can be walked to, well apart from each other.</summary>
        void Scatter()
        {
            if (spawns.Length == 0) return; var b = new Bounds(spawns[0].transform.position, Vector3.zero); foreach (var s in spawns) b.Encapsulate(s.transform.position); foreach (var z in zones) b.Encapsulate(z.transform.position); b.Expand(new Vector3(6f, 6f, 6f)); NavMesh.SamplePosition(spawns[0].transform.position, out var start, 3f, -1); var path = new NavMeshPath(); var found = new List<(Vector3 at, float yaw)>();
            for (float x = b.min.x; x <= b.max.x; x += 4f) for (float z = b.min.z; z <= b.max.z; z += 4f) for (float y = b.min.y; y <= b.max.y; y += 2.5f)
            {
                if (!NavMesh.SamplePosition(new Vector3(x, y, z), out var h, 1.4f, -1) || found.Any(o => (o.at - h.position).sqrMagnitude < 9f)) continue; if (!Physics.Raycast(h.position + Vector3.up, Vector3.down, out var g, 2f, 1) || g.normal.y < 0.98f || Physics.CheckCapsule(g.point + Vector3.up * 0.5f, g.point + Vector3.up * 1.6f, 0.4f, 1)) continue; if (!NavMesh.CalculatePath(start.position, h.position, -1, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                float far = 0f, turn = 0f; for (int a = 0; a < 16; a++) { var d = Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward; float free = Physics.SphereCast(g.point + Vector3.up * 1.5f, 0.2f, d, out var w, 40f, 1) ? w.distance : 40f; if (free > far) { far = free; turn = a * 22.5f; } } if (far > 4f) found.Add((g.point, turn));
            }
            while (found.Count > 0 && places.Count < 48) { int best = 0; float most = -1f; for (int i = 0; i < found.Count; i++) { float near = 999f; foreach (var p in places) near = Mathf.Min(near, (p.at - found[i].at).sqrMagnitude); if (near > most) { most = near; best = i; } } places.Add(found[best]); found.RemoveAt(best); }
        }
        public int PlaceCount => places.Count;
        /// <summary>Far from everyone, and out of everyone's sight where possible.</summary>
        (Vector3 at, float yaw) Alone(Fighter f)
        {
            var others = All.Where(o => o != f && o.Alive && placed[o.Id]).ToArray(); var ranked = places.OrderByDescending(p => Mathf.Min(40f, others.Select(o => Vector3.Distance(o.State.Position, p.at)).DefaultIfEmpty(40f).Min()) + rng.Next(8)).Take(10).ToArray();
            foreach (var p in ranked) if (!others.Any(o => !Physics.Linecast(o.Eye, p.at + Vector3.up * 1.5f, 1))) return p; return ranked[0];
        }
        public bool Clear(Vector3 a, Vector3 b) => !Physics.Linecast(a, b, 1, QueryTriggerInteraction.Ignore) && !Grenades.Smoked(a, b);
        void Shop(int id) { if (Me == null || id != Me.Id) BotShopper.Shop(Rules, id, rng); }

        void StartRound()
        {
            Grenades.Clear(); calls.Clear(); ChargeLoose = false; if (Player != null) Player.Locked = Config.Rounds; if (Replica) return; int lane = rng.Next(1000);
            for (int i = 0; i < Bots.Count; i++) Bots[i].Lane = lane * 97 + Bots[i].Me.Id;
            foreach (var f in All) f.Team = Rules.Cards[f.Id].Team;
            foreach (var f in All) { if (!Rules.Cards[f.Id].Alive) { f.Gone(); continue; } Shop(f.Id); SpawnOne(f); }
            if (Config.Mode == GameMode.BreachCharge) { var a = All.Where(f => f.Team == Rules.Attackers).ToArray(); Rules.Carrier = a[rng.Next(a.Length)].Id; }
        }
        /// <summary>Equipment is handed over when buying ends, so changing your mind is free.</summary>
        void GoLive() { foreach (var f in All) if (Config.Rounds && (!Replica || f == Me)) Arm(f); if (Player != null) Player.Locked = false; }
        public void Arm(Fighter f) { var c = Rules.Cards[f.Id]; f.Shooter.Equip(c.Guns(), c.Primary); f.Armor = c.Armor; f.Helmet = c.Helmet; }

        void SpawnOne(Fighter f)
        {
            if (Rules.Cards[f.Id].Crust != Crust.None) { SpawnCrusted(f); return; } if (Config.Infects) { SpawnSurvivor(f); return; }
            if (Config.Solo && places.Count > 0) { var p = Alone(f); placed[f.Id] = true; Enter(f, p.at, p.yaw); return; }
            if (Config.Waves && f.Team == 1)
            {   // Raiders come from both ends, out of sight and well away from everybody.
                var foes = All.Where(e => e.Alive && e.Team == 0).ToArray(); var from = spawns.OrderByDescending(s => foes.Select(e => Mathf.Min(32f, Vector3.Distance(e.State.Position, s.transform.position)) - (Physics.Linecast(e.Eye, s.transform.position + Vector3.up * 1.5f, 1) ? 0f : 14f)).DefaultIfEmpty(0f).Min() + rng.Next(9)).First().transform; Enter(f, from.position, from.eulerAngles.y); return;
            }
            bool ahead = Config.Mode == GameMode.BreachCharge && f.Team != Rules.Attackers; int end = End(f.Team); var own = spawns.Where(s => s.Team == end && s.Forward == ahead).ToArray(); if (own.Length == 0) own = spawns.Where(s => s.Team == end).ToArray(); var at = own.Length > 0 ? own[f.Id % own.Length].transform : transform;
            if (!Config.Rounds && Now > 1f)
            {   // Respawn on whichever of your points no enemy is near.
                at = own.OrderByDescending(s => Mathf.Min(35f, All.Where(e => e.Alive && e.Team != f.Team).Select(e => Vector3.Distance(e.State.Position, s.transform.position)).DefaultIfEmpty(99f).Min()) + rng.Next(6)).First().transform;
            }
            Enter(f, at.position, at.eulerAngles.y);
        }
        void Enter(Fighter f, Vector3 at, float yaw)
        {
            Rules.Issue(f.Id); f.Spawn(at, yaw, move); if (Config.Waves && f.Team == 1) f.Health = MatchRules.RaiderHealth(Rules.Round); if (Rules.Cards[f.Id].Crust != Crust.None) f.Health = MatchRules.CrustHealth(Rules.Cards[f.Id].Crust, Rules.People, All.Count - Rules.People); Arm(f); Bots.Find(b => b.Me == f)?.Reset(); Spawned?.Invoke(f);
        }

        void Update()
        {
            if (!Running) return;
            accumulator = Mathf.Min(accumulator + Time.deltaTime, 0.1f); while (accumulator >= FixedStep) { accumulator -= FixedStep; Step(FixedStep); }
        }

        /// <summary>One tick of the whole match.</summary>
        public void Step(float dt)
        {
            Now += dt; TickNow++; Physics.SyncTransforms(); watch.Restart(); foreach (var f in All) { float daze = f.Dazed(Now); f.Load = (Config.Mode == GameMode.Recovery && Rules.CrateBy == f.Id ? CrateLoad : 1f) * (1f - 0.5f * daze); if (f.Local != null) { f.Local.Load = f.Load; f.Local.Drowsy = daze; } }
            if (Replica) { if (Me != null && Rules.Phase == MatchPhase.Live) Rules.Cards[Me.Id].Fresh += dt; Mirror?.Invoke(dt); foreach (var f in All) if (f.Alive && f != Me) Sounds(f, dt); Physics.SyncTransforms(); Bullets.Step(dt); Grenades.Step(dt); return; }
            for (int i = calls.Count - 1; i >= 0; i--) if (calls[i].at <= Now) { foreach (var b in Bots) if (b.Me.Team == calls[i].team && b.Me.Alive && b.Me.Id != calls[i].speaker) b.Senses.Told(calls[i].enemy, calls[i].where); calls.RemoveAt(i); }
            think.Clear(); foreach (var b in Bots) think.Add(b.Me.Alive ? b.Think(dt) : default); BotMs = watch.Elapsed.TotalMilliseconds;
            for (int i = 0; i < Bots.Count; i++) { var f = Bots[i].Me; if (!f.Alive) continue; f.Step(think[i], dt, move, collision); AfterStep(f, think[i], dt); }
            if (Drive != null) foreach (var f in All)
            {
                if (!Human[f.Id]) continue; int n = Drive(f, drive); Bullets.Lag = LagOf != null ? LagOf(f.Id) : 0;
                for (int k = 0; k < n && f.Alive; k++) { var i = drive[k]; if (Rules.Phase == MatchPhase.Finished || Config.Rounds && Rules.Phase == MatchPhase.Buying) { i.Move = Vector2.zero; i.Buttons = 0; } f.Step(i, dt, move, collision); AfterStep(f, i, dt); } Bullets.Lag = 0;
            }
            foreach (var f in All) past[f.Id, TickNow % Kept] = (f.State, f.Input.Pitch);
            Physics.SyncTransforms(); Bullets.Step(dt); Grenades.Step(dt); if (bursts.Count > 0) LateBursts(); if (Config.Mode == GameMode.Holdpoints) Areas(dt); if (Config.Mode == GameMode.Convoy) Haul(dt); Rules.Step(dt); Ticked?.Invoke();
        }

        void Areas(float dt)
        {
            for (int z = 0; z < zones.Length && z < 3; z++) { int w = 0, e = 0; foreach (var f in All) if (f.Alive && zones[z].Contains(f.State.Position)) { if (f.Team == 0) w++; else e++; } Rules.Stand(z, w, e, dt); }
        }

        void Rewind(int lag)
        {
            foreach (var f in All) { if (!f.Alive) continue; if (lag == 0) f.ZonesAt(f.State, f.Input.Pitch); else { var (s, pitch) = past[f.Id, (TickNow - (uint)Mathf.Min(lag, (int)Mathf.Min(TickNow, Kept - 1))) % Kept]; if (s.Height > 0f && (s.Position - f.State.Position).sqrMagnitude < 25f) f.ZonesAt(s, pitch); } } Physics.SyncTransforms();
        }

        /// <summary>Gives a seat to a person, or back to a bot when the name is null. The fighter carries on where it stands.</summary>
        public void Seat(int id, string name)
        {
            var f = All[id]; Bots.RemoveAll(b => b.Me == f); Human[id] = name != null; f.DisplayName = name ?? names[id % names.Length]; if (name == null) { var b = new BotBrain(f, this, Level, Seed * 1000 + id + (int)TickNow); b.Reset(); Bots.Add(b); }
        }

        /// <summary>Something bought for one player: 0 gun, 1 armour, 2 throwable, 3 kit. The rules decide whether it is allowed.</summary>
        public bool Shop(int id, int kind, int arg)
        {
            var c = Rules.Cards[id]; bool ok = kind switch { 0 => arg < WeaponCatalog.All.Length && Rules.Buy(id, WeaponCatalog.All[arg].Id), 1 => Rules.BuyArmor(id), 2 => arg < Economy.Kinds && Rules.Buy(id, (Throwable)arg), 3 => Rules.BuyKit(id), 4 => arg < WeaponCatalog.All.Length && Rules.Unequip(id, WeaponCatalog.All[arg].Id), _ => false }; if (!ok) return false; if (kind is 0 or 4) { if (Rules.Phase == MatchPhase.Buying) Arm(All[id]); else All[id].Shooter.Hand(c.Guns()); } else if (kind == 1) { All[id].Armor = c.Armor; All[id].Helmet = c.Helmet; } return true;
        }
        /// <summary>The local player buys something. A guest shows it at once and the host confirms.</summary>
        public void Order(int kind, int arg) { if (Me != null && Shop(Me.Id, kind, arg) && Replica) Ordered?.Invoke(kind, arg); }

        // What a host tells its guests
        public void MirrorSpawn(Fighter f, Vector3 at, float yaw) { Rules.Cards[f.Id].Fresh = 0f; f.Spawn(at, yaw, move); Arm(f); Spawned?.Invoke(f); }
        public void MirrorHurt(Fighter f, HitInfo h, float d) => Hurt?.Invoke(f, h, d);
        public void MirrorCharge(Vector3 at, bool loose) { Charge = at; ChargeLoose = loose; }
        /// <summary>The host says that somebody has begun to throw.</summary>
        public void MirrorWind(Fighter f, Throwable kind) { if (f.Alive) f.Shooter.BeginThrow(kind); }
        public void MirrorThrow(int owner, Throwable kind, Vector3 at, Vector3 velocity, float late) { Grenades.Throw(owner, kind, at, velocity); Thrown?.Invoke(Grenades.Live[Grenades.Count - 1]); if (owner >= 0 && owner < All.Count) MakeNoise(at, 7f, owner, "throw"); Grenades.Hurry(late); }
        readonly List<PlayerInput> think = new();

        /// <summary>Steps, landings and reloads other players can hear.</summary>
        float Sounds(Fighter f, float dt)
        {
            var v = f.State.Velocity; float speed = f.State.Grounded ? new Vector2(v.x, v.z).magnitude : 0f; stepped[f.Id] += speed * dt;
            if (!f.Previous.Grounded && f.State.Grounded && f.Previous.AirTime > 0.25f) MakeNoise(f.State.Position, 16f, f.Id, "land");
            if (stepped[f.Id] > (speed > 5f ? 2.0f : 1.6f)) { stepped[f.Id] = 0f; MakeNoise(f.State.Position, speed > 5f ? 22f : speed > 3f ? 15f : 4f, f.Id, "step"); }
            if (f.Shooter.State.Phase == WeaponPhase.Reloading && !reloading[f.Id]) MakeNoise(f.Eye, 10f, f.Id, "reload"); reloading[f.Id] = f.Shooter.State.Phase == WeaponPhase.Reloading; return speed;
        }

        void AfterStep(Fighter f, in PlayerInput input, float dt)
        {
            if (!f.Alive) return; float speed = Sounds(f, dt); if (Drill != null && f == Me) Drill.Tick(input, dt);
            bool press = input.Has(Buttons.Frag) || input.Has(Buttons.Flash) || input.Has(Buttons.Smoke);
            if (press && !throwHeld[f.Id] && Rules.Phase == MatchPhase.Live) { if (Economy.Next(Rules.Cards[f.Id], input.Has(Buttons.Frag) ? 0 : input.Has(Buttons.Flash) ? 1 : 2) is { } kind && f.Shooter.BeginThrow(kind)) Winding?.Invoke(f); }
            throwHeld[f.Id] = press; if (Replica) return; if (f.Shooter.StrikeDue && Rules.Phase != MatchPhase.Finished) { Strike(f); if (!f.Alive) return; } if (f.Shooter.ThrowDue && Rules.Phase == MatchPhase.Live) Toss(f, f.Shooter.ThrowKind);
            if (Config.Mode == GameMode.Colours) { TouchFlags(f); return; } if (Config.Mode == GameMode.Recovery) { TouchCrate(f); return; }
            if (Config.Mode != GameMode.BreachCharge || Rules.Phase != MatchPhase.Live) return;
            if (ChargeLoose && f.Team == Rules.Attackers && (f.State.Position - Charge).sqrMagnitude < 1.7f) { Rules.Carrier = f.Id; ChargeLoose = false; }
            if (!input.Has(Buttons.Use) || speed > 0.6f) return;
            if (Rules.Planted) { if ((f.State.Position - Charge).sqrMagnitude < 3f) Rules.Work(f.Id, Rules.Site, dt); }
            else if (Rules.Carrier == f.Id) foreach (var z in sites) if (z.Contains(f.State.Position)) { Charge = f.State.Position; Rules.Work(f.Id, z.Label, dt); break; }
        }
        readonly bool[] reloading = new bool[32];

        void Toss(Fighter f, Throwable kind)
        {
            var have = Rules.Cards[f.Id].Throwables; if (have[(int)kind] <= 0) return; have[(int)kind]--;
            var dir = f.Aim * Vector3.forward; Grenades.Throw(f.Id, kind, f.Eye + dir * 0.35f, dir * ThrowableSystem.Speed); Thrown?.Invoke(Grenades.Live[Grenades.Count - 1]); MakeNoise(f.Eye, 7f, f.Id, "throw");
        }

        void Launch(Fighter f, Vector3 eye, Vector3 dir)
        {
            if (Replica || Rules.Phase == MatchPhase.Finished) return; Grenades.Throw(f.Id, Throwable.Shell, eye + dir * 0.6f, dir * ThrowableSystem.ShellSpeed); Thrown?.Invoke(Grenades.Live[Grenades.Count - 1]);
        }

        /// <summary>A decoy sounds like a gun, a sensor shows enemies near it to its team.</summary>
        void OnActed(ThrowableSystem.Flying g)
        {
            if (g.Kind == Throwable.Decoy) { MakeNoise(g.Position, 55f, g.Owner, "decoy"); return; } int team = TeamOf(g.Owner); Noise?.Invoke(g.Position, 12f, g.Owner, "ping");
            foreach (var f in All)
            {
                if (!f.Alive || f.Team == team || Vector3.Distance(f.Chest, g.Position) > ThrowableSystem.SensorRadius) continue; f.MarkedUntil = Now + 1.5f; f.MarkedFor = team; f.MarkedAt = f.State.Position;
                foreach (var b in Bots) if (b.Me.Team == team && b.Me.Alive) b.Senses.Told(f.Id, f.State.Position);
            }
        }

        static readonly WeaponStats flame = new() { Id = "fire" };
        void OnBurned(ThrowableSystem.Blaze b)
        {
            if (Replica) return;
            foreach (var f in All)
            {
                var d = f.State.Position - b.Centre; if (!f.Alive || Mathf.Abs(d.y) > 1.6f || new Vector2(d.x, d.z).magnitude > b.Radius || b.Owner >= 0 && f.Id != b.Owner && f.Team == TeamOf(b.Owner)) continue;
                if (Physics.Linecast(b.Centre + Vector3.up * 0.5f, f.Chest, 1, QueryTriggerInteraction.Ignore)) continue; f.Damage(ThrowableSystem.FireDamage, new HitInfo { Weapon = flame, Zone = HitZone.Leg, Point = f.State.Position + Vector3.up * 0.4f, Direction = Vector3.up, Attacker = b.Owner, Speed = 1f });
            }
        }

        public void MakeNoise(Vector3 at, float radius, int source, string what)
        {
            Noise?.Invoke(at, radius, source, what); if (source < 0) return; int team = TeamOf(source);
            foreach (var b in Bots) if (b.Me.Team != team) b.Senses.Hear(at, radius, source);
        }

        public void Say(int speaker, int enemy, Vector3 at)
        {
            if (Config.Solo) return; var s = All[speaker]; if (calls.Count > 24) return; calls.Add((Now + 0.35f, s.Team, enemy, at, speaker)); FriendCalled?.Invoke(s, at, Now);
        }

        void OnImpact(int owner, WeaponStats w, Impact i)
        {
            bool body = i.Collider.TryGetComponent(out Hitbox box); if (w == spit) { CrustDid?.Invoke(-1, i.Point, Crust.Spitter); if (body && !Replica) box.Owner?.TakeHit(new HitInfo { Weapon = w, Zone = box.Zone, Point = i.Point, Direction = i.Direction, Speed = i.Speed, Attacker = owner }); return; }
            if (body && !i.Exit) box.Owner?.TakeHit(new HitInfo { Weapon = w, Zone = box.Zone, Point = i.Point, Direction = i.Direction, Speed = i.Speed, Attacker = owner });
            if (Effects != null) Effects.Impact(i, body ? SurfaceKind.Flesh : Surface.Of(i.Collider), w.Pellets > 1 ? 0.35f : 1f);
        }

        void OnBurst(ThrowableSystem.Flying g)
        {
            Burst?.Invoke(g); MakeNoise(g.Position, g.Kind is Throwable.Smoke or Throwable.Sensor or Throwable.Decoy ? 15f : g.Kind == Throwable.Fire ? 30f : 60f, g.Owner, g.Kind.ToString().ToLowerInvariant());
            if (g.Kind == Throwable.Frag && !Replica) Explode(g.Position + Vector3.up * 0.15f, g.Owner, ThrowableSystem.FragRadius, ThrowableSystem.FragDamage);
            if (g.Kind == Throwable.Shell && !Replica) { var w = WeaponCatalog.Get("varrow_thumper").Stats; Explode(g.Position + g.Normal * 0.15f, g.Owner, ThrowableSystem.ShellRadius, w.Damage, w); }
            if (g.Kind == Throwable.Breach && !Replica) Explode(g.Position + g.Normal * 0.15f, g.Owner, ThrowableSystem.BreachRadius, ThrowableSystem.BreachDamage, blast, true);
            if (g.Kind == Throwable.Stun) foreach (var f in All)
            {
                float d = Vector3.Distance(f.Chest, g.Position); if (!f.Alive || d > ThrowableSystem.StunRadius || !Clear(f.Eye, g.Position + Vector3.up * 0.1f)) continue; float time = ThrowableSystem.StunTime * Mathf.Lerp(1f, 0.35f, d / ThrowableSystem.StunRadius); if (Now + time > f.StunUntil) { f.StunUntil = Now + time; f.StunFull = time; }
            }
            if (g.Kind != Throwable.Flash) return;
            foreach (var f in All)
            {
                float d = Vector3.Distance(f.Eye, g.Position); if (!f.Alive || d > ThrowableSystem.FlashRadius || !Clear(f.Eye, g.Position + Vector3.up * 0.1f)) continue;
                float facing = Mathf.InverseLerp(110f, 40f, Vector3.Angle(f.Aim * Vector3.forward, g.Position - f.Eye)), time = Mathf.Lerp(0.4f, 3.6f, facing) * Mathf.Lerp(1f, 0.3f, d / ThrowableSystem.FlashRadius); f.BlindUntil = Now + time; f.BlindFull = time;
            }
        }

        static readonly WeaponStats blast = new() { Id = "frag" }; public static WeaponStats Blast => blast;
        /// <summary>A breaching slab works through the wall it sticks to.</summary>
        void Explode(Vector3 at, int owner, float radius, float damage, WeaponStats by = null, bool through = false)
        {
            foreach (var f in All)
            {
                if (!f.Alive || (owner >= 0 && f.Id != owner && f.Team == TeamOf(owner))) continue; float d = Vector3.Distance(f.Chest, at); if (d > radius || !through && Physics.Linecast(at, f.Chest, 1) && Physics.Linecast(at, f.Eye, 1)) continue;
                float k = 1f - d / radius, hit = damage * k * k * (f.Armor > 0f ? 0.6f : 1f) + damage * 0.12f * k; f.Damage(hit, new HitInfo { Weapon = by ?? blast, Zone = HitZone.Chest, Point = f.Chest, Direction = (f.Chest - at).normalized, Attacker = owner, Speed = 400f });
            }
        }

        void OnDied(Fighter f, HitInfo hit, float _)
        {
            bool head = hit.Zone == HitZone.Head && hit.Weapon != blast; int killer = hit.Attacker; if (Replica) { Killed?.Invoke(killer >= 0 ? All[killer] : null, f, WeaponCatalog.Get(hit.Weapon?.Id), head); return; } bool burst = Rules.Cards[f.Id].Crust == Crust.Burster && hit.Weapon != blast; Rules.Kill(killer, f.Id, f.Assist(killer), head); if (burst) bursts.Add((Now + 0.12f, f.Chest, f.Id));
            var info = WeaponCatalog.Get(hit.Weapon?.Id); if (killer >= 0 && TeamOf(killer) != f.Team) Rules.Reward(killer, info != null ? info.Reward : 300);
            if (Rules.Carrier == f.Id) { Rules.Carrier = -1; ChargeLoose = true; Charge = f.State.Position; }
            Killed?.Invoke(killer >= 0 ? All[killer] : null, f, info, head);
        }
    }
}
