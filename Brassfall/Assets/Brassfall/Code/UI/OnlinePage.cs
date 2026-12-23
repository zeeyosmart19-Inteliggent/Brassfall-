using System;
using System.Collections.Generic;
using System.Linq;
using Brassfall.Core;
using Brassfall.Net;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Brassfall.UI
{
    /// <summary>Fills the page for playing with others: host, pick a game found on the network, or type an address.</summary>
    public sealed class OnlinePage : MonoBehaviour
    {
        public Action HostGame, BackOut; public Action<System.Net.IPEndPoint> Join; RectTransform found; TextMeshProUGUI status; float wait; string shown;
        public void Build(RectTransform list)
        {
            Field(list, L.T("Your name"), GameOptions.PlayerName, 16, s => GameOptions.PlayerName = Wire.Clean(s, 16)); Kit.Button(list, L.T("Host a game"), 62f, () => HostGame(), true); var h = Kit.Box(list, "Found", new Vector2(0f, 1f), Vector2.zero, new Vector2(0f, 36f)); h.gameObject.AddComponent<LayoutElement>().minHeight = 36f; Kit.Text(h, "Text", L.T("Games on this network"), 20f, Kit.Dim, TextAlignmentOptions.BottomLeft);
            found = Kit.Box(list, "Games", new Vector2(0f, 1f), Vector2.zero, new Vector2(0f, 0f)); var g = found.gameObject.AddComponent<VerticalLayoutGroup>(); g.spacing = 6f; g.childControlHeight = g.childControlWidth = true; g.childForceExpandHeight = false;
            var address = Field(list, L.T("Address"), "", 21, null); Kit.Button(list, L.T("Join"), 52f, () => { if (NetSession.Parse(address.text, out var at)) Join(at); else Tell(L.T("That address does not look right")); }); var s = Kit.Box(list, "Status", new Vector2(0f, 1f), Vector2.zero, new Vector2(0f, 34f)); s.gameObject.AddComponent<LayoutElement>().minHeight = 34f; status = Kit.Text(s, "Text", "", 21f, Kit.Brass, TextAlignmentOptions.Left); Kit.Button(list, L.T("Back"), 52f, () => BackOut());
        }
        public void Tell(string text) => status.text = text;
        void OnEnable() { shown = null; NetSession.Get.Search(true); }
        void OnDisable() { if (Application.isPlaying) NetSession.Get.Search(false); }
        void Update()
        {
            wait -= Time.unscaledDeltaTime; if (wait > 0f || found == null) return; wait = 0.5f; var games = NetSession.Get.Games; string key = string.Join("|", games.Select(g => g.At + g.Name + g.People + g.Mode + "." + g.Map)); if (key == shown) return; shown = key; for (int i = found.childCount - 1; i >= 0; i--) Destroy(found.GetChild(i).gameObject);
            if (games.Count == 0) { var e = Kit.Box(found, "None", new Vector2(0f, 1f), Vector2.zero, new Vector2(0f, 40f)); e.gameObject.AddComponent<LayoutElement>().minHeight = 40f; Kit.Text(e, "Text", L.T("None found yet"), 22f, Kit.Paper, TextAlignmentOptions.Left).margin = new Vector4(22f, 0f, 0f, 0f); return; }
            foreach (var g in games.Take(4)) { var at = g.At; var b = Kit.Button(found, "Game", 48f, () => Join(at)); b.GetComponentInChildren<TextMeshProUGUI>().text = $"{g.Name}   {GameUi.ModeName((Sim.GameMode)g.Mode)}   {MapList.All[g.Map].Name}   {g.People}/{g.Seats}"; }
        }

        public static TMP_InputField Field(Transform list, string label, string value, int most, Action<string> changed)
        {
            var row = Kit.Box(list, label, new Vector2(0f, 1f), Vector2.zero, new Vector2(0f, 50f)); row.gameObject.AddComponent<LayoutElement>().minHeight = 50f; var left = Kit.Box(row, "Name", Vector2.zero, new Vector2(0.42f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero); Kit.Text(left, "Text", label, 22f, Kit.Paper, TextAlignmentOptions.Left).margin = new Vector4(22f, 0f, 4f, 0f);
            var box = Kit.Box(row, "Box", new Vector2(0.42f, 0f), Vector2.one, new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero); return Input(box, value, most, changed);
        }
        public static TMP_InputField Input(RectTransform box, string value, int most, Action<string> changed)
        {
            var back = Kit.Paint(box, new Color(0f, 0f, 0f, 0.55f), true); var area = Kit.Fill(box, "Area"); area.offsetMin = new Vector2(14f, 4f); area.offsetMax = new Vector2(-14f, -4f); area.gameObject.AddComponent<RectMask2D>(); var text = Kit.Text(area, "Text", "", 22f, Kit.Paper, TextAlignmentOptions.Left); text.enableAutoSizing = false; text.fontSize = 22f; text.overflowMode = TextOverflowModes.Overflow; text.richText = false;
            var f = box.gameObject.AddComponent<TMP_InputField>(); f.targetGraphic = back; f.textViewport = area; f.textComponent = text; f.characterLimit = most; f.lineType = TMP_InputField.LineType.SingleLine; f.richText = false; f.caretColor = Kit.Brass; f.customCaretColor = true; f.selectionColor = new Color(0.89f, 0.66f, 0.29f, 0.4f); f.text = value; if (changed != null) f.onEndEdit.AddListener(s => changed(s)); return f;
        }
    }
}
