using System;
using System.Collections.Generic;
using System.Linq;
using Brassfall.Characters;
using Brassfall.Core;
using Brassfall.Modes;
using Brassfall.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Brassfall.UI
{
    /// <summary>The shop. It opens from the Esc menu during a match and nowhere else. It stands at the left edge with a view of the chosen gun next to it, so that the middle of the picture and your own hands stay free.</summary>
    public sealed class BuyMenu : MonoBehaviour
    {
        public Match Match; TextMeshProUGUI money, note; float again; const int Kinds = 7, Gears = 6; readonly List<Card>[] columns = new List<Card>[Kinds]; readonly Button[] tabs = new Button[Kinds]; readonly RectTransform[] pages = new RectTransform[Kinds]; int column = -1, page = 3;
        TextMeshProUGUI title, kind, price; Button take; readonly RectTransform[] bars = new RectTransform[6]; TextMeshProUGUI rounds; GameObject figures; GunStage stage; Card seen; MatchView view;
        sealed class Card { public Button Button; public TextMeshProUGUI Price; public Func<string> Name; public Func<int> Cost; public Func<bool> Owned, Allowed; public Action Buy; public WeaponInfo Gun; public Throwable? Thrown; }
        static readonly string[] titles = { "PISTOLS", "SUBMACHINE GUNS", "SHOTGUNS", "RIFLES", "SNIPER RIFLES", "MACHINE GUNS", "EQUIPMENT" };
        static readonly float[] tabWide = { 100f, 172f, 112f, 78f, 108f, 108f, 86f };
        const float Wide = 432f, Tall = 880f, Side = 444f;

        public void Build()
        {
            var back = Kit.Box(transform, "Panel", new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(Wide, Tall)); Kit.Paint(back, Kit.Ink, true); Kit.Label(back, "Title", new Vector2(0f, 1f), new Vector2(20f, -14f), new Vector2(200f, 46f), L.T("BUY"), 38f, Kit.Paper, TextAlignmentOptions.Left, true); money = Kit.Label(back, "Money", Vector2.one, new Vector2(-20f, -14f), new Vector2(200f, 46f), "", 34f, Kit.Brass, TextAlignmentOptions.Right, true);
            for (int c = 0; c < Kinds; c++)
            {
                int me = c; columns[c] = new List<Card>(); var tab = tabs[c] = Kit.Button(back, titles[c], 36f, () => Page(me)); var r = (RectTransform)tab.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f); r.sizeDelta = new Vector2(tabWide[c], 36f); float x = 20f; for (int k = c < 3 ? 0 : 3; k < c; k++) x += tabWide[k] + 4f; r.anchoredPosition = new Vector2(x, c < 3 ? -66f : -106f);
                var text = tab.GetComponentInChildren<TextMeshProUGUI>(); text.text = $"{c + 1} {L.T(titles[c])}"; text.fontSizeMax = 15f; text.fontSizeMin = 8f; text.margin = new Vector4(7f, 0f, 5f, 0f); text.fontStyle = FontStyles.Bold;
                var list = pages[c] = Kit.Column(back, "Page" + c, new Vector2(0f, 1f), new Vector2(20f, -152f), Wide - 40f, 4f);
                if (c < Gears) foreach (var w in WeaponCatalog.All.Where(w => ColumnOf(w.Class) == c)) Gun(list, c, w);
                else { Gear(list, () => Mine.Armor < 100 ? L.T("Armor") : !Mine.Helmet ? L.T("Helmet") : L.T("Heavy plates"), () => Mine.Armor < 100 ? Economy.ArmorPrice : !Mine.Helmet ? Economy.HelmetPrice : Economy.PlatesPrice, () => Mine.Armor >= Economy.FullArmor && Mine.Helmet, () => Match.Order(1, 0)); for (int i = 0; i < Economy.Kinds; i++) { var k = (Throwable)i; Gear(list, () => L.T(Hud.NameOf(k)), () => Economy.Price(k), () => Mine.Throwables[(int)k] >= Economy.Limit(k), () => Match.Order(2, (int)k), k); } Gear(list, () => L.T("Defuse kit"), () => Economy.KitPrice, () => Mine.Kit, () => Match.Order(3, 0)); }
            }
            note = Kit.Label(back, "Note", Vector2.zero, new Vector2(20f, 34f), new Vector2(Wide - 40f, 24f), "", 16f, Kit.Brass, TextAlignmentOptions.Left); Kit.Label(back, "Help", Vector2.zero, new Vector2(20f, 10f), new Vector2(Wide - 40f, 24f), L.T("Column number, then item number. Esc closes."), 16f, Kit.Dim, TextAlignmentOptions.Left);
            Look(); view = FindAnyObjectByType<MatchView>();
        }

        /// <summary>The panel next to the list: the gun itself, turning, and its figures.</summary>
        void Look()
        {
            var side = Kit.Box(transform, "Look", new Vector2(0f, 0.5f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero); side.anchorMin = side.anchorMax = new Vector2(0f, 0.5f); side.sizeDelta = new Vector2(Side, 530f); side.anchoredPosition = new Vector2(20f + Wide + 8f, Tall * 0.5f); Kit.Paint(side, Kit.Ink, true);
            var frame = Kit.Box(side, "Picture", new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(Side - 16f, 243f)); var raw = frame.gameObject.AddComponent<RawImage>(); stage = frame.gameObject.AddComponent<GunStage>(); stage.Picture = raw;
            Kit.Label(frame, "Turn", new Vector2(1f, 0f), new Vector2(-10f, 6f), new Vector2(240f, 20f), L.T("Drag to turn"), 14f, Kit.Dim, TextAlignmentOptions.Right);
            title = Kit.Label(side, "Name", new Vector2(0f, 1f), new Vector2(20f, -286f), new Vector2(280f, 38f), "", 30f, Kit.Paper, TextAlignmentOptions.Left, true); price = Kit.Label(side, "Price", Vector2.one, new Vector2(-20f, -286f), new Vector2(130f, 38f), "", 28f, Kit.Brass, TextAlignmentOptions.Right, true); kind = Kit.Label(side, "Kind", new Vector2(0f, 1f), new Vector2(20f, -322f), new Vector2(Side - 40f, 24f), "", 17f, Kit.Dim, TextAlignmentOptions.Left);
            var box = Kit.Box(side, "Figures", new Vector2(0f, 1f), new Vector2(20f, -356f), new Vector2(Side - 40f, 96f)); figures = box.gameObject; string[] names = { "Damage", "Fire rate", "Range", "Accuracy", "Handling", "Magazine" };
            for (int i = 0; i < 6; i++)
            {
                var b = Kit.Box(box, names[i], new Vector2(0f, 1f), new Vector2(i % 2 * 208f, -(i / 2) * 32f), new Vector2(196f, 28f)); Kit.Label(b, "Name", new Vector2(0f, 1f), Vector2.zero, new Vector2(150f, 19f), L.T(names[i]), 15f, Kit.Dim, TextAlignmentOptions.Left); if (i == 5) rounds = Kit.Label(b, "Count", Vector2.one, Vector2.zero, new Vector2(66f, 19f), "", 15f, Kit.Paper, TextAlignmentOptions.Right, true);
                var g = Kit.Box(b, "Bar", Vector2.zero, Vector2.zero, new Vector2(196f, 5f)); Kit.Paint(g, new Color(1f, 1f, 1f, 0.16f)); bars[i] = Kit.Box(g, "Fill", Vector2.zero, Vector2.up, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero); Kit.Paint(bars[i], Kit.Brass);
            }
            take = Kit.Button(side, "Take", 50f, () => { seen?.Buy(); Refresh(); }, true); var t = (RectTransform)take.transform; t.anchorMin = t.anchorMax = t.pivot = new Vector2(0.5f, 0f); t.anchoredPosition = new Vector2(0f, 14f); t.sizeDelta = new Vector2(Side - 40f, 50f); take.GetComponentInChildren<TextMeshProUGUI>().alignment = TextAlignmentOptions.Center;
        }

        static int ColumnOf(WeaponClass c) => c switch { WeaponClass.Pistol => 0, WeaponClass.Smg => 1, WeaponClass.Shotgun => 2, WeaponClass.Rifle => 3, WeaponClass.Sniper => 4, WeaponClass.MachineGun or WeaponClass.Launcher => 5, _ => -1 };
        static string Way(FireMode m) => m switch { FireMode.Auto => L.T("Automatic"), FireMode.Burst => L.T("Bursts of three"), FireMode.Pump => L.T("Pump action"), FireMode.Bolt => L.T("Bolt action"), _ => L.T("Single shots") };
        PlayerCard Mine => Match.Rules.Cards[Match.Me.Id];

        void Gun(Transform list, int c, WeaponInfo w) => Make(list, c, () => w.Name, () => w.Price, () => Mine.Owns(w.Id), () => Match.Order(Mine.Owns(w.Id) ? 4 : 0, Array.IndexOf(WeaponCatalog.All, w))).Gun = w;
        void Gear(Transform list, Func<string> name, Func<int> cost, Func<bool> owned, Action buy, Throwable? thrown = null) => Make(list, Gears, name, cost, owned, buy).Thrown = thrown;

        Card Make(Transform list, int c, Func<string> name, Func<int> cost, Func<bool> owned, Action buy)
        {
            var card = new Card { Name = name, Cost = cost, Owned = owned, Buy = buy, Allowed = () => c < Gears ? Match.Rules.CanBuyGun(Match.Me.Id) : Match.Rules.CanBuy(Match.Me.Id) }; int n = columns[c].Count + 1; card.Button = Kit.Button(list, $"{(n < 10 ? n.ToString() : n == 10 ? "0" : "  ")}   {name()}", 46f, () => { buy(); Refresh(); }); var label = card.Button.GetComponentInChildren<TextMeshProUGUI>(); label.margin = new Vector4(14f, 0f, 100f, 0f);
            card.Price = Kit.Label(card.Button.transform, "Price", new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(110f, 32f), "", 21f, Kit.Brass, TextAlignmentOptions.Right, true); card.Button.gameObject.AddComponent<Hovered>().Seen = () => Show(card); columns[c].Add(card); return card;
        }

        /// <summary>Looks at an item of the open page without buying it, for test pictures. Ready: it can be seen.</summary>
        public void Peek(int item) { Show(columns[page][Mathf.Min(item, columns[page].Count - 1)]); Refresh(); } public bool Ready => stage.Full;

        /// <summary>Puts an item into the view next to the list.</summary>
        void Show(Card card)
        {
            if (card == null) return; seen = card; title.text = card.Name(); var w = card.Gun; figures.SetActive(w != null); kind.text = w == null ? L.T("EQUIPMENT") : (w.Class == WeaponClass.Launcher ? L.T("Grenade launcher") : L.T(titles[ColumnOf(w.Class)])) + "  ·  " + Way(w.Stats.Mode) + (w.Quiet ? "  ·  " + L.T("Silenced") : ""); stage.Show(w?.Id, card.Thrown is { } t && view != null && (int)t < view.Throwables.Length ? view.Throwables[(int)t] : null);
            if (w != null)
            {
                var s = w.Stats; float[] v = { s.Damage * s.Pellets / 125f, s.RoundsPerMinute / 1000f, w.IdealRange / 44f, 1f - Mathf.Sqrt(Mathf.Clamp01(s.SpreadAim / (s.Pellets > 1 ? 3.2f : 0.8f))) * 0.9f, Mathf.InverseLerp(0.72f, 1.05f, w.MoveScale) * 0.6f + Mathf.InverseLerp(1.3f, 0.3f, w.SwapTime) * 0.4f, Mathf.Sqrt(s.Magazine / 120f) };
                for (int i = 0; i < 6; i++) bars[i].anchorMax = new Vector2(Mathf.Clamp(v[i], 0.03f, 1f), 1f); rounds.text = s.Magazine.ToString();
            }
            Refresh();
        }

        /// <summary>True while the shop is open, so the HUD can hide what stands behind it.</summary>
        public static bool Showing { get; private set; }
        void OnDisable() => Showing = false;
        public void Open(bool on)
        {
            Showing = on; gameObject.SetActive(on); column = -1; if (!on) return; var held = WeaponCatalog.Get(Mine.Primary ?? Mine.Sidearm); int c = held == null ? page : ColumnOf(held.Class); Page(c < 0 ? page : c, held); if (EventSystem.current != null && Gamepad.current != null) EventSystem.current.SetSelectedGameObject((seen ?? columns[page][0]).Button.gameObject);
        }
        void Page(int c, WeaponInfo first = null) { page = c; for (int i = 0; i < Kinds; i++) pages[i].gameObject.SetActive(i == c); Show(columns[c].Find(k => first != null && k.Gun == first) ?? columns[c][0]); }

        void Refresh()
        {
            again = 0.25f; var r = Match.Rules; int id = Match.Me.Id; float wait = r.WaitForGun(id); note.text = !r.Cards[id].Alive ? L.T("You can buy again once you are back in the fight") : r.CanBuy(id) || r.Phase != MatchPhase.Live ? "" : wait > 0f ? L.T("Next gun in") + " " + Mathf.CeilToInt(wait) : L.T("Armor and grenades only right after you spawn");
            money.text = Match.Config.Money ? "$" + Mine.Money : L.T("FREE"); for (int c = 0; c < Kinds; c++) tabs[c].colors = Kit.States(c == page ? new Color(0.70f, 0.49f, 0.18f, 1f) : Kit.Slate);
            foreach (var k in columns[page]) { k.Price.text = Cost(k); k.Button.interactable = Can(k); } if (seen != null) { price.text = Match.Config.Money ? "$" + seen.Cost() : ""; take.interactable = Can(seen); take.GetComponentInChildren<TextMeshProUGUI>().text = seen.Gun == null ? L.T(seen.Owned() ? "OWNED" : "BUY") : seen.Owned() ? L.T("UNEQUIP") : Mine.Bought.Contains(seen.Gun.Id) ? L.T("EQUIP") : L.T("BUY"); }
        }
        string Cost(Card k) => k.Gun != null && k.Owned() ? L.T("EQUIPPED") : k.Owned() || k.Gun != null && Mine.Bought.Contains(k.Gun.Id) ? L.T("OWNED") : Match.Config.Money ? "$" + k.Cost() : "";
        bool Can(Card k) => k.Allowed() && (k.Gun != null && k.Owned() ? k.Gun.Id != WeaponCatalog.DefaultSidearm : k.Gun != null && Mine.Bought.Contains(k.Gun.Id) || !k.Owned() && (!Match.Config.Rounds || Mine.Money >= k.Cost()));

        static readonly Key[] keys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9, Key.Digit0 };
        void Update()
        {
            if ((again -= Time.unscaledDeltaTime) < 0f) Refresh(); var k = Keyboard.current; if (k == null) return; for (int i = 0; i < keys.Length; i++) if (k[keys[i]].wasPressedThisFrame) { Number(i); return; }
        }
        /// <summary>First a page, then an item on it.</summary>
        public void Number(int i)
        {
            if (column < 0) { if (i < Kinds) { column = i; Kit.Click(); Page(i); } return; }
            if (i < columns[column].Count) { Kit.Click(); Show(columns[column][i]); if (Can(seen)) seen.Buy(); } column = -1; Refresh();
        }
        /// <summary>Shows a gun without buying it.</summary>
        public void Show(string id) { var w = WeaponCatalog.Get(id); Page(ColumnOf(w.Class), w); }
    }

}
