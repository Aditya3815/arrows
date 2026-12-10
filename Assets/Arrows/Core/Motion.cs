using System;
using System.Collections.Generic;

namespace Arrows.Core
{
    /// <summary>Position of one body segment in cell coordinates (not pixels). Fractions are between cell centres.</summary>
    public readonly struct SegmentPose
    {
        public readonly float X, Y;
        public SegmentPose(float x, float y) { X = x; Y = y; }
    }

    /// <summary>
    /// The pure-math part of Docs/reference-js/motion.js: where a cable is while it slides out, and how long slide and bump take.
    /// No UnityEngine, no state, no timing source: callers pass the advance in cells. Views turn it into pixels and curves.
    /// </summary>
    public static class Motion
    {
        const float BumpBaseMs = 120f;
        const float BumpMsPerGapCell = 35f;
        const int BumpGapCap = 8;
        const float BumpOvershoot = 0.3f;

        /// <summary>
        /// The path an arrow travels when it slides out: its own cells (tail to head), then the ray, then
        /// <c>cells.Length + 1</c> cells beyond the last ray cell in the exit direction, so the whole body clears the board.
        /// </summary>
        public static Cell[] TraceFor(Level level, Arrow arrow)
        {
            var g = Engine.GeometryOf(level, arrow);
            var trace = new List<Cell>(arrow.Cells.Length + g.Ray.Length + arrow.Cells.Length + 1);
            trace.AddRange(arrow.Cells);
            trace.AddRange(g.Ray);
            var last = trace[trace.Count - 1];
            int dx = Engine.Dx(g.ExitDir), dy = Engine.Dy(g.ExitDir);
            for (int i = 1; i <= arrow.Cells.Length + 1; i++) trace.Add(new Cell(last.X + dx * i, last.Y + dy * i));
            return trace.ToArray();
        }

        /// <summary>
        /// Cell coordinates of each of the <paramref name="len"/> body segments, tail to head, once the head has advanced
        /// <paramref name="s"/> cells along <paramref name="trace"/>. A negative advance counts as 0 (a frame timestamp can
        /// precede the tap time); an advance past the end parks every segment on the last trace cell.
        /// </summary>
        public static SegmentPose[] PosesAt(Cell[] trace, int len, float s)
        {
            var poses = new SegmentPose[len];
            int lastIdx = trace.Length - 1;
            float adv = Math.Max(0f, s);
            for (int k = 0; k < len; k++)
            {
                float p = Math.Min(k + adv, lastIdx);
                int i = (int)MathF.Floor(p);
                float f = p - i;
                var a = trace[i];
                var b = trace[Math.Min(i + 1, lastIdx)];
                poses[k] = new SegmentPose(a.X + (b.X - a.X) * f, a.Y + (b.Y - a.Y) * f);
            }
            return poses;
        }

        /// <summary>Milliseconds for the head to cover the trace beyond the body length at <paramref name="cellsPerSecond"/>.</summary>
        public static float SlideMs(Cell[] trace, int len, float cellsPerSecond) =>
            (trace.Length - len) / cellsPerSecond * 1000f;

        /// <summary>Duration of the blocked bump: 120 ms plus 35 ms per free cell in front, the gap counted up to 8.</summary>
        public static float BumpMs(int gap) => BumpBaseMs + BumpMsPerGapCell * Math.Min(gap, BumpGapCap);

        /// <summary>Forward travel (in cells) of the bump at normalized time <paramref name="u"/> in [0, 1]: a half sine, peak gap + 0.3.</summary>
        public static float BumpProgress(int gap, float u) => (Math.Min(gap, BumpGapCap) + BumpOvershoot) * MathF.Sin(MathF.PI * u);
    }
}
