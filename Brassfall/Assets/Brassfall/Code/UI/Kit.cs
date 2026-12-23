using System;
using Brassfall.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Brassfall.UI
{
    /// <summary>Small building blocks for every screen, so all of them share one look.</summary>
    public static class Kit
    {
        public static readonly Color Ink = new(0.045f, 0.052f, 0.058f, 0.88f), Slate = new(0.12f, 0.135f, 0.145f, 0.92f), Brass = new(0.89f, 0.66f, 0.29f), Paper = new(0.94f, 0.93f, 0.89f), Dim = new(0.94f, 0.93f, 0.89f, 0.62f), Warn = new(0.92f, 0.30f, 0.20f);
        /// <summary>Team colours: Stillwater, then Ferrymen. The other sets stay distinct for colour-blind players.</summary>
        /// <summary>In Lone Wolf: the only side that is not an enemy. Otherwise -1.</summary>
        public static int Solo = -1;
        public static Color Team(int t) => Side(Solo < 0 ? t : t == Solo ? 0 : 1);
        public static Color Side(int t) => (GameOptions.Colors, t) switch { (0, 0) => new Color(0.42f, 0.70f, 0.92f), (0, _) => new Color(0.93f, 0.52f, 0.30f), (1, 0) => new Color(0.35f, 0.66f, 1f), (1, _) => new Color(1f, 0.82f, 0.25f), (2, 0) => new Color(0.35f, 0.85f, 0.80f), _ => new Color(0.96f, 0.36f, 0.42f) };
        public static readonly string[] Teams = { "STILLWATER", "FERRYMEN" };

        public static RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 at, Vector2 size) => Box(parent, name, anchor, anchor, anchor, at, size);
        public static RectTransform Box(Transform parent, string name, Vector2 min, Vector2 max, Vector2 pivot, Vector2 at, Vector2 size)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false); r.anchorMin = min; r.anchorMax = max; r.pivot = pivot; r.anchoredPosition = at; r.sizeDelta = size; return r;
        }
        public static RectTransform Fill(Transform parent, string name) => Box(parent, name, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        public static Image Paint(RectTransform r, Color c, bool hit = false) { var i = r.gameObject.AddComponent<Image>(); i.color = c; i.raycastTarget = hit; return i; }

        public static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align, bool bold = false)
        {
            var t = Fill(parent, name).gameObject.AddComponent<TextMeshProUGUI>(); Style(t, text, size, color, align, bold); return t;
        }
        static void Style(TextMeshProUGUI t, string text, float size, Color color, TextAlignmentOptions align, bool bold)
        {
            t.fontSize = size;   // set first: text created on a hidden screen would otherwise fall back to the package defaults when it wakes
            t.fontSizeMax = size * GameOptions.TextScale; t.fontSizeMin = size * 0.5f; t.enableAutoSizing = true; t.color = color; t.alignment = align; t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal; t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Ellipsis; t.text = text;
        }
        public static TextMeshProUGUI Label(Transform parent, string name, Vector2 anchor, Vector2 at, Vector2 size, string text, float points, Color color, TextAlignmentOptions align, bool bold = false) => Text(Box(parent, name, anchor, at, size), "Text", text, points, color, align, bold);

        static ColorBlock States(Color normal) => new() { normalColor = normal, highlightedColor = Brass, selectedColor = Brass, pressedColor = Paper, disabledColor = new Color(normal.r, normal.g, normal.b, normal.a * 0.35f), colorMultiplier = 1f, fadeDuration = 0.08f };

        public static Button Button(Transform parent, string label, float height, Action click, bool strong = false)
        {
            var r = Box(parent, label, new Vector2(0f, 1f), Vector2.zero, new Vector2(0f, height)); var b = r.gameObject.AddComponent<Button>(); var i = Paint(r, Color.white, true); b.targetGraphic = i; b.colors = States(strong ? new Color(0.70f, 0.49f, 0.18f, 1f) : Slate); b.onClick.AddListener(() => { Clicked?.Invoke(); click(); });
            var e = r.gameObject.AddComponent<LayoutElement>(); e.preferredHeight = e.minHeight = height; var t = Text(r, "Label", label, strong ? 30f : 24f, Paper, TextAlignmentOptions.Left, strong); t.margin = new Vector4(22f, 0f, 22f, 0f); r.gameObject.AddComponent<Tint>().Text = t; return b;
        }
        /// <summary>Any button press, for the interface sound.</summary>
        public static event Action Clicked; public static void Click() => Clicked?.Invoke();

        /// <summary>A line with a name and a value. Left and right change it, on keyboard, mouse and gamepad alike.</summary>
        public static Stepper Step(Transform parent, string label, Func<string> value, Action<int> change)
        {
            var r = Box(parent, label, new Vector2(0f, 1f), Vector2.zero, new Vector2(0f, 48f)); var i = Paint(r, Color.white, true); var s = r.gameObject.AddComponent<Stepper>(); s.targetGraphic = i; s.colors = States(Slate); var e = r.gameObject.AddComponent<LayoutElement>(); e.preferredHeight = e.minHeight = 48f;
            var left = Box(r, "Name", Vector2.zero, new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero); var name = Text(left, "Text", label, 22f, Paper, TextAlignmentOptions.Left); name.margin = new Vector4(22f, 0f, 4f, 0f);
            var right = Box(r, "Value", new Vector2(0.5f, 0f), Vector2.one, new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero); var v = Text(right, "Text", "", 22f, Paper, TextAlignmentOptions.Center, true); v.margin = new Vector4(34f, 0f, 34f, 0f); Text(right, "Less", "<", 24f, Paper, TextAlignmentOptions.Left, true).margin = new Vector4(10f, 0f, 0f, 0f); Text(right, "More", ">", 24f, Paper, TextAlignmentOptions.Right, true).margin = new Vector4(0f, 0f, 14f, 0f);
            s.Value = value; s.Change = change; s.Shown = v; s.Refresh(); return s;
        }

        public static RectTransform Column(Transform parent, string name, Vector2 anchor, Vector2 at, float width, float gap)
        {
            var r = Box(parent, name, anchor, at, new Vector2(width, 0f)); var g = r.gameObject.AddComponent<VerticalLayoutGroup>(); g.spacing = gap; g.childControlWidth = g.childControlHeight = true; g.childForceExpandWidth = true; g.childForceExpandHeight = false; r.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize; return r;
        }

        /// <summary>Two columns inside a list.</summary>
        public static RectTransform Grid(Transform list, Vector2 cell)
        {
            var r = Box(list, "Grid", new Vector2(0f, 1f), Vector2.zero, Vector2.zero); var g = r.gameObject.AddComponent<GridLayoutGroup>(); g.cellSize = cell; g.spacing = new Vector2(8f, 6f); g.constraint = GridLayoutGroup.Constraint.FixedColumnCount; g.constraintCount = 2; return r;
        }

        static Sprite ring, soft, disc;
        public static Sprite Disc => disc != null ? disc : disc = Make(64, d => Mathf.Clamp01((0.92f - d) * 14f));
        /// <summary>Clear in the middle, dark towards the edges: hurt vignette.</summary>
        public static Sprite Vignette => ring != null ? ring : ring = Make(128, d => Mathf.Pow(Mathf.InverseLerp(0.45f, 1.25f, d), 1.6f));
        /// <summary>A soft wedge that points up, for "you were hit from there".</summary>
        public static Sprite Glow => soft != null ? soft : soft = Make(64, d => Mathf.Pow(Mathf.Clamp01(1f - d), 1.5f));
        static Sprite Make(int n, Func<float, float> alpha)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var p = new Color32[n * n]; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f; p[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(Mathf.Sqrt(dx * dx + dy * dy))) * 255f)); }
            t.SetPixels32(p); t.Apply(); return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }
        /// <summary>The view through a telescopic sight: a sharp round hole with fine cross lines and range marks.</summary>
        public static Texture2D ScopeView()
        {
            const int n = 1024; var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var p = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f, d = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.90f, 0.965f, d)); float ax = Mathf.Abs(dx), ay = Mathf.Abs(dy); if (d < 0.96f) { float thick = Mathf.Max(ax, ay) > 0.42f ? 0.0085f : 0.0016f; if ((ax < thick || ay < thick) && Mathf.Max(ax, ay) > 0.012f) a = 1f; if (dy < -0.02f && dy > -0.42f && ax < 0.022f && Mathf.Repeat(-dy, 0.08f) < 0.003f) a = 1f; }
                p[y * n + x] = new Color32(3, 3, 4, (byte)(Mathf.Clamp01(a) * 255f));
            }
            t.SetPixels32(p); t.Apply(); return t;
        }
    }
}
