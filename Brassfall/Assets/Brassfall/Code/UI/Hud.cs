using System.Collections.Generic;
using Brassfall.Characters;
using Brassfall.Core;
using Brassfall.Modes;
using Brassfall.Sim;
using Brassfall.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Brassfall.UI
{
    /// <summary>Everything on screen while you play: health, ammo, score, crosshair, hits, kill feed, scope and flash.</summary>
    public sealed class Hud : MonoBehaviour
    {
        public Match Match; public MatchView View; public FirstPerson First; public Shooter Range;
        TextMeshProUGUI health, armor, ammo, reserve, gun, extras, money, clock, west, east, alive, note, hint, watching, phase; Image bar, armorBar, vignette, white, progress; RectTransform progressBox, cross, hit; readonly Image[] lines = new Image[4], hitLines = new Image[4], arrows = new Image[4]; readonly float[] arrowAge = { 9, 9, 9, 9 }; readonly Vector3[] arrowFrom = new Vector3[4]; RawImage scope; Image[] scopeSides; Image dot, dotGlow, dark;
        sealed class Line { public RectTransform Box; public TextMeshProUGUI Text; public Image Plate; public float Left; } readonly List<Line> feed = new(); float hitAge = 9f, hurt, noteLeft; bool killHit; int nextArrow, shownAmmo = -1, shownReserve = -1, shownHealth = -1, shownArmor = -1, shownMoney = -1, shownClock = -1; RectTransform lowLeft;
        static readonly Vector2 Mid = new(0.5f, 0.5f);

        public void Build()
        {
            var root = transform; vignette = Kit.Paint(Kit.Fill(root, "Hurt"), new Color(0.55f, 0.03f, 0.02f, 0f)); vignette.sprite = Kit.Vignette;
            var s = Kit.Box(root, "Scope", new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), Mid, Vector2.zero, new Vector2(1080f, 0f)); s.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth; scope = s.gameObject.AddComponent<RawImage>(); scope.texture = Kit.ScopeView(); scope.raycastTarget = false;
            scopeSides = new[] { Kit.Paint(Kit.Box(s, "Left", Vector2.zero, new Vector2(0f, 1f), new Vector2(1f, 0.5f), new Vector2(1f, 0f), new Vector2(3000f, 0f)), new Color(0.01f, 0.01f, 0.013f)), Kit.Paint(Kit.Box(s, "Right", new Vector2(1f, 0f), Vector2.one, new Vector2(0f, 0.5f), new Vector2(-1f, 0f), new Vector2(3000f, 0f)), new Color(0.01f, 0.01f, 0.013f)) }; s.gameObject.SetActive(false);

            dotGlow = Kit.Paint(Kit.Box(root, "DotGlow", Mid, Vector2.zero, new Vector2(26f, 26f)), Color.clear); dotGlow.sprite = Kit.Glow; dot = Kit.Paint(Kit.Box(root, "Dot", Mid, Vector2.zero, new Vector2(9f, 9f)), Color.clear); dot.sprite = Kit.Disc;
            cross = Kit.Box(root, "Crosshair", Mid, Vector2.zero, Vector2.zero); hit = Kit.Box(root, "Hit", Mid, Vector2.zero, Vector2.zero);
            for (int i = 0; i < 4; i++) { bool flat = i < 2; lines[i] = Kit.Paint(Kit.Box(cross, "Line", Mid, Vector2.zero, flat ? new Vector2(11f, 2.2f) : new Vector2(2.2f, 11f)), new Color(1f, 1f, 1f, 0.92f)); lines[i].gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.6f); hitLines[i] = Kit.Paint(Kit.Box(hit, "Line", Mid, Quaternion.Euler(0, 0, 45 + 90 * i) * Vector2.up * 15f, new Vector2(2.6f, 13f)), Color.white); hitLines[i].rectTransform.localRotation = Quaternion.Euler(0, 0, 45 + 90 * i); arrows[i] = Kit.Paint(Kit.Box(root, "HitFrom", Mid, Vector2.zero, new Vector2(230f, 74f)), new Color(0.95f, 0.16f, 0.09f, 0f)); arrows[i].sprite = Kit.Glow; }

            lowLeft = Kit.Box(root, "Health", Vector2.zero, new Vector2(42f, 38f), new Vector2(330f, 116f)); Kit.Paint(lowLeft, Kit.Ink); health = Kit.Label(lowLeft, "Value", Vector2.zero, new Vector2(18f, 28f), new Vector2(130f, 72f), "100", 58f, Kit.Paper, TextAlignmentOptions.BottomLeft, true); armor = Kit.Label(lowLeft, "Armor", Vector2.zero, new Vector2(156f, 32f), new Vector2(160f, 40f), "", 25f, Kit.Dim, TextAlignmentOptions.BottomLeft, true);
            bar = Meter(lowLeft, "HealthBar", new Vector2(18f, 16f), new Vector2(130f, 7f), Kit.Paper); armorBar = Meter(lowLeft, "ArmorBar", new Vector2(156f, 16f), new Vector2(156f, 7f), Kit.Brass); money = Kit.Label(root, "Money", Vector2.zero, new Vector2(44f, 164f), new Vector2(300f, 42f), "", 32f, Kit.Brass, TextAlignmentOptions.BottomLeft, true);

            var right = Kit.Box(root, "Ammo", new Vector2(1f, 0f), new Vector2(-42f, 38f), new Vector2(330f, 116f)); Kit.Paint(right, Kit.Ink); ammo = Kit.Label(right, "Loaded", new Vector2(1f, 0f), new Vector2(-116f, 22f), new Vector2(190f, 76f), "", 62f, Kit.Paper, TextAlignmentOptions.BottomRight, true); reserve = Kit.Label(right, "Reserve", new Vector2(1f, 0f), new Vector2(-18f, 30f), new Vector2(90f, 44f), "", 29f, Kit.Dim, TextAlignmentOptions.BottomLeft, true); gun = Kit.Label(right, "Gun", Vector2.one, new Vector2(-18f, -8f), new Vector2(290f, 26f), "", 19f, Kit.Dim, TextAlignmentOptions.Right); extras = Kit.Label(root, "Throwables", new Vector2(1f, 0f), new Vector2(-44f, 162f), new Vector2(560f, 34f), "", 22f, Kit.Paper, TextAlignmentOptions.BottomRight, true);

            var top = Kit.Box(root, "Score", new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(400f, 74f)); Kit.Paint(top, Kit.Ink); clock = Kit.Label(top, "Clock", Mid, new Vector2(0f, 8f), new Vector2(150f, 46f), "", 38f, Kit.Paper, TextAlignmentOptions.Center, true); phase = Kit.Label(top, "Phase", new Vector2(0.5f, 0f), new Vector2(0f, 5f), new Vector2(170f, 20f), "", 14f, Kit.Dim, TextAlignmentOptions.Center);
            west = Kit.Label(top, "West", new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(100f, 60f), "0", 44f, Kit.Side(0), TextAlignmentOptions.Center, true); east = Kit.Label(top, "East", new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(100f, 60f), "0", 44f, Kit.Side(1), TextAlignmentOptions.Center, true); alive = Kit.Label(root, "Alive", new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(400f, 28f), "", 20f, Kit.Paper, TextAlignmentOptions.Center, true);

            note = Kit.Label(root, "Note", Mid, new Vector2(0f, 190f), new Vector2(1200f, 60f), "", 42f, Kit.Paper, TextAlignmentOptions.Center, true); Shade(note); hint = Kit.Label(root, "Hint", new Vector2(0.5f, 0f), new Vector2(0f, 190f), new Vector2(1200f, 40f), "", 25f, Kit.Paper, TextAlignmentOptions.Center, true); Shade(hint); watching = Kit.Label(root, "Watching", new Vector2(0.5f, 0f), new Vector2(0f, 90f), new Vector2(900f, 44f), "", 30f, Kit.Paper, TextAlignmentOptions.Center, true); Shade(watching);
            progressBox = Kit.Box(root, "Progress", Mid, new Vector2(0f, -120f), new Vector2(360f, 14f)); progress = Meter(progressBox, "Bar", Vector2.zero, new Vector2(360f, 14f), Kit.Brass); progressBox.gameObject.SetActive(false);
            for (int i = 0; i < 6; i++) { var b = Kit.Box(root, "Feed", Vector2.one, new Vector2(-42f, -24f - i * 42f), new Vector2(560f, 36f)); var plate = Kit.Paint(b, Color.clear); var t = Kit.Text(b, "Text", "", 22f, Kit.Paper, TextAlignmentOptions.Right, true); t.margin = new Vector4(14f, 0f, 14f, 0f); feed.Add(new Line { Box = b, Text = t, Plate = plate }); Ready(t, "<color=#FFFFFF>Brannel</color>  <size=80%>[Corvane AR-1  HEAD]</size>  <color=#FFFFFF>Dunmore</color>"); } Ready(note, "Half-time. The teams trade ends. Stop them"); Ready(watching, "Watching Brannel Dunmore");
            for (int z = 0; z < 3; z++)
            {   // Holdpoints: one plate per area under the clock, and a marker floating over each area.
                areas[z] = Kit.Box(root, "Area", new Vector2(0.5f, 1f), new Vector2((z - 1) * 64f, -104f), new Vector2(54f, 40f)); Kit.Paint(areas[z], Kit.Ink); areaFill[z] = Kit.Paint(Kit.Box(areas[z], "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0f), Vector2.zero, Vector2.zero), Color.clear); areaName[z] = Kit.Label(areas[z], "Name", Mid, Vector2.zero, new Vector2(54f, 40f), "ABC"[z].ToString(), 27f, Kit.Paper, TextAlignmentOptions.Center, true);
                spots[z] = Kit.Box(root, "Spot", Vector2.zero, Vector2.zero, new Vector2(46f, 46f)); spots[z].pivot = Mid; spotBack[z] = Kit.Paint(spots[z], Kit.Ink); spotBack[z].sprite = Kit.Disc; spotName[z] = Kit.Label(spots[z], "Name", Mid, Vector2.zero, new Vector2(120f, 60f), "", 24f, Kit.Paper, TextAlignmentOptions.Center, true); areas[z].gameObject.SetActive(false); spots[z].gameObject.SetActive(false);
            }
            haul = Kit.Box(root, "Hauler", new Vector2(0.5f, 1f), new Vector2(0f, -106f), new Vector2(400f, 26f)); Kit.Paint(haul, Kit.Ink); haulBar = Meter(haul, "Way", new Vector2(6f, 6f), new Vector2(388f, 14f), Kit.Brass); haulText = Kit.Label(haul, "Text", new Vector2(0.5f, 0f), new Vector2(0f, -34f), new Vector2(500f, 28f), "", 20f, Kit.Paper, TextAlignmentOptions.Center, true); Shade(haulText); haul.gameObject.SetActive(false);
            dark = Kit.Paint(Kit.Fill(root, "Dark"), Color.clear); dark.transform.SetAsFirstSibling(); white = Kit.Paint(Kit.Fill(root, "Flash"), new Color(1f, 1f, 1f, 0f));
        }

        readonly RectTransform[] areas = new RectTransform[3], spots = new RectTransform[3]; readonly Image[] areaFill = new Image[3], spotBack = new Image[3]; readonly TextMeshProUGUI[] areaName = new TextMeshProUGUI[3], spotName = new TextMeshProUGUI[3];
        void ShowAreas(MatchRules r, Fighter shown)
        {
            if (Match.Config.Mode is GameMode.Colours or GameMode.Convoy or GameMode.Recovery) return; bool on = Match.Config.Mode == GameMode.Holdpoints && Match.Zones.Count > 2; var cam = on ? Camera.main != null ? Camera.main : Camera.allCamerasCount > 0 ? Camera.allCameras[0] : null : null; var size = ((RectTransform)transform).rect.size;
            for (int z = 0; z < 3; z++)
            {
                if (areas[z].gameObject.activeSelf != on) areas[z].gameObject.SetActive(on); if (!on) { if (spots[z].gameObject.activeSelf) spots[z].gameObject.SetActive(false); continue; }
                float turned = r.Turned[z]; int owner = r.Owner[z]; var side = Kit.Team(turned < 0f ? 0 : 1); areaFill[z].color = new Color(side.r, side.g, side.b, owner >= 0 ? 0.85f : 0.5f); areaFill[z].rectTransform.anchorMax = new Vector2(1f, Mathf.Abs(turned));
                var at = Match.Zones[z].transform.position + Vector3.up * 2.6f; var v = cam != null ? cam.WorldToViewportPoint(at) : -Vector3.one; float far = shown != null ? Vector3.Distance(shown.State.Position, Match.Zones[z].transform.position) : 99f; bool see = v.z > 1f && v.x is > 0.02f and < 0.98f && v.y is > 0.05f and < 0.95f && far > Match.Zones[z].Radius; if (spots[z].gameObject.activeSelf != see) spots[z].gameObject.SetActive(see); if (!see) continue;
                spots[z].anchoredPosition = new Vector2(v.x * size.x, v.y * size.y); var back = owner >= 0 ? Kit.Team(owner) : Kit.Ink; float clear = Mathf.Lerp(0.18f, 1f, Mathf.InverseLerp(30f, 110f, Vector2.Distance(spots[z].anchoredPosition, size * 0.5f))); spotBack[z].color = new Color(back.r, back.g, back.b, 0.7f * clear); spotName[z].alpha = clear; spotName[z].text = $"{(char)('A' + z)}\n<size=60%>{far:F0} m</size>";
            }
        }

        /// <summary>Two plates under the clock: full while the flag is home, half when it lies somewhere, blinking while it is carried. The markers show where to go, but never where an enemy runs with your flag.</summary>
        void ShowFlags(MatchRules r, Fighter me, Fighter shown)
        {
            var cam = Camera.main != null ? Camera.main : Camera.allCamerasCount > 0 ? Camera.allCameras[0] : null; var size = ((RectTransform)transform).rect.size; int own = me != null ? me.Team : 0;
            for (int t = 0; t < 2; t++)
            {
                int plate = t * 2; if (!areas[plate].gameObject.activeSelf) areas[plate].gameObject.SetActive(true); bool home = r.FlagHome[t]; int by = r.FlagBy[t]; var c = Kit.Side(t); areaFill[plate].color = new Color(c.r, c.g, c.b, home ? 0.85f : by >= 0 ? 0.55f + 0.12f * Mathf.Sin(Time.unscaledTime * 3f) : 0.6f); areaFill[plate].rectTransform.anchorMax = new Vector2(1f, home || by >= 0 ? 1f : 0.5f); areaName[plate].text = Kit.Teams[t].Substring(0, 1);
                bool secret = by >= 0 && t == own; var at = (secret ? Match.FlagPost(t) : Match.FlagAt(t)) + Vector3.up * (home || secret ? 2.95f : 2.3f); var v = cam != null ? cam.WorldToViewportPoint(at) : -Vector3.one; float far = shown != null ? Vector3.Distance(shown.State.Position, at) : 99f; bool see = v.z > 1f && v.x is > 0.02f and < 0.98f && v.y is > 0.05f and < 0.95f && far > 4f && !(by >= 0 && shown != null && by == shown.Id); if (spots[t].gameObject.activeSelf != see) spots[t].gameObject.SetActive(see); if (!see) continue;
                spots[t].anchoredPosition = new Vector2(v.x * size.x, v.y * size.y); float clear = Mathf.Lerp(0.18f, 1f, Mathf.InverseLerp(30f, 110f, Vector2.Distance(spots[t].anchoredPosition, size * 0.5f))); spotBack[t].color = new Color(c.r, c.g, c.b, (secret ? 0.25f : 0.7f) * clear); spotName[t].alpha = clear; spotName[t].text = $"{Kit.Teams[t][0]}\n<size=60%>{far:F0} m</size>";
            }
        }
        void FlagNews(int flag, FlagEvent what, int who)
        {
            var me = Match.Me; bool own = me != null && me.Team == flag; if (what == FlagEvent.Captured) { Say(L.T(flag == 1 ? "Stillwater captured the flag" : "Ferrymen captured the flag"), 3.5f); return; }
            string s = what switch { FlagEvent.Taken => me != null && who == me.Id ? "You have the flag. Bring it home." : own ? "Your flag was taken" : "Your team has the enemy flag", FlagEvent.Dropped => own ? "Your flag was dropped" : "The enemy flag was dropped", _ => own ? "Your flag is back" : "The enemy flag is back" }; Say(L.T(s), 2.8f);
        }

        float toughest = 100f; Crust tough;
        RectTransform haul; Image haulBar; TextMeshProUGUI haulText;
        /// <summary>One marker that floats over a place, with its distance.</summary>
        void Mark(int i, Vector3 at, string sign, Color c, Fighter shown, float hideWithin)
        {
            var cam = Camera.main != null ? Camera.main : Camera.allCamerasCount > 0 ? Camera.allCameras[0] : null; var size = ((RectTransform)transform).rect.size; var v = cam != null ? cam.WorldToViewportPoint(at) : -Vector3.one; float far = shown != null ? Vector3.Distance(shown.State.Position, at) : 99f; bool see = v.z > 1f && v.x is > 0.02f and < 0.98f && v.y is > 0.05f and < 0.95f && far > hideWithin; if (spots[i].gameObject.activeSelf != see) spots[i].gameObject.SetActive(see); if (!see) return;
            spots[i].anchoredPosition = new Vector2(v.x * size.x, v.y * size.y); float clear = Mathf.Lerp(0.18f, 1f, Mathf.InverseLerp(30f, 110f, Vector2.Distance(spots[i].anchoredPosition, size * 0.5f))); spotBack[i].color = new Color(c.r, c.g, c.b, 0.7f * clear); spotName[i].alpha = clear; spotName[i].text = $" \n<size=60%>{far:F0} m</size>"; Draw(i, sign, clear);
        }
        /// <summary>The signs are drawn, because the letters of the game have no such shapes: a diamond, a square or a dot.</summary>
        void Draw(int i, string sign, float clear)
        {
            var g = signs[i]; if (g == null) { var box = Kit.Box(spots[i], "Sign", new Vector2(0.5f, 0.5f), new Vector2(0f, 9f), new Vector2(17f, 17f)); box.pivot = new Vector2(0.5f, 0.5f); box.anchoredPosition = new Vector2(0f, 9f); g = signs[i] = Kit.Paint(box, Kit.Paper); g.raycastTarget = false; }
            g.enabled = sign.Length > 0; g.sprite = sign == "dot" ? Kit.Disc : null; g.rectTransform.localRotation = Quaternion.Euler(0f, 0f, sign == "diamond" ? 45f : 0f); var p = Kit.Paper; g.color = new Color(p.r, p.g, p.b, clear);
        }
        readonly Image[] signs = new Image[8];
        void Unmark(int i) { if (signs[i] != null) signs[i].enabled = false; if (spots[i].gameObject.activeSelf) spots[i].gameObject.SetActive(false); }
        void ShowHaul(MatchRules r, Fighter shown)
        {
            if (!haul.gameObject.activeSelf) haul.gameObject.SetActive(true); var c = Kit.Team(r.Attackers); Level(haulBar, r.Progress); haulBar.color = r.Blocked ? Kit.Warn : c; float left = Match.RouteLength * (1f - r.Progress); string say = $"{left:F0} m   " + L.T(r.Blocked ? "CONTESTED" : r.Rolling > 0 ? "ROLLING" : r.Rolling < 0 ? "ROLLING BACK" : "STANDING STILL"); if (haulText.text != say) haulText.text = say; Mark(0, Match.HaulNow + Vector3.up * 2.4f, "diamond", c, shown, 6f); Mark(1, Match.HaulAt(1f, out _) + Vector3.up * 2f, "dot", c, shown, 6f);
        }
        void ShowCrate(MatchRules r, Fighter me, Fighter shown)
        {
            int own = me != null ? me.Team : 0; bool mine = shown != null && r.CrateBy == shown.Id; if (r.CrateOut && !mine) Mark(0, Match.CrateAt + Vector3.up * (r.CrateBy >= 0 ? 2.3f : 1.3f), "square", r.CrateBy >= 0 ? Kit.Team(Match.All[r.CrateBy].Team) : Kit.Brass, shown, 3f); else Unmark(0); if (r.CrateBy >= 0 && Match.All[r.CrateBy].Team == own) Mark(1, Match.FlagPost(own) + Vector3.up * 2f, "dot", Kit.Team(own), shown, 2f); else Unmark(1);
        }
        void CrateNews(FlagEvent what, int who)
        {
            var me = Match.Me; bool ours = me != null && who >= 0 && Match.All[who].Team == me.Team; string s = what switch { FlagEvent.Taken => me != null && who == me.Id ? "You have the crate. Carry it to your post." : ours ? "Your team has the crate" : "The enemy has the crate", FlagEvent.Dropped => "The crate was dropped", FlagEvent.Captured => ours ? "Your team brought the crate home" : "The enemy brought the crate home", _ => "A crate has been found" }; Say(L.T(s), 2.8f);
        }
        static string KindName(Crust k) => L.T(k switch { Crust.Brute => "Brute", Crust.Spitter => "Spitter", Crust.Burster => "Burster", Crust.Howler => "Howler", _ => "Runner" });
        static string KindTip(Crust k) => L.T(k switch { Crust.Brute => "Slow and hard to kill. Your fists throw people back.", Crust.Spitter => "You spit salt from afar.", Crust.Burster => "Get close and burst.", Crust.Howler => "Your howl shows the others where people hide.", _ => "Fast. Tear them down with your claws." });
        void Turned(int who) { var f = Match.All[who]; if (f == Match.Me) Say(L.T("You have turned") + ".  " + KindName(Match.Rules.Cards[who].Crust), 3.5f); else Say(f.DisplayName + "  " + L.T("has turned"), 2.2f); }

        static string Seconds(float t) => t.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " s";
        void ShowDrill(Drill d, Fighter shown)
        {
            if (d.Next is { } at) Mark(0, at + Vector3.up * 2f, "", Kit.Brass, shown, 1.5f); else Unmark(0); clock.color = Kit.Paper; clock.text = Seconds(d.Going ? d.Time : d.Last); shownClock = -1; phase.text = d.Best > 0f ? L.T("BEST") + " " + Seconds(d.Best) : ""; west.text = d.Down.ToString(); east.text = d.Count.ToString(); alive.text = "";
        }
        static string LessonText(Drill d)
        {
            if (d.Going) return d.Time < 4f ? L.T("Knock down every plate as fast as you can") : ""; string K(Act a) => KeysPage.Name(a); if (d.Now == Drill.Lesson.Done) return (d.Last > 0f ? L.T(d.Record ? "New best time" : "Finished") + "   " + Seconds(d.Last) + "      " : "") + string.Format(L.T("Press {0} to start the course"), K(Act.Use));
            return d.Now switch { Drill.Lesson.Walk => string.Format(L.T("Walk with {0}"), K(Act.Forward) + " " + K(Act.Left) + " " + K(Act.Backward) + " " + K(Act.Right)), Drill.Lesson.Sprint => string.Format(L.T("Hold {0} to sprint"), K(Act.Sprint)), Drill.Lesson.Jump => string.Format(L.T("Jump with {0}"), K(Act.Jump)), Drill.Lesson.Crouch => string.Format(L.T("Crouch with {0}"), K(Act.Crouch)), Drill.Lesson.Shoot => string.Format(L.T("Shoot the plate with {0}"), K(Act.Fire)), Drill.Lesson.Aim => string.Format(L.T("Hold {0} to aim and hit it again"), K(Act.Aim)), Drill.Lesson.Reload => string.Format(L.T("Reload with {0}"), K(Act.Reload)), _ => string.Format(L.T("Throw a grenade with {0}"), K(Act.Frag)) };
        }

        static void Shade(TextMeshProUGUI t) { var m = t.fontMaterial; m.EnableKeyword("UNDERLAY_ON"); m.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.75f)); m.SetFloat("_UnderlayOffsetX", 0.4f); m.SetFloat("_UnderlayOffsetY", -0.4f); m.SetFloat("_UnderlaySoftness", 0.25f); }
        static Image Meter(Transform parent, string name, Vector2 at, Vector2 size, Color c) { var back = Kit.Box(parent, name, Vector2.zero, at, size); Kit.Paint(back, new Color(1f, 1f, 1f, 0.14f)); var f = Kit.Box(back, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero); return Kit.Paint(f, c); }
        static void Level(Image i, float k) => i.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(k), 1f);

        public void Hook()
        {
            Kit.Solo = Match.Config.Solo ? Match.Me != null ? Match.Me.Team : 0 : -1; Match.Rules.FlagMoved += FlagNews; Match.Rules.CrateChanged += CrateNews; Match.Rules.Infected += Turned; if (Match.Config.Mode != GameMode.Convoy) haul.gameObject.SetActive(false); if (Match.Config.Mode is not (GameMode.Convoy or GameMode.Recovery or GameMode.Colours or GameMode.Holdpoints)) for (int i = 0; i < 3; i++) Unmark(i);
            Match.Hurt += (f, h, d) =>
            {
                var me = Match.Me; if (me == null) return; if (h.Attacker == me.Id && f != me) { hitAge = 0f; killHit = f.Health <= 0.01f; }
                if (f != me) return; hurt = Mathf.Min(1f, hurt + d / 55f); if (h.Attacker < 0 || h.Attacker == me.Id) return; arrowFrom[nextArrow] = Match.All[h.Attacker].State.Position; arrowAge[nextArrow] = 0f; nextArrow = (nextArrow + 1) % 4;
            };
            Match.Killed += (k, v, w, head) => Feed(k, v, w, head); Match.Rules.RoundBegan += Began; Match.Rules.RoundLive += () => Say(Match.Config.Mode == GameMode.BreachCharge && Match.Me != null ? L.T(Match.Me.Team == Match.Rules.Attackers ? "Plant the charge at a marked site" : "Stop them from planting the charge") : L.T(Match.Config.Waves ? "They are coming" : Match.Config.Infects ? "Somebody is turning. Stay together." : Match.Config.Mode == GameMode.Convoy ? Match.Me != null && Match.Me.Team == Match.Rules.Attackers ? "Stay at the hauler to push it" : "Stop the hauler" : Match.Config.Mode == GameMode.Recovery ? "Find the crate" : Match.Config.Mode == GameMode.Colours ? "Take their flag and bring it to yours" : "Go!"), 2.6f);
            Match.Rules.Climbed += id => { if (Match.Me != null && id == Match.Me.Id) Say(L.T("Next gun") + "   " + WeaponCatalog.Get(MatchRules.Ladder[MatchRules.Rung(Match.Rules.Cards[id])]).Name, 1.8f); };
            Match.Rules.AreaTaken += (z, team) => { if (team >= 0) Say((char)('A' + z) + "   " + L.T(team == 0 ? "Stillwater hold the area" : "Ferrymen hold the area"), 2.2f); };
            Match.Rules.ChargePlanted += () => Say(L.T("The charge is planted") + "  " + Match.Rules.Site, 3f); Match.Rules.RoundEnded += (w, how) => Say(w < 0 ? L.T("Round drawn") : Match.Config.Infects ? L.T(w == 0 ? "The survivors made it" : "Nobody is left") : how == RoundEnd.Delivered ? L.T("The hauler has arrived") : Match.Config.Mode == GameMode.Convoy ? L.T("The hauler was stopped") : L.T(w == 0 ? "Stillwater win the round" : "Ferrymen win the round"), 4.5f);
        }
        TextMeshProUGUI bank; static MatchRules paidFor;
        /// <summary>Every finished match pays $100 to $500, more for more eliminations. The panel at the top shows the saved total.</summary>
        void Bank(MatchRules r, Fighter me)
        {
            if (bank == null) bank = BankPanel(transform, Vector2.up, new Vector2(24f, -24f));
            if (r.Phase == MatchPhase.Finished && me != null && paidFor != r && !Match.Config.Practice) { paidFor = r; int pay = Mathf.Min(500, 100 + 40 * r.Cards[me.Id].Kills); GameOptions.Bank += pay; PlayerPrefs.Save(); Say("+$" + pay, 5f); }
            string now = "BANK  $" + GameOptions.Bank; if (bank.text != now) bank.text = now;
        }
        public static TextMeshProUGUI BankPanel(Transform root, Vector2 corner, Vector2 at)
        {
            var box = Kit.Box(root, "Bank", corner, at, new Vector2(260f, 52f)); Kit.Paint(box, Kit.Ink); return Kit.Label(box, "Total", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(244f, 44f), "BANK  $" + GameOptions.Bank, 28f, Kit.Brass, TextAlignmentOptions.Center, true);
        }
        TextMeshProUGUI places;
        /// <summary>The five places above the ammunition, the drawn one lit.</summary>
        void ShowPlaces(Fighter shown)
        {
            if (places == null) { var box = Kit.Box(transform, "Places", new Vector2(1f, 0f), new Vector2(-42f, 162f), new Vector2(330f, 150f)); Kit.Paint(box, Kit.Ink); places = Kit.Label(box, "List", new Vector2(0.5f, 0f), Vector2.zero, new Vector2(330f, 150f), "", 20f, Kit.Paper, TextAlignmentOptions.BottomRight); }
            var text = ""; if (shown != null && !BuyMenu.Showing) for (int i = 0; i < WeaponInfo.Places; i++) { var w = shown.Shooter.Slot(i); string line = (w != null ? w.Name : "-") + "  " + (i + 1); text += (i > 0 ? "\n" : "") + (w != null && shown.Shooter.Active == i ? "<color=#E3A84A>" + line + "</color>" : "<alpha=#88>" + line + "<alpha=#FF>"); }
            if (places.text != text) places.text = text;
        }
        void Began()
        {
            hurt = 0f; var r = Match.Rules; if (Match.Config.Mode == GameMode.Convoy && r.Swapped) { Say(L.T("Half-time. The teams trade ends."), 4f); return; } if (!Match.Config.Rounds && !Match.Config.Infects) return; bool half = !Match.Config.Infects && r.Swapped && r.Round == Match.Config.SwapAfter + 1;
            Say(half ? L.T("Half-time. The teams trade ends.") : L.T("Round") + " " + r.Round, half ? 5f : 2.5f);
        }
        /// <summary>Lays a text out once while loading, so that its first real use in a fight costs nothing.</summary>
        static void Ready(TextMeshProUGUI t, string sample) { string was = t.text; t.text = sample; t.GetPreferredValues(sample, 2000f, 36f); t.ForceMeshUpdate(true, true); t.text = was; }
        public void Say(string text, float seconds) { note.text = text; noteLeft = seconds; }

        void Feed(Fighter killer, Fighter victim, WeaponInfo w, bool head)
        {
            string Name(Fighter f) => $"<color=#{ColorUtility.ToHtmlStringRGB(Kit.Team(f.Team))}>{(f == Match.Me ? L.T("You") : f.DisplayName)}</color>"; var last = feed[^1]; feed.RemoveAt(feed.Count - 1); feed.Insert(0, last); last.Left = 6f;
            last.Text.text = (killer != null && killer != victim ? Name(killer) + "  " : "") + $"<size=80%>[{(w != null ? w.Name : L.T("Blast"))}{(head ? "  " + L.T("HEAD") : "")}]</size>  " + Name(victim); last.Box.sizeDelta = new Vector2(Mathf.Min(760f, last.Text.GetPreferredValues(last.Text.text, 2000f, 36f).x + 2f), 36f); for (int i = 0; i < feed.Count; i++) feed[i].Box.anchoredPosition = new Vector2(-42f, -24f - i * 42f);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime; Fighter me = Match != null && Match.Running ? Match.Me : null, shown = me != null && me.Alive ? me : View != null ? View.Watching : null; var s = shown != null ? shown.Shooter : Match == null ? Range : null; bool own = shown != null || Match == null; if (View != null) dark.color = new Color(0.004f, 0.004f, 0.006f, Match != null && Match.Running && (me == null || !me.Alive) ? View.Dark : 0f);
            lowLeft.gameObject.SetActive(shown != null); if (shown != null) { Number(health, ref shownHealth, Mathf.CeilToInt(shown.Health)); var turned = Match.Rules.Cards[shown.Id].Crust; if (turned == Crust.None) toughest = 100f; else if (shown.Health > toughest || turned != tough || !shown.Alive) { toughest = Mathf.Max(1f, shown.Health); } tough = turned; Level(bar, shown.Health / toughest); bar.color = shown.Health < 30f ? Kit.Warn : Kit.Paper; int a = turned != Crust.None ? -10 - (int)turned : Mathf.CeilToInt(shown.Armor); if (a != shownArmor) { shownArmor = a; armor.text = turned != Crust.None ? KindName(turned) : a > 0 ? L.T("ARMOR") + " " + a + (shown.Helmet ? " +" : "") : L.T("NO ARMOR"); } Level(armorBar, shown.Armor / 100f); }
            ammo.transform.parent.parent.gameObject.SetActive(s != null); if (s != null) { if (s.Info.Melee) { if (shownAmmo != -9) { shownAmmo = shownReserve = -9; ammo.text = reserve.text = ""; } } else { Number(ammo, ref shownAmmo, s.State.Ammo); Number(reserve, ref shownReserve, s.State.Reserve); } ammo.color = s.State.Ammo <= s.Weapon.Magazine / 5 ? Kit.Warn : Kit.Paper; if (gun.text != s.Info.Name) gun.text = s.Info.Name; }

            bool scoped = own && First != null && First.Scoped; if (scope.gameObject.activeSelf != scoped) scope.gameObject.SetActive(scoped);
            if (lowLeft.gameObject.activeSelf == BuyMenu.Showing) lowLeft.gameObject.SetActive(!BuyMenu.Showing); bool aim = s != null && own && !scoped && s.Aim01 < 0.85f && s.Swap01 < 0.3f; if (cross.gameObject.activeSelf != aim) cross.gameObject.SetActive(aim); if (aim) { float spread = WeaponSim.Spread(s.State, s.Weapon, s.Aim01), gap = 5f + Mathf.Tan(spread * Mathf.Deg2Rad) / Mathf.Tan(First.Camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * 540f; for (int i = 0; i < 4; i++) lines[i].rectTransform.anchoredPosition = i switch { 0 => new Vector2(-gap - 5f, 0f), 1 => new Vector2(gap + 5f, 0f), 2 => new Vector2(0f, gap + 5f), _ => new Vector2(0f, -gap - 5f) }; }
            // The lit dot of a reflex sight. It points where the gun points, and only shows inside the glass.
            float lit = 0f; if (own && First != null && First.Current != null && First.Current.Dot(First.Camera, out var view, out lit)) { var at = new Vector2((view.x - 0.5f) * ((RectTransform)transform).rect.width, (view.y - 0.5f) * ((RectTransform)transform).rect.height); dot.rectTransform.anchoredPosition = dotGlow.rectTransform.anchoredPosition = at; } dot.color = new Color(1f, 0.13f, 0.08f, lit); dotGlow.color = new Color(1f, 0.10f, 0.05f, lit * 0.35f);
            hitAge += dt; float h = 1f - Mathf.Clamp01(hitAge / 0.28f); foreach (var l in hitLines) l.color = killHit ? new Color(1f, 0.25f, 0.15f, h) : new Color(1f, 1f, 1f, h); hit.localScale = Vector3.one * (killHit ? 1.35f : 1f);
            hurt = Mathf.MoveTowards(hurt, 0f, dt * 0.55f); vignette.color = new Color(0.55f, 0.03f, 0.02f, Mathf.Max(hurt * 0.75f, me != null && me.Alive && me.Health < 30f ? 0.32f + Mathf.Sin(Time.time * 4f) * 0.06f : 0f));
            for (int i = 0; i < 4; i++) { arrowAge[i] += dt; float k = 1f - Mathf.Clamp01(arrowAge[i] / 1.4f); arrows[i].color = new Color(0.95f, 0.16f, 0.09f, k * 0.85f); if (k <= 0f || me == null) continue; var d = arrowFrom[i] - me.State.Position; float turn = Mathf.DeltaAngle(me.Input.Yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg); arrows[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, -turn); arrows[i].rectTransform.anchoredPosition = Quaternion.Euler(0f, 0f, -turn) * Vector2.up * 250f; }
            noteLeft -= dt; note.alpha = Mathf.Clamp01(noteLeft * 2f); foreach (var l in feed) { l.Left -= dt; l.Text.alpha = Mathf.Clamp01(l.Left); l.Plate.color = new Color(Kit.Ink.r, Kit.Ink.g, Kit.Ink.b, l.Text.text.Length > 0 ? 0.72f * l.Text.alpha : 0f); }
            if (Match == null || !Match.Running) { white.color = Color.clear; return; }

            var r = Match.Rules; Bank(r, me); ShowPlaces(shown); bool solo = Match.Config.Solo; int left = !solo ? 0 : me != null ? me.Team : r.Leader(), other = solo ? r.Leader(left) : 1; west.text = r.Score[left].ToString(); east.text = r.Score[other].ToString(); float time = r.Planted ? r.ChargeLeft : r.Clock; int whole = Mathf.Max(0, Mathf.CeilToInt(time)); if (whole != shownClock) { shownClock = whole; clock.text = $"{whole / 60}:{whole % 60:00}"; } clock.color = r.Planted || (r.Phase == MatchPhase.Live && whole <= 10) ? Kit.Warn : Kit.Paper;
            phase.text = Match.Config.Waves ? (r.Phase == MatchPhase.Buying ? L.T("BUY TIME") + "   " : "") + L.T("WAVE") + " " + r.Round + " / " + Match.Config.KillsToWin : r.Phase == MatchPhase.Buying ? (Match.Config.FixedGuns ? L.T("GET READY") : L.T("BUY TIME")) : r.Planted ? L.T("CHARGE") + " " + r.Site : r.Phase == MatchPhase.RoundOver ? L.T("ROUND OVER") : Match.Config.Rounds || Match.Config.Infects ? L.T("Round") + " " + r.Round : Match.Config.Mode == GameMode.Convoy ? L.T(r.Swapped ? "SECOND HALF" : "FIRST HALF") : Match.Config.Practice ? "" : L.T("FIRST TO") + " " + Match.Config.KillsToWin; alive.text = Match.Config.Waves ? $"{r.Living(0)} {L.T("ALIVE")}     {r.Score[1]} {L.T("ENEMIES LEFT")}" : Match.Config.Infects ? $"{People(r)} {L.T("HUMAN")}     {r.Cards.Length - People(r)} {L.T("CRUSTED")}" : Match.Config.Rounds ? $"<color=#{ColorUtility.ToHtmlStringRGB(Kit.Team(0))}>{r.Living(0)}</color>  {L.T("ALIVE")}  <color=#{ColorUtility.ToHtmlStringRGB(Kit.Team(1))}>{r.Living(1)}</color>" : "";
            if (me != null) { var c = r.Cards[me.Id]; Number(money, ref shownMoney, c.Money); if (Match.Config.Money) { if (!money.text.StartsWith("$")) money.text = "$" + c.Money; } else money.text = ""; extras.text = $"{Have(c, 0, Act.Frag)}{Have(c, 1, Act.Flash)}{Have(c, 2, Act.Smoke)}{(r.Carrier == me.Id ? "   <color=#E3A84A>" + L.T("CHARGE") + "</color>" : c.Kit ? "   " + L.T("KIT") : "")}"; } else { money.text = extras.text = ""; }
            ShowAreas(r, shown); if (Match.Config.Mode == GameMode.Colours) ShowFlags(r, me, shown); else if (Match.Config.Mode == GameMode.Convoy) ShowHaul(r, shown); else if (Match.Config.Mode == GameMode.Recovery) ShowCrate(r, me, shown); else if (Match.Drill != null) ShowDrill(Match.Drill, shown);
            float blind = shown != null ? Mathf.Clamp01((shown.BlindUntil - Match.Now) / Mathf.Max(0.3f, shown.BlindFull * 0.6f)) : 0f; white.color = GameOptions.ReducedFlash ? new Color(0.08f, 0.08f, 0.09f, blind) : new Color(1f, 1f, 0.98f, blind); float daze = shown != null ? shown.Dazed(Match.Now) : 0f; if (daze > 0f && blind < 0.05f) white.color = new Color(0.03f, 0.03f, 0.05f, daze * (0.45f + 0.12f * Mathf.Sin(Match.Now * 5f))); ShowMarks(shown);
            watching.text = me != null && !me.Alive ? (View.Watching != null ? L.T("Watching") + " " + View.Watching.DisplayName : "") + ((Match.Config.Rounds || Match.Config.Waves) && r.Cards[me.Id].RespawnIn <= 0f ? "" : "   " + Mathf.CeilToInt(Mathf.Max(0f, r.Cards[me.Id].RespawnIn))) : "";
            bool working = r.Worker >= 0 && shown != null && r.Worker == shown.Id; if (progressBox.gameObject.activeSelf != working) progressBox.gameObject.SetActive(working); if (working) Level(progress, r.WorkDone / r.WorkNeeded); hint.text = BuyMenu.Showing ? "" : Hint(me, r, working);
        }

        readonly RectTransform[] marks = new RectTransform[12];
        /// <summary>Enemies that a sensor of the own team has found: a red corner mark where they were.</summary>
        void ShowMarks(Fighter shown)
        {
            var cam = Camera.main != null ? Camera.main : Camera.allCamerasCount > 0 ? Camera.allCameras[0] : null; var size = ((RectTransform)transform).rect.size; int n = 0;
            if (cam != null && shown != null) foreach (var f in Match.All)
            {
                if (n == marks.Length || !f.Alive || f.MarkedUntil <= Match.Now || f.MarkedFor != shown.Team || f.Team == shown.Team) continue; var v = cam.WorldToViewportPoint(f.MarkedAt + Vector3.up * 1.1f); if (v.z < 0.5f || v.x is < 0f or > 1f || v.y is < 0f or > 1f) continue;
                if (marks[n] == null) { var b = marks[n] = Kit.Box(transform, "Mark", Vector2.zero, Vector2.zero, new Vector2(18f, 18f)); b.pivot = new Vector2(0.5f, 0.5f); b.localRotation = Quaternion.Euler(0f, 0f, 45f); Kit.Paint(b, Kit.Warn).raycastTarget = false; var hole = Kit.Box(b, "Hole", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(11f, 11f)); hole.pivot = new Vector2(0.5f, 0.5f); Kit.Paint(hole, Kit.Ink).raycastTarget = false; }
                if (!marks[n].gameObject.activeSelf) marks[n].gameObject.SetActive(true); marks[n++].anchoredPosition = new Vector2(v.x * size.x, v.y * size.y);
            }
            for (; n < marks.Length; n++) if (marks[n] != null && marks[n].gameObject.activeSelf) marks[n].gameObject.SetActive(false);
        }

        static int People(MatchRules r) { int n = 0; foreach (var c in r.Cards) if (c.Crust == Crust.None) n++; return n; }
        string Hint(Fighter me, MatchRules r, bool working)
        {
            if (me == null || !me.Alive) return ""; var kind = r.Cards[me.Id].Crust; if (kind != Crust.None) return r.Cards[me.Id].Fresh < 6f ? KindTip(kind) : ""; if (Match.Drill != null) return LessonText(Match.Drill); if (working) return L.T(r.Planted ? "Defusing" : "Planting"); if (Match.Config.Mode == GameMode.Colours && r.FlagBy[1 - me.Team] == me.Id && !r.FlagHome[me.Team]) return L.T("Your own flag must be home first"); if (r.CanBuy(me.Id) && r.Phase == MatchPhase.Buying) return "Esc   " + L.T("Buy weapons"); if (Match.Config.Mode != GameMode.BreachCharge || r.Phase != MatchPhase.Live) return "";
            if (r.Planted) return me.Team != r.Attackers && (me.State.Position - Match.Charge).sqrMagnitude < 3f ? string.Format(L.T("Hold {0} to defuse"), KeysPage.Name(Act.Use)) : ""; if (r.Carrier != me.Id) return ""; foreach (var z in Match.Sites) if (z.Contains(me.State.Position)) return string.Format(L.T("Hold {0} to plant the charge"), KeysPage.Name(Act.Use)); return "";
        }
        /// <summary>What a throwing key throws next, and how much more it has.</summary>
        static string Have(PlayerCard c, int key, Act act)
        {
            if (Economy.Next(c, key) is not { } t) return ""; int all = 0; foreach (var k in Economy.Keys[key]) all += c.Throwables[(int)k]; return $"   <size=80%><color=#E3A84A>{KeysPage.Name(act)}</color></size> {L.T(NameOf(t))}{(all > 1 ? " +" + (all - 1) : "")}";
        }
        public static string NameOf(Throwable t) => t switch { Throwable.Fire => "Firebomb", Throwable.Stun => "Stun grenade", Throwable.Sensor => "Motion sensor", Throwable.Breach => "Breaching slab", _ => t.ToString() };
        static void Number(TextMeshProUGUI t, ref int was, int now) { if (was == now) return; was = now; t.text = now.ToString(); }
    }
}
