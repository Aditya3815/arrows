using System;
using System.Collections.Generic;
using Arrows.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Arrows.Game
{
    /// <summary>
    /// Glue: pointer input -> picking -> <see cref="GameSession"/> (the logic commits at once) -> events drive the view, audio, haptics, telemetry and HUD.
    /// Holds no game rules. A cable that is bumping ignores repeat taps (the session decides). Dev launch flag <c>autoplay</c> drives the same entry points.
    /// </summary>
    public sealed class GameController : MonoBehaviour
    {
        const float PickRadius = 0.85f;

        MotionTuning _tuning = new MotionTuning();
        BoardStage _stage; IBoardView _view; Hud _hud; AudioDirector _director; AudioPlayer _audio; ITelemetry _telemetry; PerfOverlay _perf;
        IReadOnlyList<LevelEntry> _levels;
        PlayerProgress _progress; IRewardedAd _ads;
        TeachingCoach _coach = new TeachingCoach(false, 0);
        int _levelIndex; GameSession _session;
        double _clockMs; double _frozenUntilReal; bool _viewIsDebug;
        double _levelStartMs; bool _levelEnded;
        SessionPhase _lastPhase;
        int _shownHint = -1;
        AutoplayDriver _auto;

        readonly List<SlidePlan> _plans = new List<SlidePlan>();
        struct Scheduled { public double AtMs; public int Kind; public int Arg; }       // 0 sound, 1 haptic, 2 heart loss
        readonly List<Scheduled> _scheduled = new List<Scheduled>();

        public GameSession Session => _session;
        public double Clock => _clockMs;
        public int LevelIndex => _levelIndex;
        public int LevelCount => _levels.Count;
        public bool Frozen => Time.realtimeSinceStartupAsDouble < _frozenUntilReal;
        public IBoardView View => _view;

        void Awake()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.orientation = ScreenOrientation.Portrait;

            BoardStage.ConfigureRenderPipeline();
            DisableSceneDefaults();
            UiKit.Init();
            TuningPanel.Load(_tuning);

            _levels = LevelCatalog.Playlist();
            _stage = BoardStage.Create(transform);
            _telemetry = GameTelemetry.Create();
            _director = new AudioDirector(new SeededRandom(20241210));
            _audio = new AudioPlayer(transform, _director);
            _hud = new Hud(transform, _tuning, TuningPanel.FilePath);
            _hud.HintPressed += OnHint; _hud.UndoPressed += OnUndo; _hud.CardPressed += OnCardButton;
            _hud.DevLoadLevel += i => LoadLevel(i);
            _hud.LevelChosen += i => LoadLevel(i);
            _hud.RevivePressed += OnRevive;
            _progress = ProgressStore.Load(_levels.Count);
            _hud.BindProgress(_progress);
            _ads = new PlaceholderRewardedAd();               // PLACEHOLDER: grants the reward at once, swap for the ad SDK
            _hud.DevPerfToggled += on => { if (_perf != null) _perf.Visible = on; };
            _hud.UiTapped += () => { Sound(SoundEvent.UiTap); Haptics.Perform(HapticKind.Tick); _perf?.MarkEvent(); };
            GameSettings.Changed += OnSettingsChanged;
            if (Debug.isDebugBuild) { _perf = new PerfOverlay(_hud.Canvas.transform); _perf.Visible = LaunchArgs.Get("perf") == "on" || !string.IsNullOrEmpty(LaunchArgs.Get("autoplay")); }

            // start level: --level <1-based number or key> for tests, otherwise the first level the player has not cleared yet (the last one when all are cleared)
            int start = Mathf.Clamp(_progress.FirstUncleared, 0, _levels.Count - 1);
            string levelArg = LaunchArgs.Get("level");
            if (!string.IsNullOrEmpty(levelArg)) start = IndexOf(levelArg, start);
            string auto = LaunchArgs.Get("autoplay");
            if (!string.IsNullOrEmpty(auto)) _auto = new AutoplayDriver(this, auto == "shots");
            if (LaunchArgs.Get("view") == "debug") GameSettings.DebugView = true;
            if (LaunchArgs.Get("view") == "3d") GameSettings.DebugView = false;
            Debug.Log("ARROWS_BOOT view=" + (GameSettings.DebugView ? "debug" : "3d") + " autoplay=" + (auto ?? "off") + " font=" + (UiKit.UsingFallbackFont ? "fallback" : "JetBrainsMono") + " screen=" + Screen.width + "x" + Screen.height);
            LoadLevel(start);
        }

        static void DisableSceneDefaults()
        {
            foreach (var c in FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) c.gameObject.SetActive(false);
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) l.gameObject.SetActive(false);
        }

        int IndexOf(string arg, int fallback)
        {
            if (int.TryParse(arg, out int n) && n >= 1 && n <= _levels.Count) return n - 1;
            for (int i = 0; i < _levels.Count; i++) if (string.Equals(_levels[i].Key, arg, StringComparison.OrdinalIgnoreCase)) return i;
            return fallback;
        }

        // ------------------------------------------------------------------ levels

        public void LoadLevel(int index)
        {
            if (_session != null && !_levelEnded) EndLevel("quit");
            index = ((index % _levels.Count) + _levels.Count) % _levels.Count;
            _levelIndex = index;
            var entry = _levels[index];
            var level = entry.Level;
            _session = new GameSession(level, _tuning);
            _plans.Clear(); _scheduled.Clear();

            bool wantDebug = GameSettings.DebugView;
            if (_view == null || wantDebug != _viewIsDebug)
            {
                _view?.Dispose();
                _view = wantDebug ? (IBoardView)new DebugBoardView(_stage) : new Board3DView(_stage);
                _viewIsDebug = wantDebug;
            }
            _view.SetReducedMotion(GameSettings.ReducedMotion);
            _view.SetLevel(level, _session.State.Alive, entry.Colours, _tuning);
            _hud.SetLevel(entry.Title, entry.Subtitle, _session.CablesLeft, _session.State.Hearts, _session.HintsLeft);
            _hud.SetLevelPicker(_levels.Count, index);
            _lastPhase = SessionPhase.Playing; _shownHint = -1; _levelEnded = false;
            _coach = new TeachingCoach(_auto == null && Teaching.Applies(index, level.Mirrors.Length > 0, _progress, TipStore.MirrorDone), _clockMs);
            _levelStartMs = _clockMs;
            _telemetry.LevelStart(level.Name, level.Hearts);
            _perf?.MarkEvent();
            Debug.Log("ARROWS_LEVEL " + entry.Title + " (" + level.Name + ") cables=" + level.Arrows.Length + " " + level.W + "x" + level.H + " view=" + _view.Name);
        }

        void EndLevel(string outcome)
        {
            if (_levelEnded) return;
            _levelEnded = true;
            _telemetry.LevelEnd(_session.Level.Name, outcome, _session.State.Moves, _session.State.Mistakes, (long)(_clockMs - _levelStartMs));
        }

        // ------------------------------------------------------------------ buttons

        void OnHint()
        {
            int id = _session.UseHint(_clockMs);
            if (id < 0) return;
            _coach.Activity(_clockMs);
            _telemetry.HintUsed(_session.Level.Name, id);
            Sound(SoundEvent.Hint);
            _hud.SetHints(_session.HintsLeft);
            _perf?.MarkEvent();
        }

        void OnUndo()
        {
            int id = _session.Undo(_clockMs);
            if (id < 0) return;
            _view.Restore(id);
            _telemetry.UndoUsed(_session.Level.Name, id, _session.UndoDepth);
            _hud.SetCablesLeft(_session.CablesLeft); _hud.SetProgress((float)_session.Progress);
            _perf?.MarkEvent();
        }

        // Revive: the player watches a rewarded ad (placeholder grants it at once), then the failed level goes on with one heart.
        void OnRevive()
        {
            var session = _session;
            if (!session.CanRevive) return;
            _ads.Show(earned =>
            {
                if (!earned || session != _session || !session.Revive()) return;       // ad skipped, or the player left the level meanwhile
                _view.SetFailed(false);
                _hud.HideCard();
                _hud.SetHearts(session.State.Hearts, false);
                _hud.SetCablesLeft(session.CablesLeft);
                _lastPhase = SessionPhase.Playing;
                _levelEnded = false;                                                    // the level is running again: its real end is still to come
                _telemetry.Revive(session.Level.Name, session.State.Hearts);
                _perf?.MarkEvent();
            });
        }

        void OnCardButton()
        {
            // cleared: the next level of the play-list (wraps after the last); failed: try the same one again
            bool won = _session.Phase == SessionPhase.Cleared;
            LoadLevel(won ? _levelIndex + 1 : _levelIndex);
        }

        void OnSettingsChanged()
        {
            _audio.ApplySettings();
            _view.SetReducedMotion(GameSettings.ReducedMotion);
            if (GameSettings.DebugView != _viewIsDebug && _session != null)
            {
                // swap the view in place, keeping the game: redraw the cables that are still on the board
                var entry = _levels[_levelIndex];
                var level = entry.Level;
                _view.Dispose();
                _viewIsDebug = GameSettings.DebugView;
                _view = _viewIsDebug ? (IBoardView)new DebugBoardView(_stage) : new Board3DView(_stage);
                _view.SetReducedMotion(GameSettings.ReducedMotion);
                _view.SetLevel(level, _session.State.Alive, entry.Colours, _tuning);
                _plans.Clear();
            }
        }

        // ------------------------------------------------------------------ frame

        public void Freeze(double seconds) { _frozenUntilReal = Time.realtimeSinceStartupAsDouble + seconds; }

        void Update()
        {
            _perf?.BeginFrame();
            if (!Frozen) _clockMs += Time.unscaledDeltaTime * 1000.0;
            double now = _clockMs;

            PollPointer();
            _auto?.Update(now);
            RunScheduled(now);
            _session.Update(now);
            OnPhase(now);
            if (_coach.Due(now) && _session.Phase == SessionPhase.Playing && !_hud.ModalOpen && _session.ShowFreeHint(now) >= 0) _perf?.MarkEvent();

            int hl = _session.HintHighlight(now);
            if (hl != _shownHint) { _view.SetHint(hl); _shownHint = hl; }
            _view.Tick(now);

            // friction follows the fastest sliding cable
            float speed = 0f;
            for (int i = _plans.Count - 1; i >= 0; i--)
            {
                var p = _plans[i];
                if (now >= p.FinishMs) { _plans.RemoveAt(i); continue; }
                speed = Mathf.Max(speed, (float)p.SpeedAt(now));
            }
            _audio.Begin(_director.UpdateFriction(now, speed));
            _audio.Update();

            _hud.SetProgress((float)_session.Progress);
            _hud.SetCablesLeft(_session.CablesLeft);
            _hud.SetUndoEnabled(_session.CanUndo(now));
            _hud.Update();
            if (_perf != null) { _perf.Extra = "view " + _view.Name + "  moving " + _view.MovingCount; _perf.EndFrame(); }
        }

        // ---- pointer: taps, and on zoomable boards (small cells such as the Dog) pinch-zoom, one-finger pan and two-finger-tap reset
        bool _tapCandidate, _tapMoved, _pinchActive;
        Vector2 _tapStart, _lastPos, _pinchPrevMid;
        float _tapT, _pinchPrevDist, _pinchStartT, _pinchTravel;
        float DragSlopPx => Mathf.Max(12f, 12f * (Screen.dpi > 1f ? Screen.dpi / 160f : 1f));

        void PollPointer()
        {
            if (_stage.ZoomEnabled)
            {
                var mouse = Mouse.current;
                if (mouse != null) { float wheel = mouse.scroll.ReadValue().y; if (Mathf.Abs(wheel) > 0.01f) { var mp = mouse.position.ReadValue(); _stage.Gesture(mp, mp, Mathf.Pow(1.1f, wheel / 120f)); } }
                if (PollPinch()) { _tapCandidate = false; return; }
            }
            var ptr = Pointer.current;
            if (ptr == null) return;
            bool pressed = ptr.press.wasPressedThisFrame, released = ptr.press.wasReleasedThisFrame, down = ptr.press.isPressed;
            if (!pressed && !released && !down) return;
            Vector2 pos = ptr.position.ReadValue();
            bool consumed = _hud.Pointer(pos, pressed, released, down);
            if (!_stage.ZoomEnabled)
            {
                if (pressed && !consumed) TapAtScreen(pos);                     // taps commit on press: instant
                return;
            }
            // zoomable board: a press may still become a pinch or a pan, so a tap commits on release
            if (pressed) { _tapCandidate = !consumed; _tapMoved = false; _tapStart = pos; _lastPos = pos; _tapT = Time.unscaledTime; }
            else if (down && _tapCandidate)
            {
                if (!_tapMoved && (pos - _tapStart).magnitude > DragSlopPx) _tapMoved = true;
                if (_tapMoved && _stage.Zoom.Zoomed) _stage.Gesture(_lastPos, pos, 1f);
                _lastPos = pos;
            }
            if (released)
            {
                if (_tapCandidate && !_tapMoved && Time.unscaledTime - _tapT < 0.5f) TapAtScreen(pos);
                _tapCandidate = false;
            }
        }

        /// <summary>Two fingers down: pinch-zoom about their midpoint and pan with it. A quick two-finger tap resets the zoom. True while a pinch owns the touches.</summary>
        bool PollPinch()
        {
            var ts = Touchscreen.current;
            if (ts == null) return false;
            int n = 0; Vector2 a = default, b = default;
            foreach (var t in ts.touches)
            {
                if (!t.press.isPressed) continue;
                if (n == 0) a = t.position.ReadValue(); else if (n == 1) b = t.position.ReadValue();
                n++;
            }
            if (n >= 2)
            {
                float dist = Mathf.Max(1f, (a - b).magnitude); Vector2 mid = (a + b) * 0.5f;
                if (!_pinchActive) { _pinchActive = true; _pinchStartT = Time.unscaledTime; _pinchTravel = 0f; }
                else
                {
                    _stage.Gesture(_pinchPrevMid, mid, dist / _pinchPrevDist);
                    _pinchTravel += (mid - _pinchPrevMid).magnitude + Mathf.Abs(dist - _pinchPrevDist);
                }
                _pinchPrevDist = dist; _pinchPrevMid = mid;
                return true;
            }
            if (_pinchActive)
            {
                if (n == 0)
                {
                    _pinchActive = false;
                    if (Time.unscaledTime - _pinchStartT < 0.25f && _pinchTravel < 20f) _stage.ResetZoom();
                }
                return true;                                                   // a leftover finger after the pinch does nothing
            }
            return false;
        }

        public void TapAtScreen(Vector2 screen)
        {
            if (!_view.TryScreenToBoard(screen, out var board)) return;
            int id = Picking.Nearest(_session.Level, _session.State.Alive, board.x, board.y, PickRadius);
            if (id >= 0) TapArrow(id);
        }

        /// <summary>Taps a cable (the same path the pointer takes). Returns the outcome.</summary>
        public TapOutcome TapArrow(int id)
        {
            double now = _clockMs;
            var o = _session.Tap(id, now);
            if (!o.Accepted) return o;
            _coach.Activity(now);
            _perf?.MarkEvent();
            var level = _session.Level;
            foreach (var e in o.Events)
            {
                switch (e.Kind)
                {
                    case EventKind.Slide:
                        _audio.Begin(_director.Handle(new[] { e }, now));
                        Haptics.Perform(HapticKind.Tick);
                        _view.StartSlide(id, o.Plan);
                        _plans.Add(o.Plan);
                        var geo = _session.State.Geo[id];
                        _scheduled.Add(new Scheduled { AtMs = o.Plan.TimeAtAdvanceMs(geo.Ray.Length + 0.5), Kind = 0, Arg = (int)SoundEvent.Exit });
                        break;
                    case EventKind.Blocked:
                        _view.StartBump(id, o.BumpGap, o.Blockers, now);
                        _scheduled.Add(new Scheduled { AtMs = o.ContactAtMs, Kind = 0, Arg = (int)SoundEvent.Blocked });
                        _scheduled.Add(new Scheduled { AtMs = o.ContactAtMs, Kind = 1, Arg = (int)HapticKind.Heavy });
                        _telemetry.Mistake(level.Name, id, o.BumpGap, _session.State.Hearts);
                        break;
                    case EventKind.Heart:
                        _scheduled.Add(new Scheduled { AtMs = o.ContactAtMs, Kind = 2, Arg = e.Hearts });
                        _scheduled.Add(new Scheduled { AtMs = o.ContactAtMs + 60, Kind = 0, Arg = (int)SoundEvent.HeartLoss });
                        break;
                    case EventKind.Fail:
                        _telemetry.FailReason(level.Name, e.Reason ?? "hearts");
                        break;
                }
            }
            return o;
        }

        void RunScheduled(double now)
        {
            for (int i = _scheduled.Count - 1; i >= 0; i--)
            {
                var s = _scheduled[i];
                if (now < s.AtMs) continue;
                _scheduled.RemoveAt(i);
                _perf?.MarkEvent();
                if (s.Kind == 0) Sound((SoundEvent)s.Arg);
                else if (s.Kind == 1) Haptics.Perform((HapticKind)s.Arg);
                else _hud.SetHearts(s.Arg, true);
            }
        }

        void Sound(SoundEvent e) { _audio.Begin(_director.Play(e, _clockMs)); }

        void OnPhase(double now)
        {
            var phase = _session.Phase;
            if (phase == SessionPhase.SlidingOut || phase == SessionPhase.Cleared) _view.SetSlideOut((float)_session.SlideOutProgress(now));
            if (phase == _lastPhase) return;
            _lastPhase = phase;
            _perf?.MarkEvent();
            switch (phase)
            {
                case SessionPhase.SlidingOut:
                    Sound(SoundEvent.Win); Haptics.Perform(HapticKind.Click);
                    EndLevel("won");
                    RecordStars();
                    if (_auto == null && _session.Level.Mirrors.Length > 0) TipStore.MirrorDone = true;
                    break;
                case SessionPhase.Cleared:
                    _hud.SetProgress(1f);
                    _hud.ShowCard(true, _session.State.Mistakes == 0 ? "NO MISTAKES" : _session.State.Mistakes + (_session.State.Mistakes == 1 ? " MISTAKE" : " MISTAKES"), "NEXT", Stars.For(_session.State.Mistakes), false);
                    break;
                case SessionPhase.Failed:
                    _view.SetFailed(true);
                    EndLevel("failed");
                    _hud.ShowCard(false, _levels[_levelIndex].Title, "AGAIN", -1, _session.CanRevive);
                    break;
            }
        }

        // Saves the stars of the level just won. Autoplay (test runs) never touches the player's saved progress.
        void RecordStars()
        {
            if (_auto != null) return;
            if (_progress.Record(_levelIndex, Stars.For(_session.State.Mistakes))) ProgressStore.Save(_progress);
        }

        void OnDestroy() { GameSettings.Changed -= OnSettingsChanged; }
    }
}
