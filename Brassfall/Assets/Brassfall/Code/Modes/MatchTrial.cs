using System;
using System.Linq;
using Brassfall.AI;
using Brassfall.Characters;
using Brassfall.Sim;
using UnityEngine;

namespace Brassfall.Modes
{
    /// <summary>With "-bfTrial count" a build plays whole bot matches as fast as it can, without drawing, and reports balance, stuck bots and cost.</summary>
    public sealed class MatchTrial : MonoBehaviour
    {
        int left, done, rounds, west, east, attackWins, defendWins, draws, stuck; double worstMs, sumMs; long ticks; int seed; Match match; GameMode mode; BotLevel level; int toWin; readonly int[] ends = new int[5], kills = new int[2], first = new int[2], won = new int[2]; float worst; Vector3 worstAt; readonly bool flat = Array.IndexOf(Environment.GetCommandLineArgs(), "-bfFlat") >= 0; double longest; int unfinished, early; readonly int[] flags = new int[4], reach = new int[10], aims = new int[16];
        static string Arg(string key, string fallback) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, key); return i >= 0 && i + 1 < a.Length ? a[i + 1] : fallback; }
        public static bool Wanted => Array.IndexOf(Environment.GetCommandLineArgs(), "-bfTrial") >= 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot() { if (Application.isEditor || !Wanted) return; UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, _) => { if (Brassfall.Core.MapList.Find(s.name) >= 0) new GameObject("MatchTrial").AddComponent<MatchTrial>(); }; }

        /// <summary>Tries another layout or defence without a new build: "-bfHome w,e" and "-bfAhead w,e" move the starts away from the middle, "-bfZoneShift a,b,c" moves the zones along x, "-bfDefend range,count,spares,probes".</summary>
        static void Tune()
        {
            float[] Numbers(string key) { string s = Arg(key, ""); return s == "" ? null : s.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); }
            var home = Numbers("-bfHome"); var ahead = Numbers("-bfAhead"); foreach (var s in FindObjectsByType<Brassfall.World.SpawnPoint>()) { var by = s.Forward ? ahead : home; if (by != null) s.transform.position += Vector3.right * (s.Team == 0 ? -by[0] : by[1]); }
            var zones = Numbers("-bfZoneShift"); if (zones != null) { int i = 0; foreach (var z in FindObjectsByType<Brassfall.World.ObjectiveZone>().OrderBy(z => z.Label)) z.transform.position += Vector3.right * zones[i++]; }
            var d = Numbers("-bfDefend"); if (d != null) { BotBrain.ThreatRange = d[0]; BotBrain.ThreatCount = (int)d[1]; BotBrain.Spares = (int)d[2]; BotBrain.Probes = (int)d[3]; if (d.Length > 4) BotSenses.HoldEdge = d[4]; if (d.Length > 5) BotBrain.Nooks = (int)d[5]; if (d.Length > 6) BotBrain.TryHold = d[6]; }
        }

        void Start()
        {
            Tune();
            left = int.Parse(Arg("-bfTrial", "1")); seed = int.Parse(Arg("-bfSeed", "1")); mode = Enum.Parse<GameMode>(Arg("-bfMode", "LastUnit")); level = Enum.Parse<BotLevel>(Arg("-bfLevel", "Regular")); toWin = int.Parse(Arg("-bfRounds", "9"));
            foreach (var p in FindObjectsByType<LocalPlayer>()) p.gameObject.SetActive(false); QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; Application.runInBackground = true; Next();
        }

        void Next()
        {
            if (match != null) { scores.Add(match.Rules.Score[0] + "-" + match.Rules.Score[1]); foreach (var b in match.Bots) if (b.WorstStuck > 5f) { stuck++; Debug.Log($"TRIAL stuck {b.Me.name} {b.WorstStuck:F1}s at {b.StuckAt:F1}"); } foreach (var b in match.Bots) if (b.WorstStuck > worst) { worst = b.WorstStuck; worstAt = b.StuckAt; } DestroyImmediate(match.gameObject); }
            if (done == left) { Report(); return; }
            match = new GameObject("Trial").AddComponent<Match>(); match.enabled = false; match.Seed = seed * 7919 + done; match.Level = level; match.Config = new MatchConfig { Mode = mode, RoundsToWin = mode == GameMode.Outbreak ? 3 : toWin, SwapAfter = Mathf.Max(1, toWin - 1), RoundTime = mode == GameMode.Outbreak ? 150f : mode == GameMode.Convoy ? 240f : 105f, BuyTime = 1f, OverTime = 1f, KillsToWin = mode is GameMode.Crossfire or GameMode.Longshot ? toWin * 6 : MatchConfig.Target(mode, 8) };
            match.Flip = Array.IndexOf(Environment.GetCommandLineArgs(), "-bfFlip") >= 0; match.Begin(); match.Killed += (k, v, _, _) => { if (k != null && k.Team != v.Team) { if (match.Rules.Cards[v.Id].Fresh < 2.5f && match.Now > 8f) early++; kills[k.Team & 1]++; Duel(k, v); } }; match.Rules.FlagMoved += (_, what, _) => flags[(int)what]++; match.Rules.Infected += _ => infected++; match.Rules.ChargePlanted += () => Note("planted"); match.Rules.RoundEnded += (w, how) => { rounds++; if (how is RoundEnd.ChargeBlown or RoundEnd.ChargeDefused) Note(how.ToString()); if (match.Rules.Round == 1 && w >= 0) first[w]++; ends[(int)how]++; if (w >= 0) won[w]++; if (w < 0) draws++; else if (match.End(w) == 0) west++; else east++; if (w >= 0) { if (w == match.Rules.Attackers) attackWins++; else defendWins++; } };
        }

        /// <summary>With "-bfNotes", writes who is where when a charge is planted, defused or goes off.</summary>
        void Note(string what)
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-bfNotes") < 0) return; var r = match.Rules; int d = 1 - r.Attackers;
            Debug.Log($"NOTE r{r.Round} {match.Now:F0}s {what} site {r.Site} attackers {match.All.Count(f => f.Alive && f.Team == r.Attackers)} defenders " + string.Join(" ", match.Bots.Where(b => b.Me.Alive && b.Me.Team == d).Select(b => $"{b.Me.Id}:{b.Goal}:{Vector3.Distance(b.Me.State.Position, match.Charge):F0}m:{b.Me.Health:F0}hp")));
        }

        /// <summary>One line per kill: who was doing what, and how many friends each had close by.</summary>
        void Duel(Fighter k, Fighter v)
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-bfNotes") < 0) return; var r = match.Rules; int Near(Fighter f) => match.All.Count(o => o.Alive && o != f && o.Team == f.Team && Vector3.Distance(o.State.Position, f.State.Position) < 14f); BotGoal Doing(Fighter f) => match.Bots.Find(b => b.Me == f).Goal;
            Debug.Log($"DUEL {(k.Team == r.Attackers ? "att" : "def")} planted={r.Planted} t={r.Clock:F0} {Vector3.Distance(k.State.Position, v.State.Position):F0}m killer {Doing(k)} with {Near(k)} {k.Shooter.Info.Class} victim {Doing(v)} with {Near(v)} {v.Shooter.Info.Class} | {(match.End(k.Team) == 0 ? "west" : "east")} {k.State.Position.x:F0} {k.State.Position.y:F0} {k.State.Position.z:F0} {v.State.Position.x:F0} {v.State.Position.y:F0} {v.State.Position.z:F0}");
        }

        void Update()
        {
            if (match == null) return; double end = Time.realtimeSinceStartupAsDouble + 0.25;
            while (Time.realtimeSinceStartupAsDouble < end)
            {
                match.Step(Match.FixedStep); ticks++;
                if (mode == GameMode.Colours && ticks % 60 == 0 && match.Rules.Phase == MatchPhase.Live) foreach (var b in match.Bots) if (b.Me.Alive) { int near = (int)Mathf.Min(9f, Vector3.Distance(b.Me.State.Position, match.FlagPost(1 - b.Me.Team)) / 8f); reach[near]++; if (b.Me.Id % 8 is not (1 or 4 or 6)) aims[(int)b.Goal]++; }
                // "-bfFlat": everyone starts each round with the same money, so rounds do not depend on each other and only map and roles count.
                if (flat && match.Rules.Phase == MatchPhase.RoundOver) foreach (var card in match.Rules.Cards) { card.LoseEquipment(); card.Money = 4600; } sumMs += match.BotMs; if (ticks > 600) worstMs = Math.Max(worstMs, match.BotMs);
                if (match.Rules.Phase != MatchPhase.Finished && match.Now < 60 * 60) continue;
                if (match.Rules.Phase != MatchPhase.Finished) unfinished++; longest = Math.Max(longest, match.Now); done++;
                var c = match.Rules.Cards; if (done == 1 && mode == GameMode.LoneWolf) Debug.Log($"TRIAL places {match.PlaceCount}"); if (done == 1 && mode == GameMode.Colours) Debug.Log($"TRIAL posts {match.FlagPost(0)} {match.FlagPost(1)}"); if (done == 1 && mode == GameMode.Convoy) Debug.Log($"TRIAL route {match.RouteLength:F0} m, {match.Route.Count} points"); if (done == 1 && mode == GameMode.Recovery) Debug.Log($"TRIAL hiding places {match.HidingCount}"); Debug.Log($"TRIAL match {done} {mode} {(mode == GameMode.LoneWolf ? string.Join(",", match.Rules.Score.OrderByDescending(s => s)) : match.Rules.Score[0] + ":" + match.Rules.Score[1])} {match.Now / 60f:F1} min kills {c.Sum(x => x.Kills)} heads {c.Sum(x => x.Heads)}"); Next(); return;
            }
        }

        int infected; readonly System.Collections.Generic.List<string> scores = new();
        void Report()
        {
            Debug.Log($"TRIAL_OK mode={mode} level={level} matches={done} unfinished={unfinished} rounds={rounds} west={west} east={east} draws={draws} attack={attackWins} defend={defendWins} ends=elim:{ends[1]},time:{ends[2]},blown:{ends[3]},defused:{ends[4]} teams={won[0]}:{won[1]} kills={kills[0]}:{kills[1]} first={first[0]}:{first[1]} stuck={stuck} worst={worst:F1}s@{worstAt:F0} botMs={sumMs / Math.Max(1, ticks):F3} longest={longest / 60:F1}min early={early} flags=taken:{flags[0]},dropped:{flags[1]},returned:{flags[2]},captured:{flags[3]} infected={infected} scores={string.Join(" ", scores)}");
            if (mode == GameMode.Colours) Debug.Log($"TRIAL seconds by distance to the enemy flag, 8 m steps: {string.Join(" ", reach)}, by goal: {string.Join(" ", aims.Select((n, i) => (BotGoal)i + ":" + n).Take(10))}");
            match = null; Application.Quit();
        }
    }
}
