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

        public static readonly Color ScreenBg = Hex("#15181c"), Inset = Hex("#262c34"), Frame = Hex("#2e353f"), BoardCol = Hex("#222830");
        public static readonly Color Cream = Hex("#d8d2c4"), Dim = Hex("#8b929b"), Ochre = Hex("#c9a44c"), Terracotta = Hex("#c76a52");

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

        public void SetLabel(string label) { string tracked = UiKit.Track(label, _fontSize); if (_text.text != tracked) _text.text = tracked; }
        public void SetVisible(bool v) { if (Root.gameObject.activeSelf != v) Root.gameObject.SetActive(v); }

        public bool Contains(Vector2 screen) => Root.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(Root, screen, null);

        public void SetPressed(bool pressed)
        {
            if (Pressed == pressed) return;
            Pressed = pressed;
            float d = pressed ? 2f : 0f;
            _face.anchoredPosition = new Vector2(0, -d);
            _faceFace.anchoredPosition = new Vector2(2, -2 - d);
            _label.anchoredPosition = new Vector2(0, -d);
            _shadow.anchoredPosition = new Vector2(0, -(pressed ? 4f : 7f));
        }
    }
}
