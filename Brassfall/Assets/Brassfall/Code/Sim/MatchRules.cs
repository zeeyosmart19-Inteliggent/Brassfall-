using System;
using UnityEngine;

namespace Brassfall.Sim
{
    public enum GameMode : byte { LastUnit, Crossfire, BreachCharge }
    public enum MatchPhase : byte { Buying, Live, RoundOver, Finished }
    public enum RoundEnd : byte { None, Eliminated, TimeUp, ChargeBlown, ChargeDefused }
    public enum Throwable : byte { Frag, Flash, Smoke }

    [Serializable]
    public sealed class MatchConfig
    {
        public GameMode Mode = GameMode.LastUnit;
        public int RoundsToWin = 9, SwapAfter = 8, KillsToWin = 60;
        public float BuyTime = 12f, RoundTime = 105f, OverTime = 5f, MatchTime = 480f, Respawn = 4f;
        public float ChargeTime = 38f, PlantTime = 3.2f, DefuseTime = 7f, KitDefuseTime = 4f;
        public bool Rounds => Mode != GameMode.Crossfire;
    }

    /// <summary>All money rules in one place.</summary>
    public static class Economy
    {
        public const int Start = 1200, Cap = 14000, Win = 2800, LossBase = 1500, LossStep = 450, MaxLossSteps = 3, ArmorPrice = 650, HelmetPrice = 350, KitPrice = 400, Plant = 300, Defuse = 500, PlantedLoss = 600;
        /// <param name="streak">Losses in a row including this one, so the first loss is 1.</param>
        public static int Loss(int streak) => LossBase + LossStep * Mathf.Clamp(streak - 1, 0, MaxLossSteps);
        public static int Price(Throwable t) => t == Throwable.Frag ? 350 : t == Throwable.Smoke ? 300 : 250;
        public static int Limit(Throwable t) => t == Throwable.Flash ? 2 : 1;
    }

    /// <summary>One player's money, equipment and results.</summary>
    public sealed class PlayerCard
    {
        public int Id, Team, Money = Economy.Start, Kills, Deaths, Assists, Heads, Armor;
        public bool Alive = true, Helmet, Kit; public float RespawnIn;
        /// <summary>Seconds since this player last came into the match.</summary>
        public float Fresh;
        public string Primary, Sidearm = WeaponCatalog.DefaultSidearm;
        public readonly int[] Throwables = new int[3];
        public void LoseEquipment() { Primary = null; Sidearm = WeaponCatalog.DefaultSidearm; Armor = 0; Helmet = Kit = false; Array.Clear(Throwables, 0, 3); }
        public void Earn(int n) => Money = Mathf.Clamp(Money + n, 0, Economy.Cap);
    }

    /// <summary>Rounds, money, scoring and the charge. No scenes, no physics, so every rule can be tested directly.</summary>
    public sealed class MatchRules
    {
        public readonly MatchConfig Config; public readonly PlayerCard[] Cards;
        public MatchPhase Phase { get; private set; } = MatchPhase.Buying;
        public float Clock { get; private set; }
        public int Round { get; private set; } = 1;
        public readonly int[] Score = new int[2], Streak = new int[2];
        public int Winner { get; private set; } = -1;
        public int LastWinner { get; private set; } = -1;
        public RoundEnd LastEnd { get; private set; }
        public bool Swapped { get; private set; }
        public int Attackers => Swapped ? 0 : 1;
        // Charge
        public int Carrier { get; set; } = -1;
        public bool Planted { get; private set; }
        public string Site { get; private set; }
        public float ChargeLeft { get; private set; }
        public int Worker { get; private set; } = -1;
        public float WorkDone { get; private set; }
        public float WorkNeeded => Planted ? (Worker >= 0 && Cards[Worker].Kit ? Config.KitDefuseTime : Config.DefuseTime) : Config.PlantTime;
        float idle;

        public event Action RoundBegan, RoundLive, ChargePlanted; public event Action<int, RoundEnd> RoundEnded; public event Action<int> Finished, Respawn;

        public MatchRules(MatchConfig config, int[] teams)
        {
            Config = config; Cards = new PlayerCard[teams.Length];
            for (int i = 0; i < teams.Length; i++) Cards[i] = new PlayerCard { Id = i, Team = teams[i] };
        }

        public void Begin() { Phase = MatchPhase.Buying; Clock = Config.Rounds ? Config.BuyTime : 3f; ResetCharge(); RoundBegan?.Invoke(); }
        public int Living(int team) { int n = 0; foreach (var c in Cards) if (c.Team == team && c.Alive) n++; return n; }
        void ResetCharge() { Planted = false; Site = null; Worker = Carrier = -1; WorkDone = 0f; }

        public void Kill(int attacker, int victim, int assist, bool head)
        {
            if (Phase is MatchPhase.Finished or MatchPhase.Buying) return;
            var v = Cards[victim]; if (!v.Alive) return;
            v.Alive = false; v.Deaths++;
            if (!Config.Rounds) v.RespawnIn = Config.Respawn;
            if (attacker >= 0 && attacker != victim && Cards[attacker].Team != v.Team)
            {
                var a = Cards[attacker]; a.Kills++; if (head) a.Heads++;
                if (!Config.Rounds && Phase == MatchPhase.Live) Score[a.Team]++;
            }
            if (assist >= 0 && assist != attacker && assist != victim) { Cards[assist].Assists++; Cards[assist].Earn(100); }
        }
        public void Reward(int player, int amount) => Cards[player].Earn(amount);

        /// <summary>In Crossfire everything is free, so guns can only be changed right after coming in. Otherwise a swap would be an instant reload.</summary>
        public const float FreshTime = 12f;
        public bool CanBuy(int player) => Cards[player].Alive && (Phase == MatchPhase.Buying || !Config.Rounds && Cards[player].Fresh < FreshTime);

        public bool Buy(int player, string weapon)
        {
            var w = WeaponCatalog.Get(weapon); var c = Cards[player];
            if (w == null || !CanBuy(player) || (w.Sidearm ? c.Sidearm : c.Primary) == weapon || !Pay(c, w.Price)) return false;
            if (w.Sidearm) c.Sidearm = weapon; else c.Primary = weapon;
            return true;
        }
        public bool BuyArmor(int player)
        {
            var c = Cards[player]; if (!CanBuy(player)) return false;
            if (c.Armor < 100) { if (!Pay(c, Economy.ArmorPrice)) return false; c.Armor = 100; return true; }
            if (c.Helmet || !Pay(c, Economy.HelmetPrice)) return false;
            c.Helmet = true; return true;
        }
        public bool Buy(int player, Throwable t)
        {
            var c = Cards[player]; if (!CanBuy(player) || c.Throwables[(int)t] >= Economy.Limit(t) || !Pay(c, Economy.Price(t))) return false;
            c.Throwables[(int)t]++; return true;
        }
        public bool BuyKit(int player) { var c = Cards[player]; if (!CanBuy(player) || c.Kit || Config.Mode != GameMode.BreachCharge || c.Team == Attackers || !Pay(c, Economy.KitPrice)) return false; return c.Kit = true; }
        /// <summary>Crossfire is about shooting, not saving, so everything is free there.</summary>
        bool Pay(PlayerCard c, int price) { if (!Config.Rounds) return true; if (c.Money < price) return false; c.Money -= price; return true; }

        /// <summary>Called every tick a player holds Use at a site or at the charge. Letting go, moving or dying resets the work.</summary>
        public void Work(int player, string site, float dt)
        {
            var c = Cards[player];
            if (Config.Mode != GameMode.BreachCharge || Phase != MatchPhase.Live || !c.Alive) return;
            if (Planted ? c.Team == Attackers : player != Carrier) return;
            if (Worker != player) { if (Worker >= 0 && idle <= 0f) return; Worker = player; WorkDone = 0f; }
            WorkDone += dt; idle = -1f;
            if (WorkDone + 1e-4f < WorkNeeded) return;
            Worker = -1; WorkDone = 0f;
            if (Planted) { c.Earn(Economy.Defuse); EndRound(1 - Attackers, RoundEnd.ChargeDefused); }
            else { Planted = true; Site = site; ChargeLeft = Config.ChargeTime; Carrier = -1; c.Earn(Economy.Plant); ChargePlanted?.Invoke(); }
        }

        public void Step(float dt)
        {
            if (Phase == MatchPhase.Finished) return;
            Clock -= dt;
            if (Worker >= 0) { idle += dt; if (idle > dt * 2.5f || !Cards[Worker].Alive) { Worker = -1; WorkDone = 0f; } else if (idle < 0f) idle = 0f; }
            if (Phase == MatchPhase.Buying && Clock <= 0f) { Phase = MatchPhase.Live; Clock = Config.Rounds ? Config.RoundTime : Config.MatchTime; RoundLive?.Invoke(); return; }
            if (Phase == MatchPhase.RoundOver) { if (Clock <= 0f) NextRound(); return; }
            if (!Config.Rounds) { StepRespawns(dt); if (Phase == MatchPhase.Live && (Clock <= 0f || Score[0] >= Config.KillsToWin || Score[1] >= Config.KillsToWin)) Finish(Score[0] == Score[1] ? -1 : Score[0] > Score[1] ? 0 : 1); return; }
            if (Phase != MatchPhase.Live) return;
            int a = Living(0), b = Living(1);
            if (Config.Mode == GameMode.BreachCharge)
            {
                int att = Attackers, def = 1 - att, attackers = att == 0 ? a : b, defenders = att == 0 ? b : a;
                if (Planted) { ChargeLeft -= dt; if (ChargeLeft <= 0f) { EndRound(att, RoundEnd.ChargeBlown); return; } if (defenders == 0) EndRound(att, RoundEnd.Eliminated); return; }
                if (defenders == 0) EndRound(att, RoundEnd.Eliminated); else if (attackers == 0) EndRound(def, RoundEnd.Eliminated); else if (Clock <= 0f) EndRound(def, RoundEnd.TimeUp);
                return;
            }
            if (a == 0 || b == 0) EndRound(a == b ? -1 : a > 0 ? 0 : 1, RoundEnd.Eliminated);
            else if (Clock <= 0f) EndRound(a == b ? -1 : a > b ? 0 : 1, RoundEnd.TimeUp);
        }

        void StepRespawns(float dt) { foreach (var c in Cards) if (c.Alive) c.Fresh += dt; else if ((c.RespawnIn -= dt) <= 0f) { c.Alive = true; c.Fresh = 0f; Respawn?.Invoke(c.Id); } }

        void EndRound(int winner, RoundEnd how)
        {
            Phase = MatchPhase.RoundOver; Clock = Config.OverTime; LastWinner = winner; LastEnd = how;
            for (int t = 0; t < 2; t++)
            {
                bool won = t == winner; Streak[t] = won || winner < 0 ? 0 : Streak[t] + 1; if (won) Score[t]++;
                int pay = won ? Economy.Win : winner < 0 ? Economy.LossBase : Economy.Loss(Streak[t]);
                if (!won && Planted && t == Attackers) pay += Economy.PlantedLoss;
                foreach (var c in Cards) if (c.Team == t) c.Earn(pay);
            }
            RoundEnded?.Invoke(winner, how);
            if (winner >= 0 && Score[winner] >= Config.RoundsToWin) Finish(winner);
            else if (Round >= Config.RoundsToWin * 2 + 6) Finish(Score[0] == Score[1] ? -1 : Score[0] > Score[1] ? 0 : 1);
        }

        void NextRound()
        {
            Round++;
            foreach (var c in Cards) { if (!c.Alive) c.LoseEquipment(); c.Alive = true; }
            if (Config.Rounds && !Swapped && Round > Config.SwapAfter)
            {   // Teams trade ends (and roles, where there are any) once, so no map favours a team. Everyone starts fresh so nobody carries an advantage over.
                Swapped = true; Streak[0] = Streak[1] = 0; foreach (var c in Cards) { c.LoseEquipment(); c.Money = Economy.Start; }
            }
            Begin();
        }
        /// <summary>What a host tells its guests about the rules.</summary>
        public struct Copy { public MatchPhase Phase; public float Clock, WorkDone, ChargeLeft; public int Round, West, East, LastWinner, Winner, Carrier, Worker; public bool Swapped, Planted; public string Site; public RoundEnd LastEnd; }
        /// <summary>Takes over the host's state and raises the same events a local match would.</summary>
        public void Apply(in Copy c)
        {
            var was = Phase; bool planted = Planted; int round = Round; Phase = c.Phase; Clock = c.Clock; Round = c.Round; Score[0] = c.West; Score[1] = c.East; Swapped = c.Swapped; Planted = c.Planted; Site = c.Site; ChargeLeft = c.ChargeLeft; Carrier = c.Carrier; Worker = c.Worker; WorkDone = c.WorkDone; LastWinner = c.LastWinner; LastEnd = c.LastEnd; Winner = c.Winner;
            if (was != MatchPhase.Buying && Phase == MatchPhase.Buying || round != Round) RoundBegan?.Invoke(); if (was != MatchPhase.Live && Phase == MatchPhase.Live) RoundLive?.Invoke(); if (!planted && Planted) ChargePlanted?.Invoke();
            if (Config.Rounds && was != MatchPhase.RoundOver && (Phase == MatchPhase.RoundOver || Phase == MatchPhase.Finished && was != MatchPhase.Finished)) RoundEnded?.Invoke(LastWinner, LastEnd); if (was != MatchPhase.Finished && Phase == MatchPhase.Finished) Finished?.Invoke(Winner);
        }
        void Finish(int winner) { Phase = MatchPhase.Finished; Winner = winner; Finished?.Invoke(winner); }
    }
}
