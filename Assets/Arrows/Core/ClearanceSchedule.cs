using System;
using System.Collections.Generic;

namespace Arrows.Core
{
    /// <summary>
    /// The visual timeline of one cable's slide: how far along its trace (in cells) the tail has advanced at any time.
    /// Built by <see cref="ClearanceSchedule.Start"/>; read-only afterwards. Purely visual: the engine already committed the tap.
    /// </summary>
    public sealed class SlidePlan
    {
        // s(t) = S0 + V0*dt + 0.5*A*dt^2 for t in [T0, T1] (times in seconds from the schedule's zero, converted at the edges).
        internal readonly struct Piece
        {
            public readonly double T0, T1, S0, V0, A;
            public Piece(double t0, double t1, double s0, double v0, double a) { T0 = t0; T1 = t1; S0 = s0; V0 = v0; A = a; }
            public double S1 { get { double d = T1 - T0; return S0 + V0 * d + 0.5 * A * d * d; } }
        }

        public int ArrowId { get; }
        /// <summary>The trace from <see cref="Motion.TraceFor"/>: own cells, the ray, then len+1 cells past the exit.</summary>
        public Cell[] Trace { get; }
        public int BodyLength { get; }
        public double TapMs { get; }
        /// <summary>Time the tail starts moving along the path (tap + lift).</summary>
        public double StartMs { get; }
        public double FinishMs { get; }
        /// <summary>Total tail advance until the cable is entirely past the exit: trace length minus body length.</summary>
        public double TravelCells { get; }

        internal readonly Piece[] Pieces;

        internal SlidePlan(int arrowId, Cell[] trace, int len, double tapMs, double startMs, Piece[] pieces)
        {
            ArrowId = arrowId; Trace = trace; BodyLength = len; TapMs = tapMs; StartMs = startMs;
            Pieces = pieces; TravelCells = trace.Length - len;
            FinishMs = pieces.Length == 0 ? startMs : pieces[pieces.Length - 1].T1 * 1000.0;
        }

        /// <summary>Tail advance in cells (what you pass to <see cref="Motion.PosesAt"/>) at the given time. 0 before the slide starts.</summary>
        public double AdvanceAt(double tMs)
        {
            double t = tMs / 1000.0;
            if (Pieces.Length == 0 || t <= Pieces[0].T0) return 0;
            var last = Pieces[Pieces.Length - 1];
            if (t >= last.T1) return TravelCells;
            for (int i = 0; i < Pieces.Length; i++)
            {
                var p = Pieces[i];
                if (t <= p.T1)
                {
                    double d = t - p.T0;
                    return Math.Min(TravelCells, p.S0 + p.V0 * d + 0.5 * p.A * d * d);
                }
            }
            return TravelCells;
        }

        /// <summary>Tail speed in cells per second at the given time: 0 before the slide, while waiting for a cell and after the end.</summary>
        public double SpeedAt(double tMs)
        {
            double t = tMs / 1000.0;
            if (Pieces.Length == 0 || t <= Pieces[0].T0 || t >= Pieces[Pieces.Length - 1].T1) return 0;
            for (int i = 0; i < Pieces.Length; i++)
            {
                var p = Pieces[i];
                if (t <= p.T1) return p.V0 + p.A * (t - p.T0);
            }
            return 0;
        }

        /// <summary>First time (ms) at which the tail advance reaches <paramref name="advance"/>; +Infinity if it never does.</summary>
        public double TimeAtAdvanceMs(double advance)
        {
            for (int i = 0; i < Pieces.Length; i++)
            {
                var p = Pieces[i];
                if (advance > p.S0 && advance <= p.S1 + 1e-9)
                {
                    double dist = advance - p.S0;
                    double dt = p.A == 0 ? dist / p.V0 : (-p.V0 + Math.Sqrt(p.V0 * p.V0 + 2 * p.A * dist)) / p.A;
                    return (p.T0 + dt) * 1000.0;
                }
            }
            return double.PositiveInfinity;
        }
    }

    /// <summary>
    /// The visual clearance rule. The engine commits every tap instantly, so two cables can be sliding at once and one's ray can run
    /// through cells the other is still covering. Visually, a head may enter a cell only once the cable that was there has its tail
    /// out of it. Each started slide registers a "release time" per board cell (when its tail passed the cell's far edge); a later
    /// slide that wants such a cell holds with its head on the cell's edge until that time, then restarts from rest.
    /// Tap times must be non-decreasing. Never touches game state.
    /// </summary>
    public sealed class ClearanceSchedule
    {
        /// <summary>
        /// How much earlier than the cell's near edge a head stops while it waits. The head tip reaches <see cref="CableGeometry.HeadLength"/> beyond
        /// the head's centre and the cable ahead may still have its tail centre right on that edge, so the tip has to stay one radius short of it.
        /// Checked at 1 ms steps by NoCableThroughBodyTests.
        /// </summary>
        public static double HeadMargin(Level level) => CableGeometry.HeadLength(level) + CableGeometry.Radius(level);

        readonly MotionTuning _tuning;
        readonly Dictionary<Cell, double> _release = new Dictionary<Cell, double>();
        double _lastTapMs = double.NegativeInfinity;

        public ClearanceSchedule(MotionTuning tuning)
        {
            _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
        }

        /// <summary>When the cell becomes visually empty after every slide started so far; -Infinity if nothing ever covered it (or it is off the board).</summary>
        public double ReleaseTimeMs(Cell cell) => _release.TryGetValue(cell, out var r) ? r : double.NegativeInfinity;

        public SlidePlan Start(Level level, Arrow arrow, double tapMs)
        {
            if (tapMs < _lastTapMs) throw new ArgumentException("tap times must not go backwards", nameof(tapMs));
            if (Engine.GeometryOf(level, arrow).Status != RayStatus.Exits)
                throw new InvalidOperationException("arrow " + arrow.Id + " has no exit, so there is no slide to schedule");
            _lastTapMs = tapMs;

            var trace = Motion.TraceFor(level, arrow);
            int len = arrow.Cells.Length;
            double accel = _tuning.AccelCellsPerSec2, vmax = _tuning.MaxSpeedCellsPerSec;
            double travel = trace.Length - len;
            double margin = HeadMargin(level);
            double startMs = tapMs + _tuning.LiftMs;

            var pieces = new List<SlidePlan.Piece>();
            double t = startMs / 1000.0, s = 0, v = 0;

            // Head index p (>= len) may enter its cell once advance > p - len + 0.5; the head tip needs HeadMargin more room, so it waits that much earlier
            // until the cell is released.
            for (int p = len; p < trace.Length; p++)
            {
                if (!_release.TryGetValue(trace[p], out double releaseMs)) continue;
                double limit = p - len + 0.5 - margin;
                Advance(pieces, ref t, ref s, ref v, limit, accel, vmax);
                double release = releaseMs / 1000.0;
                if (t < release)
                {
                    pieces.Add(new SlidePlan.Piece(t, release, s, 0, 0));
                    t = release; v = 0;
                }
            }
            Advance(pieces, ref t, ref s, ref v, travel, accel, vmax);

            var plan = new SlidePlan(arrow.Id, trace, len, tapMs, startMs, pieces.ToArray());

            // Register release times for every board cell this cable covers: cell at trace index i is clear once advance >= i + 0.5.
            for (int i = 0; i < trace.Length; i++)
            {
                var c = trace[i];
                if (c.X < 0 || c.Y < 0 || c.X >= level.W || c.Y >= level.H) continue;
                double r = plan.TimeAtAdvanceMs(i + 0.5);
                if (!_release.TryGetValue(c, out double old) || r > old) _release[c] = r;
            }
            return plan;
        }

        // Moves the tail from advance s to target: accelerate to vmax, then cruise. Adds at most two pieces.
        static void Advance(List<SlidePlan.Piece> pieces, ref double t, ref double s, ref double v, double target, double accel, double vmax)
        {
            double remaining = target - s;
            if (remaining <= 1e-12) return;
            if (v < vmax)
            {
                double toVmax = (vmax * vmax - v * v) / (2 * accel);
                if (remaining <= toVmax)
                {
                    double dt = (-v + Math.Sqrt(v * v + 2 * accel * remaining)) / accel;
                    pieces.Add(new SlidePlan.Piece(t, t + dt, s, v, accel));
                    t += dt; v += accel * dt; s = target;
                    return;
                }
                double dtAcc = (vmax - v) / accel;
                pieces.Add(new SlidePlan.Piece(t, t + dtAcc, s, v, accel));
                t += dtAcc; s += toVmax; v = vmax; remaining -= toVmax;
            }
            double dtCruise = remaining / vmax;
            pieces.Add(new SlidePlan.Piece(t, t + dtCruise, s, vmax, 0));
            t += dtCruise; s = target; v = vmax;
        }
    }
}
