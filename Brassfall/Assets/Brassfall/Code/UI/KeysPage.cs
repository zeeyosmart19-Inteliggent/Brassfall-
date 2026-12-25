using System;
using System.Collections.Generic;
using Brassfall.Characters;
using Brassfall.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Brassfall.UI
{
    /// <summary>The list of actions and their keys. Pick a line, then press the new key or mouse button. Escape keeps the old one.</summary>
    public sealed class KeysPage : MonoBehaviour
    {
        readonly List<TextMeshProUGUI> shown = new(); CanvasGroup group; int waiting = -1, since; bool settling;
        /// <summary>True while the next key press belongs to this page, and until that key is let go.</summary>
        public bool Listening => waiting >= 0 || settling;

        public static string Label(Act a) => a switch
        {
            Act.Forward => L.T("Move forward"), Act.Backward => L.T("Move back"), Act.Left => L.T("Move left"), Act.Right => L.T("Move right"), Act.Jump => L.T("Jump"), Act.Crouch => L.T("Crouch"), Act.Prone => L.T("Lie down"), Act.Sprint => L.T("Sprint"), Act.Walk => L.T("Walk quietly"),
            Act.LeanLeft => L.T("Lean left"), Act.LeanRight => L.T("Lean right"), Act.Fire => L.T("Fire"), Act.Aim => L.T("Aim"), Act.Reload => L.T("Reload"), Act.Use => L.T("Use"), Act.Swap => L.T("Switch weapon"), Act.First => L.T("First weapon"), Act.Second => L.T("Second weapon"), Act.Third => L.T("Third weapon"), Act.Fourth => L.T("Fourth weapon"), Act.Fifth => L.T("Fifth weapon"),
            Act.Frag => L.T("Frag"), Act.Flash => L.T("Flash"), Act.Smoke => L.T("Smoke"), Act.Scores => L.T("Scoreboard"), Act.Chat => L.T("Chat"), Act.Mute => L.T("Mute all sound"), _ => L.T("Team chat")
        };
        public static string Name(Act a) { int m = Bindings.MouseNumber(a); return m > 0 ? L.T("Mouse") + " " + m : Bindings.KeyName(a); }

        public void Build(RectTransform list, Action back)
        {
            group = gameObject.AddComponent<CanvasGroup>(); var grid = Kit.Grid(list, new Vector2(472f, 42f));
            for (int i = 0; i < Bindings.Count; i++)
            {
                int n = i; var b = Kit.Button(grid, Label((Act)i), 42f, () => Listen(n)); b.GetComponentInChildren<TextMeshProUGUI>().fontSize *= 0.88f; var t = Kit.Text((RectTransform)b.transform, "Key", "", 21f, Kit.Brass, TextAlignmentOptions.Right, true); t.margin = new Vector4(0f, 0f, 20f, 0f); b.gameObject.AddComponent<Tint>().Text = t; b.GetComponents<Tint>()[1].Normal = Kit.Brass; shown.Add(t);
            }
            var row = Kit.Grid(list, new Vector2(472f, 52f)); Kit.Button(row, L.T("Reset to defaults"), 52f, () => { Bindings.Reset(); Refresh(); }); Kit.Button(row, L.T("Back"), 52f, back); Refresh();
        }
        void Refresh() { for (int i = 0; i < shown.Count; i++) shown[i].text = i == waiting ? L.T("Press a key") : Name((Act)i); }
        void Listen(int i) { waiting = i; since = Time.frameCount; group.interactable = group.blocksRaycasts = false; Refresh(); }
        void OnDisable() { waiting = -1; settling = false; if (group != null) group.interactable = group.blocksRaycasts = true; }

        void Update()
        {
            if (settling) { if (Keyboard.current != null && Keyboard.current.anyKey.isPressed || Mouse.current != null && (Mouse.current.leftButton.isPressed || Mouse.current.rightButton.isPressed)) return; settling = false; group.interactable = group.blocksRaycasts = true; return; }
            if (waiting < 0 || Time.frameCount <= since) return; bool stop = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame || Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame; int code = stop ? 0 : Bindings.Fresh(); if (!stop && code == 0) return;
            if (code != 0) Bindings.Set((Act)waiting, code); waiting = -1; settling = true; Refresh();
        }
    }
}
