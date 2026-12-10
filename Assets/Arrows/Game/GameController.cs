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
        // standard levels use these palette entries (metal is the tip colour, so it is not a cable colour); shape levels a warm subset
        static readonly int[] StandardColours = { 0, 1, 2, 3, 4 };
        static readonly int[] ShapeColours = { Palette.RampBase, Palette.RampBase + 1, Palette.RampBase + 2, Palette.RampBase + 3 };
        const float PickRadius = 0.85f;

        MotionTuning _tuning = new MotionTuning();
        BoardStage _stage; IBoardView _view; Hud _hud; AudioDirector _director; AudioPlayer _audio; ITelemetry _telemetry; PerfOverlay _perf;
        Level[] _levels; string[] _titles; string[] _subtitles; int[][] _palettes;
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
        public int LevelCount => _levels.Length;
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

            LoadLevels();
            _stage = BoardStage.Create(transform);
            _telemetry = GameTelemetry.Create();
            _director = new AudioDirector(new SeededRandom(20241210));
            _audio = new AudioPlayer(transform, _director);
            _hud = new Hud(transform, _tuning, TuningPanel.FilePath);
            _hud.HintPressed += OnHint; _hud.SwitchPressed += OnSwitch; _hud.CardPressed += OnCardButton;
            _hud.UiTapped += () => { Sound(SoundEvent.UiTap); Haptics.Perform(HapticKind.Tick); _perf?.MarkEvent(); };
            GameSettings.Changed += OnSettingsChanged;
            if (Debug.isDebugBuild) _perf = new PerfOverlay(_hud.Canvas.transform);

            string levelArg = LaunchArgs.Get("level");
            int start = 0;
            if (!string.IsNullOrEmpty(levelArg)) start = levelArg.StartsWith("d", StringComparison.OrdinalIgnoreCase) || levelArg == "1" ? 1 : 0;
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

        void LoadLevels()
        {
            var pack = LevelLoader.LoadPack(Resources.Load<TextAsset>("Levels/levels").text);
            var shapes = LevelLoader.LoadPack(Resources.Load<TextAsset>("Levels/levels-shape").text);
            int near = LevelPick.ClosestToCableCount(pack, 11);
            int dog = 0; for (int i = 0; i < shapes.Length; i++) if (shapes[i].Name.IndexOf("Dog", StringComparison.OrdinalIgnoreCase) >= 0) dog = i;
            _levels = new[] { pack[near], shapes[dog] };
            _titles = new[] { pack[near].Name, "Level " + (shapes[dog].Name) };
            _titles[1] = shapes[dog].Name;
            _subtitles = new[] { "", "Shape" };
            _palettes = new[] { StandardColours, ShapeColours };
        }

        // ------------------------------------------------------------------ levels

        public void LoadLevel(int index)
        {
            if (_session != null && !_levelEnded) EndLevel("quit");
            _levelIndex = index;
            var level = _levels[index];
            _session = new GameSession(level, _tuning);
            _plans.Clear(); _scheduled.Clear();
            var assigned = CableColors.Assign(level, _palettes[index].Length);
            var colours = new int[assigned.Length];
            for (int i = 0; i < colours.Length; i++) colours[i] = _palettes[index][assigned[i]];

            bool wantDebug = GameSettings.DebugView;
            if (_view == null || wantDebug != _viewIsDebug)
            {
                _view?.Dispose();
                _view = wantDebug ? (IBoardView)new DebugBoardView(_stage) : new Board3DView(_stage);
                _viewIsDebug = wantDebug;
            }
            _view.SetReducedMotion(GameSettings.ReducedMotion);
            _view.SetLevel(level, _session.State.Alive, colours, _tuning);
            _hud.SetLevel(_titles[index], _subtitles[index], _session.CablesLeft, _session.State.Hearts, _session.HintsLeft, "GO · " + _titles[1 - index].ToUpperInvariant());
            _lastPhase = SessionPhase.Playing; _shownHint = -1; _levelEnded = false;
            _levelStartMs = _clockMs;
            _telemetry.LevelStart(level.Name, level.Hearts);
            _perf?.MarkEvent();
            Debug.Log("ARROWS_LEVEL " + level.Name + " cables=" + level.Arrows.Length + " " + level.W + "x" + level.H + " view=" + _view.Name);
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
            _telemetry.HintUsed(_session.Level.Name, id);
            Sound(SoundEvent.Hint);
            _hud.SetHints(_session.HintsLeft);
            _perf?.MarkEvent();
        }

        void OnSwitch() { LoadLevel(1 - _levelIndex); }

        void OnCardButton()
        {
            // cleared: the other level; failed: try the same one again
            bool won = _session.Phase == SessionPhase.Cleared;
            LoadLevel(won ? 1 - _levelIndex : _levelIndex);
        }

        void OnSettingsChanged()
        {
            _audio.ApplySettings();
            _view.SetReducedMotion(GameSettings.ReducedMotion);
            if (GameSettings.DebugView != _viewIsDebug && _session != null)
            {
                // swap the view in place, keeping the game: redraw the cables that are still on the board
                int index = _levelIndex;
                var level = _levels[index];
                var assigned = CableColors.Assign(level, _palettes[index].Length);
                var colours = new int[assigned.Length];
                for (int i = 0; i < colours.Length; i++) colours[i] = _palettes[index][assigned[i]];
                _view.Dispose();
                _viewIsDebug = GameSettings.DebugView;
                _view = _viewIsDebug ? (IBoardView)new DebugBoardView(_stage) : new Board3DView(_stage);
                _view.SetReducedMotion(GameSettings.ReducedMotion);
                _view.SetLevel(level, _session.State.Alive, colours, _tuning);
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
            _hud.Update();
            if (_perf != null) { _perf.Extra = "view " + _view.Name + "  moving " + _view.MovingCount; _perf.EndFrame(); }
        }

        void PollPointer()
        {
            var ptr = Pointer.current;
            if (ptr == null) return;
            bool pressed = ptr.press.wasPressedThisFrame, released = ptr.press.wasReleasedThisFrame, down = ptr.press.isPressed;
            if (!pressed && !released && !down) return;
            Vector2 pos = ptr.position.ReadValue();
            bool consumed = _hud.Pointer(pos, pressed, released, down);
            if (pressed && !consumed) TapAtScreen(pos);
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
                    break;
                case SessionPhase.Cleared:
                    _hud.SetProgress(1f);
                    _hud.ShowCard(true, _session.State.Mistakes == 0 ? "NO MISTAKES" : _session.State.Mistakes + (_session.State.Mistakes == 1 ? " MISTAKE" : " MISTAKES"), "NEXT");
                    break;
                case SessionPhase.Failed:
                    _view.SetFailed(true);
                    EndLevel("failed");
                    _hud.ShowCard(false, _session.Level.Name, "AGAIN");
                    break;
            }
        }

        void OnDestroy() { GameSettings.Changed -= OnSettingsChanged; }
    }
}
