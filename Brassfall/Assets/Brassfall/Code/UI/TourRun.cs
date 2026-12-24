using System;
using System.Collections;
using Brassfall.Characters;
using Brassfall.Core;
using Brassfall.Modes;
using Brassfall.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using PlayerInput = Brassfall.Sim.PlayerInput;

namespace Brassfall.UI
{
    /// <summary>With "-bfTour folder" a build walks through menu, shop, a fight, death, the scoreboard and the results, taking pictures, then quits.</summary>
    public sealed class TourRun : MonoBehaviour
    {
        IEnumerator Start()
        {
            var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, "-bfTour"); if (i < 0 || i + 1 >= args.Length) yield break; string dir = args[i + 1]; int shot = 0; Application.runInBackground = true; QualitySettings.vSyncCount = 0; Application.targetFrameRate = 60; var ui = GetComponent<GameUi>(); var match = ui.Match; var player = ui.Player;
            // A key pressed by someone at the computer may open a page, which stops the time. The photographer closes it again.
            IEnumerator Clear() { while (true) { yield return new WaitForSecondsRealtime(0.5f); if (Time.timeScale == 0f) { Debug.Log($"TOUR closed page {ui.Now}"); ui.Show(GameUi.Page.None); } } }
            if (Array.IndexOf(args, "-bfClose") >= 0) StartCoroutine(Clear());
            IEnumerator Take(string label) { yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot($"{dir}/{shot++:00}_{label}.png"); yield return null; }
            if (Array.IndexOf(args, "-bfClose") >= 0) { yield return new WaitForSecondsRealtime(4f); ui.Play(GameMode.Crossfire, 1); yield return new WaitForSeconds(1f); ui.Shop.Number(1); ui.Shop.Number(0); goto fight; }
            int m = Array.IndexOf(args, "-bfTourMode"); if (m >= 0) { yield return Mode(ui, Enum.Parse<GameMode>(args[m + 1]), Take); Debug.Log("TOUR_OK " + shot); yield return new WaitForSecondsRealtime(1f); Application.Quit(); yield break; }
            if (Array.IndexOf(args, "-bfKeys") >= 0) { yield return Keys(ui, Take); Debug.Log("TOUR_OK " + shot); yield return new WaitForSecondsRealtime(1f); Application.Quit(); yield break; }
            yield return new WaitForSecondsRealtime(6f); yield return Take("menu"); ui.Show(GameUi.Page.Settings); yield return new WaitForSecondsRealtime(0.4f); yield return Take("settings"); ui.Show(GameUi.Page.Menu); ui.Play(GameMode.Crossfire, 8); yield return new WaitForSeconds(1.5f); yield return Take("start");
            ui.Show(GameUi.Page.Buy); yield return new WaitForSecondsRealtime(0.3f); yield return Take("shop"); ui.Shop.Number(1); ui.Shop.Number(0); ui.Shop.Number(3); ui.Shop.Number(0); ui.Show(GameUi.Page.None);
            fight: float yaw = player.State.Yaw, pitch = 0f; Buttons press = 0; Vector2 move = default; player.Script = () => new PlayerInput { Yaw = yaw, Pitch = pitch, Buttons = press, Move = move }; yield return new WaitForSeconds(2f); yield return Take("rifle"); press = Buttons.Fire; yield return new WaitForSeconds(0.35f); yield return Take("burst"); press = Buttons.Aim; yield return new WaitForSeconds(0.7f); yield return Take("aim"); press = Buttons.Reload; yield return new WaitForSeconds(0.1f); press = 0; for (int k = 0; k < 4; k++) { yield return new WaitForSeconds(0.42f); yield return Take("reload"); }
            if (Array.IndexOf(args, "-bfClose") >= 0)
            {
                foreach (var w in WeaponCatalog.All)
                {
                    bool small = w.Class == WeaponClass.Pistol; match.Me.Puppet = true; Debug.Log($"TOUR {w.Id}: alive {match.Me.Alive}, page {ui.Now}, time {Time.timeScale}"); while (!match.Me.Alive) yield return null; match.Me.Shooter.Hand(small ? null : w.Id, small ? w.Id : "tallis_t4"); yield return new WaitForSeconds(1.9f); yield return Take(w.Id);
                    press = Buttons.Fire; yield return new WaitForSeconds(0.1f); press = 0; yield return new WaitForSeconds(1.5f); press = Buttons.Aim; yield return new WaitForSeconds(0.8f); yield return Take(w.Id + "_aim"); press = Buttons.Reload; yield return new WaitForSeconds(0.1f); press = 0; yield return new WaitForSeconds(w.Stats.ReloadPartial * 0.3f); yield return Take(w.Id + "_reload"); yield return new WaitForSeconds(w.Stats.ReloadEmpty);
                }
            }
            if (Array.IndexOf(args, "-bfClose") >= 0) { yield return Close(match, player, Take, (y, p, b) => { yaw = y; pitch = p; press = b; }); Debug.Log("TOUR_OK " + shot); yield return new WaitForSecondsRealtime(1f); Application.Quit(); yield break; }
            // Stand where the fighting is and look at the nearest enemy.
            for (int n = 0; n < 5; n++) { yield return new WaitForSeconds(4f); if (!match.Me.Alive) { yield return Take("dead"); while (!match.Me.Alive) yield return null; yield return new WaitForSeconds(0.5f); continue; } Fighter near = null; float best = 1e9f; foreach (var f in match.All) if (f.Alive && f.Team != match.Me.Team && (f.Chest - match.Me.Eye).sqrMagnitude < best) { best = (f.Chest - match.Me.Eye).sqrMagnitude; near = f; } if (near == null) continue; var d = near.Chest - match.Me.Eye; yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; pitch = -Mathf.Asin(d.normalized.y) * Mathf.Rad2Deg; move = Vector2.up; yield return new WaitForSeconds(0.3f); yield return Take("fight"); }
            move = default; ui.Board.gameObject.SetActive(true); yield return null; yield return null; match.Me.Damage(500f, new Brassfall.World.HitInfo { Weapon = WeaponCatalog.Get("corvane_ar1").Stats, Attacker = Array.Find(match.All.ToArray(), f => f.Team != match.Me.Team).Id, Direction = Vector3.forward, Point = match.Me.Chest }); yield return new WaitForSeconds(0.6f); yield return Take("killed"); yield return new WaitForSeconds(2.6f); yield return Take("watching");
            Debug.Log("TOUR_OK " + shot); yield return new WaitForSecondsRealtime(1f); Application.Quit();
        }

        /// <summary>The screens of one mode: the start, the areas or the next gun, and the scores later on.</summary>
        IEnumerator Mode(GameUi ui, GameMode mode, Func<string, IEnumerator> take)
        {
            yield return new WaitForSecondsRealtime(4f); ui.Play(mode, 5); var match = ui.Match; float yaw = ui.Player.State.Yaw; ui.Player.Script = () => new PlayerInput { Yaw = yaw }; yield return new WaitForSeconds(1.5f); yield return take(mode + "_start"); if (match.Config.FixedGuns) { ui.Show(GameUi.Page.Buy); yield return null; ui.Show(GameUi.Page.None); }
            if (mode == GameMode.Holdout)
            {   // The shop in the break, raiders in the first wave, then the next break with its money.
                ui.Show(GameUi.Page.Buy); yield return null; yield return take("Holdout_shop"); ui.Show(GameUi.Page.None); int cleared = 0; match.Rules.WaveCleared += _ => cleared++; match.Me.Puppet = true; while (match.Rules.Phase == MatchPhase.Buying) yield return null; yield return new WaitForSeconds(0.5f); yield return take("Holdout_begins");
                for (int k = 0; k < 4; k++)
                {
                    Fighter foe = null; for (float t = 0f; t < 9f && foe == null; t += 0.1f) { foreach (var f in match.All) if (f.Alive && f.Team == 1 && Vector3.Distance(f.Chest, match.Me.Eye) < 40f && !Physics.Linecast(match.Me.Eye, f.Chest, 1)) foe = f; yield return new WaitForSeconds(0.1f); }
                    if (foe != null) { var d = foe.Chest - match.Me.Eye; yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; yield return null; yield return null; yield return take("Holdout_raider"); } yield return new WaitForSeconds(1.5f);
                }
                for (float t = 0f; t < 60f && cleared == 0; t += Time.deltaTime) yield return null; yield return new WaitForSeconds(0.5f); yield return take("Holdout_break"); Debug.Log($"TOUR waves cleared {cleared}, money {match.Rules.Cards[match.Me.Id].Money}"); ui.Show(GameUi.Page.Results); yield return new WaitForSeconds(0.4f); yield return take("Holdout_board"); yield break;
            }
            for (int n = 0; n < 5; n++)
            {
                yield return new WaitForSeconds(n == 0 ? 6f : 9f); while (!match.Me.Alive) yield return null; yield return new WaitForSeconds(0.3f);
                if (mode == GameMode.Holdpoints) { var d = match.Zones[n % 3].transform.position - match.Me.State.Position; yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; yield return new WaitForSeconds(0.4f); }
                if (mode == GameMode.Colours)
                {   // My own flag up close, then the enemy's, then carrying it, then a mate carrying it.
                    match.Me.Puppet = true; int own = match.Me.Team; var post = match.FlagPost(n == 0 ? own : 1 - own); if (n < 2) { var back = Quaternion.Euler(0f, n * 180f + 200f, 0f) * Vector3.forward * 3.4f; if (UnityEngine.AI.NavMesh.SamplePosition(post + back, out var near, 1.5f, -1)) ui.Player.Place(near.position, 0f); var see = post - match.Me.State.Position; yield return null; see = post - match.Me.State.Position; yaw = Mathf.Atan2(see.x, see.z) * Mathf.Rad2Deg; yield return new WaitForSeconds(1.2f); }
                    else if (n == 2) { ui.Player.Place(post, yaw); yield return new WaitForSeconds(1f); } else for (int w = 0; w < 1500; w++) { int by = match.Rules.FlagBy[1 - own]; if (by >= 0 && by != match.Me.Id && match.Rules.Cards[by].Alive) { var mate = match.All[by]; var behind = mate.State.Position - Quaternion.Euler(0f, mate.Input.Yaw, 0f) * Vector3.forward * 2.6f; if (!Physics.Linecast(behind + Vector3.up * 1.6f, mate.Eye, 1) && UnityEngine.AI.NavMesh.SamplePosition(behind, out var ok, 0.7f, -1)) { ui.Player.Place(ok.position, 0f); var d = mate.State.Position - ok.position; yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; yield return null; yield return null; break; } } yield return null; }
                }
                if (mode == GameMode.ArmoryClimb) { for (int k = 0; k < 2; k++) { Fighter foe = null; foreach (var f in match.All) if (f.Alive && f.Team != match.Me.Team) { foe = f; break; } foe?.Damage(500f, new Brassfall.World.HitInfo { Weapon = match.Me.Shooter.Info.Stats, Attacker = match.Me.Id, Direction = Vector3.forward, Point = foe.Chest }); } yield return new WaitForSeconds(0.9f); Debug.Log($"TOUR holds {match.Me.Shooter.Info.Name} after {match.Rules.Cards[match.Me.Id].Kills} kills"); }
                yield return take(mode + "_" + n);
            }
            ui.Show(GameUi.Page.Results); yield return new WaitForSeconds(0.4f); yield return take(mode + "_board");
        }

        /// <summary>Changes keys on the real page with real key events, then checks that the new key works in a match and the old one does not.</summary>
        UnityEngine.UI.Button shopButton;
        IEnumerator Keys(GameUi ui, Func<string, IEnumerator> take)
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; var k = InputSystem.AddDevice<Keyboard>(); k.MakeCurrent(); var kept = new int[Bindings.Count]; for (int i = 0; i < kept.Length; i++) kept[i] = Bindings.Get((Act)i); Bindings.Reset(); int bad = 0; void Check(bool ok, string what) { if (!ok) bad++; Debug.Log($"KEYS {(ok ? "ok" : "BAD")} {what}"); }
            IEnumerator Tap(Key key, int frames) { InputSystem.QueueStateEvent(k, new KeyboardState(key)); for (int i = 0; i < frames; i++) yield return null; InputSystem.QueueStateEvent(k, new KeyboardState()); yield return null; yield return null; }
            yield return new WaitForSecondsRealtime(4f); ui.Show(GameUi.Page.Settings); yield return null; yield return take("settings"); ui.Show(GameUi.Page.Controls); yield return null; yield return take("controls"); ui.Show(GameUi.Page.Credits); yield return null; yield return take("credits"); ui.Show(GameUi.Page.Sound); yield return null; yield return take("sound"); ui.Show(GameUi.Page.Controls); yield return null; var page = FindFirstObjectByType<KeysPage>(); UnityEngine.UI.Button Row(Act a) => page.GetComponentsInChildren<UnityEngine.UI.Button>()[(int)a];
            Row(Act.Jump).onClick.Invoke(); yield return null; yield return take("waiting"); yield return Tap(Key.P, 3); Check(Bindings.Get(Act.Jump) == (int)Key.P, "jump moved to P"); Check(!page.Listening, "page listens no more"); Row(Act.Prone).onClick.Invoke(); yield return null; yield return Tap(Key.Escape, 3); Check(Bindings.Get(Act.Prone) == (int)Key.Z && ui.Now == GameUi.Page.Controls, "escape keeps the old key and the page"); yield return Tap(Key.Escape, 2); Check(ui.Now == GameUi.Page.Settings, "escape goes back"); 
            ui.Play(GameMode.Crossfire, 1); yield return new WaitForSeconds(1.5f); k.MakeCurrent(); ui.Match.Me.Puppet = true; float ground = ui.Match.Me.State.Position.y, top = 0f; IEnumerator Jump(Key key) { top = 0f; InputSystem.QueueStateEvent(k, new KeyboardState(key)); for (int i = 0; i < 25; i++) { yield return null; top = Mathf.Max(top, ui.Match.Me.State.Position.y - ground); } InputSystem.QueueStateEvent(k, new KeyboardState()); yield return new WaitForSeconds(1f); }
            yield return Jump(Key.Space); Check(top < 0.1f, $"space no longer jumps ({top:F2} m)"); yield return Jump(Key.P); Check(top > 0.3f, $"P jumps ({top:F2} m)"); var from = ui.Match.Me.State.Position; InputSystem.QueueStateEvent(k, new KeyboardState(Key.W)); yield return new WaitForSeconds(0.5f); InputSystem.QueueStateEvent(k, new KeyboardState()); Check((ui.Match.Me.State.Position - from).magnitude > 0.5f, "W still walks");
            // The shop: not on a key and not in the main menu, only behind Esc.
            string Has(string text) { foreach (var b in FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Exclude)) { var t = b.GetComponentInChildren<TMPro.TextMeshProUGUI>(); if (t != null && t.text == L.T(text)) { shopButton = b; return text; } } return null; }
            yield return Tap(Key.B, 2); Check(ui.Now == GameUi.Page.None, "B opens nothing"); yield return Tap(Key.Escape, 2); Check(ui.Now == GameUi.Page.Pause && Has("Buy weapons") != null, "Esc shows the shop button"); yield return take("pause"); shopButton.onClick.Invoke(); yield return null; Check(ui.Now == GameUi.Page.Buy, "the button opens the shop"); yield return take("shop");
            var me = ui.Match.Me; var gun = me.Shooter.Info; int bullets = me.Shooter.State.Ammo; ui.Shop.Number(2); ui.Shop.Number(0); yield return null; Check(me.Shooter.Info.Id == "varrow_anvil", $"bought {me.Shooter.Info.Name} in the middle of the match, before {gun?.Name}"); yield return take("bought"); yield return Tap(Key.Escape, 2); Check(ui.Now == GameUi.Page.None, "Esc goes back to the fight");
            bool heard = SoundGroups.Sound; SoundGroups.Sound = true; yield return null; yield return null; float loud = AudioListener.volume; yield return Tap(Key.M, 2); yield return null; Check(!SoundGroups.Sound && AudioListener.volume == 0f && loud > 0f, "M mutes everything"); yield return take("muted"); yield return Tap(Key.M, 2); yield return null; Check(SoundGroups.Sound && AudioListener.volume == loud, "M brings the sound back"); yield return SoundGroups.Test(Check); SoundGroups.Sound = heard;
            Bindings.Reset(); for (int i = 0; i < kept.Length; i++) Bindings.Set((Act)i, kept[i]); PlayerPrefs.Save(); Debug.Log(bad == 0 ? "KEYS_OK" : "KEYS_FAILED " + bad);
        }

        /// <summary>Bullet holes, dust, casings, an explosion and smoke from two metres away.</summary>
        IEnumerator Close(Match match, LocalPlayer player, Func<string, IEnumerator> take, Action<float, float, Buttons> act)
        {
            match.Me.Puppet = true; var home = match.Me.State.Position; // nothing hurts the photographer
            foreach (var kind in new[] { SurfaceKind.Concrete, SurfaceKind.Metal, SurfaceKind.Wood })
            {
                if (!Wall(home, kind, out var at, out float turn)) { Debug.Log("TOUR nowhere to shoot " + kind); continue; }
                if (match.Me.Shooter.State.Ammo < 20) { act(turn, 0f, Buttons.Reload); yield return new WaitForSeconds(3.5f); }
                Debug.Log($"TOUR {kind} at {at} turn {turn:F0}"); act(turn, 0f, Buttons.Aim); player.Place(at, turn); yield return new WaitForSeconds(1.6f); act(turn, 0f, Buttons.Aim | Buttons.Fire); yield return new WaitForSeconds(0.12f); yield return take(kind + "_hit"); yield return new WaitForSeconds(0.5f); act(turn, 0f, Buttons.Aim); yield return new WaitForSeconds(2f); yield return take(kind + "_holes");
            }
            float look = player.State.Yaw + 70f; act(look, 52f, 0); yield return new WaitForSeconds(0.8f); yield return take("casings");
            player.Place(home, 0f); float open = 0f, best = 0f; for (int a = 0; a < 360; a += 15) { float d = Physics.SphereCast(home + Vector3.up * 1.2f, 0.4f, Quaternion.Euler(0f, a, 0f) * Vector3.forward, out var h, 30f, 1) ? h.distance : 30f; if (d > best) { best = d; open = a; } }
            act(open, 4f, 0); player.Place(home, open); yield return new WaitForSeconds(1.5f); var spot = home + Quaternion.Euler(0f, open, 0f) * Vector3.forward * Mathf.Min(9f, best - 1f); if (Physics.Raycast(spot + Vector3.up * 2f, Vector3.down, out var ground, 6f, 1)) spot = ground.point;
            match.Effects.Explosion(spot + Vector3.up * 0.1f, 1f); yield return take("blast_a"); yield return new WaitForSeconds(0.12f); yield return take("blast_b"); yield return new WaitForSeconds(0.6f); yield return take("blast_c"); yield return new WaitForSeconds(2f); yield return take("blast_d");
            match.Grenades.Throw(match.Me.Id, Throwable.Smoke, spot + Vector3.up * 0.5f, Vector3.zero); yield return new WaitForSeconds(5f); yield return take("smoke");
        }

        /// <summary>Finds a standing place two metres in front of a wall made of this material.</summary>
        static bool Wall(Vector3 from, SurfaceKind kind, out Vector3 at, out float turn)
        {
            for (int ring = 0; ring < 14; ring++) for (int a = 0; a < 360; a += 20)
            {
                var o = from + Quaternion.Euler(0f, a, 0f) * Vector3.forward * (ring * 3f); if (!UnityEngine.AI.NavMesh.SamplePosition(o, out var walk, 0.8f, -1) || !Physics.Raycast(walk.position + Vector3.up * 1.4f, Vector3.down, out var floor, 2f, 1) || Physics.CheckCapsule(floor.point + Vector3.up * 0.5f, floor.point + Vector3.up * 1.6f, 0.4f, 1)) continue;
                for (int b = 0; b < 360; b += 45)
                {
                    var d = Quaternion.Euler(0f, b, 0f) * Vector3.forward; var eye = floor.point + Vector3.up * 1.62f; if (!Physics.Raycast(eye, d, out var hit, 12f, 1) || hit.distance < 2.2f || Brassfall.World.Surface.Of(hit.collider) != kind || Mathf.Abs(hit.normal.y) > 0.1f || !Physics.Raycast(eye + Vector3.down * 0.5f, d, out var low, 12f, 1) || Mathf.Abs(low.distance - hit.distance) > 0.3f || !hit.collider.GetComponentInParent<Renderer>() && !hit.collider.GetComponentInChildren<Renderer>()) continue;
                    var stand = hit.point + hit.normal * 2f; if (!Physics.Raycast(stand, Vector3.down, out var under, 2.2f, 1) || !UnityEngine.AI.NavMesh.SamplePosition(under.point, out _, 0.5f, -1) || Physics.CheckCapsule(under.point + Vector3.up * 0.5f, under.point + Vector3.up * 1.6f, 0.4f, 1)) continue; at = under.point; var n = -hit.normal; turn = Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg; return true;
                }
            }
            at = default; turn = 0f; return false;
        }
    }
}
