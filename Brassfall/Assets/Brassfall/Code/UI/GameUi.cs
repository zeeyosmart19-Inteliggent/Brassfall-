using System;
using System.Linq;
using Brassfall.AI;
using Brassfall.Characters;
using Brassfall.Core;
using Brassfall.Modes;
using Brassfall.Net;
using Brassfall.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Brassfall.UI
{
    /// <summary>The whole interface and its flow: menu, match, pause, settings, results and back to the menu.</summary>
    public sealed class GameUi : MonoBehaviour
    {
        public enum Page { None, Menu, Settings, Pause, Buy, Results, Online, People, Controls, Credits, Sound }
        public LocalPlayer Player; public FirstPerson First; public Match Match; public MatchView View;
        public Page Now { get; private set; }
        /// <summary>Where the menu camera stands and what it looks at.</summary>
        public Vector3 MenuSpot = new(-34f, 0.02f, -15f); public float MenuYaw = 180f;
        // Choices survive the scene reload between matches.
        static GameMode mode = GameMode.BreachCharge; static int picked = -1; static BotLevel level = BotLevel.Regular; static int size = 5, side; static bool again, hosting; static string news; OnlinePage online; RectTransform onlinePage, people; ChatBox chat; HomeBattle battle; bool joining;
        Canvas canvas; Hud hud; BuyMenu buy; Scoreboard board; RectTransform menu, settings, controls, sound, credits, pause, results; KeysPage keys; Page before; TextMeshProUGUI verdict, summary; bool fast;
        static string[] Args => Environment.GetCommandLineArgs(); static bool Has(string a) => Array.IndexOf(Args, a) >= 0; static string Arg(string key, string fallback) { int i = Array.IndexOf(Args, key); return i >= 0 && i + 1 < Args.Length ? Args[i + 1] : fallback; }

        void Start()
        {
            if (Has("-bfTrial")) { enabled = false; return; } if (picked < 0 || !again && !NetSession.Get.Rejoin) picked = Has("-bfMap") ? MapList.Now : MapList.Chosen;
            if (EventSystem.current == null) { var e = new GameObject("EventSystem"); e.AddComponent<EventSystem>(); e.AddComponent<InputSystemUIInputModule>().AssignDefaultActions(); }
            Build(); if (Match == null || Has("-bfDemo")) { hud.Match = null; hud.Range = Player.GetComponent<Shooter>(); if (Has("-bfDemo")) { var gun = Arg("-bfGun", null); if (gun != null) hud.Range.Equip(gun, null); } Show(Page.None); return; }
            if (Has("-bfSmoke") || Has("-bfWatch")) { Player.enabled = false; Player.GetComponent<Shooter>().enabled = false; Match.Player = null; First.Hidden = true; mode = GameMode.Crossfire; size = 8; Play(); return; }
            if (Has("-bfHost")) { mode = Enum.Parse<GameMode>(Arg("-bfMode", "Crossfire")); size = int.Parse(Arg("-bfHost", "4")); hosting = true; Play(); return; }
            if (Has("-bfJoin") && NetSession.Parse(Arg("-bfJoin", ""), out var there)) { Player.enabled = false; First.Hidden = true; Show(Page.Online); Join(there); return; }
            if (NetSession.Get.Rejoin) { Player.enabled = false; First.Hidden = true; Show(Page.Online); joining = true; NetSession.Get.CallAgain(); return; }
            if (again) { again = false; Play(); } else { hosting = false; Player.enabled = false; First.Hidden = true; Show(Page.Menu); if (news != null) { Show(Page.Online); online.Tell(news); news = null; } }
        }

        /// <summary>Rebuilds every screen, for example after changing language or text size.</summary>
        void Build()
        {
            if (canvas != null) { canvas.gameObject.SetActive(false); Destroy(canvas.gameObject); }
            canvas = new GameObject("Canvas").AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 10; var scale = canvas.gameObject.AddComponent<CanvasScaler>(); scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scale.referenceResolution = new Vector2(1920f, 1080f); scale.matchWidthOrHeight = 0.5f; canvas.gameObject.AddComponent<GraphicRaycaster>(); var root = canvas.transform;
            hud = Kit.Fill(root, "Hud").gameObject.AddComponent<Hud>(); hud.Match = Match; hud.View = View; hud.First = First; hud.Build(); if (Match != null && Match.Running) hud.Hook();
            board = Kit.Fill(root, "Scoreboard").gameObject.AddComponent<Scoreboard>(); board.Match = Match; board.Build(); board.gameObject.SetActive(false);
            if (Match != null) { buy = Kit.Fill(root, "Buy").gameObject.AddComponent<BuyMenu>(); buy.Match = Match; buy.gameObject.SetActive(false); if (Match.Running && Match.Me != null) buy.Build(); }
            menu = MainMenu(root); settings = SettingsPage(root); controls = ControlsPage(root); sound = SoundPage(root); credits = CreditsPage(root); pause = PausePage(root); results = ResultsPage(root); onlinePage = OnlineSheet(root); people = null; chat = Kit.Fill(root, "Chat").gameObject.AddComponent<ChatBox>(); chat.Build();
        }

        RectTransform Sheet(Transform root, string name, string title, float width)
        {
            var page = Kit.Fill(root, name); var panel = Kit.Box(page, "Panel", Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(96f, 0f), new Vector2(width, 0f)); Kit.Paint(panel, new Color(0.035f, 0.042f, 0.048f, 0.90f), true); Kit.Paint(Kit.Box(panel, "Edge", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(5f, 0f)), Kit.Brass);
            Kit.Label(panel, "Title", new Vector2(0f, 1f), new Vector2(44f, -60f), new Vector2(width - 80f, 84f), title, 72f, Kit.Paper, TextAlignmentOptions.Left, true); return Kit.Column(panel, "List", new Vector2(0f, 1f), new Vector2(44f, -176f), width - 88f, 9f);
        }
        static RectTransform PageOf(RectTransform list) => (RectTransform)list.parent.parent;
        static void Gap(Transform list, float height) => Kit.Box(list, "Gap", Vector2.zero, Vector2.zero, Vector2.zero).gameObject.AddComponent<LayoutElement>().minHeight = height;
        static int Wrap(int v, int n) => (v % n + n) % n;
        public static string ModeName(GameMode m) => L.T(m switch { GameMode.LastUnit => "Last Unit", GameMode.Crossfire => "Crossfire", GameMode.Longshot => "Longshot", GameMode.ArmoryClimb => "Armory Climb", GameMode.Holdpoints => "Holdpoints", GameMode.LoneWolf => "Lone Wolf", GameMode.Colours => "Colours", GameMode.Holdout => "Holdout", GameMode.Blades => "Blades", GameMode.Outbreak => "Outbreak", GameMode.Convoy => "Convoy", GameMode.Recovery => "Recovery", GameMode.Range => "Proving Ground", _ => "Breach Charge" });
        static string LevelName(BotLevel b) => L.T(b.ToString());

        RectTransform MainMenu(Transform root)
        {
            var page = Kit.Fill(root, "Menu"); HomeKit.Shade(page, Vector2.zero, new Vector2(0.56f, 1f), 0f, 0.96f); HomeKit.Shade(page, Vector2.zero, new Vector2(1f, 0.36f), 1f, 0.92f); Hud.BankPanel(page, new Vector2(0.5f, 1f), new Vector2(60f, -24f)); Kit.Label(page, "Maker", new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(600f, 30f), "CREATED BY ZEEYO", 22f, Kit.Brass, TextAlignmentOptions.Center, true); HomeKit.Picture(page, "Name", new Vector2(0f, 1f), new Vector2(66f, -51f), new Vector2(720f, 144f)).color = new Color(0f, 0f, 0f, 0.85f); HomeKit.Picture(page, "Name", new Vector2(0f, 1f), new Vector2(60f, -44f), new Vector2(720f, 144f));
            var rounds = Kit.Column(page, "Rounds", new Vector2(0f, 1f), new Vector2(72f, -222f), 640f, 6f); HomeKit.Round(rounds, L.T("PLAY"), 116f, () => { hosting = false; Play(); }, true); HomeKit.Round(rounds, L.T("Multiplayer"), 88f, () => Show(Page.Online)); HomeKit.Round(rounds, L.T("Settings"), 88f, () => { before = Page.Menu; Show(Page.Settings); }); HomeKit.Round(rounds, L.T("Quit"), 88f, Application.Quit);
            var panel = Kit.Box(page, "Orders", new Vector2(1f, 1f), new Vector2(-72f, -56f), new Vector2(520f, 456f)); Kit.Paint(panel, Kit.Ink, true); Kit.Paint(Kit.Box(panel, "Edge", new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 5f)), Kit.Brass); var title = Kit.Label(panel, "Title", new Vector2(0f, 1f), new Vector2(28f, -24f), new Vector2(464f, 58f), "", 42f, Kit.Brass, TextAlignmentOptions.Left, true);
            var list = Kit.Column(panel, "List", new Vector2(0f, 1f), new Vector2(28f, -92f), 464f, 9f); var about = Kit.Box(list, "About", new Vector2(0f, 1f), Vector2.zero, new Vector2(0f, 112f)); about.gameObject.AddComponent<LayoutElement>().minHeight = 112f; var text = Kit.Text(about, "Text", "", 23f, Kit.Paper, TextAlignmentOptions.TopLeft); text.textWrappingMode = TextWrappingModes.Normal; text.overflowMode = TextOverflowModes.Overflow;
            Stepper crowd = null; void Tell() { title.text = ModeName(mode); text.text = L.T(mode switch { GameMode.LastUnit => "No respawns. The last team standing takes the round.", GameMode.Crossfire => "Respawn and keep fighting. First team to the kill target wins.", GameMode.Longshot => "Sniper rifles only. First team to the kill target wins.", GameMode.ArmoryClimb => "Every two kills bring the next gun. First through all six wins.", GameMode.Holdpoints => "Hold three areas. Each one you own brings points.", GameMode.LoneWolf => "No teams. Everyone fights everyone.", GameMode.Colours => "Steal the enemy flag and bring it to your own.", GameMode.Holdout => "Survive twenty waves together. Buy between the waves.", GameMode.Blades => "Knives only. First team to the kill target wins.", GameMode.Outbreak => "One of you turns, and whoever falls turns too. Last until the clock runs out.", GameMode.Convoy => "Push the hauler to the end of its way, or stop it. Then the teams trade.", GameMode.Recovery => "Find the crate and carry it to your own post.", GameMode.Range => "Alone with steel targets. Learn the controls and beat your time.", _ => "Attackers plant a charge at a marked site. Defenders stop them." }); if (crowd != null) { crowd.GetComponentInChildren<TextMeshProUGUI>().text = L.T(mode is GameMode.LoneWolf or GameMode.Holdout or GameMode.Outbreak ? "Players" : "Players per team"); crowd.Refresh(); } }
            Kit.Step(list, L.T("Mode"), () => ModeName(mode), d => { mode = (GameMode)Wrap((int)mode + d, Enum.GetValues(typeof(GameMode)).Length); Tell(); }); Kit.Step(list, L.T("Team"), () => Kit.Teams[side], d => side = Wrap(side + d, 2)); crowd = Kit.Step(list, L.T("Players per team"), () => (mode == GameMode.Range ? 1 : mode is GameMode.LoneWolf or GameMode.Outbreak ? size * 2 : mode == GameMode.Holdout ? Mathf.Min(size, 4) : size).ToString(), d => { int most = mode == GameMode.Holdout ? 4 : 8; size = Wrap(Mathf.Min(size, most) - 1 + d, most) + 1; }); Kit.Step(list, L.T("Bot skill"), () => LevelName(level), d => level = (BotLevel)Wrap((int)level + d, Enum.GetValues(typeof(BotLevel)).Length)); Tell();
            var row = Kit.Box(page, "Maps", Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 48f), new Vector2(-144f, 158f)); var flow = row.gameObject.AddComponent<HorizontalLayoutGroup>(); flow.spacing = 12f; flow.childControlWidth = flow.childControlHeight = flow.childForceExpandWidth = flow.childForceExpandHeight = true; for (int i = 0; i < MapList.All.Length; i++) HomeKit.Card(row, i, () => picked, m => { picked = m; MapList.Chosen = m; }); return page;
        }

        static readonly string[] groupNames = { "Music", "Gunfire", "Explosions", "Footsteps", "Weapon handling", "Hits and impacts", "Surroundings", "Signals and radio", "Menu clicks", "Voices of the Crusted" };
        /// <summary>One switch for everything, one for the music, and one for each kind of sound.</summary>
        RectTransform SoundPage(Transform root)
        {
            var list = Sheet(root, "Sound", L.T("Sound"), 760f); string Yes(bool b) => L.T(b ? "On" : "Off"); string Percent(float f) => Mathf.RoundToInt(f * 100f) + "%"; void Switch(SoundGroup g) => Kit.Step(list, L.T(groupNames[(int)g]), () => Yes(SoundGroups.On(g)), _ => SoundGroups.Set(g, !SoundGroups.On(g)));
            Kit.Step(list, L.T("All sound"), () => Yes(SoundGroups.Sound), _ => SoundGroups.Sound = !SoundGroups.Sound); Kit.Step(list, L.T("Sound volume"), () => Percent(GameOptions.Volume), d => GameOptions.Volume += d * 0.05f); Switch(SoundGroup.Music); Kit.Step(list, L.T("Music volume"), () => Percent(GameOptions.Music), d => GameOptions.Music += d * 0.05f);
            Gap(list, 6f); for (int i = 1; i < SoundGroups.Count; i++) Switch((SoundGroup)i); Gap(list, 6f); Kit.Button(list, L.T("Back"), 52f, () => { PlayerPrefs.Save(); Show(Page.Settings); }); return PageOf(list);
        }

        RectTransform SettingsPage(Transform root)
        {
            var list = Sheet(root, "Settings", L.T("Settings"), 760f); string Yes(bool b) => L.T(b ? "On" : "Off"); string Percent(float f) => Mathf.RoundToInt(f * 100f) + "%";
            Kit.Step(list, L.T("Graphics"), () => QualitySettings.names[QualitySettings.GetQualityLevel()], d => { int q = Wrap(QualitySettings.GetQualityLevel() + d, QualitySettings.names.Length); QualitySettings.SetQualityLevel(q, true); PlayerPrefs.SetInt(QualityBoot.Key, q); }); Kit.Step(list, L.T("Steady 60 frames"), () => Yes(GameOptions.SteadyFrames), _ => GameOptions.SteadyFrames = !GameOptions.SteadyFrames);
            Kit.Step(list, L.T("Field of view"), () => Mathf.RoundToInt(GameOptions.FieldOfView).ToString(), d => GameOptions.FieldOfView += d); Kit.Step(list, L.T("Mouse sensitivity"), () => GameOptions.Sensitivity.ToString("0.00"), d => GameOptions.Sensitivity += d * 0.05f); Kit.Step(list, L.T("Invert look"), () => Yes(GameOptions.InvertY), _ => GameOptions.InvertY = !GameOptions.InvertY); Kit.Step(list, L.T("Aim"), () => L.T(GameOptions.ToggleAim ? "Toggle" : "Hold"), _ => GameOptions.ToggleAim = !GameOptions.ToggleAim);
            Kit.Button(list, L.T("Sound"), 48f, () => Show(Page.Sound)); Kit.Step(list, L.T("Subtitles"), () => Yes(GameOptions.Subtitles), _ => GameOptions.Subtitles = !GameOptions.Subtitles);
            Kit.Step(list, L.T("Language"), () => L.Labels[Mathf.Max(0, L.Codes.ToList().IndexOf(GameOptions.Language))], d => { GameOptions.Language = L.Codes[Wrap(L.Codes.ToList().IndexOf(GameOptions.Language) + d, L.Codes.Count)]; Rebuild(); }); Kit.Step(list, L.T("Text size"), () => Percent(GameOptions.TextScale), d => { GameOptions.TextScale += d * 0.1f; Rebuild(); }); Kit.Step(list, L.T("Team colors"), () => L.T(GameOptions.Colors == 0 ? "Standard" : GameOptions.Colors == 1 ? "Red-green safe" : "Blue-yellow safe"), d => { GameOptions.Colors += d; Rebuild(); });
            Kit.Step(list, L.T("Reduced flashing"), () => Yes(GameOptions.ReducedFlash), _ => GameOptions.ReducedFlash = !GameOptions.ReducedFlash); Kit.Step(list, L.T("Reduced shake"), () => Yes(GameOptions.ReducedShake), _ => GameOptions.ReducedShake = !GameOptions.ReducedShake); Kit.Step(list, L.T("Blood"), () => Yes(GameOptions.Blood), _ => GameOptions.Blood = !GameOptions.Blood); Gap(list, 6f); var row = Kit.Grid(list, new Vector2(218f, 52f)); row.GetComponent<GridLayoutGroup>().constraintCount = 3; Kit.Button(row, L.T("Controls"), 52f, () => Show(Page.Controls)); Kit.Button(row, L.T("Credits"), 52f, () => Show(Page.Credits)); Kit.Button(row, L.T("Back"), 52f, () => { PlayerPrefs.Save(); Show(before); }); return PageOf(list);
        }
        RectTransform ControlsPage(Transform root)
        {
            var list = Sheet(root, "Controls", L.T("Controls"), 1040f); var page = PageOf(list); keys = page.gameObject.AddComponent<KeysPage>(); keys.Build(list, () => { PlayerPrefs.Save(); Show(Page.Settings); }); return page;
        }
        /// <summary>Names everyone whose work is in the game. Several licences ask for this.</summary>
        RectTransform CreditsPage(Transform root)
        {
            var list = Sheet(root, "Credits", L.T("Credits"), 1040f);
            void Part(string title, string body) { Line(L.T(title), 25f, Kit.Brass, true); Line(body, 21f, Kit.Paper, false); Gap(list, 8f); }
            void Line(string s, float size, Color c, bool bold) { var x = Kit.Text(list, "Line", s, size, c, TextAlignmentOptions.TopLeft, bold); x.textWrappingMode = TextWrappingModes.Normal; x.overflowMode = TextOverflowModes.Overflow; }
            Part("Recorded movement", "100STYLE by Ian Mason, Sebastian Starke and Taku Komura, CC BY 4.0, creativecommons.org/licenses/by/4.0, zenodo.org/records/8127870\nACCAD Motion Lab, The Ohio State University, CC BY 3.0, creativecommons.org/licenses/by/3.0, accad.osu.edu\nThe data used in this project was obtained from mocap.cs.cmu.edu. The database was created with funding from NSF EIA-0196217. BVH conversion by Bruce Hahne.\nMixamo by Adobe: Running, Reloading, Strafe, Dying\nAll recordings were cut and fitted to the soldiers of this game.");
            Part("Surfaces, props and sky", "Poly Haven, CC0: Greg Zaal, Dimitrios Savva, Rob Tuytel, Charlotte Baglioni, Amal Kumar, Rico Cilliers, Dario Barresi, Jorge Camacho, Serhii Khromov, James Ray Cock, Jack Mavar, Timothy3D, Yann Kervran, John Hutcheson, MP, Luca B, Rahul Chaudhary, Slinc, Matterfield, Jenelle van Heerden, Sergej Majboroda, Josh Dean, Kuutti Siitonen, Ulan Cabanilla, Ethan Place, Garreth Dean, Jule Bielitz, Monsta3D, PierreB3D, Benny Weimer");
            Part("Bodies", "MakeHuman Community, MPFB, CC0");
            Part("Gun sounds", "Real recordings. The Free Firearm Sound Library, CC0. Snake's Authentic Gun Sounds 1 and 2 by F8 Studios. Shotgun Reload Sound Effects, OpenGameArt, CC0");
            Kit.Button(list, L.T("Back"), 52f, () => Show(Page.Settings)); return PageOf(list);
        }
        void ToggleSound() { SoundGroups.Sound = !SoundGroups.Sound; PlayerPrefs.Save(); foreach (var s in canvas.GetComponentsInChildren<Stepper>()) s.Refresh(); if (Now is Page.None or Page.Buy) hud.Say(L.T(SoundGroups.Sound ? "Sound on" : "Sound off"), 1.4f); }
        void Rebuild() { var on = before; Build(); before = on; Show(Page.Settings); }

        RectTransform PausePage(Transform root)
        {
            var list = Sheet(root, "Pause", L.T("Paused"), 560f); Kit.Button(list, L.T("Resume"), 64f, () => Show(Page.None), true); if (Match != null && Match.Me != null) { bool sells = !Match.Config.FixedGuns; Kit.Button(list, L.T(sells ? "Buy weapons" : "This mode hands out the guns"), 60f, () => Show(Page.Buy), sells).interactable = sells; } Kit.Button(list, L.T("Settings"), 52f, () => { before = Page.Pause; Show(Page.Settings); }); Kit.Step(list, L.T("All sound"), () => L.T(SoundGroups.Sound ? "On" : "Off"), _ => { SoundGroups.Sound = !SoundGroups.Sound; PlayerPrefs.Save(); }); if (NetSession.Online) Kit.Button(list, L.T("Players"), 52f, () => Show(Page.People)); Kit.Button(list, L.T("Leave match"), 52f, () => Leave(false)); return PageOf(list);
        }
        RectTransform ResultsPage(Transform root)
        {
            var page = Kit.Fill(root, "Results"); verdict = Kit.Label(page, "Verdict", new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(1400f, 100f), "", 82f, Kit.Paper, TextAlignmentOptions.Center, true); summary = Kit.Label(page, "Summary", new Vector2(0.5f, 1f), new Vector2(0f, -166f), new Vector2(1400f, 40f), "", 27f, Kit.Dim, TextAlignmentOptions.Center);
            var row = Kit.Column(page, "Buttons", new Vector2(0.5f, 0f), new Vector2(0f, 40f), 460f, 9f); Kit.Button(row, L.T("Play again"), 60f, () => Leave(true), true); Kit.Button(row, L.T("Main menu"), 50f, () => Leave(false)); return page;
        }

        RectTransform OnlineSheet(Transform root)
        {
            var list = Sheet(root, "Online", L.T("Multiplayer"), 700f); var page = PageOf(list); page.gameObject.SetActive(false); online = page.gameObject.AddComponent<OnlinePage>(); online.HostGame = () => { hosting = true; Play(); }; online.Join = Join; online.BackOut = () => { joining = false; NetSession.Get.Close(); Show(Page.Menu); }; online.Build(list); return page;
        }
        void Join(System.Net.IPEndPoint at) { joining = true; NetSession.Get.Call(at); }

        /// <summary>Follows the call to a host until the match can begin or it is clear that it cannot.</summary>
        void Answer()
        {
            var c = NetSession.Get.Client; if (c == null) { joining = false; return; } if (c.State == NetClient.Stage.Calling) { online.Tell(L.T("Connecting")); return; } joining = false; if (c.State != NetClient.Stage.Playing) { string why = Failure(c); NetSession.Get.Close(); online.Tell(why); if (Has("-bfProbe")) { Debug.Log("NET_FAILED " + why); Application.Quit(); } return; }
            var d = c.Deal; if (!MapList.Open(d.Map)) { picked = d.Map; NetSession.Get.Rejoin = true; MapList.Load(d.Map); return; } mode = d.Config.Mode; size = d.PerTeam; hosting = false; Match.Config = d.Config; Match.PerTeam = d.PerTeam; Match.MySeat = d.Seat; Match.Replica = true; Launch(); c.Restart += () => { NetSession.Get.Rejoin = true; Reload(); }; c.Attach(Match); NetProbe.Drive(Match);
        }
        static string Failure(NetClient c) => L.T(c.State != NetClient.Stage.Refused ? "The connection was lost" : c.Reason == Wire.RefusedFull ? "That game is full" : c.Reason == Wire.RefusedVersion ? "That game uses another version" : "The host removed you");
        void ReloadNow() => Reload();   // for SwitchRun
        static void Reload() { Time.timeScale = 1f; AudioListener.pause = false; SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex); }

        static void Leave(bool replay) { var net = NetSession.Get; if (net.Now == NetSession.Role.Host && replay) net.Host.Restarting(); else if (net.Now == NetSession.Role.Client && replay) net.Rejoin = true; else { net.Rejoin = false; net.Close(); } again = replay && net.Now != NetSession.Role.Client; Time.timeScale = 1f; AudioListener.pause = false; SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex); }

        /// <summary>Starts a match. If another map is picked, that map opens first and the match begins there.</summary>
        public void Play() { if (!MapList.Open(picked) && Application.CanStreamedLevelBeLoaded(MapList.All[picked].Scene)) { again = true; MapList.Load(picked); return; } Play(mode, size); }
        public void Play(GameMode m, int players)
        {
            mode = m; size = players; Match.Replica = false; Match.MySeat = -1; Match.Config = new MatchConfig { Mode = mode, RoundsToWin = mode == GameMode.BreachCharge ? 7 : mode == GameMode.Outbreak ? 3 : 6, RoundTime = mode == GameMode.Outbreak ? 180f : mode == GameMode.Convoy ? 240f : 105f, KillsToWin = MatchConfig.Target(mode, size), Defenders = Mathf.Min(size, 4) }; if (Has("-bfWin")) Match.Config.RoundsToWin = Match.Config.KillsToWin = int.Parse(Arg("-bfWin", "6")); if (Has("-bfRoundTime")) Match.Config.RoundTime = int.Parse(Arg("-bfRoundTime", "60")); Match.Config.SwapAfter = Mathf.Max(1, Match.Config.RoundsToWin - 1); Match.PerTeam = size; Match.Level = level; Match.PlayerTeam = side; Match.Seed = Environment.TickCount & 0xFFFFF; Launch(); if (!hosting) return; if (NetSession.Get.Open(Match, Has("-bfHost"))) NetProbe.Drive(Match); else hud.Say(L.T("Could not open the game to others"), 4f);
        }

        void Launch()
        {
            if (Match.Player != null) { Player.enabled = true; First.Hidden = false; } View.Hook(); Match.Begin(); hud.Hook(); if (pause != null) { Destroy(pause.gameObject); pause = PausePage(canvas.transform); pause.gameObject.SetActive(false); } if (Match.Me != null) buy.Build(); Match.Rules.Finished += Finish; Show(Page.None);
        }

        void Finish(int winner)
        {
            verdict.text = winner < 0 ? L.T("Draw") : Match.Me != null ? L.T(winner == Match.Me.Team ? "VICTORY" : "DEFEAT") : Match.Config.Solo ? Match.All[winner].DisplayName : Kit.Teams[winner]; verdict.color = winner < 0 ? Kit.Paper : Kit.Team(winner); if (Match.Me != null) { var c = Match.Rules.Cards[Match.Me.Id]; summary.text = $"{L.T("Kills")} {c.Kills}    {L.T("Deaths")} {c.Deaths}    {L.T("Assists")} {c.Assists}    {L.T("Headshots")} {c.Heads}"; } Show(Page.Results);
        }

        public void Show(Page p)
        {
            Now = p; menu.gameObject.SetActive(p == Page.Menu); settings.gameObject.SetActive(p == Page.Settings); controls.gameObject.SetActive(p == Page.Controls); sound.gameObject.SetActive(p == Page.Sound); credits.gameObject.SetActive(p == Page.Credits); pause.gameObject.SetActive(p == Page.Pause); results.gameObject.SetActive(p == Page.Results); onlinePage.gameObject.SetActive(p == Page.Online); if (people != null) Destroy(people.gameObject); people = null; if (p == Page.People) { var rows = Sheet(canvas.transform, "People", L.T("Players"), 640f); PeopleList.Fill(rows, Match, t => hud.Say(t, 2f)); Kit.Button(rows, L.T("Back"), 52f, () => Show(Page.Pause)); people = PageOf(rows); } board.gameObject.SetActive(p == Page.Results); if (buy != null) buy.Open(p == Page.Buy && Match.Me != null); hud.gameObject.SetActive(p is Page.None or Page.Buy);
            bool stop = !NetSession.Online && (p is Page.Pause or Page.Buy || p is Page.Settings or Page.Controls or Page.Credits or Page.Sound && before == Page.Pause); Time.timeScale = stop ? 0f : 1f; AudioListener.pause = stop; if (Player != null) { Player.Menu = p != Page.None; if (p == Page.Results) Player.Locked = true; } if (!Application.isBatchMode) { Cursor.lockState = p == Page.None ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = p != Page.None; }
            var list = p switch { Page.Menu => menu, Page.Settings => settings, Page.Controls => controls, Page.Sound => sound, Page.Credits => credits, Page.Pause => pause, Page.Results => results, Page.Online => onlinePage, Page.People => people, _ => null }; if (list != null) foreach (var s in list.GetComponentsInChildren<Stepper>()) s.Refresh(); if (list != null && EventSystem.current != null) { var first = list.GetComponentsInChildren<Selectable>().FirstOrDefault(s => s is Button && p == Page.Menu) ?? list.GetComponentInChildren<Selectable>(); EventSystem.current.SetSelectedGameObject(Gamepad.current != null && first != null ? first.gameObject : null); }
        }

        void Update()
        {
            if (joining) Answer(); var net = NetSession.Get.Client; if (net != null && !joining && Match.Running && net.State is NetClient.Stage.Lost or NetClient.Stage.Refused) { if (net.State == NetClient.Stage.Lost && !NetSession.Get.Rejoin) NetSession.Get.Rejoin = true; else if (net.State == NetClient.Stage.Refused) { news = Failure(net); NetSession.Get.Close(); } Reload(); return; }
            if (Match != null && Match.Running && NetSession.Online) { bool was = chat.Typing; chat.Tick(Now is Page.None or Page.Results); if (was != chat.Typing && Now == Page.None) Player.Menu = chat.Typing; if (chat.Busy) return; }
            if (Now is Page.None or Page.Buy or Page.Menu or Page.Pause or Page.Results or Page.Sound && Bindings.Pressed(Act.Mute)) ToggleSound();
            if (Now is Page.Credits or Page.Sound) { if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame || Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame) Show(Page.Settings); return; }
            if (Now == Page.Controls) { if (!keys.Listening && (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame || Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame)) { PlayerPrefs.Save(); Show(Page.Settings); } return; }
            var k = Keyboard.current; var g = Gamepad.current; bool Key(Func<Keyboard, bool> f) => k != null && f(k); bool Pad(Func<Gamepad, bool> f) => g != null && f(g); if (Match == null || !Match.Running) { if (Match != null && (Now == Page.Settings && Key(x => x.escapeKey.wasPressedThisFrame))) Show(before); return; }
            if (Key(x => x.escapeKey.wasPressedThisFrame) || Pad(x => x.startButton.wasPressedThisFrame)) { if (Now is Page.None) Show(Page.Pause); else if (Now is Page.Pause or Page.Buy) Show(Page.None); else if (Now == Page.Settings) Show(before); else if (Now == Page.People) Show(Page.Pause); }
            if (Now is not (Page.None or Page.Buy)) return;
            if (Now == Page.Buy && Pad(x => x.buttonEast.wasPressedThisFrame)) Show(Page.Pause); bool list = Now == Page.None && (Bindings.Held(Act.Scores) || Pad(x => x.selectButton.isPressed)); if (board.gameObject.activeSelf != list) board.gameObject.SetActive(list);
            if ((Match.Me == null || !Match.Me.Alive) && Now == Page.None && (Bindings.Pressed(Act.Jump) || Bindings.Pressed(Act.Fire) || Pad(x => x.buttonSouth.wasPressedThisFrame))) View.Next(1);
        }

        void LateUpdate()
        {
            if (Match == null || Match.Running || Has("-bfDemo") || View == null) return; if (battle == null) { battle = gameObject.AddComponent<HomeBattle>(); battle.Match = Match; battle.Eye = First.Camera; } View.PoseForMenu(MenuSpot, MenuYaw); var turn = Quaternion.Euler(0f, MenuYaw, 0f); float t = Time.time * 0.12f; var look = MenuSpot + Vector3.up * 1.32f + turn * Vector3.right * 0.14f; float jolt = battle.Shake * battle.Shake * 0.03f; look += new Vector3(Mathf.PerlinNoise(Time.time * 19f, 0f) - 0.5f, Mathf.PerlinNoise(0f, Time.time * 23f) - 0.5f, 0f) * jolt; var at = MenuSpot + turn * new Vector3(0.14f + Mathf.Sin(t) * 0.12f, 1.42f + Mathf.Sin(t * 1.7f) * 0.03f, 2.75f); First.Camera.transform.SetPositionAndRotation(at, Quaternion.LookRotation(look - at));
        }
        public Scoreboard Board => board; public BuyMenu Shop => buy;
    }
}
