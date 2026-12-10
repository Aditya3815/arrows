using System;
using System.Collections.Generic;
using Arrows.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Arrows.Game
{
    /// <summary>
    /// The HUD, built from code on a 780 x 1688 reference canvas, laid out like the mockups: back button top left, title and "N CABLES LEFT" in the
    /// middle, hint bulb top right, a thin progress bar under the plate, UNDO and HINT at the bottom. Hearts (not in the mockups) sit in the empty band
    /// between the subtitle and the plate (the plate is always the same 700 px square, so that band is free on every board). Back opens the player menu (sound, haptics, reduced motion); a 800 ms long press on the title opens the hidden dev menu (view switch,
    /// motion tuning, perf overlay, level picker). Dark theme only, mono caps with wide tracking, procedural icons. Pointer events come from
    /// <see cref="GameController"/> (no EventSystem), so a HUD press never reaches the board.
    /// </summary>
    public sealed class Hud
    {
        public const float RefW = 780f, RefH = 1688f;
        public const float DevLongPressSeconds = 0.8f;

        public Canvas Canvas { get; }
        public event Action HintPressed, UndoPressed, CardPressed, UiTapped;
        /// <summary>Dev menu: load the level at this play-list index.</summary>
        public event Action<int> DevLoadLevel;
        /// <summary>The player picked a level in the level-select screen (a play-list index).</summary>
        public event Action<int> LevelChosen;
        /// <summary>The player pressed REVIVE on the fail card (the controller shows the rewarded ad).</summary>
        public event Action RevivePressed;
        /// <summary>Dev menu: the perf overlay was switched on or off.</summary>
        public event Action<bool> DevPerfToggled;

        readonly Transform _root;
        readonly UiButton _back, _bulb, _undo, _hint;
        readonly Image[] _hearts = new Image[3];
        readonly int[] _heartState = new int[3];      // 0 full, 1 cracking, 2 empty
        readonly int[] _crackFrames = new int[3];
        readonly Text _title, _sub;
        readonly RectTransform _fill, _titleHit;
        public const float BarX = 169f, BarY = 1224f, BarW = 440f, BarH = 7f;

        // player menu (back button)
        readonly GameObject _menuPanel;
        readonly UiButton _soundBtn, _hapticsBtn, _reducedBtn, _levelsBtn, _closeMenu;
        // hidden dev menu
        readonly GameObject _devPanel;
        readonly UiButton _viewBtn, _tuningBtn, _perfBtn, _prevLevel, _nextLevel, _loadLevel, _closeDev;
        readonly Text _levelPick;
        readonly TuningPanel _tuningPanel;
        int _pickIndex, _levelCount = 1; bool _perfOn;
        // card
        readonly GameObject _card; readonly Text _cardTitle, _cardDetail;
        readonly UiButton[] _cardButtons = new UiButton[3];       // stacked: [REVIVE] NEXT / AGAIN, [AGAIN], LEVELS
        readonly Action[] _cardActions = new Action[3];
        readonly Image[] _cardStars = new Image[3];
        // level select
        public const int LevelCols = 6, MaxLevelButtons = 42;
        readonly GameObject _levelsPanel;
        readonly UiButton[] _levelBtns = new UiButton[MaxLevelButtons];
        readonly Image[][] _levelStars = new Image[MaxLevelButtons][];
        readonly UiButton _closeLevels, _prevPage, _nextPage; readonly Text _levelsSummary;
        int _page;                                                     // level-select page, MaxLevelButtons levels each
        PlayerProgress _progress;

        UiButton _pressed;
        string _lastTitle; int _lastLeft = -1, _lastHints = -1; float _lastProgress = -1f;
        string _titleSub = "";
        float _titlePressAt = -1f; bool _devOpened;

        public bool ModalOpen => _menuPanel.activeSelf || _devPanel.activeSelf || _tuningPanel.Visible || _card.activeSelf || _levelsPanel.activeSelf;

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

            // top row: back, title + cables left, hint bulb (rects measured on the mockups)
            _back = new UiButton(_root, "Back", 40, 112, 87, 88, "", 20);
            _back.SetIcon(UiKit.IconBack, 46, false);
            _bulb = new UiButton(_root, "Bulb", 653, 112, 87, 88, "", 20);
            _bulb.SetIcon(UiKit.IconBulb, 46, false);
            _title = UiKit.Label(_root, "Title", 190, 108, 400, 50, 32, UiKit.Cream, TextAnchor.MiddleCenter);
            _sub = UiKit.Label(_root, "Sub", 140, 160, 500, 36, 20, UiKit.Dim, TextAnchor.MiddleCenter);
            _titleHit = UiKit.Rect(_root, "TitleHit", 190, 100, 400, 100);

            // progress bar under the plate, ochre fill
            UiKit.Box(_root, "BarTrack", BarX, BarY, BarW, BarH, UiKit.BoardCol, true);
            var fill = UiKit.Box(_root, "BarFill", BarX, BarY, 0, BarH, UiKit.Ochre, true);
            _fill = fill.rectTransform;

            // hearts: centred in the empty band between "N CABLES LEFT" (bottom y 196) and the plate (top y ~470)
            for (int i = 0; i < 3; i++)
            {
                _hearts[i] = UiKit.Box(_root, "Heart" + i, 324 + i * 48, 236, 36, 36, Color.white, false);
                _hearts[i].sprite = UiKit.HeartFull;
            }

            // bottom buttons
            _undo = new UiButton(_root, "Undo", 40, 1500, 337, 108, "UNDO", 28);
            _undo.SetIcon(UiKit.IconUndo, 44, true);
            _hint = new UiButton(_root, "Hint", 402, 1500, 338, 108, "HINT", 28);
            _hint.SetIcon(UiKit.IconBulb, 44, true);

            _back.Clicked = OpenMenu;
            _bulb.Clicked = () => HintPressed?.Invoke();
            _hint.Clicked = () => HintPressed?.Invoke();
            _undo.Clicked = () => UndoPressed?.Invoke();
            _undo.SetEnabled(false);

            // player menu
            _menuPanel = Panel("MenuPanel", 90, 380, 600, 640, "MENU", out var mp);
            _soundBtn = new UiButton(mp, "Sound", 30, 110, 540, 84, "SOUND", 24);
            _hapticsBtn = new UiButton(mp, "Haptics", 30, 204, 540, 84, "HAPTICS", 24);
            _reducedBtn = new UiButton(mp, "Reduced", 30, 298, 540, 84, "REDUCED MOTION", 24);
            _levelsBtn = new UiButton(mp, "Levels", 30, 392, 540, 84, "LEVELS", 24);
            _closeMenu = new UiButton(mp, "Close", 30, 520, 540, 84, "CLOSE", 24);
            _soundBtn.Clicked = () => { GameSettings.Sound = !GameSettings.Sound; RefreshMenu(); };
            _hapticsBtn.Clicked = () => { GameSettings.Haptics = !GameSettings.Haptics; RefreshMenu(); };
            _reducedBtn.Clicked = () => { GameSettings.ReducedMotion = !GameSettings.ReducedMotion; RefreshMenu(); };
            _levelsBtn.Clicked = OpenLevels;
            _closeMenu.Clicked = () => _menuPanel.SetActive(false);
            _menuPanel.SetActive(false);

            // hidden dev menu
            _devPanel = Panel("DevPanel", 90, 300, 600, 860, "DEV", out var dp);
            _viewBtn = new UiButton(dp, "View", 30, 120, 540, 84, "VIEW", 24);
            _tuningBtn = new UiButton(dp, "Tuning", 30, 224, 540, 84, "MOTION TUNING", 24);
            _perfBtn = new UiButton(dp, "Perf", 30, 328, 540, 84, "PERF OVERLAY", 24);
            _prevLevel = new UiButton(dp, "Prev", 30, 472, 110, 84, "<", 28);
            _levelPick = UiKit.Label(dp, "Pick", 150, 472, 300, 84, 24, UiKit.Cream, TextAnchor.MiddleCenter);
            _nextLevel = new UiButton(dp, "Next", 460, 472, 110, 84, ">", 28);
            _loadLevel = new UiButton(dp, "Load", 30, 576, 540, 84, "LOAD LEVEL", 24);
            _closeDev = new UiButton(dp, "Close", 30, 740, 540, 84, "CLOSE", 24);
            _viewBtn.Clicked = () => { GameSettings.DebugView = !GameSettings.DebugView; RefreshDev(); };
            _tuningBtn.Clicked = () => { _devPanel.SetActive(false); _tuningPanel.Show(); };
            _perfBtn.Clicked = () => { _perfOn = !_perfOn; DevPerfToggled?.Invoke(_perfOn); RefreshDev(); };
            _prevLevel.Clicked = () => { _pickIndex = (_pickIndex + _levelCount - 1) % _levelCount; RefreshDev(); };
            _nextLevel.Clicked = () => { _pickIndex = (_pickIndex + 1) % _levelCount; RefreshDev(); };
            _loadLevel.Clicked = () => { _devPanel.SetActive(false); DevLoadLevel?.Invoke(_pickIndex); };
            _closeDev.Clicked = () => _devPanel.SetActive(false);
            _devPanel.SetActive(false);

            _tuningPanel = new TuningPanel(_root, tuning, tuningPath);

            // end-of-level card: title, stars (cleared only), detail line, up to three stacked buttons
            _card = Panel("Card", 130, 560, 520, 580, "", out var cp);
            _cardTitle = UiKit.Label(cp, "CardTitle", 0, 44, 520, 70, 44, UiKit.Cream, TextAnchor.MiddleCenter);
            for (int i = 0; i < 3; i++)
            {
                _cardStars[i] = UiKit.Box(cp, "Star" + i, 144 + i * 84, 126, 64, 64, UiKit.Ochre, false);
                _cardStars[i].sprite = UiKit.Star;
            }
            _cardDetail = UiKit.Label(cp, "CardDetail", 0, 206, 520, 40, 20, UiKit.Dim, TextAnchor.MiddleCenter);
            for (int i = 0; i < 3; i++)
            {
                int slot = i;
                _cardButtons[i] = new UiButton(cp, "CardButton" + i, 90, 262 + i * 98, 340, 88, "", 26);
                _cardButtons[i].Clicked = () => _cardActions[slot]?.Invoke();
            }
            _card.SetActive(false);

            // level select: a grid of numbered buttons with three stars each (drawn after the card so it covers it)
            _levelsPanel = Panel("LevelsPanel", 40, 296, 700, 1180, "LEVELS", out var lp);
            for (int i = 0; i < MaxLevelButtons; i++)
            {
                float x = 30 + (i % LevelCols) * 109, y = 110 + (i / LevelCols) * 124;
                int slot = i;
                _levelBtns[i] = new UiButton(lp, "Level" + i, x, y, 96, 110, (i + 1).ToString(), 26);
                _levelBtns[i].Clicked = () => { int index = _page * MaxLevelButtons + slot; if (index < _levelCount && (_progress == null || _progress.IsUnlocked(index))) { _levelsPanel.SetActive(false); LevelChosen?.Invoke(index); } };
                _levelStars[i] = new Image[3];
                for (int s = 0; s < 3; s++)
                {
                    _levelStars[i][s] = UiKit.Box(lp, "Level" + i + "Star" + s, x + 15 + s * 24, y + 80, 18, 18, UiKit.StarEmpty, false);
                    _levelStars[i][s].sprite = UiKit.Star;
                }
            }
            _levelsSummary = UiKit.Label(lp, "Summary", 0, 980, 700, 40, 20, UiKit.Dim, TextAnchor.MiddleCenter);
            _prevPage = new UiButton(lp, "PrevPage", 30, 1050, 140, 84, "<", 28);
            _closeLevels = new UiButton(lp, "CloseLevels", 190, 1050, 320, 84, "CLOSE", 24);
            _nextPage = new UiButton(lp, "NextPage", 530, 1050, 140, 84, ">", 28);
            _prevPage.Clicked = () => { if (_page > 0) { _page--; RefreshLevels(); } };
            _nextPage.Clicked = () => { if (_page < LevelPages - 1) { _page++; RefreshLevels(); } };
            _closeLevels.Clicked = () => _levelsPanel.SetActive(false);
            _levelsPanel.SetActive(false);
            RefreshMenu();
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
            if (title.Length > 0) UiKit.Label(box, "Title", 0, 36, w, 50, 30, UiKit.Cream, TextAnchor.MiddleCenter, UiKit.Track(title, 30));
            content = box;
            return go;
        }

        void OpenMenu() { RefreshMenu(); _menuPanel.SetActive(true); }
        void OpenDev() { RefreshDev(); _devPanel.SetActive(true); }

        void RefreshMenu()
        {
            _soundBtn.SetLabel("SOUND  " + (GameSettings.Sound ? "ON" : "OFF"));
            _hapticsBtn.SetLabel("HAPTICS  " + (GameSettings.Haptics ? "ON" : "OFF"));
            _reducedBtn.SetLabel("REDUCED MOTION  " + (GameSettings.ReducedMotion ? "ON" : "OFF"));
        }

        void RefreshDev()
        {
            _viewBtn.SetLabel("VIEW  " + (GameSettings.DebugView ? "DEBUG" : "3D"));
            _perfBtn.SetLabel("PERF OVERLAY  " + (_perfOn ? "ON" : "OFF"));
            _levelPick.text = UiKit.Track("LEVEL " + (_pickIndex + 1) + " / " + _levelCount, 24);
        }

        // ---------------------------------------------------------------- state from the controller

        /// <summary>Title is the full text ("LEVEL 24"); subtitle is "" or the shape name ("DOG"), shown as "DOG · 35 CABLES LEFT".</summary>
        public void SetLevel(string title, string subtitle, int cablesLeft, int hearts, int hintsLeft)
        {
            _lastTitle = null; _lastLeft = -1; _lastHints = -1; _lastProgress = -1f;
            SetTitle(title); _titleSub = subtitle ?? "";
            SetCablesLeft(cablesLeft); SetHearts(hearts, false); SetHints(hintsLeft); SetProgress(0f);
            _card.SetActive(false);
        }

        /// <summary>The dev level picker: how many levels there are and which one is playing.</summary>
        public void SetLevelPicker(int count, int current) { _levelCount = Mathf.Max(1, count); _pickIndex = Mathf.Clamp(current, 0, _levelCount - 1); }

        void SetTitle(string t) { string tr = UiKit.Track(t.ToUpperInvariant(), 32); if (tr != _lastTitle) { _lastTitle = tr; _title.text = tr; } }

        public void SetCablesLeft(int n)
        {
            if (n == _lastLeft) return;
            _lastLeft = n;
            _sub.text = UiKit.Track((_titleSub.Length > 0 ? _titleSub.ToUpperInvariant() + " · " : "") + n + (n == 1 ? " CABLE LEFT" : " CABLES LEFT"), 20);
        }

        public void SetHints(int n)
        {
            if (n == _lastHints) return;
            _lastHints = n;
            _hint.SetLabel("HINT · " + n);
        }

        public void SetUndoEnabled(bool on) { _undo.SetEnabled(on); }

        public void SetProgress(float p)
        {
            p = Mathf.Clamp01(p);
            if (Mathf.Abs(p - _lastProgress) < 1e-4f) return;
            _lastProgress = p;
            _fill.sizeDelta = new Vector2(BarW * p, BarH);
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

        /// <summary>The end-of-level card without stars or revive (kept for the editor capture tool).</summary>
        public void ShowCard(bool won, string detail, string button) { ShowCard(won, detail, button, -1, false); }

        /// <summary>
        /// Cleared: title, <paramref name="stars"/> (0-3; negative hides the row), detail, NEXT-style button and LEVELS.
        /// Failed: REVIVE first when <paramref name="canRevive"/>, then the retry button, then LEVELS.
        /// </summary>
        public void ShowCard(bool won, string detail, string button, int stars, bool canRevive)
        {
            _cardTitle.text = UiKit.Track(won ? "CLEARED" : "OUT OF HEARTS", 44);
            _cardDetail.text = UiKit.Track(detail.ToUpperInvariant(), 20);
            bool showStars = won && stars >= 0;
            for (int i = 0; i < 3; i++)
            {
                _cardStars[i].gameObject.SetActive(showStars);
                if (showStars) _cardStars[i].color = i < stars ? UiKit.Ochre : UiKit.StarEmpty;
            }
            int n = 0;
            if (!won && canRevive) CardSlot(n++, "REVIVE · AD", () => RevivePressed?.Invoke());
            CardSlot(n++, button, () => CardPressed?.Invoke());
            CardSlot(n++, "LEVELS", OpenLevels);
            for (; n < _cardButtons.Length; n++) { _cardButtons[n].SetVisible(false); _cardActions[n] = null; }
            _card.SetActive(true);
        }

        void CardSlot(int i, string label, Action action)
        {
            _cardButtons[i].SetVisible(true);
            _cardButtons[i].SetLabel(label);
            _cardActions[i] = action;
        }

        /// <summary>Gives the level-select screen the progress it shows (stars, locks). The same object is kept up to date by the controller.</summary>
        public void BindProgress(PlayerProgress progress) { _progress = progress; }

        /// <summary>Opens the level-select screen (from the menu or the end card).</summary>
        public void OpenLevels()
        {
            _menuPanel.SetActive(false);
            int target = _progress == null ? 0 : Mathf.Min(_progress.FirstUncleared, _levelCount - 1);       // open on the page of the level to play next
            _page = Mathf.Clamp(target / MaxLevelButtons, 0, LevelPages - 1);
            RefreshLevels();
            _levelsPanel.SetActive(true);
        }

        int LevelPages => Mathf.Max(1, (_levelCount + MaxLevelButtons - 1) / MaxLevelButtons);

        void RefreshLevels()
        {
            _page = Mathf.Clamp(_page, 0, LevelPages - 1);
            int first = _page * MaxLevelButtons;
            for (int i = 0; i < MaxLevelButtons; i++)
            {
                int index = first + i;
                bool visible = index < _levelCount;
                _levelBtns[i].SetVisible(visible);
                for (int s = 0; s < 3; s++) _levelStars[i][s].gameObject.SetActive(visible);
                if (!visible) continue;
                _levelBtns[i].SetLabel((index + 1).ToString());
                bool unlocked = _progress == null || _progress.IsUnlocked(index);
                int st = _progress == null ? 0 : _progress.StarsOf(index);
                _levelBtns[i].SetEnabled(unlocked);
                for (int s = 0; s < 3; s++) _levelStars[i][s].color = !unlocked ? UiKit.StarLocked : (s < st ? UiKit.Ochre : UiKit.StarEmpty);
            }
            _prevPage.SetEnabled(_page > 0);
            _nextPage.SetEnabled(_page < LevelPages - 1);
            int total = _progress == null ? 0 : _progress.TotalStars;
            _levelsSummary.text = UiKit.Track("PAGE " + (_page + 1) + " / " + LevelPages + "   STARS " + total + " / " + _levelCount * Stars.Max, 20);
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

        readonly List<UiButton> _active = new List<UiButton>(8);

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
            if (_devPanel.activeSelf) { _active.Add(_viewBtn); _active.Add(_tuningBtn); _active.Add(_perfBtn); _active.Add(_prevLevel); _active.Add(_nextLevel); _active.Add(_loadLevel); _active.Add(_closeDev); }
            else if (_levelsPanel.activeSelf) { foreach (var b in _levelBtns) _active.Add(b); _active.Add(_prevPage); _active.Add(_nextPage); _active.Add(_closeLevels); }
            else if (_menuPanel.activeSelf) { _active.Add(_soundBtn); _active.Add(_hapticsBtn); _active.Add(_reducedBtn); _active.Add(_levelsBtn); _active.Add(_closeMenu); }
            else if (_card.activeSelf) foreach (var b in _cardButtons) _active.Add(b);
            else { _active.Add(_hint); _active.Add(_undo); _active.Add(_back); _active.Add(_bulb); }

            // hidden dev menu: hold the title for 800 ms (only on the plain screen)
            bool onTitle = !ModalOpen && RectTransformUtility.RectangleContainsScreenPoint(_titleHit, pos, null);
            if (pressed && onTitle) { _titlePressAt = Time.unscaledTime; _devOpened = false; }
            if (_titlePressAt >= 0f)
            {
                if (released || !down || !onTitle) _titlePressAt = -1f;
                else if (!_devOpened && Time.unscaledTime - _titlePressAt >= DevLongPressSeconds) { _devOpened = true; _titlePressAt = -1f; OpenDev(); UiTapped?.Invoke(); }
            }
            if (onTitle) return true;

            UiButton hit = null;
            foreach (var b in _active) if (b.Contains(pos)) { hit = b; break; }
            HandleButton(hit, pos, pressed, released);
            if (released && _pressed != null) { _pressed.SetPressed(false); _pressed = null; }
            return hit != null || ModalOpen;
        }

        void HandleButton(UiButton hit, Vector2 pos, bool pressed, bool released)
        {
            if (pressed && hit != null)
            {
                _pressed = hit;
                if (hit.Enabled) { hit.SetPressed(true); UiTapped?.Invoke(); }
            }
            else if (released && _pressed != null)
            {
                var p = _pressed; _pressed = null; p.SetPressed(false);
                if (p.Enabled && p.Contains(pos)) p.Clicked?.Invoke();
            }
        }
    }
}
