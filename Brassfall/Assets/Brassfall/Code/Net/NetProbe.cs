using System;
using System.Linq;
using Brassfall.AI;
using Brassfall.Modes;
using Brassfall.Sim;
using UnityEngine;

namespace Brassfall.Net
{
    /// <summary>For tests: a bot brain sits at the keyboard of a real host or guest, so two builds can play each other with nobody there. Logs what each side saw.</summary>
    public sealed class NetProbe : MonoBehaviour
    {
        public static bool Wanted => Array.IndexOf(Environment.GetCommandLineArgs(), "-bfProbe") >= 0;
        Match match; BotBrain brain; float peakIn, peakOut, sumIn, wait = 5f; int seconds, mine, hits; int beat; bool done; float cheat;
        public static void Drive(Match m) { if (Wanted) new GameObject("NetProbe").AddComponent<NetProbe>().match = m; }

        void Start()
        {
            var args = Environment.GetCommandLineArgs(); int c = Array.IndexOf(args, "-bfCheat"); cheat = c >= 0 ? float.Parse(args[c + 1], System.Globalization.CultureInfo.InvariantCulture) : 0f; Application.runInBackground = true; Application.targetFrameRate = 60; brain = new BotBrain(match.Me, match, BotLevel.Veteran, match.Me.Id + 77);
            match.Spawned += f => { if (f == match.Me) brain.Reset(); }; match.Killed += (k, v, _, _) => { if (k == match.Me && v != k) mine++; }; match.Hurt += (f, h, _) => { if (h.Attacker == match.Me.Id && f != match.Me) hits++; }; match.Noise += (at, r, id, _) => { if (id >= 0 && match.TeamOf(id) != match.Me.Team) brain.Senses.Hear(at, r, id); };
            match.Player.Script = () => { var i = match.Me.Alive ? brain.Think(Mathf.Clamp(Time.deltaTime, 0.001f, 0.05f)) : default; if (cheat > 0f) { match.Player.Config.Sprint = 6.2f * cheat; match.Player.Config.Run = 4.4f * cheat; match.Me.Shooter.State.Ammo = 30; match.Rules.Cards[match.Me.Id].Money = 14000; } return i; };
            void Shop() { match.Order(0, Wire.IndexOf("corvane_ar1")); match.Order(1, 0); match.Order(1, 0); match.Order(2, 0); } match.Rules.RoundBegan += Shop; Shop();
        }

        void Update()
        {
            wait -= Time.unscaledDeltaTime; if (wait <= 0f) { wait = 1f; var s = NetSession.Get; if (s.KbpsIn > 0) { peakIn = Mathf.Max(peakIn, s.KbpsIn); peakOut = Mathf.Max(peakOut, s.KbpsOut); sumIn += s.KbpsIn; seconds++; } if (++beat % 10 == 0) Debug.Log("NET beat " + Report()); }
            if (done || match.Rules.Phase != MatchPhase.Finished) return; done = true; StartCoroutine(Tell());
        }
        System.Collections.IEnumerator Tell()
        {
            yield return new WaitForSecondsRealtime(1.5f); Debug.Log("NET_OK " + Report()); yield return new WaitForSecondsRealtime(NetSession.Get.Client == null ? 3f : 0.5f); Application.Quit();
        }
        string Report()
        {
            var s = NetSession.Get; var c = match.Rules.Cards[match.Me.Id]; var n = s.Client; string net = n == null ? $"guests={s.Host.Guests.Count} faults={s.Host.Guests.Sum(g => g.Faults)}" : $"rtt={n.Link.Rtt * 1000:F0}ms fixes={n.Corrections} worst={n.WorstError:F2}m gunfixes={n.GunFixes} snapshots={n.Snapshots}";
            return $"role={s.Now} score={(match.Config.Solo ? string.Join(",", match.Rules.Score) : match.Rules.Score[0] + ":" + match.Rules.Score[1])} flags={string.Join("/", match.Rules.FlagBy)} winner={match.Rules.Winner} clock={match.Rules.Clock:F0} kills={match.Rules.Cards.Sum(x => x.Kills)} mine={mine} card={c.Kills}/{c.Deaths} hits={hits} in={sumIn / Mathf.Max(1, seconds):F0}kbps peak={peakIn:F0} out={peakOut:F0} chat={s.Chat.Count} {net}";
        }
    }
}
