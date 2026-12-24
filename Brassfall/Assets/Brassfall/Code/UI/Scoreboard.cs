using System.Linq;
using Brassfall.Core;
using Brassfall.Modes;
using TMPro;
using UnityEngine;

namespace Brassfall.UI
{
    /// <summary>Both teams, sorted by kills. Also used on the results screen.</summary>
    public sealed class Scoreboard : MonoBehaviour
    {
        public Match Match; readonly TextMeshProUGUI[,,] cells = new TextMeshProUGUI[2, 9, 5]; readonly TextMeshProUGUI[] totals = new TextMeshProUGUI[2], names = new TextMeshProUGUI[2]; float wait;
        static readonly float[] xs = { 20f, 330f, 420f, 510f, 600f }; static readonly float[] widths = { 300f, 80f, 80f, 80f, 100f };

        public void Build()
        {
            for (int t = 0; t < 2; t++)
            {
                var p = Kit.Box(transform, "Team", new Vector2(0.5f, 0.5f), new Vector2(t == 0 ? -374f : 374f, 0f), new Vector2(728f, 560f)); Kit.Paint(p, Kit.Ink); names[t] = Kit.Label(p, "Name", new Vector2(0f, 1f), new Vector2(20f, -14f), new Vector2(480f, 50f), Match != null && Match.Config.Solo ? t == 0 ? L.T("Lone Wolf") : "" : Match != null && Match.Config.Infects ? L.T(t == 0 ? "Survivors" : "Crusted") : Kit.Teams[t], 36f, Kit.Side(t), TextAlignmentOptions.Left, true); totals[t] = Kit.Label(p, "Score", Vector2.one, new Vector2(-24f, -12f), new Vector2(160f, 54f), "0", 46f, Kit.Side(t), TextAlignmentOptions.Right, true);
                for (int r = 0; r < 9; r++) { var row = Kit.Box(p, "Row", new Vector2(0f, 1f), new Vector2(0f, -76f - r * 52f), new Vector2(728f, 48f)); if (r > 0) Kit.Paint(row, new Color(1f, 1f, 1f, r % 2 == 0 ? 0.03f : 0.07f)); for (int c = 0; c < 5; c++) cells[t, r, c] = Kit.Label(row, "Cell", new Vector2(0f, 0.5f), new Vector2(xs[c], 0f), new Vector2(widths[c], 40f), r == 0 ? c switch { 0 => L.T("PLAYER"), 1 => L.T("KILLS"), 2 => L.T("DEATHS"), 3 => L.T("ASSISTS"), _ => L.T("MONEY") } : "", r == 0 ? 15f : 23f, r == 0 ? Kit.Dim : Kit.Paper, c == 0 ? TextAlignmentOptions.Left : TextAlignmentOptions.Center, r > 0); }
            }
        }
        void OnEnable() { wait = 0f; }
        void Update()
        {
            wait -= Time.unscaledDeltaTime; if (wait > 0f || Match == null || !Match.Running) return; wait = 0.25f; var rules = Match.Rules;
            for (int t = 0; t < 2; t++)
            {
                bool solo = Match.Config.Solo; names[t].text = solo ? t == 0 ? L.T("Lone Wolf") : "" : Match.Config.Infects ? L.T(t == 0 ? "Survivors" : "Crusted") : Kit.Teams[t]; totals[t].text = solo ? "" : rules.Score[t].ToString(); var list = rules.Cards.Where(c => solo || c.Team == t).OrderByDescending(c => c.Kills).ThenBy(c => c.Deaths).Skip(solo ? t * 8 : 0).Take(8).ToArray(); /* sixteen can be on one side in Outbreak: the best eight are shown */
                for (int r = 0; r < 8; r++) { bool on = r < list.Length; for (int c = 0; c < 5; c++) { var x = cells[t, r + 1, c]; if (!on) { x.text = ""; continue; } var p = list[r]; var f = Match.All[p.Id]; bool secret = Match.Me != null && Match.Me.Team != t || !Match.Config.Money; x.text = c switch { 0 => f == Match.Me ? L.T("You") : f.DisplayName, 1 => p.Kills.ToString(), 2 => p.Deaths.ToString(), 3 => p.Assists.ToString(), _ => secret ? "" : "$" + p.Money }; x.color = f == Match.Me ? Kit.Brass : p.Alive ? Kit.Paper : new Color(1f, 1f, 1f, 0.35f); } }
            }
        }
    }
}
