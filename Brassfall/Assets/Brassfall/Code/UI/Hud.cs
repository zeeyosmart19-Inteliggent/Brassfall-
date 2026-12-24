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
            dark = Kit.Paint(Kit.Fill(root, "Dark"), Color.clear); dark.transform.SetAsFirstSibling(); white = Kit.Paint(Kit.Fill(root, "Flash"), new Color(1f, 1f, 1f, 0f));
        }

        readonly RectTransform[] areas = new RectTransform[3], spots = new RectTransform[3]; readonly Image[] areaFill = new Image[3], spotBack = new Image[3]; readonly TextMeshProUGUI[] areaName = new TextMeshProUGUI[3], spotName = new TextMeshProUGUI[3];
        void ShowAreas(MatchRules r, Fighter shown)
        {
            if (Match.Config.Mode == GameMode.Colours) return; bool on = Match.Config.Mode == GameMode.Holdpoints && Match.Zones.Count > 2; var cam = on ? Camera.main != null ? Camera.main : Camera.allCamerasCount > 0 ? Camera.allCameras[0] : null : null; var size = ((RectTransform)transform).rect.size;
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
                int plate = t * 2; if (!areas[plate].gameObject.activeSelf) areas[plate].gameObject.SetActive(true); bool home = r.FlagHome[t]; int by = r.FlagBy[t]; var c = Kit.Side(t); areaFill[plate].color = new Color(c.r, c.g, c.b, home ? 0.85f : by >= 0 ? 0.25f + 0.55f * Mathf.PingPong(Time.unscaledTime * 1.6f, 1f) : 0.6f); areaFill[plate].rectTransform.anchorMax = new Vector2(1f, home || by >= 0 ? 1f : 0.5f); areaName[plate].text = Kit.Teams[t].Substring(0, 1);
                bool secret = by >= 0 && t == own; var at = (secret ? Match.FlagPost(t) : Match.FlagAt(t)) + Vector3.up * (home || secret ? 2.95f : 2.3f); var v = cam != null ? cam.WorldToViewportPoint(at) : -Vector3.one; float far = shown != null ? Vector3.Distance(shown.State.Position, at) : 99f; bool see = v.z > 1f && v.x is > 0.02f and < 0.98f && v.y is > 0.05f and < 0.95f && far > 4f && !(by >= 0 && shown != null && by == shown.Id); if (spots[t].gameObject.activeSelf != see) spots[t].gameObject.SetActive(see); if (!see) continue;
                spots[t].anchoredPosition = new Vector2(v.x * size.x, v.y * size.y); float clear = Mathf.Lerp(0.18f, 1f, Mathf.InverseLerp(30f, 110f, Vector2.Distance(spots[t].anchoredPosition, size * 0.5f))); spotBack[t].color = new Color(c.r, c.g, c.b, (secret ? 0.25f : 0.7f) * clear); spotName[t].alpha = clear; spotName[t].text = $"{Kit.Teams[t][0]}\n<size=60%>{far:F0} m</size>";
            }
        }
        void FlagNews(int flag, FlagEvent what, int who)
        {
            var me = Match.Me; bool own = me != null && me.Team == flag; if (what == FlagEvent.Captured) { Say(L.T(flag == 1 ? "Stillwater captured the flag" : "Ferrymen captured the flag"), 3.5f); return; }
            string s = what switch { FlagEvent.Taken => me != null && who == me.Id ? "You have the flag. Bring it home." : own ? "Your flag was taken" : "Your team has the enemy flag", FlagEvent.Dropped => own ? "Your flag was dropped" : "The enemy flag was dropped", _ => own ? "Your flag is back" : "The enemy flag is back" }; Say(L.T(s), 2.8f);
        }

        static void Shade(TextMeshProUGUI t) { var m = t.fontMaterial; m.EnableKeyword("UNDERLAY_ON"); m.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.75f)); m.SetFloat("_UnderlayOffsetX", 0.4f); m.SetFloat("_UnderlayOffsetY", -0.4f); m.SetFloat("_UnderlaySoftness", 0.25f); }
        static Image Meter(Transform parent, string name, Vector2 at, Vector2 size, Color c) { var back = Kit.Box(parent, name, Vector2.zero, at, size); Kit.Paint(back, new Color(1f, 1f, 1f, 0.14f)); var f = Kit.Box(back, "Fill", Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero); return Kit.Paint(f, c); }
        static void Level(Image i, float k) => i.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(k), 1f);

        public void Hook()
        {
            Kit.Solo = Match.Config.Solo ? Match.Me != null ? Match.Me.Team : 0 : -1; Match.Rules.FlagMoved += FlagNews;
            Match.Hurt += (f, h, d) =>
            {
                var me = Match.Me; if (me == null) return; if (h.Attacker == me.Id && f != me) { hitAge = 0f; killHit = f.Health <= 0.01f; }
                if (f != me) return; hurt = Mathf.Min(1f, hurt + d / 55f); if (h.Attacker < 0 || h.Attacker == me.Id) return; arrowFrom[nextArrow] = Match.All[h.Attacker].State.Position; arrowAge[nextArrow] = 0f; nextArrow = (nextArrow + 1) % 4;
            };
            Match.Killed += (k, v, w, head) => Feed(k, v, w, head); Match.Rules.RoundBegan += Began; Match.Rules.RoundLive += () => Say(Match.Config.Mode == GameMode.BreachCharge && Match.Me != null ? L.T(Match.Me.Team == Match.Rules.Attackers ? "Plant the charge at a marked site" : "Stop them from planting the charge") : L.T(Match.Config.Waves ? "They are coming" : Match.Config.Mode == GameMode.Colours ? "Take their flag and bring it to yours" : "Go!"), 2.6f);
            Match.Rules.Climbed += id => { if (Match.Me != null && id == Match.Me.Id) Say(L.T("Next gun") + "   " + WeaponCatalog.Get(MatchRules.Ladder[MatchRules.Rung(Match.Rules.Cards[id])]).Name, 1.8f); };
            Match.Rules.AreaTaken += (z, team) => { if (team >= 0) Say((char)('A' + z) + "   " + L.T(team == 0 ? "Stillwater hold the area" : "Ferrymen hold the area"), 2.2f); };
            Match.Rules.ChargePlanted += () => Say(L.T("The charge is planted") + "  " + Match.Rules.Site, 3f); Match.Rules.RoundEnded += (w, how) => Say(w < 0 ? L.T("Round drawn") : L.T(w == 0 ? "Stillwater win the round" : "Ferrymen win the round"), 4.5f);
        }
        void Began()
        {
            hurt = 0f; var r = Match.Rules; if (!Match.Config.Rounds) return; bool half = r.Swapped && r.Round == Match.Config.SwapAfter + 1;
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
            lowLeft.gameObject.SetActive(shown != null); if (shown != null) { Number(health, ref shownHealth, Mathf.CeilToInt(shown.Health)); Level(bar, shown.Health / 100f); bar.color = shown.Health < 30f ? Kit.Warn : Kit.Paper; int a = Mathf.CeilToInt(shown.Armor); if (a != shownArmor) { shownArmor = a; armor.text = a > 0 ? L.T("ARMOR") + " " + a + (shown.Helmet ? " +" : "") : L.T("NO ARMOR"); } Level(armorBar, shown.Armor / 100f); }
            ammo.transform.parent.parent.gameObject.SetActive(s != null); if (s != null) { Number(ammo, ref shownAmmo, s.State.Ammo); Number(reserve, ref shownReserve, s.State.Reserve); ammo.color = s.State.Ammo <= s.Weapon.Magazine / 5 ? Kit.Warn : Kit.Paper; if (gun.text != s.Info.Name) gun.text = s.Info.Name; }

            bool scoped = own && First != null && First.Scoped; if (scope.gameObject.activeSelf != scoped) scope.gameObject.SetActive(scoped);
            bool aim = s != null && own && !scoped && s.Aim01 < 0.85f && s.Swap01 < 0.3f; if (cross.gameObject.activeSelf != aim) cross.gameObject.SetActive(aim); if (aim) { float spread = WeaponSim.Spread(s.State, s.Weapon, s.Aim01), gap = 5f + Mathf.Tan(spread * Mathf.Deg2Rad) / Mathf.Tan(First.Camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * 540f; for (int i = 0; i < 4; i++) lines[i].rectTransform.anchoredPosition = i switch { 0 => new Vector2(-gap - 5f, 0f), 1 => new Vector2(gap + 5f, 0f), 2 => new Vector2(0f, gap + 5f), _ => new Vector2(0f, -gap - 5f) }; }
            // The lit dot of a reflex sight. It points where the gun points, and only shows inside the glass.
            float lit = 0f; if (own && First != null && First.Current != null && First.Current.Dot(First.Camera, out var view, out lit)) { var at = new Vector2((view.x - 0.5f) * ((RectTransform)transform).rect.width, (view.y - 0.5f) * ((RectTransform)transform).rect.height); dot.rectTransform.anchoredPosition = dotGlow.rectTransform.anchoredPosition = at; } dot.color = new Color(1f, 0.13f, 0.08f, lit); dotGlow.color = new Color(1f, 0.10f, 0.05f, lit * 0.35f);
            hitAge += dt; float h = 1f - Mathf.Clamp01(hitAge / 0.28f); foreach (var l in hitLines) l.color = killHit ? new Color(1f, 0.25f, 0.15f, h) : new Color(1f, 1f, 1f, h); hit.localScale = Vector3.one * (killHit ? 1.35f : 1f);
            hurt = Mathf.MoveTowards(hurt, 0f, dt * 0.55f); vignette.color = new Color(0.55f, 0.03f, 0.02f, Mathf.Max(hurt * 0.75f, me != null && me.Alive && me.Health < 30f ? 0.32f + Mathf.Sin(Time.time * 4f) * 0.06f : 0f));
            for (int i = 0; i < 4; i++) { arrowAge[i] += dt; float k = 1f - Mathf.Clamp01(arrowAge[i] / 1.4f); arrows[i].color = new Color(0.95f, 0.16f, 0.09f, k * 0.85f); if (k <= 0f || me == null) continue; var d = arrowFrom[i] - me.State.Position; float turn = Mathf.DeltaAngle(me.Input.Yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg); arrows[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, -turn); arrows[i].rectTransform.anchoredPosition = Quaternion.Euler(0f, 0f, -turn) * Vector2.up * 250f; }
            noteLeft -= dt; note.alpha = Mathf.Clamp01(noteLeft * 2f); foreach (var l in feed) { l.Left -= dt; l.Text.alpha = Mathf.Clamp01(l.Left); l.Plate.color = new Color(Kit.Ink.r, Kit.Ink.g, Kit.Ink.b, l.Text.text.Length > 0 ? 0.72f * l.Text.alpha : 0f); }
            if (Match == null || !Match.Running) { white.color = Color.clear; return; }

            var r = Match.Rules; bool solo = Match.Config.Solo; int left = !solo ? 0 : me != null ? me.Team : r.Leader(), other = solo ? r.Leader(left) : 1; west.text = r.Score[left].ToString(); east.text = r.Score[other].ToString(); float time = r.Planted ? r.ChargeLeft : r.Clock; int whole = Mathf.Max(0, Mathf.CeilToInt(time)); if (whole != shownClock) { shownClock = whole; clock.text = $"{whole / 60}:{whole % 60:00}"; } clock.color = r.Planted || (r.Phase == MatchPhase.Live && whole <= 10) ? Kit.Warn : Kit.Paper;
            phase.text = Match.Config.Waves ? (r.Phase == MatchPhase.Buying ? L.T("BUY TIME") + "   " : "") + L.T("WAVE") + " " + r.Round + " / " + Match.Config.KillsToWin : r.Phase == MatchPhase.Buying ? (Match.Config.FixedGuns ? L.T("GET READY") : L.T("BUY TIME")) : r.Planted ? L.T("CHARGE") + " " + r.Site : r.Phase == MatchPhase.RoundOver ? L.T("ROUND OVER") : Match.Config.Rounds ? L.T("Round") + " " + r.Round : L.T("FIRST TO") + " " + Match.Config.KillsToWin; alive.text = Match.Config.Waves ? $"{r.Living(0)} {L.T("ALIVE")}     {r.Score[1]} {L.T("ENEMIES LEFT")}" : Match.Config.Rounds ? $"<color=#{ColorUtility.ToHtmlStringRGB(Kit.Team(0))}>{r.Living(0)}</color>  {L.T("ALIVE")}  <color=#{ColorUtility.ToHtmlStringRGB(Kit.Team(1))}>{r.Living(1)}</color>" : "";
            if (me != null) { var c = r.Cards[me.Id]; Number(money, ref shownMoney, c.Money); if (Match.Config.Money) { if (!money.text.StartsWith("$")) money.text = "$" + c.Money; } else money.text = ""; extras.text = $"{Have(c, 0, KeysPage.Name(Act.Frag), "Frag")}{Have(c, 1, KeysPage.Name(Act.Flash), "Flash")}{Have(c, 2, KeysPage.Name(Act.Smoke), "Smoke")}{(r.Carrier == me.Id ? "   <color=#E3A84A>" + L.T("CHARGE") + "</color>" : c.Kit ? "   " + L.T("KIT") : "")}"; } else { money.text = extras.text = ""; }
            ShowAreas(r, shown); if (Match.Config.Mode == GameMode.Colours) ShowFlags(r, me, shown);
            float blind = shown != null ? Mathf.Clamp01((shown.BlindUntil - Match.Now) / Mathf.Max(0.3f, shown.BlindFull * 0.6f)) : 0f; white.color = GameOptions.ReducedFlash ? new Color(0.08f, 0.08f, 0.09f, blind) : new Color(1f, 1f, 0.98f, blind);
            watching.text = me != null && !me.Alive ? (View.Watching != null ? L.T("Watching") + " " + View.Watching.DisplayName : "") + (Match.Config.Rounds || Match.Config.Waves ? "" : "   " + Mathf.CeilToInt(Mathf.Max(0f, r.Cards[me.Id].RespawnIn))) : "";
            bool working = r.Worker >= 0 && shown != null && r.Worker == shown.Id; if (progressBox.gameObject.activeSelf != working) progressBox.gameObject.SetActive(working); if (working) Level(progress, r.WorkDone / r.WorkNeeded); hint.text = BuyMenu.Showing ? "" : Hint(me, r, working);
        }

        string Hint(Fighter me, MatchRules r, bool working)
        {
            if (me == null || !me.Alive) return ""; if (working) return L.T(r.Planted ? "Defusing" : "Planting"); if (Match.Config.Mode == GameMode.Colours && r.FlagBy[1 - me.Team] == me.Id && !r.FlagHome[me.Team]) return L.T("Your own flag must be home first"); if (r.CanBuy(me.Id) && r.Phase == MatchPhase.Buying) return "Esc   " + L.T("Buy weapons"); if (Match.Config.Mode != GameMode.BreachCharge || r.Phase != MatchPhase.Live) return "";
            if (r.Planted) return me.Team != r.Attackers && (me.State.Position - Match.Charge).sqrMagnitude < 3f ? string.Format(L.T("Hold {0} to defuse"), KeysPage.Name(Act.Use)) : ""; if (r.Carrier != me.Id) return ""; foreach (var z in Match.Sites) if (z.Contains(me.State.Position)) return string.Format(L.T("Hold {0} to plant the charge"), KeysPage.Name(Act.Use)); return "";
        }
        static string Have(PlayerCard c, int i, string key, string name) => c.Throwables[i] > 0 ? $"   <size=80%><color=#E3A84A>{key}</color></size> {L.T(name)}{(c.Throwables[i] > 1 ? " x" + c.Throwables[i] : "")}" : "";
        static void Number(TextMeshProUGUI t, ref int was, int now) { if (was == now) return; was = now; t.text = now.ToString(); }
    }
}
