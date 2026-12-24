using System;
using Brassfall.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Brassfall.UI
{
    /// <summary>The parts only the home page has: the brass name, the rifle rounds that are its buttons, and the photo cards of the maps.</summary>
    public static class HomeKit
    {
        static Texture2D side;
        static Texture2D Art(string name) => Resources.Load<Texture2D>("Home/" + name);
        public static RawImage Picture(Transform parent, string name, Vector2 anchor, Vector2 at, Vector2 size, bool hit = false) { var r = Kit.Box(parent, name + "Picture", anchor, at, size).gameObject.AddComponent<RawImage>(); r.texture = Art(name); r.raycastTarget = hit; return r; }

        /// <summary>Dark on one side and clear on the other, so text stays readable while the scene shows through.</summary>
        public static void Shade(Transform page, Vector2 min, Vector2 max, float turn, float strength)
        {
            if (side == null) { side = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; for (int x = 0; x < 64; x++) side.SetPixel(x, 0, new Color(0.02f, 0.024f, 0.028f, Mathf.SmoothStep(1f, 0f, x / 63f))); side.Apply(); }
            var r = Kit.Box(page, "Shade", min, max, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero).gameObject.AddComponent<Shade>(); r.texture = side; r.raycastTarget = false; r.color = new Color(1f, 1f, 1f, strength); r.Up = turn > 0f;
        }

        /// <summary>A button in the shape of a rifle round. Pointing at it slides it forward, as if it were going into the chamber.</summary>
        public static Button Round(Transform list, string label, float height, Action click, bool strong = false)
        {
            float width = height * 2400f / 440f; var r = Kit.Box(list, label, new Vector2(0f, 1f), Vector2.zero, new Vector2(width, height)); var e = r.gameObject.AddComponent<LayoutElement>(); e.preferredHeight = e.minHeight = height; var back = Kit.Paint(r, Color.clear, true);
            var art = Kit.Box(r, "Art", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(width, height)); var shape = art.gameObject.AddComponent<RawImage>(); shape.texture = Art("Round"); shape.raycastTarget = false; var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = shape;
            b.colors = new ColorBlock { normalColor = strong ? new Color(0.92f, 0.92f, 0.92f) : new Color(0.62f, 0.62f, 0.62f), highlightedColor = Color.white, selectedColor = Color.white, pressedColor = new Color(1f, 0.86f, 0.62f), disabledColor = new Color(0.35f, 0.35f, 0.35f), colorMultiplier = 1f, fadeDuration = 0.08f }; b.onClick.AddListener(() => { Kit.Click(); click(); });
            // The name is stamped into the case: a dark cut with a light face.
            var area = Kit.Box(art, "Stamp", new Vector2(0.11f, 0.03f), new Vector2(0.62f, 0.79f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero); float size = height * 0.40f; for (int i = 0; i < 2; i++) { var t = Kit.Text(area, i == 0 ? "Cut" : "Label", label, size, i == 0 ? new Color(0.05f, 0.03f, 0.01f, 0.95f) : Kit.Paper, TextAlignmentOptions.Left, true); t.characterSpacing = 4f; if (i == 0) t.rectTransform.anchoredPosition = new Vector2(2.5f, -2.5f); }
            var c = r.gameObject.AddComponent<Chamber>(); c.Art = art; c.Way = height * 0.42f; return b;
        }

        /// <summary>One map as a photo card.</summary>
        public static MapCard Card(Transform row, int map, Func<int> picked, Action<int> pick)
        {
            var entry = MapList.All[map]; var r = Kit.Box(row, entry.Scene, new Vector2(0f, 1f), Vector2.zero, Vector2.zero); var i = Kit.Paint(r, Color.white, true); var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = i; b.colors = Kit.States(new Color(0.03f, 0.035f, 0.04f, 0.9f));
            var frame = Kit.Box(r, "Frame", new Vector2(0f, 0f), Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 17f), new Vector2(-6f, -40f)); frame.gameObject.AddComponent<RectMask2D>(); var photo = Kit.Fill(frame, "Photo").gameObject.AddComponent<RawImage>(); photo.texture = Art(entry.Scene); photo.raycastTarget = false; var fit = photo.gameObject.AddComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; fit.aspectRatio = 16f / 9f;
            var name = Kit.Text(Kit.Box(r, "Name", Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(-14f, 36f)), "Text", entry.Name, 19f, Kit.Paper, TextAlignmentOptions.Center, true); var mark = Kit.Paint(Kit.Box(r, "Mark", new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 5f)), Kit.Brass);
            r.gameObject.AddComponent<Tint>().Text = name; var card = r.gameObject.AddComponent<MapCard>(); card.Map = map; card.Picked = picked; card.Photo = photo; card.Mark = mark; b.onClick.AddListener(() => { Kit.Click(); pick(map); foreach (var other in row.GetComponentsInChildren<MapCard>()) other.Refresh(); }); card.Refresh(); return card;
        }
    }
}
