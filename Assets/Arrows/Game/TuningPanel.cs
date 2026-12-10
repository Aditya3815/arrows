using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Arrows.Core;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.UI;

namespace Arrows.Game
{
    /// <summary>Development panel: one slider per <see cref="MotionTuning"/> value, changing the live tuning; SAVE writes tuning.json in persistentDataPath, RESET goes back to the defaults.</summary>
    public sealed class TuningPanel
    {
        sealed class Row
        {
            public FieldInfo Field; public Text Value; public RectTransform Track, Fill; public float Max, Default; public Text Name;
        }

        readonly GameObject _go;
        readonly MotionTuning _live;
        readonly string _path;
        readonly List<Row> _rows = new List<Row>();
        readonly UiButton _save, _reset, _close;
        Row _drag; UiButton _pressedBtn;
        public bool Visible => _go.activeSelf;

        public static string FilePath => Path.Combine(Application.persistentDataPath, "tuning.json");

        /// <summary>Loads tuning.json over the defaults when it exists.</summary>
        public static void Load(MotionTuning target)
        {
            try { if (File.Exists(FilePath)) JsonConvert.PopulateObject(File.ReadAllText(FilePath), target); }
            catch (Exception e) { Debug.LogWarning("Arrows: tuning.json ignored: " + e.Message); }
        }

        public TuningPanel(Transform parent, MotionTuning live, string path)
        {
            _live = live; _path = path;
            _go = new GameObject("TuningPanel", typeof(RectTransform));
            _go.transform.SetParent(parent, false);
            var rt = (RectTransform)_go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var dim = _go.AddComponent<Image>(); dim.color = new Color(UiKit.ScreenBg.r, UiKit.ScreenBg.g, UiKit.ScreenBg.b, 0.94f); dim.raycastTarget = false;
            UiKit.Label(_go.transform, "Header", 0, 40, 780, 44, 28, UiKit.Cream, TextAnchor.MiddleCenter, UiKit.Track("MOTION TUNING", 28));

            var defaults = new MotionTuning();
            int i = 0;
            foreach (var f in typeof(MotionTuning).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (f.FieldType != typeof(float)) continue;
                var row = new Row { Field = f, Default = (float)f.GetValue(defaults) };
                row.Max = Mathf.Max(1f, row.Default * 2.5f);
                float y = 110 + i * 76;
                row.Name = UiKit.Label(_go.transform, "N" + i, 40, y, 520, 28, 18, UiKit.Dim, TextAnchor.MiddleLeft, f.Name);
                row.Value = UiKit.Label(_go.transform, "V" + i, 560, y, 180, 28, 20, UiKit.Cream, TextAnchor.MiddleRight);
                UiKit.Box(_go.transform, "T" + i, 40, y + 38, 700, 14, UiKit.BoardCol, true);
                row.Track = UiKit.Rect(_go.transform, "Track" + i, 40, y + 28, 700, 34);
                row.Fill = UiKit.Box(_go.transform, "F" + i, 40, y + 38, 0, 14, UiKit.Ochre, true).rectTransform;
                _rows.Add(row); i++;
            }
            _save = new UiButton(_go.transform, "Save", 40, 1500, 220, 100, "SAVE", 24);
            _reset = new UiButton(_go.transform, "Reset", 280, 1500, 220, 100, "RESET", 24);
            _close = new UiButton(_go.transform, "Close", 520, 1500, 220, 100, "CLOSE", 24);
            _save.Clicked = Save; _reset.Clicked = ResetToDefaults; _close.Clicked = () => _go.SetActive(false);
            _go.SetActive(false);
        }

        public void Show() { RefreshAll(); _go.SetActive(true); }

        void RefreshAll() { foreach (var r in _rows) Refresh(r); }

        void Refresh(Row r)
        {
            float v = (float)r.Field.GetValue(_live);
            r.Value.text = v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            r.Fill.sizeDelta = new Vector2(700f * Mathf.Clamp01(v / r.Max), 14f);
        }

        void Save()
        {
            try { File.WriteAllText(_path, JsonConvert.SerializeObject(_live, Formatting.Indented)); Debug.Log("ARROWS_TUNING saved " + _path); }
            catch (Exception e) { Debug.LogWarning("Arrows: could not save tuning: " + e.Message); }
        }

        void ResetToDefaults()
        {
            var d = new MotionTuning();
            foreach (var r in _rows) r.Field.SetValue(_live, r.Field.GetValue(d));
            RefreshAll();
        }

        public void Update() { }

        public bool Pointer(Vector2 pos, bool pressed, bool released, bool down, out UiButton button)
        {
            button = null;
            foreach (var b in new[] { _save, _reset, _close }) if (b.Contains(pos)) { button = b; break; }
            if (pressed && button == null)
                foreach (var r in _rows) if (RectTransformUtility.RectangleContainsScreenPoint(r.Track, pos, null)) { _drag = r; break; }
            if (released) _drag = null;
            if (_drag != null && down)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_drag.Track, pos, null, out var local);
                float f = Mathf.Clamp01((local.x - _drag.Track.rect.xMin) / _drag.Track.rect.width);
                _drag.Field.SetValue(_live, f * _drag.Max);
                Refresh(_drag);
            }
            return true;
        }
    }
}
