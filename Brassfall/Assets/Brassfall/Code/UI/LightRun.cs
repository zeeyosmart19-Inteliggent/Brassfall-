using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Brassfall.Characters;
using Brassfall.Sim;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Brassfall.UI
{
    /// <summary>"-bfLight folder" looks at the open map from many places and says how much of each view is washed out by light. Then it watches a fight through the eyes of the bots and counts how long they are blinded.</summary>
    [DefaultExecutionOrder(32000)]
    public sealed class LightRun : MonoBehaviour
    {
        string dir, map; Transform eye; Vector3 at0; Quaternion look0; readonly List<(float white, string name, byte[] jpg)> worst = new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin() { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-bfLight"); if (i < 0 || i + 1 >= a.Length) return; var g = new GameObject("LightRun"); DontDestroyOnLoad(g); g.AddComponent<LightRun>().dir = a[i + 1]; }

        /// <summary>The game moves its camera every picture, so ours is put in place after it.</summary>
        void LateUpdate() { if (eye != null) eye.SetPositionAndRotation(at0, look0); }
        void Put(Vector3 at, Quaternion look) { at0 = at; look0 = look; eye.SetPositionAndRotation(at, look); }

        /// <summary>Share of the picture that is as good as white, and its mean brightness.</summary>
        IEnumerator Measure(string name, Action<float, float> done)
        {
            yield return new WaitForEndOfFrame(); var t = ScreenCapture.CaptureScreenshotAsTexture(); float white = 0f, sum = 0f; int n = 0;
            for (int y = 0; y < 54; y++) for (int x = 0; x < 96; x++) { var p = t.GetPixel(x * t.width / 96, y * t.height / 54); float high = p.maxColorComponent; if (high > 0.97f && p.grayscale > 0.8f) white++; sum += p.grayscale; n++; }
            white /= n; worst.Add((white, name, t.EncodeToJPG(85))); Destroy(t); done(white, sum / n);
        }

        /// <summary>Fires the own gun in the open and under a roof and sets off a grenade there. Every picture counts, for a flash is over in two of them.</summary>
        IEnumerator Shots(GameUi ui, Modes.Match match, FirstPerson first, ViewModel[] hands, List<Vector3> spots)
        {
            eye = null; first.enabled = true; foreach (var v in hands) v.gameObject.SetActive(true); Buttons press = 0; float yaw = 0f; ui.Player.Script = () => new PlayerInput { Yaw = yaw, Buttons = press }; var effects = FindAnyObjectByType<CombatEffects>(); bool Roof(Vector3 p) => Physics.Raycast(p, Vector3.up, 30f, 1);
            // Places under a roof, looked for on purpose: a handful of random spots seldom includes one.
            List<Vector3> Rooms()
            {
                var random = new System.Random(11); var rooms = new List<Vector3>();
                for (int i = 0; i < 40000 && rooms.Count < 2; i++) { var at = new Vector3((float)random.NextDouble() * 88f - 44f, 2.4f, (float)random.NextDouble() * 48f - 24f); if (!Physics.Raycast(at, Vector3.down, out var floor, 3f, 1) || floor.normal.y < 0.9f) continue; var head = floor.point + Vector3.up * 1.62f; if (!Physics.Raycast(head, Vector3.up, 6f, 1) || Physics.CheckSphere(head, 0.45f, 1) || Physics.CheckCapsule(floor.point + Vector3.up * 0.5f, head, 0.3f, 1) || rooms.Any(r => (r - head).sqrMagnitude < 60f)) continue; rooms.Add(head); }
                Debug.Log($"LIGHT_ROOMS {map} {rooms.Count}"); return rooms;
            }
            int visit = 0; foreach (bool roof in new[] { true, false })
            {
                foreach (var s in roof ? Rooms() : spots.Where(p => !Roof(p)).Take(2).ToList())
                {
                    float far = 0f; for (int a = 0; a < 360; a += 30) { float d = Physics.SphereCast(s, 0.3f, Quaternion.Euler(0f, a, 0f) * Vector3.forward, out var h, 40f, 1) ? h.distance : 40f; if (d > far) { far = d; yaw = a; } }
                    if (!match.Me.Alive) { Debug.Log("LIGHT_SHOTS dead"); yield break; } ui.Player.Place(s - Vector3.up * 1.62f, yaw); yield return new WaitForSeconds(1.2f); Time.captureDeltaTime = 1f / 60f; float before = 0f, peak = 0f, sum = 0f; int n = 0; string tag = (roof ? "indoors" : "outside") + (++visit); yield return Measure("before_" + tag, (a, b) => before = a);
                    press = Buttons.Fire; for (int i = 0; i < 24; i++) yield return Measure($"shot_{tag}_{i:00}", (a, b) => { peak = Mathf.Max(peak, a); sum += b; n++; }); press = 0; Debug.Log($"LIGHT_SHOTS {map} {tag} white before {before * 100f:0.0}% worst while firing {peak * 100f:0.0}% mean {sum / n:0.00} room {far:0} m"); yield return new WaitForSeconds(0.5f);
                    peak = 0f; effects.Explosion(s + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * Mathf.Min(7f, far * 0.7f) - Vector3.up * 1.5f, 1f); int over = 0; for (int i = 0; i < 24; i++) yield return Measure($"blast_{tag}_{i:00}", (a, b) => { peak = Mathf.Max(peak, a); if (a > 0.3f) over++; }); Debug.Log($"LIGHT_BLAST {map} {tag} worst {peak * 100f:0.0}% pictures over a third white {over}"); Time.captureDeltaTime = 0f;
                }
            }
        }

        IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(3f); var ui = FindAnyObjectByType<GameUi>(); map = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name; ui.Play(GameMode.Crossfire, 5); var match = ui.Match; match.Me.Puppet = true; ui.Player.Script = () => new PlayerInput(); yield return new WaitForSeconds(1f);
            var first = FindAnyObjectByType<FirstPerson>(); first.enabled = false; var hands = FindObjectsByType<ViewModel>(); foreach (var v in hands) v.gameObject.SetActive(false); foreach (var c in FindObjectsByType<Canvas>()) c.enabled = false; eye = Camera.main.transform; at0 = eye.position; look0 = eye.rotation;
            float Knob(string n, float d) { var args = Environment.GetCommandLineArgs(); int k = Array.IndexOf(args, n); return k >= 0 ? float.Parse(args[k + 1], System.Globalization.CultureInfo.InvariantCulture) : d; }
            float outside = Knob("-bfLamp", 1f), inside = Knob("-bfLampIn", 1f), range = Knob("-bfAdapt", 1f), speed = Knob("-bfSpeed", 0f), bloomy = Knob("-bfBloom", 1f); if (Knob("-bfOld", 0f) > 0f) CombatEffects.Peak = 1e6f; int open = 0; var lamps = FindObjectsByType<Light>().Where(l => l.name.Contains("Lamp")).ToList();
            foreach (var l in lamps) if (!Physics.Raycast(l.transform.position + Vector3.up * 0.6f, Vector3.up, 40f, 1)) { open++; l.intensity *= outside; } else l.intensity *= inside;
            foreach (var v in FindObjectsByType<Volume>()) if (v.isGlobal && v.profile != null) { if (v.profile.TryGet(out Exposure e)) { float top = e.limitMax.value - 0.4f; e.limitMin.Override(top - (top - e.limitMin.value) * range); if (speed > 0f) e.adaptationSpeedDarkToLight.Override(speed); } if (v.profile.TryGet(out Bloom b)) b.intensity.Override(b.intensity.value * bloomy); }
            Debug.Log($"LIGHT_LAMPS {map} {lamps.Count}, in the open {open}, strongest {lamps.Select(l => l.intensity).DefaultIfEmpty().Max():0}, flash limit {CombatEffects.Peak}");
            var random = new System.Random(5); var spots = new List<Vector3>();
            for (int i = 0; i < 6000 && spots.Count < 10; i++) { var at = new Vector3((float)random.NextDouble() * 88f - 44f, 5f + (float)random.NextDouble() * 5f, (float)random.NextDouble() * 48f - 24f); if (!Physics.Raycast(at, Vector3.down, out var hit, 14f, 1) || hit.normal.y < 0.9f || hit.point.y > 3.2f) continue; var head = hit.point + Vector3.up * 1.62f; if (Physics.CheckSphere(head, 0.45f, 1) || Physics.CheckCapsule(hit.point + Vector3.up * 0.5f, head, 0.3f, 1) || spots.Any(s => (s - head).sqrMagnitude < 90f)) continue; spots.Add(head); }
            float total = 0f; int count = 0, bad = 0;
            foreach (var s in spots)
            {
                float turn = random.Next(360); for (int k = 0; k < 3; k++) { Put(s, Quaternion.Euler(2f, turn + k * 120f, 0f)); yield return new WaitForSeconds(0.12f); float quick = 0f, white = 0f, mean = 0f; yield return Measure($"{count:00}_turned", (a, b) => quick = a); yield return new WaitForSeconds(0.75f); yield return Measure($"{count:00}_still", (a, b) => { white = a; mean = b; }); total += white; if (white > 0.08f || quick > 0.12f) bad++; Debug.Log($"LIGHT {map} {count:00} at {s} yaw {(turn + k * 120f) % 360f:0} white {white * 100f:0.0}% just turned {quick * 100f:0.0}% mean {mean:0.00}"); count++; }
            }
            // Then every lamp from a few steps away: a fight only finds the bad ones by chance.
            var seenLamps = new List<Vector3>(); int glaring = 0, looked = 0;
            foreach (var l in lamps.OrderByDescending(x => x.intensity))
            {
                var at = l.transform.position; if (seenLamps.Count >= 30 || seenLamps.Any(q => (q - at).sqrMagnitude < 16f)) continue;
                for (int a = 0; a < 16; a++)
                {
                    var side = at + Quaternion.Euler(0f, a * 112.5f, 0f) * Vector3.forward * 5f; if (!Physics.Raycast(side, Vector3.down, out var floor, 9f, 1) || floor.normal.y < 0.9f) continue; var head = floor.point + Vector3.up * 1.62f; if (Physics.CheckSphere(head, 0.3f, 1) || Physics.Linecast(head, at + (head - at).normalized * 0.35f, 1)) continue;
                    seenLamps.Add(at); Put(head, Quaternion.LookRotation(at - head)); yield return new WaitForSeconds(0.9f); float white = 0f; yield return Measure($"lamp{looked:00}", (w, m) => white = w); looked++; if (white > 0.08f) { glaring++; Debug.Log($"LIGHT_LAMP {map} white {white * 100f:0}% lamp {l.intensity:0} at {at} seen from {head}"); } break;
                }
            }
            Debug.Log($"LIGHT_LAMPVIEWS {map} seen {looked}, glaring {glaring}");
            Debug.Log($"LIGHT_MAP {map} views {count} washed out {bad} mean white {total / Mathf.Max(1, count) * 100f:0.0}%");
            float blind = 0f, whole = 0f, until = Time.time + 12f, next = 0f; int shot = 0, glare = 0, seen = 0;
            while (Time.time < until)
            {
                var alive = match.All.Where(f => f.Alive && f != match.Me).ToList(); foreach (var f in alive) { if (f.BlindUntil > match.Now) blind += Time.deltaTime; whole += Time.deltaTime; }
                if (alive.Count > 0) { var f = alive[(int)(Time.time / 5f) % alive.Count]; Put(f.Eye + f.Aim * Vector3.forward * 0.25f, f.Aim); if (Time.time > next) { next = Time.time + 0.4f; float w = 0f; yield return Measure($"fight{shot++:00}", (a, b) => w = a); seen++; if (w > 0.12f) glare++; } }
                yield return null;
            }
            Debug.Log($"LIGHT_FIGHT {map} pictures {seen} with glare {glare}, a fighter is blinded {blind / Mathf.Max(1f, whole) * 60f:0.0} s per minute");
            yield return Shots(ui, match, first, hands, spots); int r = 0; foreach (var w in worst.OrderByDescending(x => x.white).Take(9)) System.IO.File.WriteAllBytes($"{dir}/{map}_{r++}_{w.white * 100f:00}_{w.name}.jpg", w.jpg); Debug.Log("LIGHT_OK " + map); Application.Quit(0);
        }
    }
}
