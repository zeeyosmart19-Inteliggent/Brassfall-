using System;
using UnityEngine;

namespace Brassfall.Sim
{
    /// <summary>What a person overgrown by the crust has become. Each kind attacks in its own way.</summary>
    public enum Crust : byte { None, Runner, Brute, Spitter, Burster, Howler }

    /// <summary>The rules of Outbreak, Convoy and Recovery.</summary>
    public sealed partial class MatchRules
    {
        // ---------------------------------------------------------------- Outbreak
        /// <summary>Somebody has become one of the Crusted.</summary>
        public event Action<int> Infected;
        public const float TurnDelay = 2.5f, CrustDelay = 4f; System.Random dice;
        /// <summary>The claws, fists or throat a kind attacks with.</summary>
        public static string CrustWeapon(Crust k) => k switch { Crust.Brute => "crust_fists", Crust.Spitter => "crust_spit", Crust.Burster => "crust_burst", Crust.Howler => "crust_howl", _ => "crust_claws" };
        public static float CrustHealth(Crust k) => k switch { Crust.Brute => 320f, Crust.Spitter => 135f, Crust.Burster => 150f, Crust.Howler => 170f, _ => 150f };
        /// <summary>The fewer they are, the tougher: the first of them faces nine rifles alone. From half and half on there is no help. A guest is told health in steps up to 655, so it stays below.</summary>
        public static float CrustHealth(Crust k, int people, int crusted) => Mathf.Min(640f, CrustHealth(k) * Mathf.Clamp(1f + 0.45f * (people / (float)Mathf.Max(1, crusted) - 1f), 1f, 4.6f));
        /// <summary>How long a killed one stays away: short while they are few.</summary>
        public static float CrustBack(int people, int crusted) => crusted >= people ? CrustDelay : Mathf.Lerp(2f, CrustDelay, (crusted - 1f) / Mathf.Max(1f, people - 1f));
        /// <summary>How many are still people. The rest has turned.</summary>
        public int People { get { int n = 0; foreach (var c in Cards) if (c.Crust == Crust.None) n++; return n; } }
        /// <summary>How many turn at the start: one of eight players, at least one.</summary>
        public static int FirstCrusted(int players) => Mathf.Max(1, players / 8);
        /// <summary>The next kind for somebody who turns. Mostly runners, and never two brutes for a small group.</summary>
        Crust NextKind()
        {
            int all = 0, brutes = 0; foreach (var c in Cards) if (c.Crust != Crust.None) { all++; if (c.Crust == Crust.Brute) brutes++; } int roll = dice.Next(100);
            if (roll < 40) return Crust.Runner; if (roll < 55) return brutes * 5 <= all ? Crust.Brute : Crust.Runner; return roll < 72 ? Crust.Spitter : roll < 88 ? Crust.Burster : Crust.Howler;
        }
        void Turn(int player) { var c = Cards[player]; c.Crust = NextKind(); c.Team = 1; c.LoseEquipment(); Issue(player); }
        void BreakOut()
        {
            dice ??= new System.Random(Config.Seed); int n = FirstCrusted(Cards.Length); for (int k = 0; k < n; k++)
            {   // Whoever was first least often is next.
                int least = int.MaxValue, many = 0, pick = -1; foreach (var c in Cards) if (c.Crust == Crust.None && c.FirstTurned < least) least = c.FirstTurned; foreach (var c in Cards) if (c.Crust == Crust.None && c.FirstTurned == least && dice.Next(++many) == 0) pick = c.Id;
                if (pick < 0) return; Cards[pick].FirstTurned++; Turn(pick); Infected?.Invoke(pick);
            }
        }
        void StepOutbreak(float dt)
        {
            foreach (var c in Cards) if (c.Alive) c.Fresh += dt; else if ((c.RespawnIn -= dt) <= 0f) { c.Alive = true; c.Fresh = 0f; if (c.Crust != Crust.None) c.Crust = NextKindFor(c); Issue(c.Id); Respawn?.Invoke(c.Id); }
            int people = 0; foreach (var c in Cards) if (c.Crust == Crust.None) people++; if (people == 0) EndRound(1, RoundEnd.Eliminated); else if (Clock <= 0f) EndRound(0, RoundEnd.TimeUp);
        }
        /// <summary>A fresh one keeps its kind. One that was killed comes back as something else.</summary>
        Crust NextKindFor(PlayerCard c) { if (!c.Killed) return c.Crust; c.Killed = false; return NextKind(); }
        void Heal() { foreach (var c in Cards) { c.Crust = Crust.None; c.Team = 0; c.Killed = false; } }
        /// <summary>A guest takes over what the host says about who has turned.</summary>
        public void MirrorCrust(int player, Crust kind) { var c = Cards[player]; if (c.Crust == kind) return; bool fresh = c.Crust == Crust.None; c.Crust = kind; c.Team = kind == Crust.None ? 0 : 1; if (fresh) Infected?.Invoke(player); }

        // ---------------------------------------------------------------- Convoy
        /// <summary>How far the hauler has come, 0 to 1, and how long each side needed or has left when its turn ended.</summary>
        public float Progress { get; private set; } public readonly float[] Spare = new float[2];
        /// <summary>1 while it is pushed, 0 while it stands, -1 while it rolls back. Blocked: both sides are at it.</summary>
        public int Rolling { get; private set; } public bool Blocked { get; private set; } float alone;
        public const float HaulSpeed = 1.45f, HaulReach = 5f, RollAfter = 12f;
        /// <summary>Who stands at the hauler this tick, and how long its way is in metres.</summary>
        public void Haul(int attackers, int defenders, float metres, float dt)
        {
            if (Config.Mode != GameMode.Convoy || Phase != MatchPhase.Live) return; Blocked = attackers > 0 && defenders > 0; Rolling = 0;
            if (attackers > 0 && !Blocked) { alone = 0f; Rolling = 1; Progress = Mathf.Min(1f, Progress + HaulSpeed * (1f + 0.3f * (Mathf.Min(attackers, 3) - 1)) * dt / Mathf.Max(10f, metres)); }
            else if (attackers == 0 && (alone += dt) > RollAfter && Progress > 0f) { Rolling = -1; Progress = Mathf.Max(0f, Progress - HaulSpeed * 0.35f * dt / Mathf.Max(10f, metres)); }
            else if (Blocked) alone = 0f;
            Score[Attackers] = Mathf.FloorToInt(Progress * 100f + 1e-3f);
        }
        void StepConvoy(float dt)
        {
            StepRespawns(dt); if (Phase != MatchPhase.Live) return; bool there = Progress >= 1f, over = Clock <= 0f && !Blocked && Rolling <= 0 || Clock <= -20f; int push = Attackers;
            // The second side wins as soon as it is further than the first one came.
            if (Swapped && Score[push] > Score[1 - push]) { Finish(push); return; } if (!there && !over) return; Spare[push] = there ? Mathf.Max(0f, Clock) : 0f; Score[push] = there ? 100 : Score[push];
            if (!Swapped) { Phase = MatchPhase.RoundOver; Clock = Config.OverTime; LastWinner = there ? push : 1 - push; LastEnd = there ? RoundEnd.Delivered : RoundEnd.TimeUp; RoundEnded?.Invoke(LastWinner, LastEnd); return; }
            Finish(Score[0] != Score[1] ? Score[0] > Score[1] ? 0 : 1 : Mathf.Abs(Spare[0] - Spare[1]) < 0.05f ? -1 : Spare[0] > Spare[1] ? 0 : 1);
        }
        public void MirrorHaul(float progress, int rolling, bool blocked) { Progress = progress; Rolling = rolling; Blocked = blocked; }

        // ---------------------------------------------------------------- Recovery
        /// <summary>Who carries the crate or -1, whether one is on the map, and which of the hiding places it was put in.</summary>
        public int CrateBy { get; private set; } = -1; public bool CrateOut { get; private set; } public int CrateSpot { get; private set; } = -1; public bool CrateMovedYet { get; private set; } float crateIn = 3f;
        public const float CratePause = 8f, CrateReturn = 25f; public event Action<FlagEvent, int> CrateChanged;
        public void TouchCrate(int player) { if (Config.Mode != GameMode.Recovery || Phase != MatchPhase.Live || !CrateOut || CrateBy >= 0 || !Cards[player].Alive) return; CrateBy = player; CrateMovedYet = true; CrateChanged?.Invoke(FlagEvent.Taken, player); }
        /// <summary>The carrier stands where its team takes things out.</summary>
        public void DeliverCrate(int player) { if (Config.Mode != GameMode.Recovery || Phase != MatchPhase.Live || CrateBy != player || !Cards[player].Alive) return; CrateBy = -1; CrateOut = false; crateIn = CratePause; Score[Cards[player].Team]++; CrateChanged?.Invoke(FlagEvent.Captured, player); }
        void DropCrate(int player) { if (CrateBy != player) return; CrateBy = -1; crateIn = CrateReturn; CrateChanged?.Invoke(FlagEvent.Dropped, player); }
        void StepCrate(float dt)
        {
            if (Phase != MatchPhase.Live || CrateBy >= 0 || CrateOut && !CrateMovedYet || (crateIn -= dt) > 0f) return; dice ??= new System.Random(Config.Seed); int places = Mathf.Max(1, Config.CratePlaces), next = dice.Next(places); if (next == CrateSpot && places > 1) next = (next + 1 + dice.Next(places - 1)) % places;
            CrateSpot = next; CrateOut = true; CrateMovedYet = false; CrateChanged?.Invoke(FlagEvent.Returned, -1);
        }
        public void MirrorCrate(int by, bool present, bool moved, int spot, bool scored)
        {
            int had = CrateBy; bool was = CrateOut; CrateBy = by; CrateOut = present; CrateMovedYet = moved; bool other = spot != CrateSpot; CrateSpot = spot;
            if (by >= 0 && by != had) CrateChanged?.Invoke(FlagEvent.Taken, by); else if (scored) CrateChanged?.Invoke(FlagEvent.Captured, had); else if (had >= 0 && by < 0 && present && moved) CrateChanged?.Invoke(FlagEvent.Dropped, had); else if (present && (!was || other)) CrateChanged?.Invoke(FlagEvent.Returned, -1);
        }
    }
}
