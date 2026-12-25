using System;
using System.Collections.Generic;
using System.Linq;
using Brassfall.AI;
using Brassfall.Characters;
using Brassfall.Sim;
using Brassfall.World;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Brassfall.Tests.EditMode
{
    public class MatchTests
    {
        const float Dt = 1f / 60f;
        static MatchRules Rules(GameMode mode = GameMode.LastUnit, int rounds = 9) { var r = new MatchRules(new MatchConfig { Mode = mode, RoundsToWin = rounds }, new[] { 0, 0, 1, 1 }); r.Begin(); return r; }
        static void Live(MatchRules r) { while (r.Phase is MatchPhase.Buying or MatchPhase.RoundOver) r.Step(Dt); }
        static void WinRound(MatchRules r, int team) { Live(r); foreach (var c in r.Cards) if (c.Team != team) r.Kill(-1, c.Id, -1, false); r.Step(Dt); }

        static MatchRules Holdout(int defenders, int waves)
        {
            var teams = new int[16]; for (int i = defenders; i < 16; i++) teams[i] = 1; var r = new MatchRules(new MatchConfig { Mode = GameMode.Holdout, Defenders = defenders, KillsToWin = waves }, teams); r.Begin(); return r;
        }

        static MatchRules New(GameMode mode, int perTeam, Action<MatchConfig> set = null) { var c = new MatchConfig { Mode = mode, KillsToWin = MatchConfig.Target(mode, perTeam), RoundsToWin = 3, RoundTime = 60f }; set?.Invoke(c); var t = new int[perTeam * 2]; if (mode != GameMode.Outbreak) for (int i = perTeam; i < t.Length; i++) t[i] = 1; var r = new MatchRules(c, t); r.Begin(); return r; }
        static void Run(MatchRules r, float s) { for (int i = 0; i < s * 60f; i++) r.Step(1f / 60f); }

        [Test]
        public void BladesGivesOnlyTheKnifeAndSellsNothing()
        {
            var r = New(GameMode.Blades, 4); for (int i = 0; i < 8; i++) r.Issue(i); Assert.IsNull(r.Cards[0].Primary); Assert.IsTrue(WeaponCatalog.Get(r.Cards[0].Sidearm).Melee); Run(r, 4f); Assert.IsFalse(r.Buy(0, "corvane_ar1")); Assert.IsFalse(r.CanBuyGun(0)); r.Kill(0, 5, -1, false); Assert.AreEqual(1, r.Score[0]);
            var free = New(GameMode.Crossfire, 4); Assert.IsFalse(free.Buy(0, WeaponCatalog.Knife), "blades are not for sale"); Assert.IsFalse(free.Buy(0, "crust_fists"));
        }

        [Test]
        public void AFewCrustedAreTougherAndBackSooner()
        {
            foreach (Crust k in Enum.GetValues(typeof(Crust))) { if (k == Crust.None) continue; float alone = MatchRules.CrustHealth(k, 9, 1), half = MatchRules.CrustHealth(k, 5, 5); Assert.AreEqual(MatchRules.CrustHealth(k), half); Assert.GreaterOrEqual(alone, half * 1.9f, k.ToString()); for (int n = 1; n < 16; n++) { float h = MatchRules.CrustHealth(k, 16 - n, n); Assert.LessOrEqual(h, 650f, "more than a guest can be told"); Assert.LessOrEqual(MatchRules.CrustHealth(k, 15 - n, n + 1), h + 0.01f); } }
            Assert.AreEqual(2f, MatchRules.CrustBack(9, 1), 1e-4f); Assert.AreEqual(MatchRules.CrustDelay, MatchRules.CrustBack(5, 5), 1e-4f); Assert.AreEqual(MatchRules.CrustDelay, MatchRules.CrustBack(0, 10), 1e-4f);
        }

        [Test]
        public void OutbreakSpreadsAndEndsBothWays()
        {
            var r = New(GameMode.Outbreak, 8); int turned = 0, back = 0; r.Infected += _ => turned++; r.Respawn += _ => back++; Assert.IsTrue(r.Buy(3, "corvane_ar1")); Run(r, 16f); Assert.AreEqual(MatchRules.FirstCrusted(16), turned); int first = Array.FindIndex(r.Cards, c => c.Crust != Crust.None), man = Array.FindIndex(r.Cards, c => c.Crust == Crust.None);
            Assert.AreEqual(1, r.Cards[first].Team); Assert.IsFalse(r.CanBuy(first)); Assert.IsTrue(WeaponCatalog.Get(r.Cards[first].Sidearm).Melee);
            r.Kill(first, man, -1, false); Assert.AreEqual(1, r.Cards[man].Team); Run(r, MatchRules.TurnDelay + 0.1f); Assert.IsTrue(r.Cards[man].Alive); Assert.AreEqual(1, back); r.Kill(-1, first, -1, false); Run(r, 1f); Assert.IsFalse(r.Cards[first].Alive); Run(r, MatchRules.CrustDelay); Assert.IsTrue(r.Cards[first].Alive);
            foreach (var c in r.Cards) if (c.Crust == Crust.None) r.Kill(first, c.Id, -1, false); r.Step(1f / 60f); Assert.AreEqual(MatchPhase.RoundOver, r.Phase); Assert.AreEqual(1, r.LastWinner);
            Run(r, 6f); Assert.AreEqual(MatchPhase.Buying, r.Phase); foreach (var c in r.Cards) { Assert.AreEqual(Crust.None, c.Crust); Assert.AreEqual(0, c.Team); Assert.IsTrue(c.Alive); } Run(r, 15f + 60.5f); Assert.AreEqual(0, r.LastWinner, "whoever lasts until the end wins"); Assert.AreEqual(1, r.Score[0]); Assert.AreEqual(1, r.Score[1]);
        }

        [Test]
        public void OutbreakTakesTurnsWithWhoIsFirst()
        {
            var r = New(GameMode.Outbreak, 4, c => c.RoundsToWin = 6); var seen = new System.Collections.Generic.HashSet<int>(); r.Infected += id => seen.Add(id); for (int k = 0; k < 6; k++) Run(r, 15f + 60f + 5.2f); Assert.AreEqual(6, seen.Count, "nobody is first twice before everybody was");
        }

        [Test]
        public void ConvoyMovesStopsRollsBackAndTradesSides()
        {
            var r = New(GameMode.Convoy, 4); Run(r, 10.1f); Assert.AreEqual(1, r.Attackers); void Push(int a, int d, float s) { for (int i = 0; i < s * 60f; i++) { r.Haul(a, d, 40f, 1f / 60f); r.Step(1f / 60f); } }
            Push(1, 0, 10f); float went = r.Progress; Assert.AreEqual(MatchRules.HaulSpeed * 10f / 40f, went, 0.01f); Push(2, 1, 5f); Assert.IsTrue(r.Blocked); Assert.AreEqual(went, r.Progress); Push(0, 0, MatchRules.RollAfter + 5f); Assert.Less(r.Progress, went); float here = r.Progress; Push(3, 0, 1f); Assert.Greater(r.Progress - here, MatchRules.HaulSpeed / 40f * 1.5f);
            for (int k = 0; k < 40 && r.Phase == MatchPhase.Live; k++) Push(3, 0, 1f); Assert.AreEqual(MatchPhase.RoundOver, r.Phase); Assert.AreEqual(100, r.Score[1]); Assert.AreEqual(RoundEnd.Delivered, r.LastEnd); Run(r, 5.2f); Assert.AreEqual(0, r.Attackers); Assert.AreEqual(0f, r.Progress); Run(r, 10.1f); Push(1, 0, 5f); Push(0, 1, 60f); Assert.AreEqual(MatchPhase.Finished, r.Phase); Assert.AreEqual(1, r.Winner);
        }

        [Test]
        public void ConvoyCannotEndWhileTheHaulerIsFoughtOver()
        {
            var r = New(GameMode.Convoy, 4); Run(r, 10.1f); for (int i = 0; i < 65 * 60; i++) { r.Haul(1, 1, 40f, 1f / 60f); r.Step(1f / 60f); } Assert.AreEqual(MatchPhase.Live, r.Phase); for (int i = 0; i < 20 * 60; i++) { r.Haul(1, 1, 40f, 1f / 60f); r.Step(1f / 60f); } Assert.AreNotEqual(MatchPhase.Live, r.Phase, "not for ever either");
        }

        [Test]
        public void RecoveryCrateIsFoundCarriedDroppedAndDelivered()
        {
            var r = New(GameMode.Recovery, 4, c => c.CratePlaces = 5); var log = new System.Collections.Generic.List<FlagEvent>(); r.CrateChanged += (w, _) => log.Add(w); Run(r, 7f); Assert.IsTrue(r.CrateOut); int spot = r.CrateSpot; r.TouchCrate(1); Assert.AreEqual(1, r.CrateBy); r.TouchCrate(5); Assert.AreEqual(1, r.CrateBy); r.DeliverCrate(5); Assert.AreEqual(0, r.Score[1]);
            r.Kill(5, 1, -1, false); Assert.AreEqual(-1, r.CrateBy); Assert.IsTrue(r.CrateOut); r.TouchCrate(5); r.DeliverCrate(5); Assert.AreEqual(1, r.Score[1]); Assert.IsFalse(r.CrateOut); Run(r, MatchRules.CratePause + 0.1f); Assert.IsTrue(r.CrateOut); Assert.AreNotEqual(spot, r.CrateSpot);
            r.TouchCrate(2); r.Kill(6, 2, -1, false); spot = r.CrateSpot; Run(r, MatchRules.CrateReturn + 0.1f); Assert.AreNotEqual(spot, r.CrateSpot, "a forgotten crate turns up elsewhere"); for (int k = 0; k < 2; k++) { r.TouchCrate(5); r.DeliverCrate(5); Run(r, MatchRules.CratePause + 0.1f); } Assert.AreEqual(1, r.Winner);
        }

        [Test]
        public void PracticeNeverEndsAndEverythingIsFree()
        {
            var r = new MatchRules(new MatchConfig { Mode = GameMode.Range }, new[] { 0 }); r.Begin(); Run(r, 900f); Assert.AreEqual(MatchPhase.Live, r.Phase); foreach (var g in new[] { "corvane_ar1", "varrow_anvil", "ostrand_horizon" }) Assert.IsTrue(r.Buy(0, g)); Assert.IsTrue(r.Buy(0, Throwable.Frag));
        }

        [Test]
        public void HoldoutRunsTwentyWavesAndGetsHarder()
        {
            var r = Holdout(4, 20); int cleared = 0, came = 0, most = 0; r.WaveCleared += _ => cleared++; r.Respawn += id => { if (r.Cards[id].Team == 1) came++; }; Assert.AreEqual(0, r.Living(1)); int due = 0; for (int w = 1; w <= 20; w++) due += MatchRules.WaveSize(w, 4);
            for (int i = 0; i < 60 * 60 * 40 && r.Phase != MatchPhase.Finished; i++) { r.Step(1f / 60f); most = System.Math.Max(most, r.Living(1)); if (i % 30 == 0 && r.Phase == MatchPhase.Live) for (int e = 4; e < 16; e++) if (r.Cards[e].Alive) { r.Kill(0, e, -1, false); break; } }
            Assert.AreEqual(MatchPhase.Finished, r.Phase); Assert.AreEqual(0, r.Winner); Assert.AreEqual(20, cleared); Assert.AreEqual(due, came); Assert.LessOrEqual(most, 12); Assert.Greater(MatchRules.WaveSize(20, 4), MatchRules.WaveSize(1, 4) * 3); Assert.Greater(MatchRules.RaiderMoney(15), MatchRules.RaiderMoney(1));
        }

        [Test]
        public void HoldoutBringsTheFallenBackAndEndsWhenNobodyStands()
        {
            var r = Holdout(2, 20); void Run(float s) { for (int i = 0; i < s * 60; i++) r.Step(1f / 60f); } Assert.IsTrue(r.CanBuyGun(0)); Run(MatchRules.Break + 1f); Assert.AreEqual(MatchPhase.Live, r.Phase); int money = r.Cards[0].Money;
            r.Kill(2, 1, -1, false); Run(8f); Assert.IsFalse(r.Cards[1].Alive, "nobody returns during a wave"); while (r.Phase == MatchPhase.Live) { for (int e = 2; e < 16; e++) if (r.Cards[e].Alive) r.Kill(0, e, -1, false); r.Step(1f / 60f); }
            Assert.AreEqual(2, r.Round); Assert.IsTrue(r.Cards[1].Alive); Assert.Greater(r.Cards[0].Money, money); Run(MatchRules.Break + 1f); r.Kill(2, 0, -1, false); r.Kill(2, 1, -1, false); r.Step(1f / 60f); Assert.AreEqual(MatchPhase.Finished, r.Phase); Assert.AreEqual(1, r.Winner);
        }

        [Test]
        public void HoldoutWaveEndsWhenItsTimeIsUp()
        {
            var r = Holdout(1, 20); r.Withdrawn += () => { for (int e = 1; e < 16; e++) if (r.Cards[e].Alive) r.Kill(-1, e, -1, false); }; for (int i = 0; i < (MatchRules.Break + MatchRules.WaveTime + 2f) * 60; i++) r.Step(1f / 60f); Assert.AreEqual(2, r.Round); Assert.AreEqual(MatchPhase.Buying, r.Phase);
        }

        [Test] public void WinnersEarnMoreThanLosers() { var r = Rules(); WinRound(r, 0); Assert.AreEqual(Economy.Start + Economy.Win, r.Cards[0].Money); Assert.AreEqual(Economy.Start + Economy.LossBase, r.Cards[2].Money); }

        [Test] public void LosingStreakPaysMoreUpToALimitAndResetsOnAWin()
        {
            CollectionAssert.AreEqual(new[] { 1500, 1950, 2400, 2850, 2850 }, Enumerable.Range(1, 5).Select(Economy.Loss)); Assert.Less(Economy.Loss(9), Economy.Win + 100);
            var r = Rules(); WinRound(r, 0); WinRound(r, 0); int before = r.Cards[2].Money; WinRound(r, 0); Assert.AreEqual(before + 2400, r.Cards[2].Money); WinRound(r, 1); Assert.AreEqual(0, r.Streak[1]); Assert.AreEqual(1, r.Streak[0]);
        }
        [Test] public void MoneyNeverPassesTheCapOrGoesNegative() { var r = Rules(); for (int i = 0; i < 8; i++) WinRound(r, 0); Assert.AreEqual(Economy.Cap, r.Cards[0].Money); r.Reward(0, -99999); Assert.AreEqual(0, r.Cards[0].Money); }
        [Test] public void BuyingNeedsMoneyAndALivingBuyer() { var r = Rules(); Assert.IsFalse(r.Buy(0, "corvane_ar1")); Assert.IsTrue(r.BuyArmor(0)); Assert.AreEqual(Economy.Start - Economy.ArmorPrice, r.Cards[0].Money); Live(r); Assert.IsFalse(r.Buy(0, "varrow_p12")); Assert.IsTrue(r.Buy(0, Throwable.Flash), "the shop stays open during the round"); r.Cards[0].Money = 9000; r.Kill(2, 0, -1, false); Assert.IsFalse(r.Buy(0, "varrow_p12"), "the dead cannot buy"); }
        [Test] public void ArmorHasThreeLevels()
        {
            var r = Rules(); var c = r.Cards[0]; c.Money = 5000; Assert.IsTrue(r.BuyArmor(0)); Assert.AreEqual(100, c.Armor); Assert.IsFalse(c.Helmet); Assert.IsTrue(r.BuyArmor(0)); Assert.IsTrue(c.Helmet); Assert.IsTrue(r.BuyArmor(0)); Assert.AreEqual(150, c.Armor);
            int left = c.Money; Assert.AreEqual(5000 - Economy.ArmorPrice - Economy.HelmetPrice - Economy.PlatesPrice, left); Assert.IsFalse(r.BuyArmor(0)); Assert.AreEqual(left, c.Money);
        }
        [Test] public void BladesModeHandsOutEveryBlade()
        {
            var seen = new HashSet<string>(); for (int i = 0; i < 6; i++) { var r = Rules(GameMode.Blades); for (int k = 0; k < i; k++) { Live(r); r.Kill(2, 0, -1, false); for (float t = 0f; t < 8f; t += Dt) r.Step(Dt); } r.Issue(0); seen.Add(r.Cards[0].Sidearm); } Assert.Greater(seen.Count, 3); foreach (var id in WeaponCatalog.Blades) { Assert.IsTrue(WeaponCatalog.Get(id).Melee); Assert.IsNotNull(Brassfall.Characters.GunRig.Of(id), id); }
        }
        [Test] public void EliminatedPlayersKeepTheirGunsButLoseTheirGear()
        {
            var r = Rules(); foreach (var c in r.Cards) { c.Money = 9000; Assert.IsTrue(r.Buy(c.Id, "corvane_ar1")); Assert.IsTrue(r.BuyArmor(c.Id)); } WinRound(r, 0); Live(r); Assert.AreEqual("corvane_ar1", r.Cards[0].Primary); Assert.AreEqual("corvane_ar1", r.Cards[2].Primary); Assert.AreEqual(0, r.Cards[2].Armor);
        }
        [Test] public void APersonComesBackMidRoundWithTheirGunAndBotsWait()
        {
            var r = Rules(); r.Returns = id => id == 0; foreach (var c in r.Cards) c.Money = 9000; Assert.IsTrue(r.Buy(0, "corvane_ar1")); Live(r); r.Kill(2, 0, -1, false); r.Kill(0, 2, -1, false); for (float t = 0f; t < MatchRules.ComeBack + 0.5f; t += Dt) r.Step(Dt); Assert.IsTrue(r.Cards[0].Alive); Assert.AreEqual("corvane_ar1", r.Cards[0].Primary); Assert.IsFalse(r.Cards[2].Alive);
        }
        [Test] public void BoughtGunsFillTheirOwnPlaces()
        {
            var r = Rules(); var c = r.Cards[0]; c.Money = 16000; Assert.IsTrue(r.Buy(0, "corvane_ar1")); Assert.IsTrue(r.Buy(0, "ostrand_horizon")); Assert.IsTrue(c.Owns("corvane_ar1")); Assert.IsFalse(r.Buy(0, "corvane_ar1")); var g = c.Guns(); Assert.AreEqual(WeaponCatalog.DefaultSidearm, g[0]); Assert.AreEqual("corvane_ar1", g[2]); Assert.AreEqual("ostrand_horizon", g[3]); c.LoseEquipment(); Assert.IsFalse(c.Owns("corvane_ar1"));
        }
        [Test] public void APutAwayGunComesBackForNothing()
        {
            var r = Rules(); var c = r.Cards[0]; c.Money = 3000; Assert.IsTrue(r.Buy(0, "corvane_ar1")); int left = c.Money; Assert.IsTrue(r.Unequip(0, "corvane_ar1")); Assert.IsNull(c.Primary); Assert.IsTrue(r.Buy(0, "corvane_ar1")); Assert.AreEqual(left, c.Money); Assert.IsFalse(r.Unequip(0, WeaponCatalog.DefaultSidearm));
        }
        [Test] public void FirstToNineWins() { var r = Rules(); for (int i = 0; i < 9; i++) { Assert.AreNotEqual(MatchPhase.Finished, r.Phase); WinRound(r, 1); } Assert.AreEqual(MatchPhase.Finished, r.Phase); Assert.AreEqual(1, r.Winner); }
        [Test] public void TimeUpGoesToTheTeamWithMoreAlive() { var r = Rules(); Live(r); r.Kill(0, 2, -1, false); while (r.Phase == MatchPhase.Live) r.Step(Dt); Assert.AreEqual(0, r.LastWinner); Assert.AreEqual(RoundEnd.TimeUp, r.LastEnd); }

        [Test] public void ChargeCanBePlantedAndThenBlowsUp()
        {
            var r = Rules(GameMode.BreachCharge); r.Carrier = 2; Live(r); for (int i = 0; i < 60 * 4 && !r.Planted; i++) { r.Work(2, "A", Dt); r.Step(Dt); } Assert.IsTrue(r.Planted); Assert.AreEqual("A", r.Site);
            r.Kill(0, 2, -1, false); r.Kill(0, 3, -1, false); r.Step(Dt); Assert.AreEqual(MatchPhase.Live, r.Phase, "killing the attackers does not stop a planted charge"); while (r.Phase == MatchPhase.Live) r.Step(Dt); Assert.AreEqual(RoundEnd.ChargeBlown, r.LastEnd); Assert.AreEqual(1, r.LastWinner);
        }
        [Test] public void DefusingWinsAndLettingGoStartsOver()
        {
            var r = Rules(GameMode.BreachCharge); r.Carrier = 2; Live(r); while (!r.Planted) { r.Work(2, "A", Dt); r.Step(Dt); }
            for (int i = 0; i < 120; i++) { r.Work(0, "A", Dt); r.Step(Dt); } Assert.AreEqual(2f, r.WorkDone, 0.1f); for (int i = 0; i < 10; i++) r.Step(Dt); Assert.AreEqual(0f, r.WorkDone); r.Work(2, "A", Dt); Assert.AreEqual(-1, r.Worker, "attackers cannot defuse");
            while (r.Phase == MatchPhase.Live) { r.Work(0, "A", Dt); r.Step(Dt); } Assert.AreEqual(RoundEnd.ChargeDefused, r.LastEnd); Assert.AreEqual(0, r.LastWinner);
        }
        [Test] public void SidesSwapOnceWithFreshMoney() { var r = Rules(GameMode.BreachCharge); int first = r.Attackers; for (int i = 0; i < 8; i++) WinRound(r, i % 2); Live(r); Assert.IsTrue(r.Swapped); Assert.AreNotEqual(first, r.Attackers); Assert.IsTrue(r.Cards.All(c => c.Money == Economy.Start)); }
        [Test] public void LastUnitTradesEndsAtHalfTimeToo() { var r = Rules(GameMode.LastUnit); for (int i = 0; i < r.Config.SwapAfter; i++) { Assert.IsFalse(r.Swapped, "round " + r.Round); WinRound(r, i % 2); } Live(r); Assert.IsTrue(r.Swapped); Assert.IsTrue(r.Cards.All(c => c.Money == Economy.Start)); }
        [Test] public void CrossfireGunSwapsCannotReplaceReloading()
        {
            var r = Rules(GameMode.Crossfire); Assert.IsTrue(r.Buy(0, "corvane_ar1")); Live(r); Assert.IsTrue(r.Buy(0, "varrow_p12")); for (float t = 0f; t < MatchRules.FreshTime + 1f; t += Dt) r.Step(Dt); Assert.IsFalse(r.BuyArmor(0)); Assert.IsFalse(r.Buy(0, Throwable.Frag)); Assert.IsTrue(r.Buy(0, "ostrand_horizon")); Assert.IsFalse(r.Buy(0, "merrow_longarm"), "the next gun has to wait"); for (float t = 0f; t < MatchRules.SwapWait + 0.1f; t += Dt) r.Step(Dt); Assert.IsTrue(r.Buy(0, "merrow_longarm"));
            r.Kill(2, 0, -1, false); while (!r.Cards[0].Alive) r.Step(Dt); Assert.IsTrue(r.Buy(0, "varrow_hauler"));
        }
        [Test] public void CrossfireRespawnsAndEndsAtTheKillLimit()
        {
            var r = Rules(GameMode.Crossfire); r.Config.KillsToWin = 3; Live(r); int back = 0; r.Respawn += _ => back++; for (int i = 0; i < 3; i++) { r.Kill(0, 2, -1, false); for (int k = 0; k < 60 * 5; k++) r.Step(Dt); } Assert.AreEqual(2, back, "the match ends on the third kill"); Assert.AreEqual(0, r.Winner);
        }

        [Test] public void LongshotHandsOutOnlySnipersAndSellsNothing()
        {
            var r = Rules(GameMode.Longshot); r.Config.KillsToWin = 2; foreach (var c in r.Cards) r.Issue(c.Id); Assert.AreEqual("ostrand_horizon", r.Cards[0].Primary); Assert.IsNull(r.Cards[0].Sidearm); Assert.IsFalse(r.Buy(0, "corvane_ar1")); Assert.IsFalse(r.Buy(0, Throwable.Frag)); Live(r); r.Kill(0, 2, -1, false); r.Kill(1, 3, -1, false); r.Step(Dt); Assert.AreEqual(0, r.Winner);
        }
        [Test] public void ArmoryClimbGivesEveryGunInOrderAndEndsAfterTheLast()
        {
            var r = Rules(GameMode.ArmoryClimb); r.Config.KillsToWin = MatchConfig.Target(GameMode.ArmoryClimb, 2); r.Issue(0); Live(r); int climbs = 0; r.Climbed += id => { Assert.AreEqual(0, id); climbs++; }; int need = MatchRules.Ladder.Length * MatchRules.KillsPerGun;
            for (int k = 0; k < need; k++) { string want = MatchRules.Ladder[k / MatchRules.KillsPerGun]; Assert.AreEqual(want, r.Cards[0].Primary ?? r.Cards[0].Sidearm, "kill " + k); while (!r.Cards[2].Alive) r.Step(Dt); r.Kill(0, 2, -1, false); }
            r.Step(Dt); Assert.AreEqual(MatchPhase.Finished, r.Phase); Assert.AreEqual(0, r.Winner); Assert.AreEqual(MatchRules.Ladder.Length - 1, climbs); foreach (var g in MatchRules.Ladder) Assert.NotNull(WeaponCatalog.Get(g), g);
        }
        [Test] public void HoldpointsAreTakenContestedLostAndScored()
        {
            var r = Rules(GameMode.Holdpoints); r.Config.KillsToWin = 5; Live(r); void For(float s, int w, int e) { for (float t = 0; t < s && r.Phase == MatchPhase.Live; t += Dt) { r.Stand(0, w, e, Dt); r.Step(Dt); } }
            For(MatchRules.TurnTime * 0.6f, 1, 0); Assert.AreEqual(-1, r.Owner[0]); float held = r.Turned[0]; For(1f, 1, 1); Assert.AreEqual(held, r.Turned[0], 1e-4f, "a contested area waits"); For(MatchRules.TurnTime * 0.5f, 1, 0); Assert.AreEqual(0, r.Owner[0]);
            For(MatchRules.TurnTime * 1.05f, 0, 2); Assert.AreEqual(1, r.Owner[0], "two players turn it twice as fast, through neutral to theirs"); int was = r.Score[0]; For(60f, 0, 0); Assert.AreEqual(1, r.Winner); Assert.AreEqual(was, r.Score[0]); Assert.AreEqual(5, r.Score[1]);
        }

        [Test] public void ATeamHoldingNothingGetsAComebackChance()
        {
            var r = Rules(GameMode.Holdpoints); r.Config.KillsToWin = 200; Live(r); for (float t = 0; t < MatchRules.TurnTime + 0.1f; t += Dt) { r.Stand(0, 1, 0, Dt); r.Stand(1, 1, 0, Dt); r.Step(Dt); } Assert.IsTrue(r.Cornered(1)); Assert.IsFalse(r.Cornered(0));
            r.Kill(0, 2, -1, false); r.Kill(2, 0, -1, false); Assert.Less(r.Cards[2].RespawnIn, r.Cards[0].RespawnIn); r.MirrorArea(2, 1, 1f); Assert.IsFalse(r.Cornered(1));
        }

        [Test] public void LoneWolfScoresEachPlayerAlone()
        {
            var r = new MatchRules(new MatchConfig { Mode = GameMode.LoneWolf, KillsToWin = 3 }, new[] { 0, 1, 2, 3, 4 }); r.Begin(); Live(r); r.Kill(4, 3, -1, false); r.Kill(2, 1, -1, false); Assert.AreEqual(1, r.Score[4]); Assert.AreEqual(1, r.Score[2]); Assert.AreEqual(4, r.Leader(2));
            for (int k = 0; k < 2; k++) { while (!r.Cards[3].Alive) r.Step(Dt); r.Kill(4, 3, -1, false); } r.Step(Dt); Assert.AreEqual(MatchPhase.Finished, r.Phase); Assert.AreEqual(4, r.Winner);
        }
        [Test] public void ColoursFlagIsTakenDroppedReturnedAndCaptured()
        {
            var r = Rules(GameMode.Colours); r.Config.KillsToWin = 1; var seen = new List<FlagEvent>(); r.FlagMoved += (_, e, _) => seen.Add(e); r.TouchFlag(1, 0); Assert.IsTrue(r.FlagHome[1], "nothing moves before the start"); Live(r);
            r.TouchFlag(0, 0); Assert.IsTrue(r.FlagHome[0], "nobody takes their own flag"); r.TouchFlag(1, 0); Assert.AreEqual(0, r.FlagBy[1]); r.TouchFlag(1, 1); Assert.AreEqual(0, r.FlagBy[1]); r.Kill(2, 0, -1, false); Assert.AreEqual(-1, r.FlagBy[1]); Assert.IsFalse(r.FlagHome[1]); r.TouchFlag(1, 3); Assert.IsTrue(r.FlagHome[1], "a defender sends it home");
            r.TouchFlag(1, 1); r.Kill(3, 1, -1, false); for (float t = 0f; t < MatchRules.FlagReturn + 0.1f; t += Dt) r.Step(Dt); Assert.IsTrue(r.FlagHome[1], "it goes home by itself after a while");
            r.TouchFlag(1, 0); r.TouchFlag(0, 2); r.ReachPost(0); Assert.AreEqual(0, r.Score[0], "not while the own flag is away"); r.Kill(1, 2, -1, false); r.TouchFlag(0, 1); r.ReachPost(1); Assert.AreEqual(0, r.Score[0], "only the carrier scores"); r.ReachPost(0); Assert.AreEqual(1, r.Score[0]); r.Step(Dt); Assert.AreEqual(0, r.Winner);
            CollectionAssert.AreEqual(new[] { FlagEvent.Taken, FlagEvent.Dropped, FlagEvent.Returned, FlagEvent.Taken, FlagEvent.Dropped, FlagEvent.Returned, FlagEvent.Taken, FlagEvent.Taken, FlagEvent.Dropped, FlagEvent.Returned, FlagEvent.Captured }, seen);
        }

        // ---------------------------------------------------------------- bots
        sealed class Stage : IBotWorld
        { public Vector3 CrateAt => default; public Vector3 HaulNow => default; public Vector3 HaulAhead(float metres) => default;
            public readonly List<Fighter> F = new(); public float T; public MatchRules R = Rules(GameMode.Crossfire);
            public IReadOnlyList<Fighter> Fighters => F; public IReadOnlyList<ObjectiveZone> Zones { get; } = new List<ObjectiveZone>(); public IReadOnlyList<ObjectiveZone> Sites => Zones; MatchRules IBotWorld.Rules => R; public float Now => T;
            public bool Clear(Vector3 a, Vector3 b) => !Physics.Linecast(a, b, 1); public Vector3 SpawnCentre(int t) => Vector3.zero; public Vector3 Charge => default; public bool ChargeLoose => false; public Vector3 FlagPost(int t) => default; public Vector3 FlagAt(int t) => default; public void Say(int s, int e, Vector3 at) { }
        }
        Stage stage; GameObject wall; readonly MoveConfig move = new(); sealed class Floor : ICollisionWorld { public bool Sweep(Vector3 f, float r, float h, Vector3 d, float n, out SweepHit hit) { hit = new SweepHit { Distance = Mathf.Max(0f, f.y), Normal = Vector3.up }; return d.y < 0f && f.y <= n; } public bool Overlaps(Vector3 f, float r, float h) => false; }
        Fighter Man(int id, int team, Vector3 at, float yaw) { var f = new GameObject("F").AddComponent<Fighter>(); f.Setup(id, team, "F" + id, false); f.Shooter.Shared = true; f.Shooter.Bullets = new Brassfall.Weapons.BulletSystem(64, 0); f.Shooter.Equip("corvane_ar1", "tallis_t4"); f.Spawn(at, yaw, move); stage.F.Add(f); return f; }
        [SetUp] public void Up() { UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene); stage = new Stage(); Live(stage.R); wall = GameObject.CreatePrimitive(PrimitiveType.Cube); wall.transform.position = new Vector3(0, 2, 8); wall.transform.localScale = new Vector3(30, 6, 0.3f); Physics.SyncTransforms(); }
        [TearDown] public void Down() { foreach (var f in stage.F) Object.DestroyImmediate(f.gameObject); Object.DestroyImmediate(wall); }
        /// <returns>Shots fired by the bot.</returns>
        uint Play(BotBrain b, float seconds, bool freeze = true) { uint start = b.Me.Shooter.State.Shots; var floor = new Floor(); for (float t = 0; t < seconds; t += Dt) { stage.T += Dt; var i = b.Think(Dt); if (freeze) i.Move = default; i.Buttons &= ~Buttons.Jump; b.Me.Step(i, Dt, move, floor); Physics.SyncTransforms(); } return b.Me.Shooter.State.Shots - start; }

        [TestCase(BotLevel.Recruit)] [TestCase(BotLevel.Elite)]
        public void BotIgnoresASilentEnemyBehindAWall(BotLevel level)
        {
            var me = Man(0, 0, Vector3.zero, 0f); Man(1, 1, new Vector3(0, 0, 14), 180f); var b = new BotBrain(me, stage, level, 5); b.Reset();
            Assert.AreEqual(0u, Play(b, 8f)); Assert.IsFalse(b.Senses.Of[1].Known); Assert.AreEqual(0, b.Senses.Seen + b.Senses.Heard);
        }
        [TestCase(BotLevel.Recruit)] [TestCase(BotLevel.Elite)]
        public void BotNeedsItsReactionTimeThenShootsWhatItSees(BotLevel level)
        {
            var me = Man(0, 0, Vector3.zero, 0f); Man(1, 1, new Vector3(0, 0, 14), 180f); var b = new BotBrain(me, stage, level, 5); b.Reset(); Play(b, 1f); wall.SetActive(false); Physics.SyncTransforms();
            float from = stage.T; while (!b.Senses.Of[1].Visible && stage.T < from + 3f) Play(b, Dt); float took = stage.T - from; Assert.Greater(took, b.Skill.Reaction * 0.6f); Assert.Less(took, b.Skill.Reaction * 2.2f + 0.2f); Assert.Greater(Play(b, 3f), 2u);
        }
        [Test] public void BotDoesNotSeeBehindItself() { var me = Man(0, 0, Vector3.zero, 180f); wall.SetActive(false); Man(1, 1, new Vector3(0, 0, 14), 180f); var b = new BotBrain(me, stage, BotLevel.Elite, 5); b.Reset(); Play(b, 0.5f); Assert.IsFalse(b.Senses.Of[1].Known); }
        [Test] public void BotHearsShotsButOnlyGuessesThePlace()
        {
            var me = Man(0, 0, Vector3.zero, 0f); Man(1, 1, new Vector3(0, 0, 30), 180f); var b = new BotBrain(me, stage, BotLevel.Regular, 5); b.Reset(); b.Senses.Hear(new Vector3(0, 0, 30), 65f, 1);
            Assert.IsTrue(b.Senses.Of[1].Known); Assert.IsFalse(b.Senses.Of[1].Visible); Assert.Greater(Vector3.Distance(b.Senses.Of[1].Position, new Vector3(0, 0, 30)), 0.05f); b.Senses.Hear(new Vector3(500, 0, 0), 65f, 1); Assert.AreEqual(1, b.Senses.Heard); Assert.AreEqual(0u, Play(b, 2f), "never shoots at a sound through a wall");
        }
        [Test] public void GrenadeThrowsLandWhereAimed()
        {
            wall.SetActive(false); var ground = GameObject.CreatePrimitive(PrimitiveType.Cube); ground.transform.position = new Vector3(0, -0.5f, 0); ground.transform.localScale = new Vector3(80, 1, 80); Physics.SyncTransforms(); var g = new ThrowableSystem(1); Vector3 hit = default; g.Bounced = (p, _) => { if (hit == default) hit = p; };
            var goal = new Vector3(5, 0, 15); Assert.IsTrue(ThrowableSystem.Solve(new Vector3(0, 1.6f, 0), goal, out var v)); g.Throw(0, Throwable.Frag, new Vector3(0, 1.6f, 0), v); for (int i = 0; i < 200; i++) g.Step(Dt); Object.DestroyImmediate(ground); Assert.Less(Vector2.Distance(new Vector2(hit.x, hit.z), new Vector2(5, 15)), 1f); Assert.AreEqual(0, g.Count);
        }
        /// <summary>Drops something from two metres and lets time pass on flat ground.</summary>
        ThrowableSystem Drop(Throwable kind, float seconds, System.Action<ThrowableSystem> before = null)
        {
            wall.SetActive(false); var ground = GameObject.CreatePrimitive(PrimitiveType.Cube); ground.transform.position = new Vector3(0, -0.5f, 0); ground.transform.localScale = new Vector3(80, 1, 80); Physics.SyncTransforms(); var g = new ThrowableSystem(1); before?.Invoke(g);
            g.Throw(0, kind, new Vector3(0, 2f, 0), Vector3.forward * 4f); for (int i = 0; i < seconds * 60f; i++) g.Step(Dt); Object.DestroyImmediate(ground); return g;
        }
        [Test] public void AFirebombBurnsWhereItBreaks()
        {
            int burns = 0; Vector3 at = default; var g = Drop(Throwable.Fire, 1f, x => { x.Burned = b => burns++; x.Burst = f => at = f.Position; }); Assert.AreEqual(1, g.FireCount); Assert.AreEqual(0f, at.y, 0.1f); Assert.Greater(burns, 0); for (int i = 0; i < 60 * 9; i++) g.Step(Dt); Assert.AreEqual(0, g.FireCount); Assert.That(burns, Is.InRange(27, 29), "seven seconds, four times a second");
        }
        [Test] public void SmokePutsAFireOut() { int fires = 0; var g = Drop(Throwable.Fire, 4.5f, x => { x.Burst = f => { if (f.Kind == Throwable.Fire) fires++; }; x.Throw(0, Throwable.Smoke, new Vector3(0, 0.5f, 1), Vector3.zero); }); Assert.AreEqual(1, fires); Assert.AreEqual(1, g.CloudCount); Assert.AreEqual(0, g.FireCount, "it would burn for seven seconds"); }
        [Test] public void ASensorSticksAndPings() { int pings = 0; var g = Drop(Throwable.Sensor, 6f, x => x.Acted = f => { pings++; Assert.IsTrue(f.Stuck); }); Assert.AreEqual(1, g.Count); Assert.That(pings, Is.InRange(3, 5)); for (int i = 0; i < 60 * 9; i++) g.Step(Dt); Assert.AreEqual(0, g.Count); }
        [Test] public void ADecoyFiresOnTheGround() { int shots = 0; Drop(Throwable.Decoy, 10f, x => x.Acted = f => { shots++; Assert.Less(f.Velocity.magnitude, 0.21f); }); Assert.That(shots, Is.InRange(8, 60)); }
        [Test] public void AShellArmsOnlyAfterSomeMetres()
        {
            bool blown = false; Drop(Throwable.Shell, 0.29f, x => { x.Burst = _ => blown = true; }); Assert.IsFalse(blown, "too close"); wall.SetActive(true); var g = new ThrowableSystem(1); g.Burst = _ => blown = true; g.Throw(0, Throwable.Shell, new Vector3(0, 30f, 0), Vector3.up); for (int i = 0; i < 230; i++) g.Step(Dt); Assert.IsFalse(blown, "nothing touched yet"); for (int i = 0; i < 20; i++) g.Step(Dt); Assert.IsTrue(blown, "and never lies around for ever");
        }
        [Test] public void AKeyThrowsWhatIsLeftForIt()
        {
            var c = new PlayerCard(); Assert.IsNull(Economy.Next(c, 0)); c.Throwables[(int)Throwable.Breach] = 1; Assert.AreEqual(Throwable.Breach, Economy.Next(c, 0)); c.Throwables[(int)Throwable.Frag] = 1; Assert.AreEqual(Throwable.Frag, Economy.Next(c, 0)); Assert.IsNull(Economy.Next(c, 1)); for (int i = 0; i < Economy.Kinds; i++) Assert.Contains((Throwable)i, Economy.Keys[Economy.KeyOf((Throwable)i)]);
        }
        [Test] public void SmokeBlocksSight() { wall.SetActive(false); var g = new ThrowableSystem(1); g.Throw(0, Throwable.Smoke, new Vector3(0, 0.5f, 10), Vector3.zero); for (int i = 0; i < 60 * 4; i++) g.Step(Dt); Assert.AreEqual(1, g.CloudCount); var c = g.Clouds[0].Centre; Assert.IsTrue(g.Smoked(c + Vector3.back * 8, c + Vector3.forward * 8)); Assert.IsFalse(g.Smoked(c + new Vector3(9, 0, -8), c + new Vector3(9, 0, 8))); }
    }
}
