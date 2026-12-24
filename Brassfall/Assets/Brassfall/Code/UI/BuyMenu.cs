using System;
using System.Collections.Generic;
using System.Linq;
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
    /// <summary>The shop. It opens from the Esc menu during a match and nowhere else. Everything is on one page: a column number, then an item number.</summary>
    public sealed class BuyMenu : MonoBehaviour
    {
        public Match Match; TextMeshProUGUI money, note; float again; readonly List<Card>[] columns = { new(), new(), new(), new() }; readonly Image[] heads = new Image[4]; int column = -1;
        sealed class Card { public Button Button; public TextMeshProUGUI Price; public Func<int> Cost; public Func<bool> Owned, Allowed; public Action Buy; }
        static readonly string[] titles = { "CLOSE RANGE", "RIFLES", "SUPPORT", "EQUIPMENT" };

        public void Build()
        {
            var back = Kit.Box(transform, "Panel", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500f, 660f)); Kit.Paint(back, Kit.Ink, true); Kit.Label(back, "Title", new Vector2(0f, 1f), new Vector2(36f, -22f), new Vector2(600f, 54f), L.T("BUY"), 44f, Kit.Paper, TextAlignmentOptions.Left, true); money = Kit.Label(back, "Money", Vector2.one, new Vector2(-36f, -22f), new Vector2(500f, 54f), "", 40f, Kit.Brass, TextAlignmentOptions.Right, true);
            for (int c = 0; c < 4; c++)
            {
                float x = 36f + c * 361f; var h = Kit.Box(back, "Head", new Vector2(0f, 1f), new Vector2(x, -92f), new Vector2(345f, 40f)); heads[c] = Kit.Paint(h, Kit.Slate); Kit.Text(h, "Text", $"{c + 1}   {L.T(titles[c])}", 21f, Kit.Paper, TextAlignmentOptions.Left, true).margin = new Vector4(14f, 0f, 0f, 0f); var list = Kit.Column(back, "Column", new Vector2(0f, 1f), new Vector2(x, -140f), 345f, 8f);
                if (c < 3) foreach (var w in WeaponCatalog.All.Where(w => ColumnOf(w.Class) == c)) Gun(list, c, w);
                else { Gear(list, () => Mine.Armor < 100 ? L.T("Armor") : L.T("Helmet"), () => Mine.Armor < 100 ? Economy.ArmorPrice : Economy.HelmetPrice, () => Mine.Armor >= 100 && Mine.Helmet, () => Match.Order(1, 0)); foreach (Throwable t in Enum.GetValues(typeof(Throwable))) { var k = t; Gear(list, () => L.T(k.ToString()), () => Economy.Price(k), () => Mine.Throwables[(int)k] >= Economy.Limit(k), () => Match.Order(2, (int)k)); } Gear(list, () => L.T("Defuse kit"), () => Economy.KitPrice, () => Mine.Kit, () => Match.Order(3, 0)); }
            }
            Kit.Label(back, "Help", Vector2.zero, new Vector2(36f, 20f), new Vector2(560f, 34f), L.T("Column number, then item number. Esc closes."), 20f, Kit.Dim, TextAlignmentOptions.Left); note = Kit.Label(back, "Note", new Vector2(1f, 0f), new Vector2(-36f, 20f), new Vector2(900f, 34f), "", 20f, Kit.Brass, TextAlignmentOptions.Right);
        }
        static int ColumnOf(WeaponClass c) => c is WeaponClass.Rifle or WeaponClass.Sniper ? 1 : c == WeaponClass.MachineGun ? 2 : 0;
        PlayerCard Mine => Match.Rules.Cards[Match.Me.Id];

        void Gun(Transform list, int c, WeaponInfo w)
        {
            var card = Make(list, c, w.Name, 96f, () => w.Price, () => (w.Sidearm ? Mine.Sidearm : Mine.Primary) == w.Id, () => Match.Order(0, Array.IndexOf(WeaponCatalog.All, w))); var s = w.Stats;
            Bars(card.Button.transform, L.T("Damage"), s.Damage * s.Pellets / 115f, 0); Bars(card.Button.transform, L.T("Fire rate"), s.RoundsPerMinute / 900f, 1); Bars(card.Button.transform, L.T("Range"), w.IdealRange / 40f, 2);
        }
        static void Bars(Transform t, string name, float k, int i) { var b = Kit.Box(t, name, Vector2.zero, new Vector2(16f + i * 108f, 12f), new Vector2(98f, 26f)); Kit.Label(b, "Name", new Vector2(0f, 1f), Vector2.zero, new Vector2(98f, 16f), name, 13f, Kit.Dim, TextAlignmentOptions.Left); var g = Kit.Box(b, "Bar", Vector2.zero, Vector2.zero, new Vector2(98f, 5f)); Kit.Paint(g, new Color(1f, 1f, 1f, 0.16f)); Kit.Paint(Kit.Box(g, "Fill", Vector2.zero, new Vector2(Mathf.Clamp01(k), 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero), Kit.Brass); }
        void Gear(Transform list, Func<string> name, Func<int> cost, Func<bool> owned, Action buy) => Make(list, 3, name(), 58f, cost, owned, buy);

        Card Make(Transform list, int c, string name, float height, Func<int> cost, Func<bool> owned, Action buy)
        {
            var card = new Card { Cost = cost, Owned = owned, Buy = buy, Allowed = () => c < 3 ? Match.Rules.CanBuyGun(Match.Me.Id) : Match.Rules.CanBuy(Match.Me.Id) }; card.Button = Kit.Button(list, $"{columns[c].Count + 1}   {name}", height, () => { buy(); Refresh(); }); var label = card.Button.GetComponentInChildren<TextMeshProUGUI>(); label.alignment = TextAlignmentOptions.TopLeft; label.margin = new Vector4(14f, 12f, 90f, 0f); card.Price = Kit.Label(card.Button.transform, "Price", Vector2.one, new Vector2(-14f, -12f), new Vector2(110f, 32f), "", 23f, Kit.Brass, TextAlignmentOptions.TopRight, true); columns[c].Add(card); return card;
        }

        /// <summary>True while the shop covers the screen, so the HUD can hide its hint.</summary>
        public static bool Showing { get; private set; }
        void OnDisable() => Showing = false;
        public void Open(bool on)
        {
            Showing = on;             gameObject.SetActive(on); column = -1; if (!on) return; Refresh(); if (EventSystem.current != null && Gamepad.current != null) EventSystem.current.SetSelectedGameObject(columns[0][0].Button.gameObject);
        }

        void Refresh()
        {
            again = 0.25f; var r = Match.Rules; int id = Match.Me.Id; float wait = r.WaitForGun(id); note.text = !r.Cards[id].Alive ? L.T("You can buy again once you are back in the fight") : r.CanBuy(id) || r.Phase != MatchPhase.Live ? "" : wait > 0f ? L.T("Next gun in") + " " + Mathf.CeilToInt(wait) : L.T("Armor and grenades only right after you spawn");
            money.text = Match.Config.Rounds ? "$" + Mine.Money : L.T("FREE"); for (int c = 0; c < 4; c++) { heads[c].color = c == column ? new Color(0.70f, 0.49f, 0.18f, 1f) : Kit.Slate; foreach (var k in columns[c]) { bool have = k.Owned(); k.Price.text = have ? L.T("OWNED") : Match.Config.Rounds ? "$" + k.Cost() : ""; k.Button.interactable = !have && k.Allowed() && (!Match.Config.Rounds || Mine.Money >= k.Cost()); } }
        }

        void Update()
        {
            if ((again -= Time.unscaledDeltaTime) < 0f) Refresh(); var k = Keyboard.current; if (k == null) return; Key[] keys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6 }; Press(k, keys);
        }
        void Press(Keyboard k, Key[] keys)
        {
            for (int i = 0; i < keys.Length; i++) { if (!k[keys[i]].wasPressedThisFrame) continue; Number(i); return; }
        }
        /// <summary>First a column, then an item in it.</summary>
        public void Number(int i)
        {
            if (column < 0) { if (i < 4) { column = i; Kit.Click(); } Refresh(); return; }
            if (i < columns[column].Count) { Kit.Click(); columns[column][i].Buy(); } column = -1; Refresh();
        }
    }
}
