using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Arrows.Core.Tests
{
    /// <summary>
    /// Harness H4. Replays random play (rapid taps of free cables in solving order plus up to two blocked taps) with the real GameSession and
    /// ClearanceSchedule, samples every drawn cable at 1 ms steps and fails when the centre-line of a moving cable (head tip included) comes closer to
    /// any other drawn cable than 2 * radius * 0.95. A bump's head touching its blocker is allowed because the head tip stays a full body width away.
    /// </summary>
    public class NoCableThroughBodyTests
    {
        const double SampleMs = 1.0;

        static IEnumerable<TestCaseData> Cases()
        {
            var sets = new List<(string, Level[])>
            {
                ("pack", LevelLoader.LoadPack(TestData.Levels)),
                ("shape", LevelLoader.LoadPack(TestData.LevelsShape)),
            };
            if (File.Exists(Path.Combine(Application.dataPath, "Arrows/Data/levels-showcase.json")))
                sets.Add(("showcase", LevelLoader.LoadPack(TestData.LevelsShowcase)));
            foreach (var (name, levels) in sets)
                for (int i = 0; i < levels.Length; i++)
                    foreach (int seed in new[] { 1, 2 })
                        yield return new TestCaseData(levels[i], seed).SetName("NoCableThroughBody_" + name + "_" + levels[i].Name.Replace(' ', '_') + "_seed" + seed);
        }

        struct Ev { public int Id; public double Tap; public SlidePlan Plan; public int Gap; public double TotalMs; public Cell[] BumpTrace; }

        [TestCaseSource(nameof(Cases))]
        public void NoCableThroughBody(Level level, int seed)
        {
            var tun = new MotionTuning();
            float MinDist = 2f * CableGeometry.Radius(level) * 0.95f;         // body against body
            float MinTipDist = CableGeometry.Radius(level) * 0.95f;           // a head's tip against the other cable's body
            float headLen = CableGeometry.HeadLength(level);
            var session = new GameSession(level, tun);
            var rng = new System.Random(seed * 7919 + level.Arrows.Length);
            var slides = new Dictionary<int, Ev>();
            var bumps = new List<Ev>();
            double now = 0, last = 0; int mistakes = 0;
            for (int guard = 0; guard < 400 && session.CablesLeft > 0 && session.Phase == SessionPhase.Playing; guard++)
            {
                bool wantBlocked = mistakes < 2 && rng.NextDouble() < 0.3;
                int id = AutoplayPlanner.Next(session.State, wantBlocked);
                if (id < 0) break;
                var o = session.Tap(id, now);
                if (!o.Accepted) { now += 10; continue; }
                if (o.Plan != null) { slides[id] = new Ev { Id = id, Tap = now, Plan = o.Plan }; last = Math.Max(last, o.Plan.FinishMs); }
                else
                {
                    mistakes++;
                    bumps.Add(new Ev { Id = id, Tap = now, Gap = o.BumpGap, TotalMs = BumpMotion.TotalMs(tun, o.BumpGap), BumpTrace = Motion.TraceFor(level, level.Arrows[id]) });
                    last = Math.Max(last, o.BumpEndMs);
                }
                now += 20 + rng.Next(0, 140);
            }

            var statics = new PointF[level.Arrows.Length][];
            for (int i = 0; i < statics.Length; i++) statics[i] = Polyline(level.Arrows[i], headLen, Motion.PosesAt(Array.ConvertAll(level.Arrows[i].Cells, c => c), level.Arrows[i].Cells.Length, 0f));

            var drawn = new PointF[level.Arrows.Length][];
            for (double t = 0; t <= last + 1; t += SampleMs)
            {
                var moving = new List<int>();
                for (int i = 0; i < drawn.Length; i++)
                {
                    drawn[i] = null;
                    var arrow = level.Arrows[i];
                    if (slides.TryGetValue(i, out var s))
                    {
                        if (t < s.Tap) drawn[i] = statics[i];
                        else if (t >= s.Plan.FinishMs) drawn[i] = null;
                        else { drawn[i] = Polyline(arrow, headLen, Motion.PosesAt(s.Plan.Trace, arrow.Cells.Length, (float)s.Plan.AdvanceAt(t))); moving.Add(i); }
                        continue;
                    }
                    drawn[i] = statics[i];
                    foreach (var b in bumps)
                        if (b.Id == i && t >= b.Tap && t < b.Tap + b.TotalMs)
                        {
                            float adv = BumpMotion.Advance(tun, b.Gap, (float)(t - b.Tap));
                            drawn[i] = Polyline(arrow, headLen, Motion.PosesAt(b.BumpTrace, arrow.Cells.Length, adv)); moving.Add(i);
                        }
                }
                foreach (int a in moving)
                    for (int b = 0; b < drawn.Length; b++)
                    {
                        if (b == a || drawn[b] == null) continue;
                        var pa = drawn[a]; var pb = drawn[b];
                        float dBody = MinDistance(pa, pa.Length - 1, pb, pb.Length - 1);                          // body points only
                        float dTipA = MinDistance(pa, pa.Length, pb, pb.Length - 1, tipOnlyA: true);              // A's head tip vs B's body
                        float dTipB = MinDistance(pb, pb.Length, pa, pa.Length - 1, tipOnlyA: true);              // B's head tip vs A's body
                        string why = dBody < MinDist ? "bodies " + dBody.ToString("F3") + " < " + MinDist.ToString("F3")
                                   : dTipA < MinTipDist ? "head tip of " + a + " into body of " + b + " " + dTipA.ToString("F3") + " < " + MinTipDist.ToString("F3")
                                   : dTipB < MinTipDist ? "head tip of " + b + " into body of " + a + " " + dTipB.ToString("F3") + " < " + MinTipDist.ToString("F3") : null;
                        if (why != null)
                            Assert.Fail("{0} (seed {1}): cable {2} passes through cable {3} at t={4} ms: {5}. A: {6} | B: {7}", level.Name, seed, a, b, t, why, Dump(pa), Dump(pb));
                    }
            }
        }

        static int Dx(Dir d) => d == Dir.L ? -1 : d == Dir.R ? 1 : 0;
        static int Dy(Dir d) => d == Dir.U ? -1 : d == Dir.D ? 1 : 0;

        static string Dump(PointF[] p) { var sb = new System.Text.StringBuilder(); foreach (var q in p) sb.Append(string.Format("({0:F2},{1:F2})", q.X, q.Y)); return sb.ToString(); }

        // ---- geometry ----

        struct PointF { public float X, Y; public PointF(float x, float y) { X = x; Y = y; } }

        // Body centre-line tail -> head, plus the head tip as a straight extension along the last segment.
        static PointF[] Polyline(Arrow arrow, float headLen, SegmentPose[] poses)
        {
            int n = poses.Length;
            var pts = new PointF[n + 1];
            for (int i = 0; i < n; i++) pts[i] = new PointF(poses[i].X, poses[i].Y);
            float dx, dy;
            if (n >= 2) { dx = poses[n - 1].X - poses[n - 2].X; dy = poses[n - 1].Y - poses[n - 2].Y; }
            else { dx = Dx(arrow.Dir); dy = Dy(arrow.Dir); }
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-4f) { dx = Dx(arrow.Dir); dy = Dy(arrow.Dir); len = 1f; }
            pts[n] = new PointF(poses[n - 1].X + dx / len * headLen, poses[n - 1].Y + dy / len * headLen);
            return pts;
        }

        // Distance between a[0..na) as a polyline and b[0..nb) as a polyline; with tipOnlyA only the last segment of a (head centre -> tip) counts.
        static float MinDistance(PointF[] a, int na, PointF[] b, int nb, bool tipOnlyA = false)
        {
            int ia0 = tipOnlyA ? na - 2 : 0;
            float minAx = float.MaxValue, minAy = float.MaxValue, maxAx = float.MinValue, maxAy = float.MinValue;
            for (int i = ia0; i < na; i++) { var p = a[i]; minAx = Math.Min(minAx, p.X); maxAx = Math.Max(maxAx, p.X); minAy = Math.Min(minAy, p.Y); maxAy = Math.Max(maxAy, p.Y); }
            float minBx = float.MaxValue, minBy = float.MaxValue, maxBx = float.MinValue, maxBy = float.MinValue;
            for (int i = 0; i < nb; i++) { var p = b[i]; minBx = Math.Min(minBx, p.X); maxBx = Math.Max(maxBx, p.X); minBy = Math.Min(minBy, p.Y); maxBy = Math.Max(maxBy, p.Y); }
            float pad = 1f;
            if (maxAx + pad < minBx || maxBx + pad < minAx || maxAy + pad < minBy || maxBy + pad < minAy) return float.MaxValue;
            float best = float.MaxValue;
            if (na - ia0 < 2 || nb < 1) return best;
            for (int i = ia0; i + 1 < na; i++)
            {
                if (nb == 1) { best = Math.Min(best, PointSeg(b[0], a[i], a[i + 1])); continue; }
                for (int j = 0; j + 1 < nb; j++) best = Math.Min(best, SegSeg(a[i], a[i + 1], b[j], b[j + 1]));
            }
            return best;
        }

        static float SegSeg(PointF p1, PointF q1, PointF p2, PointF q2)
        {
            if (Intersect(p1, q1, p2, q2)) return 0f;
            return Math.Min(Math.Min(PointSeg(p1, p2, q2), PointSeg(q1, p2, q2)), Math.Min(PointSeg(p2, p1, q1), PointSeg(q2, p1, q1)));
        }

        static float Cross(PointF o, PointF a, PointF b) => (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);

        static bool Intersect(PointF p1, PointF q1, PointF p2, PointF q2)
        {
            float d1 = Cross(p2, q2, p1), d2 = Cross(p2, q2, q1), d3 = Cross(p1, q1, p2), d4 = Cross(p1, q1, q2);
            return ((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0));
        }

        static float PointSeg(PointF p, PointF a, PointF b)
        {
            float dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
            float t = l2 <= 0f ? 0f : Math.Max(0f, Math.Min(1f, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / l2));
            float ex = p.X - (a.X + dx * t), ey = p.Y - (a.Y + dy * t);
            return (float)Math.Sqrt(ex * ex + ey * ey);
        }
    }
}
