using System;
using UnityEngine;
using UnityEngine.UI;

namespace Arrows.Game
{
    /// <summary>Small helpers for the code-built HUD: mono font, generated sprites, tracked caps text, rounded buttons that sink 2 px when pressed.</summary>
    public static class UiKit
    {
        public static Font Mono { get; private set; }
        public static bool UsingFallbackFont { get; private set; }
        public static Sprite Round { get; private set; }
        public static Sprite HeartFull, HeartCrack, HeartEmpty;
        /// <summary>Procedural line icons (white, tinted by the Image colour): no font glyphs, so they look the same on every device.</summary>
        public static Sprite IconBack, IconBulb, IconUndo, Star;

        public static readonly Color ScreenBg = Hex("#15181c"), Inset = Hex("#262c34"), Frame = Hex("#2e353f"), BoardCol = Hex("#222830");
        public static readonly Color Cream = Hex("#d8d2c4"), Dim = Hex("#8b929b"), Ochre = Hex("#c9a44c"), Terracotta = Hex("#c76a52"), StarEmpty = Hex("#2a3038"), StarLocked = Hex("#1f242a");

        public static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }

        public static void Init()
        {
            if (Round != null) return;
            Mono = Resources.Load<Font>("Fonts/JetBrainsMono-Bold");
            if (Mono == null) { Mono = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); UsingFallbackFont = true; }
            Round = MakeRound(64, 22);
            HeartFull = MakeHeart(Terracotta, false);
            HeartCrack = MakeHeart(Terracotta, true);
            HeartEmpty = MakeHeart(Hex("#2a3038"), false);
            IconBack = MakeIcon((u, v) => Stroke(Seg(u, v, 0.60f, 0.20f, 0.36f, 0.50f), 0.085f) + Stroke(Seg(u, v, 0.36f, 0.50f, 0.60f, 0.80f), 0.085f));
            IconBulb = MakeIcon((u, v) =>
                Stroke(Mathf.Abs(Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.60f) * (v - 0.60f)) - 0.20f), 0.07f) * (v > 0.44f || Mathf.Abs(u - 0.5f) > 0.09f ? 1f : 0f)
                + Stroke(Seg(u, v, 0.42f, 0.38f, 0.42f, 0.27f), 0.07f) + Stroke(Seg(u, v, 0.58f, 0.38f, 0.58f, 0.27f), 0.07f)
                + Stroke(Seg(u, v, 0.42f, 0.27f, 0.58f, 0.27f), 0.07f) + Stroke(Seg(u, v, 0.44f, 0.17f, 0.56f, 0.17f), 0.07f));
            IconUndo = MakeIcon(UndoIcon);
            Star = MakeIcon(StarCoverage);
        }

        // ---- icon painting: coverage from signed distance, 2x2 supersampled ----
        static float Seg(float px, float py, float ax, float ay, float bx, float by)
        {
            float dx = bx - ax, dy = by - ay, t = Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / (dx * dx + dy * dy));
            float cx = ax + t * dx - px, cy = ay + t * dy - py;
            return Mathf.Sqrt(cx * cx + cy * cy);
        }

        /// <summary>1 inside a stroke of the given width around a shape whose distance is <paramref name="d"/>, smooth over ~1 texel.</summary>
        static float Stroke(float d, float width) => Mathf.Clamp01((width * 0.5f - d) * 96f + 0.5f);

        /// <summary>A five-point star, point up, centred in the icon square: coverage from the signed distance to its outline.</summary>
        static float StarCoverage(float u, float v)
        {
            const float cx = 0.5f, cy = 0.5f, ro = 0.46f, ri = 0.19f;
            float minD = 1e9f; bool inside = false;
            for (int i = 0; i < 10; i++)
            {
                float a0 = Mathf.PI * 0.5f + i * Mathf.PI / 5f, a1 = a0 + Mathf.PI / 5f;
                float r0 = i % 2 == 0 ? ro : ri, r1 = i % 2 == 0 ? ri : ro;
                float x0 = cx + r0 * Mathf.Cos(a0), y0 = cy + r0 * Mathf.Sin(a0), x1 = cx + r1 * Mathf.Cos(a1), y1 = cy + r1 * Mathf.Sin(a1);
                minD = Mathf.Min(minD, Seg(u, v, x0, y0, x1, y1));
                if ((y0 > v) != (y1 > v) && x0 + (v - y0) / (y1 - y0) * (x1 - x0) > u) inside = !inside;     // ray towards +x crosses this edge
            }
            return Mathf.Clamp01((inside ? minD : -minD) * 96f + 0.5f);
        }

        static float UndoIcon(float u, float v)
        {
            const float cx = 0.5f, cy = 0.46f, r = 0.23f;
            float a0 = -150f * Mathf.Deg2Rad, a1 = 130f * Mathf.Deg2Rad;
            float ang = Mathf.Atan2(v - cy, u - cx);
            float d;
            float rho = Mathf.Sqrt((u - cx) * (u - cx) + (v - cy) * (v - cy));
            if (ang >= a0 && ang <= a1) d = Mathf.Abs(rho - r);
            else d = Mathf.Min(Mathf.Sqrt(Mathf.Pow(u - (cx + r * Mathf.Cos(a0)), 2) + Mathf.Pow(v - (cy + r * Mathf.Sin(a0)), 2)),
                               Mathf.Sqrt(Mathf.Pow(u - (cx + r * Mathf.Cos(a1)), 2) + Mathf.Pow(v - (cy + r * Mathf.Sin(a1)), 2)));
            float px = cx + r * Mathf.Cos(a1), py = cy + r * Mathf.Sin(a1);                        // arrow head at the start of the arc
            float rx = Mathf.Sin(a1), ry = -Mathf.Cos(a1);                                         // direction back along the arc (clockwise tangent)
            float c = Mathf.Cos(0.75f), sn = Mathf.Sin(0.75f), L = 0.15f;
            float h1x = px + L * (rx * c - ry * sn), h1y = py + L * (rx * sn + ry * c);
            float h2x = px + L * (rx * c + ry * sn), h2y = py + L * (-rx * sn + ry * c);
            return Mathf.Clamp01(Stroke(d, 0.075f) + Stroke(Seg(u, v, px, py, h1x, h1y), 0.075f) + Stroke(Seg(u, v, px, py, h2x, h2y), 0.075f));
        }

        static Sprite MakeIcon(Func<float, float, float> coverage)
        {
            const int size = 96;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float a = 0f;
                    for (int sy = 0; sy < 2; sy++)
                        for (int sx = 0; sx < 2; sx++) a += Mathf.Clamp01(coverage((x + (sx + 0.5f) / 2f) / size, (y + (sy + 0.5f) / 2f) / size));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a / 4f * 255f));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Wide letter-spacing for a monospace font: one space between letters, three between words.</summary>
        /// <summary>Wide letter-spacing for caps labels: a small-size space between letters (Unity's Text has no tracking). Needs rich text.</summary>
        public static string Track(string s, int fontSize)
        {
            string gap = "<size=" + Mathf.Max(4, Mathf.RoundToInt(fontSize * 0.34f)) + "> </size>";
            var sb = new System.Text.StringBuilder(s.Length * 12);
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == ' ') { sb.Append("  "); continue; }
                sb.Append(s[i]);
                if (i + 1 < s.Length && s[i + 1] != ' ') sb.Append(gap);
            }
            return sb.ToString();
        }

        static Sprite MakeRound(int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius), cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                    byte a = (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255f);
                    px[y * size + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        static Sprite MakeHeart(Color fill, bool crack)
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            var dark = ScreenBg;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int hit = 0;
                    for (int sy = 0; sy < 2; sy++)
                        for (int sx = 0; sx < 2; sx++)
                        {
                            float u = ((x + (sx + 0.5f) / 2f) / size - 0.5f) * 2.5f, v = ((y + (sy + 0.5f) / 2f) / size - 0.46f) * 2.5f;
                            float f = Mathf.Pow(u * u + v * v - 1f, 3f) - u * u * v * v * v;
                            if (f <= 0f) hit++;
                        }
                    float a = hit / 4f;
                    var col = fill;
                    if (crack)
                    {
                        // a dark zig-zag from the top notch down to the point
                        float cy = (y + 0.5f) / size;
                        float cx = 0.5f + (cy > 0.62f ? 0.0f : cy > 0.48f ? 0.07f : cy > 0.34f ? -0.06f : 0.03f);
                        if (Mathf.Abs((x + 0.5f) / size - cx) < 0.028f && cy > 0.12f && cy < 0.86f) col = dark;
                    }
                    px[y * size + x] = new Color32((byte)(col.r * 255f), (byte)(col.g * 255f), (byte)(col.b * 255f), (byte)(a * 255f));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>A rect anchored to the top-left of its parent, positioned in reference pixels (x right, y down).</summary>
        public static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        public static Image Box(Transform parent, string name, float x, float y, float w, float h, Color col, bool rounded)
        {
            var rt = Rect(parent, name, x, y, w, h);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = col; img.raycastTarget = false;
            if (rounded) { img.sprite = Round; img.type = Image.Type.Sliced; }
            return img;
        }

        public static Text Label(Transform parent, string name, float x, float y, float w, float h, int size, Color col, TextAnchor anchor, string text = "")
        {
            var rt = Rect(parent, name, x, y, w, h);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Mono; t.fontSize = size; t.color = col; t.alignment = anchor; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.text = text;
            return t;
        }
    }

    /// <summary>Rounded button: dark face, thin frame, soft drop shadow; pressing sinks it 1-2 px and shrinks the shadow (no scale-pop).</summary>
    public sealed class UiButton
    {
        public readonly RectTransform Root;
        readonly RectTransform _face, _shadow, _label;
        readonly Text _text;
        readonly Image _faceImg;
        readonly float _baseY;
        public Action Clicked;
        public bool Pressed { get; private set; }
        public bool Enabled { get; private set; } = true;
        Image _icon; float _iconSize;

        public UiButton(Transform parent, string name, float x, float y, float w, float h, string label, int fontSize)
        {
            Root = UiKit.Rect(parent, name, x, y, w, h);
            var shadow = UiKit.Box(Root, "Shadow", 0, 7, w, h, new Color(0, 0, 0, 0.5f), true);
            var frame = UiKit.Box(Root, "Frame", 0, 0, w, h, UiKit.Frame, true);
            var face = UiKit.Box(Root, "Face", 2, 2, w - 4, h - 4, UiKit.Hex("#232930"), true);
            _shadow = shadow.rectTransform; _face = frame.rectTransform; _faceImg = face;
            var t = UiKit.Label(Root, "Label", 0, 0, w, h, fontSize, UiKit.Cream, TextAnchor.MiddleCenter, UiKit.Track(label, fontSize));
            _text = t; _fontSize = fontSize; _label = t.rectTransform; _faceFace = face.rectTransform;
            _baseY = 0;
        }
        readonly RectTransform _faceFace;
        readonly int _fontSize;

        public void SetLabel(string label) { string tracked = UiKit.Track(label, _fontSize); if (_text.text != tracked) { _text.text = tracked; LayoutIcon(); } }

        /// <summary>Adds a line icon. With <paramref name="beforeLabel"/> the icon and the label are centred together (icon left of the text); without, the icon is centred.</summary>
        public void SetIcon(Sprite sprite, float size, bool beforeLabel)
        {
            if (_icon == null)
            {
                _icon = UiKit.Box(Root, "Icon", 0, 0, size, size, UiKit.Cream, false);
                _icon.transform.SetSiblingIndex(Root.childCount - 1);
            }
            _icon.sprite = sprite; _iconSize = size; _iconBefore = beforeLabel;
            LayoutIcon();
        }
        bool _iconBefore;

        void LayoutIcon()
        {
            if (_icon == null) return;
            float w = Root.sizeDelta.x, h = Root.sizeDelta.y;
            var irt = _icon.rectTransform; irt.sizeDelta = new Vector2(_iconSize, _iconSize);
            if (!_iconBefore) { irt.anchoredPosition = new Vector2((w - _iconSize) * 0.5f, -(h - _iconSize) * 0.5f); return; }
            const float gap = 18f;
            float tw = _text.preferredWidth;
            float left = (w - (_iconSize + gap + tw)) * 0.5f;
            irt.anchoredPosition = new Vector2(left, -(h - _iconSize) * 0.5f);
            _text.alignment = TextAnchor.MiddleLeft;
            _label.sizeDelta = new Vector2(tw + 20f, h);
            _label.anchoredPosition = new Vector2(left + _iconSize + gap, _label.anchoredPosition.y);
        }

        /// <summary>Greyed out (no response to taps) or normal.</summary>
        public void SetEnabled(bool on)
        {
            if (Enabled == on) return;
            Enabled = on;
            var c = on ? UiKit.Cream : new Color(UiKit.Cream.r, UiKit.Cream.g, UiKit.Cream.b, 0.32f);
            _text.color = c; if (_icon != null) _icon.color = c;
        }
        public void SetVisible(bool v) { if (Root.gameObject.activeSelf != v) Root.gameObject.SetActive(v); }

        public bool Contains(Vector2 screen) => Root.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(Root, screen, null);

        public void SetPressed(bool pressed)
        {
            if (Pressed == pressed) return;
            Pressed = pressed;
            float d = pressed ? 2f : 0f;
            _face.anchoredPosition = new Vector2(0, -d);
            _faceFace.anchoredPosition = new Vector2(2, -2 - d);
            _label.anchoredPosition = new Vector2(_label.anchoredPosition.x, -d);
            if (_icon != null) _icon.rectTransform.anchoredPosition = new Vector2(_icon.rectTransform.anchoredPosition.x, _icon.rectTransform.anchoredPosition.y + (pressed ? -2f : 2f));
            _shadow.anchoredPosition = new Vector2(0, -(pressed ? 4f : 7f));
        }
    }
}
