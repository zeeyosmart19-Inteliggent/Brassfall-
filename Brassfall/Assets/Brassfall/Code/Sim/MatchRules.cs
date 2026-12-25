using System;
using UnityEngine;

namespace Brassfall.Sim
{
    public enum GameMode : byte { LastUnit, Crossfire, BreachCharge, Longshot, ArmoryClimb, Holdpoints, LoneWolf, Colours, Holdout, Blades, Outbreak, Convoy, Recovery, Range }
    public enum FlagEvent : byte { Taken, Dropped, Returned, Captured }
    public enum MatchPhase : byte { Buying, Live, RoundOver, Finished }
    public enum RoundEnd : byte { None, Eliminated, TimeUp, ChargeBlown, ChargeDefused, Delivered }
    /// <summary>Everything that flies. Shell is the round of the launcher and is never carried as a throwable.</summary>
    public enum Throwable : byte { Frag, Flash, Smoke, Fire, Stun, Decoy, Sensor, Breach, Shell }

    [Serializable]
    public sealed class MatchConfig
    {
        public GameMode Mode = GameMode.LastUnit;
        public int RoundsToWin = 9, SwapAfter = 8, KillsToWin = 60;
        public float BuyTime = 12f, RoundTime = 105f, OverTime = 5f, MatchTime = 480f, Respawn = 4f;
        public float ChargeTime = 38f, PlantTime = 3.2f, DefuseTime = 7f, KitDefuseTime = 4f;
        public bool Rounds => Mode is GameMode.LastUnit or GameMode.BreachCharge;
        /// <summary>For what is left to chance: who turns first, where a crate lies. CratePlaces: how many hiding places the map has.</summary>
        public int Seed = 1, CratePlaces = 3;
        /// <summary>One player alone with targets. Nothing ends it.</summary>
        public bool Practice => Mode == GameMode.Range;
        /// <summary>Everybody starts as a survivor, and whoever dies changes sides.</summary>
        public bool Infects => Mode == GameMode.Outbreak;
        /// <summary>Holdout: how many players stand together against the waves. KillsToWin is the number of waves there.</summary>
        public int Defenders = 4;
        public bool Waves => Mode == GameMode.Holdout;
        /// <summary>Guns cost money. Elsewhere they are free.</summary>
        public bool Money => Rounds || Waves;
        /// <summary>Everyone for themselves: every player is a team of one.</summary>
        public bool Solo => Mode == GameMode.LoneWolf;
        /// <summary>Modes that hand out the guns themselves. Nothing can be bought there.</summary>
        public bool FixedGuns => Mode is GameMode.Longshot or GameMode.ArmoryClimb or GameMode.Blades;
        /// <summary>A sensible target for each mode without rounds.</summary>
        public static int Target(GameMode m, int perTeam) => m switch { GameMode.ArmoryClimb => MatchRules.Ladder.Length * MatchRules.KillsPerGun, GameMode.Holdpoints => 150, GameMode.LoneWolf => 20, GameMode.Colours => 3, GameMode.Holdout => 20, GameMode.Blades => 6 * perTeam, GameMode.Recovery => 3, GameMode.Convoy => 101, _ => 10 * perTeam };
    }

    /// <summary>All money rules in one place.</summary>
    public static class Economy
    {
        public const int Start = 1200, Cap = 14000, Win = 2800, LossBase = 1500, LossStep = 450, MaxLossSteps = 3, ArmorPrice = 650, HelmetPrice = 350, PlatesPrice = 600, FullArmor = 150, KitPrice = 400, Plant = 300, Defuse = 500, PlantedLoss = 600;
        /// <param name="streak">Losses in a row including this one, so the first loss is 1.</param>
        public static int Loss(int streak) => LossBase + LossStep * Mathf.Clamp(streak - 1, 0, MaxLossSteps);
        public static int Price(Throwable t) => t switch { Throwable.Frag => 350, Throwable.Smoke => 300, Throwable.Fire => 450, Throwable.Stun => 300, Throwable.Decoy => 100, Throwable.Sensor => 350, Throwable.Breach => 500, _ => 250 };
        /// <summary>How many kinds can be carried.</summary>
        public const int Kinds = 8;
        /// <summary>What each of the three throwing keys reaches for, in this order.</summary>
        public static readonly Throwable[][] Keys = { new[] { Throwable.Frag, Throwable.Fire, Throwable.Breach }, new[] { Throwable.Flash, Throwable.Stun }, new[] { Throwable.Smoke, Throwable.Decoy, Throwable.Sensor } };
        public static int KeyOf(Throwable t) { for (int k = 0; k < 3; k++) if (Array.IndexOf(Keys[k], t) >= 0) return k; return 0; }
        /// <summary>What a key throws next, or null when nothing is left for it.</summary>
        public static Throwable? Next(PlayerCard c, int key) { foreach (var t in Keys[key]) if (c.Throwables[(int)t] > 0) return t; return null; }
        public static int Limit(Throwable t) => t == Throwable.Flash ? 2 : 1;
    }

    /// <summary>One player's money, equipment and results.</summary>
    public sealed class PlayerCard
    {
        public int Id, Team, Money = Economy.Start, Kills, Deaths, Assists, Heads, Armor;
        public bool Alive = true, Helmet, Kit; public float RespawnIn;
        /// <summary>Outbreak: what this player has become, how often it was first, and whether it was killed since.</summary>
        public Crust Crust; public int FirstTurned; public bool Killed;
        /// <summary>Seconds since this player last came into the match.</summary>
        public float Fresh { get => fresh; set { if (value < fresh) Swapped = 0f; fresh = value; } } float fresh;
        /// <summary>When, on the same clock, the last gun was changed in the middle of a fight. 0 if none was.</summary>
        public float Swapped;
        public string Sidearm = WeaponCatalog.DefaultSidearm;
        /// <summary>The guns owned besides the sidearm, one for each place, and the one bought last. Setting that one puts it in its place; setting null drops them all.</summary>
        public readonly string[] Long = new string[WeaponInfo.Places]; string primary;
        public string Primary { get => primary; set { primary = value; if (value == null) Array.Clear(Long, 0, Long.Length); else Long[WeaponCatalog.Get(value).Place] = value; } }
        public bool Owns(string weapon) => Sidearm == weapon || Array.IndexOf(Long, weapon) >= 0;
        /// <summary>Guns paid for in this match. They can be put away and taken up again for nothing.</summary>
        public readonly System.Collections.Generic.HashSet<string> Bought = new();
        public bool Unequip(string weapon)
        {
            if (weapon == null || !Owns(weapon) || weapon == WeaponCatalog.DefaultSidearm) return false; Bought.Add(weapon);
            if (Sidearm == weapon) { Sidearm = WeaponCatalog.DefaultSidearm; return true; }
            Long[Array.IndexOf(Long, weapon)] = null; if (primary == weapon) primary = Array.FindLast(Long, g => g != null); return true;
        }
        /// <summary>Everything carried, by place.</summary>
        public string[] Guns() { var g = (string[])Long.Clone(); g[0] = Sidearm; return g; }
        public readonly int[] Throwables = new int[Economy.Kinds];
        public void LoseEquipment() { Bought.Clear(); Primary = null; Sidearm = WeaponCatalog.DefaultSidearm; LoseGear(); }
        /// <summary>Being eliminated costs this much. The guns stay with their owner.</summary>
        public void LoseGear() { Armor = 0; Helmet = Kit = false; Array.Clear(Throwables, 0, Throwables.Length); }
        public void Earn(int n) => Money = Mathf.Clamp(Money + n, 0, Economy.Cap);
    }

    /// <summary>Rounds, money, scoring and the charge. No scenes, no physics, so every rule can be tested directly.</summary>
    public sealed partial class MatchRules
    {
        public readonly MatchConfig Config; public readonly PlayerCard[] Cards;
        public MatchPhase Phase { get; private set; } = MatchPhase.Buying;
        public float Clock { get; private set; }
        public int Round { get; private set; } = 1;
        public readonly int[] Score, Streak;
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
        // Armory Climb: two kills with each gun, the pistol last
        public const int KillsPerGun = 1;
        public static readonly string[] Ladder = { "tallis_hornet", "varrow_docker", "varrow_p12", "corvane_compact", "corvane_ar1", "varrow_hauler", "merrow_longarm", "varrow_anvil", "corvane_drum", "corvane_dm4", "ostrand_horizon", "merrow_six" };
        public static int Rung(PlayerCard c) => Mathf.Min(c.Kills / KillsPerGun, Ladder.Length - 1);
        // Holdpoints: who owns each area, and how far it has been turned (-1 west, 1 east)
        public readonly int[] Owner = { -1, -1, -1 }; public readonly float[] Turned = new float[3]; float pointIn = PointEvery;
        public const float PointEvery = 2f, TurnTime = 4f;
        /// <summary>A team that holds nothing while the other holds two or more comes back faster and turns areas faster, so a lost start is not a lost match.</summary>
        public bool Cornered(int team) { if (Config.Mode != GameMode.Holdpoints) return false; int mine = 0, theirs = 0; foreach (int o in Owner) if (o == team) mine++; else if (o >= 0) theirs++; return mine == 0 && theirs >= 2; }
        // Colours: each team's own flag. Who carries it (or -1), and whether it stands at its post. Neither means it lies somewhere.
        public readonly int[] FlagBy = { -1, -1 }; public readonly bool[] FlagHome = { true, true }; readonly float[] flagLeft = new float[2]; public const float FlagReturn = 20f;
        /// <summary>Something happened to a team's flag (team, what, player or -1).</summary>
        public event Action<int, FlagEvent, int> FlagMoved;
        /// <summary>A player walks into a flag: an enemy picks it up, a friend sends a dropped one home.</summary>
        public void TouchFlag(int flag, int player)
        {
            if (Config.Mode != GameMode.Colours || Phase != MatchPhase.Live || FlagBy[flag] >= 0 || !Cards[player].Alive) return;
            if (Cards[player].Team != flag) { FlagBy[flag] = player; FlagHome[flag] = false; FlagMoved?.Invoke(flag, FlagEvent.Taken, player); } else if (!FlagHome[flag]) SendHome(flag, player);
        }
        /// <summary>A player stands at their own post. With the enemy flag in hand and the own flag at home that scores.</summary>
        public void ReachPost(int player)
        {
            if (Config.Mode != GameMode.Colours || Phase != MatchPhase.Live || !Cards[player].Alive) return; int own = Cards[player].Team, other = 1 - own; if (FlagBy[other] != player || !FlagHome[own]) return;
            FlagBy[other] = -1; FlagHome[other] = true; Score[own]++; FlagMoved?.Invoke(other, FlagEvent.Captured, player);
        }
        public void SendHome(int flag, int player) { FlagBy[flag] = -1; FlagHome[flag] = true; FlagMoved?.Invoke(flag, FlagEvent.Returned, player); }
        void DropFlag(int player) { for (int t = 0; t < 2; t++) if (FlagBy[t] == player) { FlagBy[t] = -1; flagLeft[t] = FlagReturn; FlagMoved?.Invoke(t, FlagEvent.Dropped, player); } }
        /// <summary>A guest takes over what the host says about a flag.</summary>
        public void MirrorFlag(int flag, int by, bool home, bool scored)
        {
            int had = FlagBy[flag]; bool was = FlagHome[flag]; FlagBy[flag] = by; FlagHome[flag] = home; if (by >= 0 && by != had) FlagMoved?.Invoke(flag, FlagEvent.Taken, by); else if (home && !was) FlagMoved?.Invoke(flag, scored ? FlagEvent.Captured : FlagEvent.Returned, had); else if (by < 0 && !home && had >= 0) FlagMoved?.Invoke(flag, FlagEvent.Dropped, had);
        }

        // Holdout: raiders who have not come yet in this wave
        public int Waiting { get; private set; } float stagger;
        public const float Break = 20f, WaveTime = 300f; const int Raiders = 1;
        public static int WaveSize(int wave, int defenders) => Mathf.Max(2, Mathf.RoundToInt((3f + wave * 1.5f) * (0.4f + 0.15f * defenders)));
        public static int AtOnce(int wave, int defenders) => 1 + defenders + wave / 3;
        /// <summary>What a raider may spend. It grows from pistols to rifles and armor.</summary>
        public static int RaiderMoney(int wave) => Mathf.Min(300 + wave * 320, 6500);
        /// <summary>Early raiders are easy to stop and hit softly. By the last wave they are as strong as a player.</summary>
        public static float RaiderHealth(int wave) => Mathf.Lerp(40f, 100f, (wave - 1) / 19f);
        public static float RaiderPower(int wave) => Mathf.Lerp(0.15f, 0.65f, (wave - 1) / 19f);
        /// <summary>A wave is over (its number). The time of a wave ran out, so the last raiders leave.</summary>
        public event Action<int> WaveCleared; public event Action Withdrawn;
        void StepWave(float dt)
        {
            if (Phase != MatchPhase.Live) return; int living = Living(Raiders); stagger -= dt;
            foreach (var c in Cards)
            {
                if (c.Alive) { c.Fresh += dt; continue; } if (c.Team != Raiders) continue; c.RespawnIn -= dt;
                if (Waiting <= 0 || stagger > 0f || c.RespawnIn > 0f || living >= AtOnce(Round, Config.Defenders)) continue;
                Waiting--; living++; stagger = 0.4f; c.LoseEquipment(); c.Money = RaiderMoney(Round); c.Alive = true; c.Fresh = 0f; Respawn?.Invoke(c.Id);
            }
            if (Living(0) > 0) StepReturns(dt); Score[Raiders] = Waiting + living; if (Living(0) == 0) { Finish(Raiders); return; }
            if (Clock <= 0f && Score[Raiders] > 0) { Waiting = 0; Withdrawn?.Invoke(); Score[Raiders] = Living(Raiders); } if (Score[Raiders] > 0) return;
            Score[0] = Round; foreach (var c in Cards) if (c.Team == 0) c.Earn(600 + Round * 100); WaveCleared?.Invoke(Round); if (Round >= Config.KillsToWin) { Finish(0); return; }
            Round++; Phase = MatchPhase.Buying; Clock = Break; Score[Raiders] = Waiting = WaveSize(Round, Config.Defenders);
            foreach (var c in Cards) if (c.Team == 0 && !c.Alive) { c.LoseGear(); c.Alive = true; c.Fresh = 0f; Respawn?.Invoke(c.Id); }
        }

        /// <summary>A player reached the next gun. An area changed hands (area, team, or -1 when it was only taken away).</summary>
        public event Action<int> Climbed; public event Action<int, int> AreaTaken;

        public event Action RoundBegan, RoundLive, ChargePlanted; public event Action<int, RoundEnd> RoundEnded; public event Action<int> Finished, Respawn;

        public MatchRules(MatchConfig config, int[] teams)
        {
            int sides = 2; foreach (int t in teams) sides = Mathf.Max(sides, t + 1); Score = new int[sides]; Streak = new int[sides]; Config = config; Cards = new PlayerCard[teams.Length];
            for (int i = 0; i < teams.Length; i++) Cards[i] = new PlayerCard { Id = i, Team = teams[i] };
        }

        public void Begin() { Phase = MatchPhase.Buying; Clock = Config.Waves ? Break : Config.Infects ? 15f : Config.Mode == GameMode.Convoy ? 10f : Config.Practice ? 0.1f : Config.Rounds ? Config.BuyTime : 3f; ResetCharge(); if (Config.Waves) { Score[Raiders] = Waiting = WaveSize(Round, Config.Defenders); foreach (var c in Cards) if (c.Team == Raiders) c.Alive = false; else c.Money = 2600; } RoundBegan?.Invoke(); }
        public int Living(int team) { int n = 0; foreach (var c in Cards) if (c.Team == team && c.Alive) n++; return n; }
        void ResetCharge() { Planted = false; Site = null; Worker = Carrier = -1; WorkDone = 0f; }

        public void Kill(int attacker, int victim, int assist, bool head)
        {
            if (Phase is MatchPhase.Finished or MatchPhase.Buying) return;
            var v = Cards[victim]; if (!v.Alive) return;
            v.Alive = false; v.Deaths++; DropFlag(victim); DropCrate(victim);
            if (Returns?.Invoke(victim) == true && (Config.Rounds || Config.Waves)) v.RespawnIn = ComeBack; else if (!Config.Rounds) v.RespawnIn = Config.Waves ? 2f : Config.Respawn * (Config.Mode == GameMode.Colours ? 1.75f : 1f) * (Cornered(v.Team) ? 0.4f : 1f);
            if (attacker >= 0 && attacker != victim && Cards[attacker].Team != v.Team)
            {
                var a = Cards[attacker]; a.Kills++; if (head) a.Heads++;
                if (Phase == MatchPhase.Live)
                {
                    if (Config.Mode is GameMode.Crossfire or GameMode.Longshot or GameMode.LoneWolf or GameMode.Blades) Score[a.Team]++;
                    else if (Config.Mode == GameMode.ArmoryClimb) { Score[a.Team] = Mathf.Max(Score[a.Team], a.Kills); if (a.Kills % KillsPerGun == 0 && a.Kills < Ladder.Length * KillsPerGun) { Issue(attacker); Climbed?.Invoke(attacker); } }
                }
            }
            if (Config.Infects && Phase == MatchPhase.Live) { if (v.Crust == Crust.None) { Turn(victim); v.RespawnIn = TurnDelay; Infected?.Invoke(victim); } else { v.Killed = true; v.RespawnIn = CrustBack(People, Cards.Length - People); } }
            if (assist >= 0 && assist != attacker && assist != victim) { Cards[assist].Assists++; Cards[assist].Earn(100); }
        }
        /// <summary>Gives a player the guns this mode wants them to have.</summary>
        public void Issue(int player)
        {
            var c = Cards[player]; if (c.Crust != Crust.None) { c.Primary = null; c.Sidearm = CrustWeapon(c.Crust); c.Armor = 0; return; } if (!Config.FixedGuns) return; if (Config.Mode == GameMode.Blades) { c.Primary = null; c.Sidearm = WeaponCatalog.Blades[(player * 5 + c.Deaths + Config.Seed) % WeaponCatalog.Blades.Length]; c.Armor = 0; return; } string gun = Config.Mode == GameMode.Longshot ? "ostrand_horizon" : Ladder[Rung(c)]; bool pistol = WeaponCatalog.Get(gun).Sidearm; c.Primary = null; c.Primary = pistol ? null : gun; c.Sidearm = pistol ? gun : null; c.Armor = 100;
        }

        /// <summary>How many of each team stand in an area this tick. Two turn it twice as fast as one. With both teams inside it waits.</summary>
        public void Stand(int area, int west, int east, float dt)
        {
            if (Config.Mode != GameMode.Holdpoints || Phase != MatchPhase.Live) return; float was = Turned[area], push = Mathf.Clamp(east - west, -2, 2); if (push != 0f && Cornered(push < 0f ? 0 : 1)) push *= 1.75f;
            if (west > 0 && east > 0) return; if (push == 0f) { float rest = Owner[area] < 0 ? 0f : Owner[area] == 0 ? -1f : 1f; Turned[area] = Mathf.MoveTowards(was, rest, dt / TurnTime * 0.5f); return; }
            float now = Turned[area] = Mathf.Clamp(was + push * dt / TurnTime, -1f, 1f); int owner = Owner[area];
            if (owner == 0 && now >= 0f || owner == 1 && now <= 0f) { Owner[area] = -1; AreaTaken?.Invoke(area, -1); } if (now <= -1f && owner != 0) { Owner[area] = 0; AreaTaken?.Invoke(area, 0); } else if (now >= 1f && owner != 1) { Owner[area] = 1; AreaTaken?.Invoke(area, 1); }
        }
        /// <summary>A guest takes over what the host says about the areas.</summary>
        public void MirrorArea(int area, int owner, float turned) { Turned[area] = turned; if (Owner[area] == owner) return; Owner[area] = owner; AreaTaken?.Invoke(area, owner); }

        public void Reward(int player, int amount) => Cards[player].Earn(amount);

        /// <summary>Where everything is free, armor and grenades only come right after spawning, and a gun can be changed every few seconds. Otherwise a swap would be an instant reload.</summary>
        public const float FreshTime = 12f, SwapWait = 10f;
        bool Trading(int player) => !Config.FixedGuns && Cards[player].Crust == Crust.None && Cards[player].Alive && Phase is (MatchPhase.Buying or MatchPhase.Live);
        /// <summary>Armor, grenades and the kit. In modes with money they can be bought at any time.</summary>
        public bool CanBuy(int player) => Trading(player) && (Config.Money || Config.Practice || Phase == MatchPhase.Buying || Cards[player].Fresh < FreshTime);
        public bool CanBuyGun(int player) => CanBuy(player) || Trading(player) && WaitForGun(player) <= 0f;
        /// <summary>Seconds until the next free gun.</summary>
        public float WaitForGun(int player) { var c = Cards[player]; return c.Swapped > 0f ? Mathf.Max(0f, SwapWait - (c.Fresh - c.Swapped)) : 0f; }

        public bool Buy(int player, string weapon)
        {
            var w = WeaponCatalog.Get(weapon); var c = Cards[player];
            if (w == null || w.Melee || !CanBuyGun(player) || c.Owns(weapon) || !c.Bought.Contains(weapon) && !Pay(c, w.Price)) return false;
            c.Bought.Add(weapon);
            if (w.Sidearm) c.Sidearm = weapon; else c.Primary = weapon; if (!Config.Money && !Config.Practice && c.Fresh >= FreshTime) c.Swapped = c.Fresh;
            return true;
        }
        /// <summary>Puts a carried gun away. It stays bought.</summary>
        public bool Unequip(int player, string weapon) => CanBuyGun(player) && Cards[player].Unequip(weapon);
        public bool BuyArmor(int player)
        {
            var c = Cards[player]; if (!CanBuy(player)) return false;
            if (c.Armor < 100) { if (!Pay(c, Economy.ArmorPrice)) return false; c.Armor = 100; return true; }
            if (!c.Helmet) { if (!Pay(c, Economy.HelmetPrice)) return false; c.Helmet = true; return true; }
            if (c.Armor >= Economy.FullArmor || !Pay(c, Economy.PlatesPrice)) return false;   // the third level: heavy plates over the vest
            c.Armor = Economy.FullArmor; return true;
        }
        public bool Buy(int player, Throwable t)
        {
            var c = Cards[player]; if (!CanBuy(player) || c.Throwables[(int)t] >= Economy.Limit(t) || !Pay(c, Economy.Price(t))) return false;
            c.Throwables[(int)t]++; return true;
        }
        public bool BuyKit(int player) { var c = Cards[player]; if (!CanBuy(player) || c.Kit || Config.Mode != GameMode.BreachCharge || c.Team == Attackers || !Pay(c, Economy.KitPrice)) return false; return c.Kit = true; }
        /// <summary>Crossfire is about shooting, not saving, so everything is free there.</summary>
        bool Pay(PlayerCard c, int price) { if (!Config.Money) return true; if (c.Money < price) return false; c.Money -= price; return true; }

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

        /// <summary>Who plays in person. They come back a few seconds after being eliminated, also in modes where bots wait for the next round or wave.</summary>
        public Func<int, bool> Returns; public const float ComeBack = 5f;
        void StepReturns(float dt) { foreach (var c in Cards) if (!c.Alive && Returns?.Invoke(c.Id) == true && (c.RespawnIn -= dt) <= 0f) { c.LoseGear(); c.Alive = true; c.Fresh = 0f; Respawn?.Invoke(c.Id); } }

        public void Step(float dt)
        {
            if (Phase == MatchPhase.Finished) return;
            Clock -= dt;
            if (Worker >= 0) { idle += dt; if (idle > dt * 2.5f || !Cards[Worker].Alive) { Worker = -1; WorkDone = 0f; } else if (idle < 0f) idle = 0f; }
            if (Phase == MatchPhase.Buying && Clock <= 0f) { Phase = MatchPhase.Live; Clock = Config.Waves ? WaveTime : Config.Rounds || Config.Infects || Config.Mode == GameMode.Convoy ? Config.RoundTime : Config.MatchTime; if (Config.Infects) BreakOut(); RoundLive?.Invoke(); return; }
            if (Phase == MatchPhase.RoundOver) { if (Clock <= 0f) NextRound(); return; }
            if (Config.Practice) { Clock = 0f; StepRespawns(dt); return; } if (Config.Infects) { if (Phase == MatchPhase.Live) StepOutbreak(dt); return; } if (Config.Mode == GameMode.Convoy) { StepConvoy(dt); return; } if (Config.Mode == GameMode.Recovery) StepCrate(dt);
            if (Config.Waves) { StepWave(dt); return; }
            if (Config.Mode == GameMode.Holdpoints && Phase == MatchPhase.Live && (pointIn -= dt) <= 0f) { pointIn += PointEvery; foreach (int o in Owner) if (o >= 0 && Score[o] < Config.KillsToWin) Score[o]++; }
            if (Config.Mode == GameMode.Colours && Phase == MatchPhase.Live) for (int t = 0; t < 2; t++) if (!FlagHome[t] && FlagBy[t] < 0 && (flagLeft[t] -= dt) <= 0f) SendHome(t, -1);
            if (!Config.Rounds) { StepRespawns(dt); if (Phase == MatchPhase.Live && (Clock <= 0f || Score[Leader()] >= Config.KillsToWin)) { int top = Leader(); bool tie = false; for (int t = 0; t < Score.Length; t++) if (t != top && Score[t] == Score[top]) tie = true; Finish(tie ? -1 : top); } return; }
            if (Phase != MatchPhase.Live) return;
            StepReturns(dt); int a = Living(0), b = Living(1);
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

        /// <summary>The side with the highest score, the first of them if several share it.</summary>
        public int Leader(int except = -1) { int best = except == 0 ? 1 : 0; for (int t = 0; t < Score.Length; t++) if (t != except && Score[t] > Score[best]) best = t; return best; }
        void StepRespawns(float dt) { foreach (var c in Cards) if (c.Alive) c.Fresh += dt; else if ((c.RespawnIn -= dt) <= 0f) { c.Alive = true; c.Fresh = 0f; Respawn?.Invoke(c.Id); } }

        void EndRound(int winner, RoundEnd how)
        {
            Phase = MatchPhase.RoundOver; Clock = Config.OverTime; LastWinner = winner; LastEnd = how;
            for (int t = 0; t < 2; t++)
            {
                bool won = t == winner; Streak[t] = won || winner < 0 ? 0 : Streak[t] + 1; if (won) Score[t]++;
                int pay = won ? Economy.Win : winner < 0 ? Economy.LossBase : Economy.Loss(Streak[t]);
                if (!won && Planted && t == Attackers) pay += Economy.PlantedLoss;
                if (Config.Money) foreach (var c in Cards) if (c.Team == t) c.Earn(pay);
            }
            RoundEnded?.Invoke(winner, how);
            if (winner >= 0 && Score[winner] >= Config.RoundsToWin) Finish(winner);
            else if (Round >= Config.RoundsToWin * 2 + 6) Finish(Score[0] == Score[1] ? -1 : Score[0] > Score[1] ? 0 : 1);
        }

        void NextRound()
        {
            Round++; if (Config.Infects) Heal(); if (Config.Mode == GameMode.Convoy) { Swapped = true; Progress = 0f; alone = 0f; Rolling = 0; Blocked = false; }
            foreach (var c in Cards) { if (!c.Alive) c.LoseGear(); c.Alive = true; }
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
            var was = Phase; bool planted = Planted; int round = Round; Phase = c.Phase; Clock = c.Clock; Round = c.Round; if (Config.Solo) foreach (var p in Cards) Score[p.Team] = p.Kills; else { Score[0] = c.West; Score[1] = c.East; } Swapped = c.Swapped; Planted = c.Planted; Site = c.Site; ChargeLeft = c.ChargeLeft; Carrier = c.Carrier; Worker = c.Worker; WorkDone = c.WorkDone; LastWinner = c.LastWinner; LastEnd = c.LastEnd; Winner = c.Winner;
            if (was != MatchPhase.Buying && Phase == MatchPhase.Buying || round != Round) RoundBegan?.Invoke(); if (was != MatchPhase.Live && Phase == MatchPhase.Live) RoundLive?.Invoke(); if (!planted && Planted) ChargePlanted?.Invoke();
            if ((Config.Rounds || Config.Infects || Config.Mode == GameMode.Convoy) && was != MatchPhase.RoundOver && (Phase == MatchPhase.RoundOver || Phase == MatchPhase.Finished && was != MatchPhase.Finished)) RoundEnded?.Invoke(LastWinner, LastEnd); if (was != MatchPhase.Finished && Phase == MatchPhase.Finished) Finished?.Invoke(Winner);
        }
        void Finish(int winner) { Phase = MatchPhase.Finished; Winner = winner; Finished?.Invoke(winner); }
    }
}
