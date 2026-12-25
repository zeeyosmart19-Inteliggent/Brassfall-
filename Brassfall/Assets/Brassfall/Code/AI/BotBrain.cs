using Brassfall.Characters;
using Brassfall.Sim;
using Brassfall.World;
using UnityEngine;
using UnityEngine.AI;

namespace Brassfall.AI
{
    public enum BotGoal : byte { Idle, Travel, Hold, Fight, Hunt, Cover, Plant, Defuse, FetchCharge, Flag }

    /// <summary>Turns what a bot knows into the same buttons and mouse movement a person would use.</summary>
    public sealed class BotBrain
    {
        public readonly Fighter Me; public readonly BotSenses Senses; public readonly BotSkill Skill;
        public BotGoal Goal { get; private set; }
        /// <summary>Longest time this bot tried to walk without getting anywhere.</summary>
        public float WorstStuck { get; private set; }
        public Vector3 StuckAt { get; private set; }
        public int Lane;
        /// <summary>Breach Charge defence: how close to a site an enemy counts as a threat, how many it takes, and how many defenders wait in the middle. Trials can try other values.</summary>
        public static float ThreatRange = 17f; public static int ThreatCount = 2, Spares = 2, Probes = 2, Nooks = 8; public static float? TryHold; readonly float HoldBack = TryHold ?? Core.MapList.All[Core.MapList.Now].Hold;
        readonly IBotWorld world; readonly System.Random rng; readonly NavMeshPath path = new(); readonly Vector3[] corners = new Vector3[48];
        int cornerCount, corner, target = -1; Vector3 destination, wantAt, lastSpot, lookAt; bool moving, run, arrived, hasLook, crouch;
        float yaw, pitch, look, decide, repath, stuck, stuckCheck, sidestep, holdUntil, strafeUntil, burstUntil, restUntil, toldAt, coverUntil, grenadeAt, zoneSince; int strafe, tries; Vector2 error, errorGoal, kick; Throwable? throwing; float throwUntil; Vector3 throwAim; int zoneIndex = -1; bool swapPressed;

        public BotBrain(Fighter me, IBotWorld world, BotLevel level, int seed)
        {
            Me = me; this.world = world; Skill = BotSkill.Of(level); rng = new System.Random(seed); Senses = new BotSenses(me, world, Skill, rng);
            look = R(0f, 0.1f); decide = R(0f, 0.2f); me.Shooter.Kicked += r => kick += r * (1f - Skill.RecoilControl);
        }

        int helping = -1; float rotateAt;
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        public void Reset()
        {
            Senses.Forget(); target = -1; Goal = BotGoal.Idle; moving = false; hasLook = false; stuck = 0f; tries = 0; kick = error = default; throwing = null; holdUntil = coverUntil = burstUntil = restUntil = 0f; zoneIndex = -1; helping = -1; way = -1; rotateAt = 0f; behindOf = new Vector3(1e6f, 0f, 0f); yaw = Me.State.Yaw; pitch = 0f; lastSpot = Me.State.Position; grenadeAt = world.Now + R(3f, 9f);
        }

        public PlayerInput Think(float dt)
        {
            if ((look -= dt) <= 0f) { Senses.Look(0.1f - look); look = 0.1f; }
            if ((decide -= dt) <= 0f) { decide = 0.2f; Decide(); }
            var i = new PlayerInput(); bool live = world.Rules.Phase != MatchPhase.Buying;
            Steer(ref i, dt, live); AimAndShoot(ref i, dt, live);
            i.Yaw = yaw; i.Pitch = pitch; return i;
        }

        // ------------------------------------------------------------ decisions
        void Decide()
        {
            Senses.Holding = Goal == BotGoal.Hold && !moving;
            var rules = world.Rules; float now = world.Now; var info = Me.Shooter.Info; var gun = Me.Shooter.State; var here = Me.State.Position; crouch = false;
            // Colours: with the flag in hand or in reach, keep running and shoot on the way. An attacker on the way there does not chase what is not close.
            bool colours = rules.Config.Mode == GameMode.Colours, carrying = colours && rules.FlagBy[1 - Me.Team] == Me.Id, raider = colours && !Guard, push = carrying || raider && rules.FlagBy[1 - Me.Team] < 0 && Flat(here, world.FlagAt(1 - Me.Team)) < 18f;
            bool crate = rules.Config.Mode == GameMode.Recovery; if (crate && rules.CrateBy == Me.Id) carrying = push = true;
            int seen = Senses.Best(here, true, 0.3f);
            if (seen >= 0)
            {
                target = seen; ref var m = ref Senses.Of[seen]; float d = Vector3.Distance(here, m.Position);
                if (now - toldAt > Skill.CalloutDelay && now - m.NoticedAt > Skill.CalloutDelay * 0.5f) { toldAt = now; world.Say(Me.Id, seen, m.Position); }
                if (push) { strafe = 0; if (crate) Crate(rules); else Flags(rules); hasLook = false; return; }
                if (info.Melee) { Goal = BotGoal.Fight; strafe = 0; float close = info.Reach > 12f ? 13f : info.Reach > 6f ? 6f : info.Reach * 0.6f; if (d > close) GoTo(m.Position, true); else moving = false; return; }
                bool empty = gun.Ammo == 0 || gun.Phase == WeaponPhase.Reloading, hurt = Me.Health < 38f && Skill.Teamwork > 0.3f;
                if ((empty || hurt) && now > coverUntil && FindCover(m.Position + Vector3.up * 1.6f, out var safe)) { Goal = BotGoal.Cover; coverUntil = now + R(2f, 3.5f); GoTo(safe, true); return; }
                if (Goal == BotGoal.Cover && now < coverUntil && !arrived) return;
                if (Goal is BotGoal.Plant or BotGoal.Defuse && rules.Worker == Me.Id && d > 12f && rules.WorkNeeded - rules.WorkDone < 0.8f) return;
                Goal = BotGoal.Fight;
                float ideal = info.IdealRange;
                if (d > ideal * 1.7f && info.Class is WeaponClass.Shotgun or WeaponClass.Smg) GoTo(m.Position, true);
                else if (now > strafeUntil) { strafe = rng.Next(3) - 1; strafeUntil = now + R(0.35f, 1.1f); moving = false; if (info.Class is WeaponClass.Sniper || (d > 26f && info.Class != WeaponClass.Shotgun)) strafe = rng.Next(4) == 0 ? strafe : 0; }
                else if (d <= ideal * 1.7f || info.Class is not (WeaponClass.Shotgun or WeaponClass.Smg)) moving = false;
                crouch = strafe == 0 && d > 16f && info.Class is WeaponClass.Rifle or WeaponClass.MachineGun && Skill.Teamwork > 0.4f; return;
            }
            strafe = 0;
            bool busy = rules.Config.Mode == GameMode.BreachCharge && (rules.Planted || rules.Carrier == Me.Id);
            int recent = Senses.Best(here, false, busy ? 3f : 7f); target = -1;
            bool wantReload = !info.Melee && gun.Ammo < info.Stats.Magazine * 0.45f && gun.Reserve > 0;
            if (Goal == BotGoal.Cover && now < coverUntil) return;
            if (recent >= 0 && !push && !(rules.Planted && rules.Attackers != Me.Team))
            {
                ref var m = ref Senses.Of[recent]; float d = Vector3.Distance(here, m.Position); lookAt = m.Position + Vector3.up * 1.3f; hasLook = d < 45f;
                if (!info.Melee && now > grenadeAt && now - m.NotedAt < 4f && TryThrow(m.Position, d)) return;
                // Someone guarding a site stays there unless the enemy is close. Chasing alone is how sites are lost.
                bool guard = rules.Config.Mode == GameMode.BreachCharge && rules.Attackers != Me.Team && Skill.Teamwork > 0.3f;
                if (d < (raider ? 9f : guard || colours ? 13f : 32f) || Skill.Teamwork < 0.4f && !raider)
                {
                    if (Goal != BotGoal.Hunt) { Goal = BotGoal.Hunt; holdUntil = now + (rng.NextDouble() < 0.4 ? R(1f, 3f) : 0f); Flank(m.Position, d); }
                    else if (now > holdUntil && (arrived || !moving)) { if (d < 2.5f) { m.Known = false; Goal = BotGoal.Idle; } else GoTo(m.Position, d > 14f); }
                    if (now < holdUntil) moving = false;
                    return;
                }
            }
            else if (!wantReload && now - Senses.LastNoiseAt < 2f) { lookAt = Senses.LastNoise + Vector3.up * 1.4f; hasLook = true; }
            Objective();
        }

        void Objective()
        {
            var rules = world.Rules; float now = world.Now; var here = Me.State.Position;
            if (rules.Config.Mode == GameMode.BreachCharge && world.Sites.Count > 0)
            {
                bool attack = Me.Team == rules.Attackers;
                if (rules.Planted)
                {
                    if (!attack)
                    {   // One defuser, everyone else guards.
                        // Going in one by one loses. With time to spare, wait just outside for the others.
                        float away = Flat(here, world.Charge); if (Skill.Teamwork > 0.3f && rules.ChargeLeft > 17f && away is > 13f and < 24f && MateBehind(world.Charge, away)) { Goal = BotGoal.Hold; moving = false; holdUntil = now + 0.4f; lookAt = world.Charge + Vector3.up * 1.4f; hasLook = true; return; }
                        Goal = BotGoal.Defuse; if (away > 1.3f) { if (Closest(world.Charge)) GoTo(world.Charge, true); else HoldNear(world.Charge, 7f); } else { moving = false; arrived = true; }
                        return;
                    }
                    HoldNear(world.Charge, 9f); return;
                }
                if (attack && world.ChargeLoose && Closest(world.Charge)) { Goal = BotGoal.FetchCharge; GoTo(world.Charge, true); return; }
                int post = attack ? Lane / 97 % world.Sites.Count : Lane % world.Sites.Count;
                // Two attackers probe the other site. Two defenders wait in the middle, ready to go either way.
                bool spare = Skill.Teamwork > 0.3f && Me.Id % 8 >= 8 - (attack ? Probes : Spares); if (attack && spare && rules.Carrier != Me.Id && rules.Clock > 60f) post = (post + 1) % world.Sites.Count;
                if (!attack && now > rotateAt) { rotateAt = now + R(0.6f, 1.6f); int danger = Threatened(helping >= 0 ? helping : spare ? -1 : post, now); if (danger >= 0) post = helping = danger; } else if (!attack && helping >= 0) post = helping;
                if (!attack && spare && helping < 0 && world.Zones.Count > 2) { HoldNear(Behind(world.Zones[1].transform.position), 5f, world.Zones[1].transform.position); return; }
                var site = world.Sites[post];
                if (rules.Carrier == Me.Id) { if (Flat(here, site.transform.position) < 1.6f) { Goal = BotGoal.Plant; moving = false; arrived = true; } else { Goal = BotGoal.Plant; GoTo(site.transform.position, true); } return; }
                if (attack) HoldNear(site.transform.position, 5.5f); else HoldNear(Behind(site.transform.position), 6.5f, site.transform.position); return;
            }
            if (rules.Config.Mode == GameMode.Holdpoints && world.Zones.Count > 2)
            {   // Go where an area is not ours yet, the nearer the better, but spread out. Guard a taken one only for a while.
                int team = Me.Team; bool mine = zoneIndex >= 0 && rules.Owner[zoneIndex] == team && Mathf.Abs(rules.Turned[zoneIndex]) > 0.95f;
                if (zoneIndex < 0 || now > zoneSince || mine && Goal == BotGoal.Hold && now > holdUntil)
                {
                    float best = float.MaxValue; int pick = 0; for (int z = 0; z < 3; z++) { int there = 0; foreach (var f in world.Fighters) if (f.Alive && f != Me && f.Team == team && Flat(f.State.Position, world.Zones[z].transform.position) < 9f) there++; float cost = Flat(here, world.Zones[z].transform.position) + there * 13f + (rules.Owner[z] == team ? 30f : 0f) + R(0f, 24f); if (cost < best) { best = cost; pick = z; } }
                    if (pick != zoneIndex) { zoneIndex = pick; holdUntil = 0f; Goal = BotGoal.Idle; } zoneSince = now + R(8f, 14f);
                }
                HoldNear(world.Zones[zoneIndex].transform.position, 3f); return;
            }
            if (rules.Config.Mode == GameMode.Colours) { Flags(rules); return; }
            if (rules.Config.Mode == GameMode.Recovery) { Crate(rules); return; }
            if (rules.Config.Mode == GameMode.Convoy) { Haul(rules); return; }
            if (rules.Config.Infects && Me.Team == 0 && world.Zones.Count > 0)
            {   // Survivors hold a corner in small groups and stay there.
                if (rules.Phase == MatchPhase.Buying && zoneIndex < 0) zoneIndex = Me.Id / 4 % world.Zones.Count; if (zoneIndex < 0) zoneIndex = Lane % world.Zones.Count; HoldNear(world.Zones[zoneIndex].transform.position, 7f); return;
            }
            if ((rules.Config.Waves || rules.Config.Infects) && rules.Phase == MatchPhase.Live && Me.Team == 1)
            {   // Raiders always know roughly where to go: to the nearest defender.
                float near = float.MaxValue; Vector3 at = here; foreach (var f in world.Fighters) if (f.Alive && f.Team == 0 && Flat(here, f.State.Position) < near) { near = Flat(here, f.State.Position); at = f.State.Position; }
                if (rules.Config.Infects || near > 9f || Mathf.Abs(at.y - here.y) > 2f) { Goal = BotGoal.Travel; GoTo(at, true); } else HoldNear(at, 5f); return;
            }
            if (rules.Config.Waves && Me.Team == 0)
            {   // Friends stay with the first defender who still stands. That one walks the areas.
                Fighter lead = null; foreach (var f in world.Fighters) if (f.Alive && f.Team == 0) { lead = f; break; }
                if (lead != null && lead != Me) { var by = lead.State.Position; if (Flat(here, by) > 13f) { Goal = BotGoal.Travel; GoTo(by, true); } else HoldNear(by, 7f); return; }
            }
            // Patrol: hold a zone for a while, then take another. Late in a round everyone closes on the middle.
            if (world.Zones.Count == 0) { HoldNear(world.SpawnCentre(1 - Me.Team), 8f); return; }
            bool late = rules.Config.Rounds && rules.Phase == MatchPhase.Live && rules.Clock < 40f;
            if (zoneIndex < 0) { zoneIndex = Lane % world.Zones.Count; zoneSince = now + R(9f, 20f); }
            else if (late && now > zoneSince) { zoneSince = now + R(7f, 11f); zoneIndex = zoneIndex == 1 ? rng.Next(world.Zones.Count) : 1 % world.Zones.Count; holdUntil = 0f; Goal = BotGoal.Idle; }
            else if (now > zoneSince && Goal == BotGoal.Hold) { zoneSince = now + R(rules.Config.Rounds ? 9f : 4f, rules.Config.Rounds ? 20f : 10f); zoneIndex = (zoneIndex + 1 + rng.Next(Mathf.Max(1, world.Zones.Count - 1))) % world.Zones.Count; Goal = BotGoal.Idle; }
            HoldNear(world.Zones[zoneIndex].transform.position, 5f);
        }

        /// <summary>Whoever has the crate runs for the own exit. Friends go along, enemies cut the way off, and a loose crate is fetched by the nearest.</summary>
        void Crate(MatchRules rules)
        {
            int own = Me.Team; var here = Me.State.Position; var home = world.FlagPost(own); if (rules.CrateBy == Me.Id) { Goal = BotGoal.Flag; GoTo(home, true); return; }
            if (!rules.CrateOut) { if (world.Zones.Count > 0) HoldNear(world.Zones[Lane % world.Zones.Count].transform.position, 5f); else HoldNear(home, 8f); return; }
            var at = world.CrateAt; if (rules.CrateBy < 0) { if (Closest(at)) { Goal = BotGoal.Flag; GoTo(at, true); } else HoldNear(at, 6f + Me.Id % 3 * 2f); return; }
            if (rules.Cards[rules.CrateBy].Team == own) { Goal = BotGoal.Flag; if (Flat(here, at) > 6f) GoTo(at, true); else GoTo(home, true); return; }
            // Half of them wait where the thief has to pass, the others run after.
            if (Me.Id % 2 == 0) HoldNear(world.FlagPost(1 - own), 6f); else { Goal = BotGoal.Flag; GoTo(at, true); }
        }
        /// <summary>The attackers walk beside the hauler. Some defenders wait ahead of it, and while nobody stops it the nearest step into its way.</summary>
        void Haul(MatchRules rules)
        {
            var at = world.HaulNow; var here = Me.State.Position; if (Me.Team == rules.Attackers) { if (Me.Id % 4 == 3) HoldNear(world.HaulAhead(9f), 5f); else if (Flat(here, at) > 3.6f) { Goal = BotGoal.Travel; GoTo(Beside(at), true); } else HoldNear(at, 3f); return; }
            bool stop = rules.Rolling > 0 && (Me.Id % 2 == 0 || rules.Progress > 0.8f || rules.Clock < 0f); if (stop && Flat(here, at) > 3.6f) { Goal = BotGoal.Travel; GoTo(Beside(at), true); } else if (stop) HoldNear(at, 3f); else HoldNear(world.HaulAhead(12f + Me.Id % 3 * 4f), 6f, at);
        }
        Vector3 Beside(Vector3 at) => at + Quaternion.Euler(0f, Me.Id * 137f, 0f) * Vector3.forward * 2.2f;

        bool rounded; float gathered; int way = -1; bool Guard => Me.Id % 8 is 1 or 4 or 6;
        /// <summary>Two in five guard, the rest go for the enemy flag by different ways. Whoever has it runs home, and a loose flag comes first.</summary>
        void Flags(MatchRules rules)
        {
            int own = Me.Team, foe = 1 - own; var here = Me.State.Position; var home = world.FlagPost(own); var goal = world.FlagPost(foe);
            if (rules.FlagBy[foe] == Me.Id) { if (rules.FlagHome[own] || Flat(here, home) > 8f) { Goal = BotGoal.Flag; GoTo(home, true); } else HoldNear(home, 5f); return; }
            for (int t = 0; t < 2; t++) if (!rules.FlagHome[t] && rules.FlagBy[t] < 0 && Closest(world.FlagAt(t))) { Goal = BotGoal.Flag; GoTo(world.FlagAt(t), true); return; }
            int by = rules.FlagBy[foe]; bool guard = Guard;
            if (by >= 0 && !guard) { var mate = world.Fighters[by].State.Position; if (Flat(here, mate) > 7f) { Goal = BotGoal.Flag; GoTo(mate, true); } else { Goal = BotGoal.Flag; GoTo(home, true); } return; }
            // The own flag is gone: wait where the thief has to bring it.
            if (!rules.FlagHome[own] && rules.FlagBy[own] >= 0) { HoldNear(goal, 7f); return; }
            if (guard) { HoldNear(home, 7f); return; }
            // Attackers who set out at about the same time take the same way and gather at its middle, so they arrive together.
            if (way < 0) { way = world.Zones.Count > 0 ? ((int)(world.Now / 22f) * 7 + own * 5) % world.Zones.Count : 0; rounded = world.Zones.Count == 0; gathered = 0f; }
            if (!rounded)
            {
                var via = world.Zones[way].transform.position; if (Flat(here, goal) < Flat(via, goal) - 4f) rounded = true;
                else if (Flat(here, via) > 5f) { Goal = BotGoal.Travel; GoTo(via, true); return; }
                else { if (gathered == 0f) gathered = world.Now; int with = 0; foreach (var f in world.Fighters) if (f.Alive && f != Me && f.Team == own && f.Id % 8 is not (1 or 4 or 6) && Flat(f.State.Position, via) < 9f) with++; if (with >= 2 || world.Now > gathered + (Skill.Teamwork > 0.3f ? 7f : 2f)) rounded = true; else { HoldNear(via, 4f); return; } }
            }
            if (rules.FlagHome[foe]) { Goal = BotGoal.Flag; GoTo(goal, true); } else HoldNear(goal, 7f);
        }

        /// <summary>The site where at least two enemies were seen or called out lately, or this bot's own site.</summary>
        int Threatened(int own, float now)
        {
            int best = own, most = ThreatCount - 1; for (int s = 0; s < world.Sites.Count; s++) { int n = 0; foreach (var m in Senses.Of) if (m.Known && now - m.NotedAt < 9f && Flat(m.Position, world.Sites[s].transform.position) < ThreatRange) n++; if (n > most || n == most && n >= ThreatCount && s == own) { most = n; best = s; } }
            return rng.NextDouble() < 0.35 + Skill.Teamwork ? best : own;
        }

        /// <summary>Where to wait when defending a spot: HoldBack metres from it on the way home, or below zero on the way the enemy comes. See MapList.</summary>
        Vector3 Behind(Vector3 spot)
        {
            if (HoldBack == 0f) return spot; if (Flat(spot, behindOf) < 0.1f) return behind; behindOf = behind = spot;
            if (!NavMesh.CalculatePath(spot, world.SpawnCentre(HoldBack > 0f ? Me.Team : 1 - Me.Team), -1, path)) return spot; int n = path.GetCornersNonAlloc(corners); cornerCount = 0; float left = Mathf.Abs(HoldBack);
            for (int c = 1; c < n; c++) { float d = Vector3.Distance(corners[c - 1], corners[c]); if (d >= left) { behind = Vector3.Lerp(corners[c - 1], corners[c], left / d); break; } left -= d; }
            return behind;
        }
        Vector3 behindOf = new(1e6f, 0f, 0f), behind;

        void HoldNear(Vector3 centre, float radius, Vector3? watch = null)
        {
            float now = world.Now;
            if (Goal == BotGoal.Hold && now < holdUntil && Flat(Me.State.Position, centre) < radius + 2f) return;
            if (Goal == BotGoal.Travel && moving && Flat(destination, centre) < radius + 1f) { if (!arrived) return; }
            else
            {
                Goal = BotGoal.Travel; if (radius > 6f && Skill.Teamwork > 0.3f && Nook(centre, radius, out var nook)) { GoTo(nook, true); return; }
                for (int k = 0; k < 5; k++) { float a = R(0f, 6.28f), r = Mathf.Sqrt(R(0.05f, 1f)) * radius; if (NavMesh.SamplePosition(centre + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), out var h, 1.5f, -1) && Mathf.Abs(h.position.y - centre.y) < 1.2f) { GoTo(h.position, true); return; } }
                GoTo(centre, true); return;
            }
            Goal = BotGoal.Hold; moving = false; holdUntil = now + R(4f, 9f); crouch = rng.Next(3) == 0;
            // Watch the way an enemy would most likely come in.
            if (NavMesh.CalculatePath(Me.State.Position, world.SpawnCentre(1 - Me.Team), -1, path) && path.GetCornersNonAlloc(corners) is int n and > 1) { int c = 1; float walked = Flat(corners[0], corners[1]); while (c < n - 1 && walked < 5f) { walked += Flat(corners[c], corners[c + 1]); c++; } lookAt = corners[c] + Vector3.up * 1.4f; hasLook = true; }
            if (HoldBack > 0f && watch is Vector3 w && world.Clear(Me.Eye, w + Vector3.up * 1.2f)) { lookAt = w + Vector3.up * 1.4f; hasLook = true; }
            cornerCount = 0;
        }

        /// <summary>A place to wait near a site with walls or cover around it, instead of one in the open. No two friends pick the same.</summary>
        bool Nook(Vector3 centre, float radius, out Vector3 spot)
        {
            spot = default; float best = 1.5f;
            for (int k = 0; k < Nooks; k++)
            {
                float a = R(0f, 6.28f), r = Mathf.Sqrt(R(0.05f, 1f)) * radius; if (!NavMesh.SamplePosition(centre + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), out var h, 1.5f, -1) || Mathf.Abs(h.position.y - centre.y) > 1.2f) continue;
                int shut = 0; for (int i = 0; i < 8; i++) if (Physics.Raycast(h.position + Vector3.up * 1.1f, Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward, 2.2f, 1, QueryTriggerInteraction.Ignore)) shut++;
                float worth = shut > 6 ? 0f : shut; foreach (var f in world.Fighters) if (f.Alive && f != Me && f.Team == Me.Team && Flat(f.State.Position, h.position) < 2.2f) worth -= 3f;
                if (worth > best) { best = worth; spot = h.position; }
            }
            return best > 1.5f;
        }

        bool MateBehind(Vector3 p, float mine) { foreach (var f in world.Fighters) if (f.Alive && f != Me && f.Team == Me.Team && Flat(f.State.Position, p) > mine + 5f) return true; return false; }
        bool Closest(Vector3 p) { float mine = Flat(Me.State.Position, p); foreach (var f in world.Fighters) if (f.Alive && f != Me && f.Team == Me.Team && f.Local == null && Flat(f.State.Position, p) < mine - 0.5f) return false; return true; }

        /// <summary>Sometimes comes around by another zone instead of walking straight at the enemy.</summary>
        void Flank(Vector3 at, float d)
        {
            if (rng.NextDouble() < Skill.Teamwork * 0.45f && d > 12f)
                foreach (var z in world.Zones) { var p = z.transform.position; if (Flat(p, at) < d * 1.1f && Flat(p, Me.State.Position) < d * 1.2f && Vector3.Angle(p - Me.State.Position, at - Me.State.Position) is > 25f and < 95f) { GoTo(p, true); return; } }
            GoTo(at, d > 14f);
        }

        bool FindCover(Vector3 threat, out Vector3 spot)
        {
            spot = default; float best = float.MaxValue; var here = Me.State.Position;
            for (int k = 0; k < 10; k++)
            {
                float a = R(0f, 6.28f), r = R(1.5f, 9f); if (!NavMesh.SamplePosition(here + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), out var h, 1f, -1) || world.Clear(threat, h.position + Vector3.up * 1.05f)) continue;
                float cost = Flat(here, h.position) - Flat(threat, h.position) * 0.25f; if (cost < best) { best = cost; spot = h.position; }
            }
            return best < float.MaxValue;
        }

        bool TryThrow(Vector3 at, float d)
        {
            grenadeAt = world.Now + R(2.5f, 6f); if (d < 9f || d > 24f || rng.NextDouble() > Skill.GrenadeChance * 2f) return false;
            var t = world.Rules.Cards[Me.Id].Throwables; Throwable? next = null; for (int k = 0; k < 3 && next == null; k++) next = Economy.Next(world.Rules.Cards[Me.Id], k); if (next is not { } kind) return false;
            foreach (var f in world.Fighters) if (f.Alive && f.Team == Me.Team && f != Me && Flat(f.State.Position, at) < 6f) return false;
            if (!ThrowableSystem.Solve(Me.Eye, at, out var v) || Physics.Raycast(Me.Eye, v.normalized, 3f, 1, QueryTriggerInteraction.Ignore)) return false;
            throwing = kind; throwAim = v.normalized; throwUntil = world.Now + 1.2f; moving = false; return true;
        }

        // ------------------------------------------------------------ legs
        static float Flat(Vector3 a, Vector3 b) { float x = a.x - b.x, z = a.z - b.z; return Mathf.Sqrt(x * x + z * z); }

        void GoTo(Vector3 where, bool fast)
        {
            run = fast; if (moving && Flat(wantAt, where) < 1f && Mathf.Abs(wantAt.y - where.y) < 1f && world.Now < repath) return;
            arrived = false; moving = true; wantAt = where; repath = world.Now + R(3f, 4.5f); corner = 1; cornerCount = 0;
            if (!NavMesh.SamplePosition(where, out var h, 2.5f, -1)) { moving = false; arrived = true; return; }
            destination = h.position; if (!NavMesh.SamplePosition(Me.State.Position, out var from, 2f, -1)) return;
            if (NavMesh.CalculatePath(from.position, destination, -1, path)) cornerCount = path.GetCornersNonAlloc(corners);
            if (cornerCount > 0 && path.status != NavMeshPathStatus.PathComplete) destination = corners[cornerCount - 1];
        }

        void Steer(ref PlayerInput i, float dt, bool live)
        {
            var here = Me.State.Position; Vector3 dir = default;
            if (!live) { stuck = 0f; lastSpot = here; return; }
            if (moving)
            {
                while (corner < cornerCount && Flat(here, corners[corner]) < (corner == cornerCount - 1 ? 0.35f : 0.45f) && Mathf.Abs(here.y - corners[corner].y) < 1.1f) corner++;
                if (cornerCount == 0 && Flat(here, destination) > 0.6f) dir = destination - here;
                else if (corner >= cornerCount) { moving = false; arrived = true; }
                else dir = corners[corner] - here;
                dir.y = 0f; dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : default;
            }
            else if (strafe != 0) dir = Quaternion.Euler(0f, yaw + 90f * strafe, 0f) * Vector3.forward;
            if (strafe != 0 && !moving && NavMesh.Raycast(here, here + dir * 0.8f, out _, -1)) { strafe = -strafe; dir = default; }
            // Keep a little space between teammates.
            foreach (var f in world.Fighters)
            {
                if (f == Me || !f.Alive || f.Team != Me.Team) continue; var away = here - f.State.Position; away.y = 0f; float d = away.magnitude; if (d > 0.9f || Mathf.Abs(here.y - f.State.Position.y) > 1.5f) continue;
                if (d < 0.02f) away = new Vector3(Me.Id % 2 - 0.5f, 0f, 0.5f); if (dir != default || d < 0.5f) dir = (dir + away.normalized * (0.9f - d)).normalized;
            }
            if (sidestep > 0f) { sidestep -= dt; dir = Quaternion.Euler(0f, (Me.Id + tries) % 2 == 0 ? 75f : -75f, 0f) * dir; }
            if (dir != default)
            {
                var local = Quaternion.Euler(0f, -yaw, 0f) * dir; i.Move = new Vector2(local.x, local.z);
                bool facing = local.z > 0.75f; if (run && moving && facing && target < 0 && throwing == null && Me.Shooter.State.Phase == WeaponPhase.Ready) i.Buttons |= Buttons.Sprint;
                if (!run && moving) i.Buttons |= Buttons.Walk;
            }
            else if (crouch && !moving) i.Buttons |= Buttons.Crouch;

            stuckCheck += dt; if (stuckCheck < 0.5f) return; stuckCheck = 0f;
            bool trying = moving && i.Move.sqrMagnitude > 0.1f; float went = Flat(here, lastSpot); lastSpot = here;
            if (!trying || went > 0.22f) { stuck = 0f; if (went > 0.6f) tries = 0; return; }
            stuck += 0.5f; if (stuck > WorstStuck) { WorstStuck = stuck; StuckAt = here; }
            tries++; if (tries % 2 == 1) { sidestep = 0.35f; i.Buttons |= Buttons.Jump; } else { repath = 0f; if (tries > 5 && NavMesh.SamplePosition(here + new Vector3(R(-2f, 2f), 0f, R(-2f, 2f)), out var h, 2f, -1)) { GoTo(h.position, false); tries = 0; } else GoTo(wantAt, run); }
        }

        // ------------------------------------------------------------ hands
        void AimAndShoot(ref PlayerInput i, float dt, bool live)
        {
            float now = world.Now; Vector3 eye = Me.Eye, want; var gun = Me.Shooter; bool fight = target >= 0 && Senses.Of[target].Known && (Senses.Of[target].Visible || now - Senses.Of[target].SeenAt < 0.35f);
            if (throwing is Throwable t)
            {
                want = eye + throwAim * 10f; Turn(want, dt, 1.4f);
                // The aim stays until the grenade has left the hand.
                if (gun.ThrowTime >= 0f) { if (gun.ThrowTime > Shooter.ThrowRelease) throwing = null; return; }
                if (Vector3.Angle(Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward, throwAim) < 2.5f) { i.Buttons |= Economy.KeyOf(t) switch { 0 => Buttons.Frag, 1 => Buttons.Flash, _ => Buttons.Smoke }; if (now > throwUntil) throwing = null; } else if (now > throwUntil || fight) throwing = null;
                return;
            }
            var goal = Goal; bool working = false;
            if (live && goal is BotGoal.Plant or BotGoal.Defuse && arrived && !fight && (goal == BotGoal.Plant ? world.Rules.Carrier == Me.Id : Flat(Me.State.Position, world.Charge) < 1.5f)) { i.Buttons |= Buttons.Use | Buttons.Crouch; i.Move = default; working = true; }
            if (fight)
            {
                ref var m = ref Senses.Of[target]; var f = Fighter(target); if (f == null) return; float d = Vector3.Distance(eye, m.Position), since = now - m.NoticedAt;
                bool head = m.HeadOnly || (Me.Id * 7 + target * 13 + (int)(now * 0.7f)) % 100 < Skill.HeadChance * 100f; float h = f.State.Height;
                want = m.Position + (head || h > 1f ? Vector3.up * (head ? h - 0.12f : h * 0.70f) : Quaternion.Euler(0f, f.State.Yaw, 0f) * new Vector3(0f, 0.24f, -0.26f)) + m.Velocity * Mathf.Clamp(d / gun.Weapon.MuzzleVelocity + now - m.SeenAt, 0f, 0.35f);
                float size = Mathf.Lerp(Skill.SteadyError, Skill.FirstError, Mathf.Exp(-since / Skill.Settle)) * (1f + Mathf.Clamp01(m.Velocity.magnitude / 6f) * 0.5f) * (Me.State.Velocity.sqrMagnitude > 4f ? 1.35f : 1f) * (now < Me.BlindUntil ? 4f : 1f) * (1f + 2.2f * Me.Dazed(now));
                if ((error - errorGoal).sqrMagnitude < 0.02f || rng.NextDouble() < dt * 2.5f) { float a = R(0f, 6.28f), r = Mathf.Sqrt(R(0f, 1f)) * size; errorGoal = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.7f); }
                error = Vector2.MoveTowards(error, errorGoal, dt * (size * 3f + 1f));
                Turn(want, dt, 1f, error);
                float off = Vector3.Angle(Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward, want - eye), body = Mathf.Atan2(gun.Info.Class == WeaponClass.Shotgun ? 0.55f : 0.34f, d) * Mathf.Rad2Deg;
                if (gun.Info.Class == WeaponClass.Sniper || (d > 9f && gun.Info.Class != WeaponClass.Shotgun && !gun.Info.Melee)) i.Buttons |= Buttons.Aim;
                if (gun.Info.Melee) { if (live && d < gun.Info.Reach * (gun.Info.Reach > 6f ? 0.8f : 0.95f) + 0.3f && off < 28f) i.Buttons |= Buttons.Fire; return; }
                bool ready = gun.Info.Class != WeaponClass.Sniper || gun.Aim01 > 0.92f;
                if (live && ready && off < body + Skill.SteadyError * 0.8f && now > restUntil && gun.State.Ammo > 0 && (gun.Info.Class != WeaponClass.Shotgun || d < 24f))
                {
                    if (gun.Weapon.Mode == FireMode.Auto) { if (burstUntil <= restUntil) burstUntil = now + (d < 9f ? R(0.5f, 1.2f) : d < 22f ? R(0.25f, 0.5f) : R(0.12f, 0.28f)); if (now < burstUntil) i.Buttons |= Buttons.Fire; else { restUntil = now + (d < 9f ? 0.08f : R(0.18f, 0.42f)); burstUntil = 0f; } }
                    else { i.Buttons |= Buttons.Fire; if (!gun.State.TriggerHeld) restUntil = now + (gun.Info.Class == WeaponClass.Pistol ? R(0.12f, 0.30f) * Mathf.Lerp(1f, 1.8f, d / 40f) : 0.05f); else i.Buttons &= ~Buttons.Fire; }
                }
            }
            else
            {
                error = Vector2.MoveTowards(error, default, dt * 4f); bool walking = moving && corner < cornerCount;
                if (working) want = eye + Quaternion.Euler(50f, yaw, 0f) * Vector3.forward;
                else if (hasLook && (!walking || Goal == BotGoal.Hunt)) want = lookAt;
                else if (walking) { hasLook = false; var a = corners[corner]; if (Flat(a, Me.State.Position) < 1.6f && corner + 1 < cornerCount) a = corners[corner + 1]; want = new Vector3(a.x, a.y + 1.45f, a.z); if (Flat(want, eye) < 0.8f) want = eye + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 4f; }
                else want = eye + Quaternion.Euler(0f, yaw + Mathf.Sin(now * 0.7f + Me.Id) * 0.6f, 0f) * Vector3.forward * 5f;
                Turn(want, dt, 0.45f); burstUntil = 0f;
            }
            // Reload when it is quiet; grab the sidearm when the main gun runs dry in a close fight.
            var s = gun.State; bool want2 = fight && s.Ammo == 0 && gun.Slot(0) != null && gun.Active != 0 && Flat(Me.State.Position, Senses.Of[target].Position) < 16f, back = !fight && gun.Active == 0 && (gun.Slot(1) ?? gun.Slot(2) ?? gun.Slot(3) ?? gun.Slot(4)) != null;
            if ((want2 || back) && !swapPressed) { i.Buttons |= Buttons.Swap; swapPressed = true; } else swapPressed = false;
            if (!gun.Info.Melee && s.Phase == WeaponPhase.Ready && s.Reserve > 0 && (s.Ammo == 0 || (!fight && s.Ammo < gun.Weapon.Magazine * 0.6f && now - Senses.LastNoiseAt > 1f))) i.Buttons |= Buttons.Reload;
        }

        Fighter Fighter(int id) { foreach (var f in world.Fighters) if (f.Id == id) return f; return null; }

        void Turn(Vector3 at, float dt, float haste, Vector2 off = default)
        {
            kick = Vector2.Lerp(kick, default, 1f - Mathf.Exp(-5f * dt)); var d = at - Me.Eye; if (d.sqrMagnitude < 1e-4f) return;
            float y = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + off.x + kick.x, p = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg + off.y - kick.y;
            float dy = Mathf.DeltaAngle(yaw, y), dp = Mathf.DeltaAngle(pitch, p), max = Skill.TurnSpeed * haste * dt, ease = 1f - Mathf.Exp(-14f * haste * dt);
            yaw += Mathf.Clamp(dy * ease, -max, max); pitch = Mathf.Clamp(pitch + Mathf.Clamp(dp * ease, -max, max), -80f, 80f);
        }
    }

    /// <summary>What a bot spends its money on. Uses the same shop and prices as a player.</summary>
    public static class BotShopper
    {
        /// <summary>One gun of this kind that the money is enough for, or null.</summary>
        static WeaponInfo Pick(WeaponClass kind, int money, System.Random rng) { WeaponInfo best = null; int seen = 0; foreach (var w in WeaponCatalog.All) if (w.Class == kind && w.Price <= money && rng.Next(++seen) == 0) best = w; return best; }

        public static void Shop(MatchRules r, int id, System.Random rng)
        {
            var c = r.Cards[id]; if (!r.CanBuy(id)) return;
            bool saving = r.Config.Rounds && c.Primary == null && c.Money < 2100 && c.Money > 1300 && r.Round > 2 && r.Streak[c.Team] < 3 && c.Armor == 0;
            if (saving) return;
            if (c.Primary == null || (r.Config.Money && c.Money > (r.Config.Waves ? 4200 : 7000) && WeaponCatalog.Get(c.Primary).Price < 2500))
            {
                int spare = r.Config.Money ? c.Money - (c.Armor < 100 ? Economy.ArmorPrice : 0) : 99999; double roll = rng.NextDouble();
                var kind = roll < 0.08 ? WeaponClass.MachineGun : roll < 0.20 ? WeaponClass.Sniper : roll < 0.74 ? WeaponClass.Rifle : roll < 0.90 ? WeaponClass.Smg : WeaponClass.Shotgun;
                // Too dear? Then something smaller, and in the end the pistol stays.
                foreach (var k in new[] { kind, WeaponClass.Rifle, WeaponClass.Smg, WeaponClass.Shotgun }) { var gun = Pick(k, spare, rng); if (gun != null) { r.Buy(id, gun.Id); break; } }
            }
            r.BuyArmor(id); if (c.Money > 1200) r.BuyArmor(id); if (c.Money > 4200) r.BuyArmor(id);
            if (r.Config.Mode == GameMode.BreachCharge && c.Money > 1500) r.BuyKit(id);
            if (c.Money > 1400 && c.Sidearm == WeaponCatalog.DefaultSidearm && rng.NextDouble() < 0.4) { var small = Pick(WeaponClass.Pistol, 700, rng); if (small.Price > 0) r.Buy(id, small.Id); }
            if (c.Money > 900 || (r.Round == 1 && c.Money >= 350)) r.Buy(id, rng.NextDouble() < 0.3 ? Throwable.Fire : Throwable.Frag); if (c.Money > 1100) r.Buy(id, rng.NextDouble() < 0.35 ? Throwable.Stun : Throwable.Flash); if (c.Money > 1600) r.Buy(id, rng.NextDouble() < 0.35 ? Throwable.Sensor : Throwable.Smoke);
        }
    }
}
