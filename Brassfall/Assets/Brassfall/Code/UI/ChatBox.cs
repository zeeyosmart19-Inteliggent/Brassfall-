using System.Collections.Generic;
using Brassfall.Characters;
using Brassfall.Core;
using Brassfall.Net;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Brassfall.UI
{
    /// <summary>Text chat to everyone or to your team. Lines fade after a while.</summary>
    public sealed class ChatBox : MonoBehaviour
    {
        readonly List<TextMeshProUGUI> lines = new(); TMP_InputField field; RectTransform entry; bool team; public bool Typing { get; private set; } int closed;
        public void Build()
        {
            var area = Kit.Box(transform, "Lines", Vector2.zero, new Vector2(44f, 250f), new Vector2(620f, 224f)); for (int i = 0; i < 7; i++) { var t = Kit.Label(area, "Line", Vector2.zero, new Vector2(0f, i * 32f), new Vector2(620f, 30f), "", 21f, Kit.Paper, TextAlignmentOptions.Left); t.richText = false; lines.Add(t); }
            entry = Kit.Box(transform, "Entry", Vector2.zero, new Vector2(44f, 206f), new Vector2(620f, 40f)); field = OnlinePage.Input(entry, "", 120, null); field.onSubmit.AddListener(s => { NetSession.Get.Say(s, team); Close(); }); entry.gameObject.SetActive(false);
        }
        void Close() { Typing = false; field.text = ""; field.DeactivateInputField(); entry.gameObject.SetActive(false); closed = Time.frameCount; }
        /// <summary>True in the frame typing ended too, so the same key press does nothing else.</summary>
        public bool Busy => Typing || Time.frameCount - closed < 2;
        public void Open(bool toTeam) { team = toTeam; Typing = true; entry.gameObject.SetActive(true); field.text = ""; field.ActivateInputField(); }
        public void Tick(bool may)
        {
            var k = Keyboard.current; if (k == null) return; if (Typing) { if (k.escapeKey.wasPressedThisFrame) Close(); return; } if (may && Bindings.Pressed(Act.Chat)) Open(false); else if (may && Bindings.Pressed(Act.TeamChat)) Open(true);
        }
        void Update()
        {
            var chat = NetSession.Get.Chat; for (int i = 0; i < lines.Count; i++)
            {
                var t = lines[i]; int at = chat.Count - 1 - i; if (at < 0) { if (t.text.Length > 0) t.text = ""; continue; } var l = chat[at]; float age = Time.unscaledTime - l.At; string s = l.System ? l.Text : (l.Team ? "[" + L.T("Team") + "] " : "") + l.Name + ": " + l.Text; if (t.text != s) t.text = s; var c = l.System ? Kit.Dim : Color.Lerp(Kit.Team(l.Side), Kit.Paper, 0.45f); c.a *= Typing ? 1f : Mathf.Clamp01(9f - age); t.color = c;
            }
        }
    }
}
