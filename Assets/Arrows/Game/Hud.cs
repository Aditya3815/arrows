using System;
using System.Collections.Generic;
using Arrows.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Arrows.Game
{
    /// <summary>
    /// The HUD, built from code on a 780 x 1688 reference canvas: hearts, title, cables left, level progress, hint and switch buttons, a settings
    /// panel (sound, haptics, reduced motion; dev: view switch, tuning sliders) and the quiet end-of-level card. Dark theme only, mono caps with wide
    /// tracking. Pointer events come from <see cref="GameController"/> (no EventSystem), so a HUD press never reaches the board.
    /// </summary>
    public sealed class Hud
    {
        public const float RefW = 780f, RefH = 1688f;

        public Canvas Canvas { get; }
        public event Action HintPressed, SwitchPressed, CardPressed, UiTapped;

        readonly Transform _root;
        readonly UiButton _hint, _switch, _settings;
        readonly Image[] _hearts = new Image[3];
        readonly int[] _heartState = new int[3];      // 0 full, 1 cracking, 2 empty
        readonly int[] _crackFrames = new int[3];
        readonly Text _title, _sub, _hintText;
        readonly RectTransform _fill;
        const float BarX = 170f, BarY = 1224f, BarW = 440f;

        // settings panel
        readonly GameObject _settingsPanel;
        readonly UiButton _soundBtn, _hapticsBtn, _reducedBtn, _viewBtn, _tuningBtn, _closeSettings;
        readonly TuningPanel _tuningPanel;
        // card
        readonly GameObject _card; readonly Text _cardTitle, _cardDetail; readonly UiButton _cardButton;

        UiButton _pressed;
        string _lastTitle, _lastSub; int _lastLeft = -1, _lastHints = -1; float _lastProgress = -1f;

        public bool ModalOpen => _settingsPanel.activeSelf || _tuningPanel.Visible || _card.activeSelf;

        public Hud(Transform parent, MotionTuning tuning, string tuningPath)
        {
            UiKit.Init();
            var go = new GameObject("Hud");
            go.transform.SetParent(parent, false);
            Canvas = go.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay; Canvas.sortingOrder = 10;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(RefW, RefH); scaler.matchWidthOrHeight = 0.5f;
            _root = go.transform;

            // top row: hearts, title, settings
            var pill = UiKit.Rect(_root, "HeartsPill", 40, 112, 190, 88);
            UiKit.Box(pill, "Shadow", 0, 6, 190, 88, new Color(0, 0, 0, 0.5f), true);
            UiKit.Box(pill, "Frame", 0, 0, 190, 88, UiKit.Frame, true);
            UiKit.Box(pill, "Face", 2, 2, 186, 84, UiKit.Hex("#232930"), true);
            for (int i = 0; i < 3; i++)
            {
                _hearts[i] = UiKit.Box(pill, "Heart" + i, 22 + i * 54, 22, 44, 44, Color.white, false);
                _hearts[i].sprite = UiKit.HeartFull;
            }
            _title = UiKit.Label(_root, "Title", 190, 108, 400, 50, 32, UiKit.Cream, TextAnchor.MiddleCenter);
            _sub = UiKit.Label(_root, "Sub", 190, 160, 400, 36, 20, UiKit.Dim, TextAnchor.MiddleCenter);
            _settings = new UiButton(_root, "Settings", 653, 112, 87, 88, "SET", 20);

            // progress
            UiKit.Box(_root, "BarTrack", BarX, BarY, BarW, 10, UiKit.BoardCol, true);
            var fill = UiKit.Box(_root, "BarFill", BarX, BarY, 0, 10, UiKit.Ochre, true);
            _fill = fill.rectTransform;

            // bottom buttons
            _switch = new UiButton(_root, "Switch", 40, 1500, 337, 108, "SWITCH", 26);
            _hint = new UiButton(_root, "Hint", 402, 1500, 338, 108, "HINT", 28);
            _hintText = null;

            _settings.Clicked = OpenSettings;
            _switch.Clicked = () => SwitchPressed?.Invoke();
            _hint.Clicked = () => HintPressed?.Invoke();

            // settings panel
            _settingsPanel = Panel("SettingsPanel", 90, 300, 600, 860, "SETTINGS", out var sp);
            _soundBtn = new UiButton(sp, "Sound", 30, 120, 540, 84, "SOUND", 24);
            _hapticsBtn = new UiButton(sp, "Haptics", 30, 224, 540, 84, "HAPTICS", 24);
            _reducedBtn = new UiButton(sp, "Reduced", 30, 328, 540, 84, "REDUCED MOTION", 24);
            _viewBtn = new UiButton(sp, "View", 30, 432, 540, 84, "VIEW", 24);
            _tuningBtn = new UiButton(sp, "Tuning", 30, 536, 540, 84, "MOTION TUNING", 24);
            _closeSettings = new UiButton(sp, "Close", 30, 700, 540, 84, "CLOSE", 24);
            _viewBtn.SetVisible(Debug.isDebugBuild); _tuningBtn.SetVisible(Debug.isDebugBuild);
            _soundBtn.Clicked = () => { GameSettings.Sound = !GameSettings.Sound; RefreshSettings(); };
            _hapticsBtn.Clicked = () => { GameSettings.Haptics = !GameSettings.Haptics; RefreshSettings(); };
            _reducedBtn.Clicked = () => { GameSettings.ReducedMotion = !GameSettings.ReducedMotion; RefreshSettings(); };
            _viewBtn.Clicked = () => { GameSettings.DebugView = !GameSettings.DebugView; RefreshSettings(); };
            _tuningBtn.Clicked = () => { _settingsPanel.SetActive(false); _tuningPanel.Show(); };
            _closeSettings.Clicked = () => _settingsPanel.SetActive(false);
            _settingsPanel.SetActive(false);

            _tuningPanel = new TuningPanel(_root, tuning, tuningPath);

            // end-of-level card
            _card = Panel("Card", 130, 640, 520, 360, "", out var cp);
            _cardTitle = UiKit.Label(cp, "CardTitle", 0, 52, 520, 70, 44, UiKit.Cream, TextAnchor.MiddleCenter);
            _cardDetail = UiKit.Label(cp, "CardDetail", 0, 138, 520, 40, 20, UiKit.Dim, TextAnchor.MiddleCenter);
            _cardButton = new UiButton(cp, "CardButton", 90, 230, 340, 88, "NEXT", 26);
            _cardButton.Clicked = () => CardPressed?.Invoke();
            _card.SetActive(false);
            RefreshSettings();
        }

        GameObject Panel(string name, float x, float y, float w, float h, string title, out Transform content)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_root, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var dim = go.AddComponent<Image>(); dim.color = new Color(UiKit.ScreenBg.r, UiKit.ScreenBg.g, UiKit.ScreenBg.b, 0.82f); dim.raycastTarget = false;
            var box = UiKit.Rect(go.transform, "Box", x, y, w, h);
            UiKit.Box(box, "Shadow", 0, 10, w, h, new Color(0, 0, 0, 0.55f), true);
            UiKit.Box(box, "Frame", 0, 0, w, h, UiKit.Frame, true);
            UiKit.Box(box, "Face", 3, 3, w - 6, h - 6, UiKit.Hex("#1c2127"), true);
            if (title.Length > 0) UiKit.Label(box, "Title", 0, 36, w, 50, 30, UiKit.Cream, TextAnchor.MiddleCenter, UiKit.Track(title));
            content = box;
            return go;
        }

        void OpenSettings() { RefreshSettings(); _settingsPanel.SetActive(true); }

        void RefreshSettings()
        {
            _soundBtn.SetLabel("SOUND  " + (GameSettings.Sound ? "ON" : "OFF"));
            _hapticsBtn.SetLabel("HAPTICS  " + (GameSettings.Haptics ? "ON" : "OFF"));
            _reducedBtn.SetLabel("REDUCED MOTION  " + (GameSettings.ReducedMotion ? "ON" : "OFF"));
            _viewBtn.SetLabel("VIEW  " + (GameSettings.DebugView ? "DEBUG" : "3D"));
        }

        // ---------------------------------------------------------------- state from the controller

        public void SetLevel(string title, string subtitle, int cablesLeft, int hearts, int hintsLeft, string switchLabel)
        {
            _lastTitle = null; _lastSub = null; _lastLeft = -1; _lastHints = -1; _lastProgress = -1f;
            SetTitle(title); _titleSub = subtitle;
            SetCablesLeft(cablesLeft); SetHearts(hearts, false); SetHints(hintsLeft); SetProgress(0f);
            _switch.SetLabel(switchLabel);
            _card.SetActive(false);
        }
        string _titleSub = "";

        void SetTitle(string t) { string tr = UiKit.Track(t.ToUpperInvariant()); if (tr != _lastTitle) { _lastTitle = tr; _title.text = tr; } }

        public void SetCablesLeft(int n)
        {
            if (n == _lastLeft) return;
            _lastLeft = n;
            string s = UiKit.Track((_titleSub.Length > 0 ? _titleSub.ToUpperInvariant() + " · " : "") + n + (n == 1 ? " CABLE LEFT" : " CABLES LEFT"));
            _sub.text = s;
        }

        public void SetHints(int n)
        {
            if (n == _lastHints) return;
            _lastHints = n;
            _hint.SetLabel("HINT · " + n);
        }

        public void SetProgress(float p)
        {
            p = Mathf.Clamp01(p);
            if (Mathf.Abs(p - _lastProgress) < 1e-4f) return;
            _lastProgress = p;
            _fill.sizeDelta = new Vector2(BarW * p, 10f);
        }

        /// <summary>Hearts left. A lost heart cracks for two frames, then goes dark (no flash, no shake).</summary>
        public void SetHearts(int count, bool animate)
        {
            for (int i = 0; i < _hearts.Length; i++)
            {
                if (i < count) { _heartState[i] = 0; _hearts[i].sprite = UiKit.HeartFull; }
                else if (_heartState[i] == 0 && animate) { _heartState[i] = 1; _crackFrames[i] = 2; _hearts[i].sprite = UiKit.HeartCrack; }
                else if (_heartState[i] != 1) { _heartState[i] = 2; _hearts[i].sprite = UiKit.HeartEmpty; }
            }
        }

        public void ShowCard(bool won, string detail, string button)
        {
            _cardTitle.text = UiKit.Track(won ? "CLEARED" : "OUT OF HEARTS");
            _cardDetail.text = UiKit.Track(detail.ToUpperInvariant());
            _cardButton.SetLabel(button);
            _card.SetActive(true);
        }

        public void HideCard() { _card.SetActive(false); }

        /// <summary>Per frame: advances the two-frame heart crack.</summary>
        public void Update()
        {
            for (int i = 0; i < _hearts.Length; i++)
                if (_heartState[i] == 1 && --_crackFrames[i] <= 0) { _heartState[i] = 2; _hearts[i].sprite = UiKit.HeartEmpty; }
            _tuningPanel.Update();
        }

        // ---------------------------------------------------------------- pointer

        List<UiButton> _active = new List<UiButton>(8);

        /// <summary>Returns true when the pointer belongs to the HUD (a press on a button/panel, or any press while a panel is open).</summary>
        public bool Pointer(Vector2 pos, bool pressed, bool released, bool down)
        {
            if (_tuningPanel.Visible)
            {
                bool used = _tuningPanel.Pointer(pos, pressed, released, down, out var tp);
                if (tp != null) HandleButton(tp, pos, pressed, released);
                return true | used;
            }

            _active.Clear();
            if (_settingsPanel.activeSelf) { _active.Add(_soundBtn); _active.Add(_hapticsBtn); _active.Add(_reducedBtn); _active.Add(_viewBtn); _active.Add(_tuningBtn); _active.Add(_closeSettings); }
            else if (_card.activeSelf) _active.Add(_cardButton);
            else { _active.Add(_hint); _active.Add(_switch); _active.Add(_settings); }

            UiButton hit = null;
            foreach (var b in _active) if (b.Contains(pos)) { hit = b; break; }
            HandleButton(hit, pos, pressed, released);
            if (released && _pressed != null) { _pressed.SetPressed(false); _pressed = null; }
            return hit != null || ModalOpen;
        }

        void HandleButton(UiButton hit, Vector2 pos, bool pressed, bool released)
        {
            if (pressed && hit != null) { _pressed = hit; hit.SetPressed(true); UiTapped?.Invoke(); }
            else if (released && _pressed != null)
            {
                var p = _pressed; _pressed = null; p.SetPressed(false);
                if (p.Contains(pos)) p.Clicked?.Invoke();
            }
        }
    }
}
