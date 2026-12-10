using System;

namespace Arrows.Core
{
    /// <summary>
    /// Which cable did a touch mean? One algorithm for every view (3D, debug): the alive cable whose centre line (its cells plus the
    /// metal tip in front of the head) is nearest to the touch point. Coordinates are board cell units, a cell's centre being (x, y).
    /// </summary>
    public static class Picking
    {
        /// <summary>How far the metal tip reaches past the head cell's centre, in cells.</summary>
        public const float TipExtension = 0.45f;

        /// <summary>The nearest alive cable within <paramref name="maxDist"/> cells of (x, y), or -1. Equal distances go to the lowest id.</summary>
        public static int Nearest(Level level, bool[] alive, float x, float y, float maxDist)
        {
            int best = -1;
            float bestD2 = float.PositiveInfinity, limit2 = maxDist * maxDist;
            for (int i = 0; i < level.Arrows.Length; i++)
            {
                if (!alive[i]) continue;
                float d2 = DistanceSquared(level.Arrows[i], x, y);
                if (d2 <= limit2 && d2 < bestD2) { bestD2 = d2; best = i; }
            }
            return best;
        }

        static float DistanceSquared(Arrow a, float px, float py)
        {
            var cells = a.Cells;
            var head = cells[cells.Length - 1];
            float tipX = head.X + Engine.Dx(a.Dir) * TipExtension, tipY = head.Y + Engine.Dy(a.Dir) * TipExtension;
            float best = float.PositiveInfinity;
            float prevX = cells[0].X, prevY = cells[0].Y;
            best = Math.Min(best, Sq(px - prevX) + Sq(py - prevY));
            for (int i = 1; i <= cells.Length; i++)
            {
                float cx = i < cells.Length ? cells[i].X : tipX, cy = i < cells.Length ? cells[i].Y : tipY;
                best = Math.Min(best, SegmentD2(px, py, prevX, prevY, cx, cy));
                prevX = cx; prevY = cy;
            }
            return best;
        }

        static float Sq(float v) => v * v;

        static float SegmentD2(float px, float py, float ax, float ay, float bx, float by)
        {
            float dx = bx - ax, dy = by - ay, len2 = dx * dx + dy * dy;
            float t = len2 <= 0f ? 0f : Math.Max(0f, Math.Min(1f, ((px - ax) * dx + (py - ay) * dy) / len2));
            return Sq(px - (ax + dx * t)) + Sq(py - (ay + dy * t));
        }
    }

    /// <summary>The blocked-tap bump: approach, contact, recoil. Pure functions of the tuning and time; the view samples them every frame.</summary>
    public static class BumpMotion
    {
        // First peak of exp(-zeta*w*t)*sin(wd*t), so the tuning amplitudes mean "peak swing" and not "gain".
        static float PeakNorm(MotionTuning t)
        {
            float z = t.RecoilZeta;
            float s = MathF.Sqrt(1f - z * z);
            float phi = MathF.Atan2(s, z);
            return MathF.Exp(-z / s * phi) * MathF.Sin(phi);
        }

        static float Damped(MotionTuning t, float seconds)
        {
            float z = t.RecoilZeta, w = t.RecoilOmegaRadPerSec;
            return MathF.Exp(-z * w * seconds) * MathF.Sin(w * MathF.Sqrt(1f - z * z) * seconds) / PeakNorm(t);
        }

        /// <summary>Cells covered after accelerating from rest for <paramref name="tauMs"/> at the tuned acceleration, capped at the blocked speed.</summary>
        static float ApproachDist(MotionTuning t, float tauMs)
        {
            float a = t.AccelCellsPerSec2, cap = t.BlockedSpeedCapCellsPerSec, tau = Math.Max(0f, tauMs) / 1000f;
            float tCap = cap / a;
            return tau <= tCap ? 0.5f * a * tau * tau : 0.5f * cap * cap / a + cap * (tau - tCap);
        }

        static float ApproachMs(MotionTuning t, int gap)
        {
            if (gap <= 0) return 0f;
            float a = t.AccelCellsPerSec2, cap = t.BlockedSpeedCapCellsPerSec;
            float dCap = 0.5f * cap * cap / a;
            float sec = gap <= dCap ? MathF.Sqrt(2f * gap / a) : cap / a + (gap - dCap) / cap;
            return sec * 1000f;
        }

        /// <summary>Milliseconds after the tap at which the head touches the blocker.</summary>
        public static float ContactMs(MotionTuning t, int gap) => t.LiftMs + ApproachMs(t, gap);

        /// <summary>When the whole bump (lift, approach, compress, retreat) is over, ms after the tap.</summary>
        public static float TotalMs(MotionTuning t, int gap) => ContactMs(t, gap) + t.ContactCompressMs + ApproachMs(t, gap);

        /// <summary>How far (cells) the cable's tail has advanced along its path, ms after the tap.</summary>
        public static float Advance(MotionTuning t, int gap, float tMs)
        {
            float contact = ContactMs(t, gap);
            if (tMs <= t.LiftMs) return 0f;
            if (tMs < contact) return Math.Min(gap, ApproachDist(t, tMs - t.LiftMs));
            float held = contact + t.ContactCompressMs;
            if (tMs < held) return gap;
            return Math.Max(0f, gap - ApproachDist(t, tMs - held));
        }

        /// <summary>The head squashes against the blocker: a triangle up to ContactCompressCells and back within ContactCompressMs.</summary>
        public static float Compress(MotionTuning t, float msSinceContact)
        {
            if (msSinceContact <= 0f || msSinceContact >= t.ContactCompressMs) return 0f;
            float half = t.ContactCompressMs * 0.5f;
            float k = msSinceContact <= half ? msSinceContact / half : (t.ContactCompressMs - msSinceContact) / half;
            return t.ContactCompressCells * k;
        }

        /// <summary>
        /// Recoil ripple of the segment <paramref name="cellsBehindHead"/> cells behind the head: a damped spring (omega, zeta), starting
        /// RecoilDelayMsPerCell later per cell and RecoilDecayPerCell weaker per cell. Peak swing of the head segment is ContactCompressCells.
        /// </summary>
        public static float Ripple(MotionTuning t, int cellsBehindHead, float msSinceContact)
        {
            float tau = (msSinceContact - cellsBehindHead * t.RecoilDelayMsPerCell) / 1000f;
            if (tau <= 0f) return 0f;
            float amp = t.ContactCompressCells * MathF.Pow(1f - t.RecoilDecayPerCell, cellsBehindHead);
            return -amp * Damped(t, tau);
        }

        /// <summary>Extra advance (cells, along the path) of one segment on top of <see cref="Advance"/>: compress for the head plus the ripple.</summary>
        public static float SegmentOffset(MotionTuning t, int cellsBehindHead, float msSinceContact, bool reducedMotion)
        {
            if (reducedMotion) return 0f;
            return (cellsBehindHead == 0 ? -Compress(t, msSinceContact) : 0f) + Ripple(t, cellsBehindHead, msSinceContact);
        }

        /// <summary>The blocker's small shudder along the impact direction: BlockerShudderCells at most, gone after BlockerShudderMs.</summary>
        public static float Shudder(MotionTuning t, float msSinceContact)
        {
            if (msSinceContact <= 0f || msSinceContact >= t.BlockerShudderMs) return 0f;
            float taper = 1f - msSinceContact / t.BlockerShudderMs;
            return t.BlockerShudderCells * taper * Damped(t, msSinceContact / 1000f);
        }

        public static float ShudderFor(MotionTuning t, float msSinceContact, bool reducedMotion) =>
            reducedMotion ? 0f : Shudder(t, msSinceContact);
    }
}
