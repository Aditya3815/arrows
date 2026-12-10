using System;

namespace Arrows.Core
{
    public enum GameStatus { Playing, Won, Failed }

    public enum EventKind { Slide, Win, Blocked, Heart, Fail }

    /// <summary>
    /// One thing that happened on a tap. Fields a kind does not use are -1 (Id, Gap, Hearts), empty (Blockers) or null (Reason):
    /// Slide: Id. Win: none. Blocked: Id, Blockers (ascending), Gap. Heart: Hearts (left). Fail: Reason.
    /// </summary>
    public readonly struct GameEvent
    {
        public readonly EventKind Kind;
        public readonly int Id;
        public readonly int[] Blockers;
        public readonly int Gap;
        public readonly int Hearts;
        public readonly string Reason;

        GameEvent(EventKind kind, int id, int[] blockers, int gap, int hearts, string reason)
        {
            Kind = kind; Id = id; Blockers = blockers; Gap = gap; Hearts = hearts; Reason = reason;
        }

        public static GameEvent Slide(int id) => new GameEvent(EventKind.Slide, id, Array.Empty<int>(), -1, -1, null);
        public static GameEvent Win() => new GameEvent(EventKind.Win, -1, Array.Empty<int>(), -1, -1, null);
        public static GameEvent Blocked(int id, int[] blockers, int gap) => new GameEvent(EventKind.Blocked, id, blockers, gap, -1, null);
        public static GameEvent Heart(int heartsLeft) => new GameEvent(EventKind.Heart, -1, Array.Empty<int>(), -1, heartsLeft, null);
        public static GameEvent Fail(string reason) => new GameEvent(EventKind.Fail, -1, Array.Empty<int>(), -1, -1, reason);
    }

    /// <summary>
    /// Immutable by convention: engine functions never modify a State, they return a new one. Treat <see cref="Alive"/> as read-only.
    /// <see cref="Geo"/> and the owner grid are shared between a state and the states derived from it (they never change).
    /// </summary>
    public sealed class State
    {
        public Level Level { get; }
        public Geometry[] Geo { get; }
        public bool[] Alive { get; }
        public int Hearts { get; }
        public GameStatus Status { get; }
        public string FailReason { get; }
        public int Mistakes { get; }
        public int Moves { get; }

        /// <summary>Cell (y * W + x) to the id of the arrow that occupies it, or -1. Shared, never mutated.</summary>
        internal int[] Owner { get; }

        internal State(Level level, Geometry[] geo, int[] owner, bool[] alive, int hearts,
                       GameStatus status, string failReason, int mistakes, int moves)
        {
            Level = level; Geo = geo; Owner = owner; Alive = alive; Hearts = hearts;
            Status = status; FailReason = failReason; Mistakes = mistakes; Moves = moves;
        }
    }

    public sealed class TapResult
    {
        public State State { get; }
        public GameEvent[] Events { get; }
        public TapResult(State state, GameEvent[] events) { State = state; Events = events; }
    }

    /// <summary>Thrown for a tap that cannot happen: id out of range, arrow already removed, or game not Playing.</summary>
    public sealed class IllegalTapException : Exception
    {
        public IllegalTapException(string message) : base(message) { }
    }
}
