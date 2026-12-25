using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Brassfall.Characters
{
    /// <summary>Everything a player can put on a key or a mouse button.</summary>
    public enum Act { Forward, Backward, Left, Right, Jump, Crouch, Prone, Sprint, Walk, LeanLeft, LeanRight, Fire, Aim, Reload, Use, Swap, First, Second, Frag, Flash, Smoke, Scores, Chat, TeamChat, Mute, Third, Fourth, Fifth }

    /// <summary>Which key or mouse button does what. Kept between sessions. A key does one thing only, so taking a used one swaps the two.</summary>
    public static class Bindings
    {
        /// <summary>Codes below this are keys, from here on mouse buttons: left, right, middle, back, forward.</summary>
        public const int Mouse0 = 1000; const int MouseButtons = 5;
        static readonly int[] standard =
        {
            (int)Key.W, (int)Key.S, (int)Key.A, (int)Key.D, (int)Key.Space, (int)Key.LeftCtrl, (int)Key.Z, (int)Key.LeftShift, (int)Key.LeftAlt, (int)Key.Q, (int)Key.E, Mouse0, Mouse0 + 1, (int)Key.R, (int)Key.F, (int)Key.X, (int)Key.Digit1, (int)Key.Digit2, (int)Key.G, (int)Key.T, (int)Key.V, (int)Key.Tab, (int)Key.Y, (int)Key.U, (int)Key.M, (int)Key.Digit3, (int)Key.Digit4, (int)Key.Digit5
        };
        public static int Count => standard.Length;
        static int[] codes;
        static string Slot(int i) => "bf.key." + (Act)i;
        static int[] Codes { get { if (codes == null) Load(); return codes; } }

        /// <summary>Reads the saved choices. Anything unusable or used twice sends the whole set back to the defaults.</summary>
        public static void Load()
        {
            codes = new int[Count]; for (int i = 0; i < Count; i++) codes[i] = PlayerPrefs.GetInt(Slot(i), standard[i]);
            // The mute key came later. If somebody already uses it for something else, take a free one instead of undoing their choices.
            int mute = (int)Act.Mute; if (!PlayerPrefs.HasKey(Slot(mute))) foreach (var k in new[] { Key.M, Key.N, Key.K, Key.L, Key.O, Key.P, Key.F9, Key.F10 }) { codes[mute] = (int)k; if (Array.IndexOf(codes, (int)k) == mute) break; }
            for (int i = 0; i < Count; i++) if (!Usable(codes[i]) || Array.IndexOf(codes, codes[i]) != i) { codes = (int[])standard.Clone(); return; }
        }
        public static bool Usable(int code) => code >= Mouse0 && code < Mouse0 + MouseButtons || code > 0 && code != (int)Key.Escape && code < (int)Key.IMESelected;
        public static int Get(Act a) => Codes[(int)a];
        public static bool Set(Act a, int code)
        {
            if (!Usable(code)) return false; int had = Codes[(int)a], other = Array.IndexOf(codes, code); if (other >= 0 && other != (int)a) { codes[other] = had; PlayerPrefs.SetInt(Slot(other), had); } codes[(int)a] = code; PlayerPrefs.SetInt(Slot((int)a), code); return true;
        }
        public static void Reset() { for (int i = 0; i < Count; i++) PlayerPrefs.DeleteKey(Slot(i)); codes = (int[])standard.Clone(); }

        static ButtonControl Control(int code)
        {
            if (code < Mouse0) return Keyboard.current?[(Key)code]; var m = Mouse.current; return m == null ? null : (code - Mouse0) switch { 0 => m.leftButton, 1 => m.rightButton, 2 => m.middleButton, 3 => m.backButton, _ => m.forwardButton };
        }
        public static bool Held(Act a) { var c = Control(Get(a)); return c != null && c.isPressed; }
        public static bool Pressed(Act a) { var c = Control(Get(a)); return c != null && c.wasPressedThisFrame; }

        /// <summary>The key or button that went down this frame, or 0.</summary>
        public static int Fresh()
        {
            for (int i = 0; i < MouseButtons; i++) { var c = Control(Mouse0 + i); if (c != null && c.wasPressedThisFrame) return Mouse0 + i; }
            var k = Keyboard.current; if (k != null && k.anyKey.wasPressedThisFrame) foreach (var c in k.allKeys) if (c != null && c.wasPressedThisFrame && Usable((int)c.keyCode)) return (int)c.keyCode; return 0;
        }
        /// <summary>The name printed on the player's own keyboard, or "" for a mouse button, see <see cref="MouseNumber"/>.</summary>
        public static string KeyName(Act a) { int code = Get(a); if (code >= Mouse0) return ""; string s = Keyboard.current?[(Key)code]?.displayName; return string.IsNullOrWhiteSpace(s) ? ((Key)code).ToString() : s.Length == 1 ? s.ToUpperInvariant() : s; }
        /// <summary>1 for the left button, 2 right, 3 middle and so on, or 0 for a key.</summary>
        public static int MouseNumber(Act a) => Get(a) >= Mouse0 ? Get(a) - Mouse0 + 1 : 0;
    }
}
