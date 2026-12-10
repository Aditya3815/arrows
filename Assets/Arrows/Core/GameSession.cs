using System;
using System.Collections.Generic;

namespace Arrows.Core
{
    public enum SessionPhase { Playing, Winning, SlidingOut, Cleared, Failing, Failed }
    public enum TapIgnored { None, NotPlaying, Bumping, AlreadyRemoved }

    /// <summary>What a tap did. Ignored taps changed nothing (no heart, no move).</summary>
    public sealed class TapOutcome
    {
        public bool Accepted;
        public TapIgnored Ignored;
        public int ArrowId = -1;
        public GameEvent[] Events = new GameEvent[0];
        /// <summary>The slide to animate (accepted, free cable); null for a blocked tap.</summary>
        public SlidePlan Plan;
        /// <summary>Blocked taps: free cells before the obstacle, the cables in the way, and when the bump touches / ends (session clock, ms).</summary>
        public int BumpGap;
        public int[] Blockers = new int[0];
        public double ContactAtMs, BumpEndMs;
    }

    /// <summary>
    /// Renderer-agnostic game flow around the engine: commits taps at once, schedules the visual slide (clearance rule), ignores repeat taps
    /// on a bumping cable, runs hints and the win/fail timeline. All times are the caller's clock in ms. Views only read from it.
    /// </summary>
    public sealed class GameSession
    {
        public const int StartingHints = 3;
        /// <summary>Hearts the player has after a revive (one revive per level attempt).</summary>
        public const int ReviveHearts = 1;

        readonly MotionTuning _tuning;
        ClearanceSchedule _schedule;
        readonly Dictionary<int, double> _bumpEnd = new Dictionary<int, double>();
        double _exitMs, _pauseEndMs, _slideOutEndMs, _failEndMs;
        int _hintId = -1; double _hintStartMs, _hintEndMs;
        readonly Stack<State> _undo = new Stack<State>();     // the state before each successful removal (blocked taps are never pushed)

        public Level Level { get; }
        public State State { get; private set; }
        public SessionPhase Phase { get; private set; }
        public int HintsLeft { get; private set; }
        /// <summary>True once the player has used the revive of this attempt.</summary>
        public bool Revived { get; private set; }

        public GameSession(Level level, MotionTuning tuning)
        {
            Level = level ?? throw new ArgumentNullException(nameof(level));
            _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
            Restart();
        }

        public void Restart()
        {
            State = Engine.CreateState(Level);
            _schedule = new ClearanceSchedule(_tuning);
            _bumpEnd.Clear();
            _undo.Clear();
            Phase = SessionPhase.Playing;
            HintsLeft = StartingHints;
            Revived = false;
            _hintId = -1;
            _exitMs = _pauseEndMs = _slideOutEndMs = _failEndMs = 0;
        }

        public int CablesLeft
        {
            get { int n = 0; foreach (var a in State.Alive) if (a) n++; return n; }
        }

        /// <summary>Fraction of the level's cables that have been removed, 0..1.</summary>
        public double Progress => 1.0 - (double)CablesLeft / Level.Arrows.Length;

        public bool IsBumping(int id, double nowMs) => _bumpEnd.TryGetValue(id, out var end) && nowMs < end;

        public TapOutcome Tap(int arrowId, double nowMs)
        {
            if (Phase != SessionPhase.Playing) return Ignore(arrowId, TapIgnored.NotPlaying);
            if (arrowId < 0 || arrowId >= Level.Arrows.Length || !State.Alive[arrowId]) return Ignore(arrowId, TapIgnored.AlreadyRemoved);
            if (IsBumping(arrowId, nowMs)) return Ignore(arrowId, TapIgnored.Bumping);

            var before = State;
            var result = Engine.Tap(State, arrowId);
            State = result.State;
            foreach (var e in result.Events) if (e.Kind == EventKind.Slide) { _undo.Push(before); break; }
            var o = new TapOutcome { Accepted = true, ArrowId = arrowId, Events = result.Events };
            foreach (var e in result.Events)
            {
                switch (e.Kind)
                {
                    case EventKind.Slide:
                        o.Plan = _schedule.Start(Level, Level.Arrows[arrowId], nowMs);
                        if (o.Plan.FinishMs > _exitMs) _exitMs = o.Plan.FinishMs;
                        break;
                    case EventKind.Blocked:
                        o.BumpGap = e.Gap;
                        o.Blockers = e.Blockers;
                        o.ContactAtMs = nowMs + BumpMotion.ContactMs(_tuning, e.Gap);
                        o.BumpEndMs = nowMs + BumpMotion.TotalMs(_tuning, e.Gap);
                        _bumpEnd[arrowId] = o.BumpEndMs;
                        break;
                }
            }
            foreach (var e in result.Events)
            {
                if (e.Kind == EventKind.Win)
                {
                    Phase = SessionPhase.Winning;
                    _pauseEndMs = _exitMs + _tuning.WinPauseMs;
                    _slideOutEndMs = _pauseEndMs + _tuning.SlideDurationMs;
                }
                else if (e.Kind == EventKind.Fail)
                {
                    Phase = SessionPhase.Failing;
                    _failEndMs = o.BumpEndMs;
                }
            }
            return o;
        }

        static TapOutcome Ignore(int id, TapIgnored why) => new TapOutcome { Accepted = false, Ignored = why, ArrowId = id };

        /// <summary>Moves the win/fail timeline forward. Cheap; call every frame.</summary>
        public void Update(double nowMs)
        {
            if (Phase == SessionPhase.Winning && nowMs >= _pauseEndMs) Phase = SessionPhase.SlidingOut;
            if (Phase == SessionPhase.SlidingOut && nowMs >= _slideOutEndMs) Phase = SessionPhase.Cleared;
            if (Phase == SessionPhase.Failing && nowMs >= _failEndMs) Phase = SessionPhase.Failed;
        }

        /// <summary>0 until the pause is over, then 0..1 over SlideDurationMs (the board slides out), then 1.</summary>
        public double SlideOutProgress(double nowMs)
        {
            if (Phase == SessionPhase.Playing || Phase == SessionPhase.Failing || Phase == SessionPhase.Failed) return 0.0;
            double p = (nowMs - _pauseEndMs) / _tuning.SlideDurationMs;
            return p < 0 ? 0 : p > 1 ? 1 : p;
        }

        /// <summary>Uses a hint: the arrow the engine recommends, highlighted for HintMs. -1 (and nothing used) when none are left or it is not playing.</summary>
        public int UseHint(double nowMs)
        {
            if (Phase != SessionPhase.Playing || HintsLeft <= 0) return -1;
            int? id = Engine.HintArrow(State);
            if (id == null) return -1;
            HintsLeft--;
            _hintId = id.Value; _hintStartMs = nowMs; _hintEndMs = nowMs + _tuning.HintMs;
            return _hintId;
        }

        /// <summary>The same highlight as a hint but free: nothing is used up (teaching levels show it when the player is idle). -1 when not playing or no cable is free.</summary>
        public int ShowFreeHint(double nowMs)
        {
            if (Phase != SessionPhase.Playing) return -1;
            int? id = Engine.HintArrow(State);
            if (id == null) return -1;
            _hintId = id.Value; _hintStartMs = nowMs; _hintEndMs = nowMs + _tuning.HintMs;
            return _hintId;
        }

        /// <summary>How many removals can still be taken back.</summary>
        public int UndoDepth => _undo.Count;

        /// <summary>
        /// Undo is available while playing, when there is a removal to take back and every slide has finished (a cable that is still sliding out
        /// may have cleared the way for another one, so it cannot reappear mid-flight). Disabled on the win/fail timeline.
        /// </summary>
        public bool CanUndo(double nowMs) => Phase == SessionPhase.Playing && _undo.Count > 0 && nowMs >= _exitMs;

        /// <summary>
        /// Puts the last successfully removed cable back. Hearts and mistakes stay as they are (no refund); a blocked tap is not undoable
        /// because it never removed anything. Returns the restored cable's id, or -1 when <see cref="CanUndo"/> is false.
        /// </summary>
        public int Undo(double nowMs)
        {
            if (!CanUndo(nowMs)) return -1;
            var snap = _undo.Pop();
            int restored = -1;
            for (int i = 0; i < snap.Alive.Length; i++) if (snap.Alive[i] && !State.Alive[i]) { restored = i; break; }
            State = new State(Level, snap.Geo, snap.Owner, (bool[])snap.Alive.Clone(), State.Hearts, GameStatus.Playing, null, State.Mistakes, snap.Moves);
            _schedule = new ClearanceSchedule(_tuning);       // every earlier slide is over, so no plan has to be remembered
            _hintId = -1;
            return restored;
        }

        /// <summary>A failed level can be revived once per attempt (the game asks for a rewarded ad first). Not while the fail animation still runs.</summary>
        public bool CanRevive => Phase == SessionPhase.Failed && !Revived;

        /// <summary>
        /// Continues a failed level with <see cref="ReviveHearts"/> heart(s): the cables left stay where they are, moves and mistakes keep counting
        /// (so the stars stay low). False, and nothing changed, when <see cref="CanRevive"/> is false.
        /// </summary>
        public bool Revive()
        {
            if (!CanRevive) return false;
            Revived = true;
            State = new State(Level, State.Geo, State.Owner, (bool[])State.Alive.Clone(), ReviveHearts, GameStatus.Playing, null, State.Mistakes, State.Moves);
            Phase = SessionPhase.Playing;
            _bumpEnd.Clear();
            _hintId = -1;
            return true;
        }

        /// <summary>The cable to highlight right now, or -1.</summary>
        public int HintHighlight(double nowMs) => _hintId >= 0 && nowMs >= _hintStartMs && nowMs < _hintEndMs ? _hintId : -1;
    }

    /// <summary>Picks the next tap for the dev "autoplay" flag.</summary>
    public static class AutoplayPlanner
    {
        /// <summary>
        /// The lowest-id free cable; or, when <paramref name="wantMistake"/> and one exists, the lowest-id alive cable that is blocked.
        /// -1 when nothing is alive. If nothing is free (an unsolvable level) the first alive cable, so the run still ends.
        /// </summary>
        public static int Next(State s, bool wantMistake)
        {
            int firstAlive = -1, firstFree = -1, firstBlocked = -1;
            for (int i = 0; i < s.Alive.Length; i++)
            {
                if (!s.Alive[i]) continue;
                if (firstAlive < 0) firstAlive = i;
                if (Engine.IsFree(s, i)) { if (firstFree < 0) firstFree = i; }
                else if (firstBlocked < 0) firstBlocked = i;
            }
            if (wantMistake && firstBlocked >= 0) return firstBlocked;
            return firstFree >= 0 ? firstFree : firstAlive;
        }
    }

    /// <summary>Picks which pack level to start with.</summary>
    public static class LevelPick
    {
        /// <summary>Index of the level whose cable count is closest to <paramref name="count"/>; the first one on a tie.</summary>
        public static int ClosestToCableCount(Level[] levels, int count)
        {
            int best = 0, bestDiff = int.MaxValue;
            for (int i = 0; i < levels.Length; i++)
            {
                int d = Math.Abs(levels[i].Arrows.Length - count);
                if (d < bestDiff) { bestDiff = d; best = i; }
            }
            return best;
        }
    }

    /// <summary>Gives every cable a palette index so cables that touch never share a colour (when the palette allows), spread evenly.</summary>
    public static class CableColors
    {
        public static int[] Assign(Level level, int paletteSize)
        {
            if (paletteSize <= 0) throw new ArgumentException("palette needs at least one colour", nameof(paletteSize));
            int n = level.Arrows.Length;
            var owner = new int[level.W * level.H];
            for (int i = 0; i < owner.Length; i++) owner[i] = -1;
            foreach (var a in level.Arrows) foreach (var c in a.Cells) owner[c.Y * level.W + c.X] = a.Id;

            var adj = new List<int>[n];
            for (int i = 0; i < n; i++) adj[i] = new List<int>();
            foreach (var a in level.Arrows)
                foreach (var c in a.Cells)
                    for (int d = 0; d < 2; d++)
                    {
                        int x = c.X + (d == 0 ? 1 : 0), y = c.Y + (d == 1 ? 1 : 0);
                        if (x >= level.W || y >= level.H) continue;
                        int o = owner[y * level.W + x];
                        if (o < 0 || o == a.Id) continue;
                        if (!adj[a.Id].Contains(o)) adj[a.Id].Add(o);
                        if (!adj[o].Contains(a.Id)) adj[o].Add(a.Id);
                    }

            // Smallest-last order (planar graphs are 5-degenerate, so six colours always suffice), then colour in reverse.
            var degree = new int[n]; var removed = new bool[n]; var order = new int[n];
            for (int i = 0; i < n; i++) degree[i] = adj[i].Count;
            for (int k = n - 1; k >= 0; k--)
            {
                int pick = -1;
                for (int i = 0; i < n; i++) if (!removed[i] && (pick < 0 || degree[i] < degree[pick])) pick = i;
                removed[pick] = true; order[k] = pick;
                foreach (int nb in adj[pick]) if (!removed[nb]) degree[nb]--;
            }

            var color = new int[n]; for (int i = 0; i < n; i++) color[i] = -1;
            var used = new int[paletteSize];
            foreach (int v in order)
            {
                int best = 0, bestConflicts = int.MaxValue;
                for (int c = 0; c < paletteSize; c++)
                {
                    int conflicts = 0;
                    foreach (int nb in adj[v]) if (color[nb] == c) conflicts++;
                    if (conflicts < bestConflicts || (conflicts == bestConflicts && used[c] < used[best])) { best = c; bestConflicts = conflicts; }
                }
                color[v] = best; used[best]++;
            }
            return color;
        }
    }
}
