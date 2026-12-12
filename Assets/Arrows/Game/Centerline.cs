using System;
using Arrows.Core;
using UnityEngine;

namespace Arrows.Game
{
    /// <summary>
    /// A cable's path as a smooth line: the trace's cell centres joined with rounded corners (world XZ, cell (x, y) is world (x, -y)).
    /// Positions are looked up by trace index (<see cref="SOfIndex"/>, the same index space as Motion.PosesAt: cell k is index k) so the
    /// view stays in step with the logic's clearance schedule; corner cells map to the middle of their arc.
    /// </summary>
    public sealed class Centerline
    {
        /// <summary>Default corner radius (cells) when the caller gives none; the board view passes tube radius + a little, so corners are tight like the mockups.</summary>
        public const float CornerRadius = 0.2f;
        /// <summary>The board view builds every cable's centre-line with corner radius = tube radius + this (the inner edge of a bend stays almost sharp, like the mockups); tests use the same value.</summary>
        public const float CornerSlack = 0.05f;
        const int ArcSegments = 6;

        float[] _x, _z, _s;
        float[] _sIdx;
        int _n;
        public float Length => _s[_n - 1];

        public static Centerline Build(Cell[] trace) { return Build(trace, CornerRadius); }

        public static Centerline Build(Cell[] trace, float cornerRadius)
        {
            // 0.5 is the most two neighbouring corners can share a one-cell segment; the floor keeps the arc from collapsing.
            float r = Mathf.Clamp(cornerRadius, 0.08f, 0.49f);
            var c = new Centerline();
            int n = trace.Length;
            int cap = n * (ArcSegments + 2) + 4;
            c._x = new float[cap]; c._z = new float[cap]; c._s = new float[cap]; c._sIdx = new float[n];
            c.Add(trace[0].X, -trace[0].Y); c._sIdx[0] = 0f;
            for (int i = 1; i < n - 1; i++)
            {
                float px = trace[i].X, pz = -trace[i].Y;
                float dx0 = Math.Sign(trace[i].X - trace[i - 1].X), dz0 = -Math.Sign(trace[i].Y - trace[i - 1].Y);
                float dx1 = Math.Sign(trace[i + 1].X - trace[i].X), dz1 = -Math.Sign(trace[i + 1].Y - trace[i].Y);
                if (dx0 == dx1 && dz0 == dz1) { c.Add(px, pz); c._sIdx[i] = c._s[c._n - 1]; continue; }
                // Arc from A = P - d0*r to B = P + d1*r around centre A + d1*r: point(t) = centre - d1*r*cos t + d0*r*sin t.
                float ccx = px - dx0 * r + dx1 * r, ccz = pz - dz0 * r + dz1 * r;
                int mid = -1;
                for (int k = 0; k <= ArcSegments; k++)
                {
                    float t = (float)k / ArcSegments * (Mathf.PI * 0.5f);
                    c.Add(ccx - dx1 * r * Mathf.Cos(t) + dx0 * r * Mathf.Sin(t), ccz - dz1 * r * Mathf.Cos(t) + dz0 * r * Mathf.Sin(t));
                    if (k == ArcSegments / 2) mid = c._n - 1;
                }
                c._sIdx[i] = c._s[mid];
            }
            c.Add(trace[n - 1].X, -trace[n - 1].Y); c._sIdx[n - 1] = c._s[c._n - 1];
            return c;
        }

        void Add(float x, float z)
        {
            if (_n == 0) _s[0] = 0f;
            else _s[_n] = _s[_n - 1] + Mathf.Sqrt((x - _x[_n - 1]) * (x - _x[_n - 1]) + (z - _z[_n - 1]) * (z - _z[_n - 1]));
            _x[_n] = x; _z[_n] = z; _n++;
        }

        /// <summary>Arc length at trace index <paramref name="u"/> (fractional; clamped to the trace).</summary>
        public float SOfIndex(float u)
        {
            if (u <= 0f) return _sIdx[0];
            int last = _sIdx.Length - 1;
            if (u >= last) return _sIdx[last];
            int i = (int)u;
            return Mathf.Lerp(_sIdx[i], _sIdx[i + 1], u - i);
        }

        /// <summary>Point at arc length s (clamped).</summary>
        public void Sample(float s, out float x, out float z)
        {
            if (s <= 0f) { x = _x[0]; z = _z[0]; return; }
            if (s >= _s[_n - 1]) { x = _x[_n - 1]; z = _z[_n - 1]; return; }
            int lo = 0, hi = _n - 1;
            while (hi - lo > 1) { int m = (lo + hi) >> 1; if (_s[m] <= s) lo = m; else hi = m; }
            float seg = _s[hi] - _s[lo];
            float f = seg <= 1e-6f ? 0f : (s - _s[lo]) / seg;
            x = _x[lo] + (_x[hi] - _x[lo]) * f; z = _z[lo] + (_z[hi] - _z[lo]) * f;
        }

        /// <summary>Unit direction of travel at arc length s (looks a little ahead and behind, so it is smooth on arcs).</summary>
        public void Tangent(float s, out float tx, out float tz)
        {
            const float e = 0.04f;
            Sample(s - e, out float ax, out float az);
            Sample(s + e, out float bx, out float bz);
            float dx = bx - ax, dz = bz - az, len = Mathf.Sqrt(dx * dx + dz * dz);
            if (len < 1e-6f) { tx = 1f; tz = 0f; return; }
            tx = dx / len; tz = dz / len;
        }
    }
}
