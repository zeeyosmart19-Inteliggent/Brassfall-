using System;
using System.Collections;
using Brassfall.Characters;
using Brassfall.Modes;
using Brassfall.Sim;
using UnityEngine;

namespace Brassfall.UI
{
    /// <summary>With "-bfTour folder" a build walks through menu, shop, a fight, death, the scoreboard and the results, taking pictures, then quits.</summary>
    public sealed class TourRun : MonoBehaviour
    {
        IEnumerator Start()
        {
            var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, "-bfTour"); if (i < 0 || i + 1 >= args.Length) yield break; string dir = args[i + 1]; int shot = 0; Application.runInBackground = true; QualitySettings.vSyncCount = 0; Application.targetFrameRate = 60; var ui = GetComponent<GameUi>(); var match = ui.Match; var player = ui.Player;
            IEnumerator Take(string label) { yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot($"{dir}/{shot++:00}_{label}.png"); yield return null; }
            if (Array.IndexOf(args, "-bfClose") >= 0) { yield return new WaitForSecondsRealtime(4f); ui.Play(GameMode.Crossfire, 1); yield return new WaitForSeconds(1f); ui.Shop.Number(1); ui.Shop.Number(0); goto fight; }
            yield return new WaitForSecondsRealtime(6f); yield return Take("menu"); ui.Show(GameUi.Page.Settings); yield return new WaitForSecondsRealtime(0.4f); yield return Take("settings"); ui.Show(GameUi.Page.Menu); ui.Play(GameMode.Crossfire, 8); yield return new WaitForSeconds(1.5f); yield return Take("start");
            ui.Show(GameUi.Page.Buy); yield return new WaitForSecondsRealtime(0.3f); yield return Take("shop"); ui.Shop.Number(1); ui.Shop.Number(0); ui.Shop.Number(3); ui.Shop.Number(0); ui.Show(GameUi.Page.None);
            fight: float yaw = player.State.Yaw, pitch = 0f; Buttons press = 0; Vector2 move = default; player.Script = () => new PlayerInput { Yaw = yaw, Pitch = pitch, Buttons = press, Move = move }; yield return new WaitForSeconds(2f); yield return Take("rifle"); press = Buttons.Fire; yield return new WaitForSeconds(0.35f); yield return Take("burst"); press = Buttons.Aim; yield return new WaitForSeconds(0.7f); yield return Take("aim"); press = Buttons.Reload; yield return new WaitForSeconds(0.1f); press = 0; for (int k = 0; k < 4; k++) { yield return new WaitForSeconds(0.42f); yield return Take("reload"); }
            if (Array.IndexOf(args, "-bfClose") >= 0) { yield return Close(match, player, Take, (y, p, b) => { yaw = y; pitch = p; press = b; }); Debug.Log("TOUR_OK " + shot); yield return new WaitForSecondsRealtime(1f); Application.Quit(); yield break; }
            // Stand where the fighting is and look at the nearest enemy.
            for (int n = 0; n < 5; n++) { yield return new WaitForSeconds(4f); if (!match.Me.Alive) { yield return Take("dead"); while (!match.Me.Alive) yield return null; yield return new WaitForSeconds(0.5f); continue; } Fighter near = null; float best = 1e9f; foreach (var f in match.All) if (f.Alive && f.Team != match.Me.Team && (f.Chest - match.Me.Eye).sqrMagnitude < best) { best = (f.Chest - match.Me.Eye).sqrMagnitude; near = f; } if (near == null) continue; var d = near.Chest - match.Me.Eye; yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; pitch = -Mathf.Asin(d.normalized.y) * Mathf.Rad2Deg; move = Vector2.up; yield return new WaitForSeconds(0.3f); yield return Take("fight"); }
            move = default; ui.Board.gameObject.SetActive(true); yield return null; yield return null; match.Me.Damage(500f, new Brassfall.World.HitInfo { Weapon = WeaponCatalog.Get("corvane_ar1").Stats, Attacker = Array.Find(match.All.ToArray(), f => f.Team != match.Me.Team).Id, Direction = Vector3.forward, Point = match.Me.Chest }); yield return new WaitForSeconds(0.6f); yield return Take("killed"); yield return new WaitForSeconds(2.6f); yield return Take("watching");
            Debug.Log("TOUR_OK " + shot); yield return new WaitForSecondsRealtime(1f); Application.Quit();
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
