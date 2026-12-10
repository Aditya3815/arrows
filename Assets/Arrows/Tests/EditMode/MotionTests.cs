using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Arrows.Core.Tests
{
    public class MotionTests
    {
        const float PoseTol = 1e-4f;

        // ---------- parity with Docs/reference-js/motion.js (fixtures from Tools/gen-motion-fixtures.js) ----------

        [Test]
        public void Matches_motion_js_on_every_fixture_arrow()
        {
            var levels = LevelLoader.LoadFixtureLevels(TestData.Fixtures);
            var root = JObject.Parse(TestData.MotionFixtures);
            var cases = (JArray)root["cases"];
            Assert.AreEqual(606, cases.Count);

            foreach (var c in cases)
            {
                var level = levels[(int)c["level"]];
                var arrow = level.Arrows[(int)c["arrow"]];
                string where = level.Name + " arrow " + arrow.Id;

                var expTrace = ((JArray)c["trace"]).Select(p => new Cell((int)p[0], (int)p[1])).ToArray();
                var trace = Motion.TraceFor(level, arrow);
                CollectionAssert.AreEqual(expTrace, trace, "trace, " + where);

                foreach (var ps in (JArray)c["poses"])
                {
                    float s = (float)ps["s"];
                    var exp = (JArray)ps["p"];
                    var act = Motion.PosesAt(trace, arrow.Cells.Length, s);
                    Assert.AreEqual(exp.Count, act.Length, "pose count, " + where);
                    for (int k = 0; k < act.Length; k++)
                    {
                        Assert.AreEqual((float)exp[k][0], act[k].X, PoseTol, "x of segment " + k + " at s=" + s + ", " + where);
                        Assert.AreEqual((float)exp[k][1], act[k].Y, PoseTol, "y of segment " + k + " at s=" + s + ", " + where);
                    }
                }

                foreach (var sl in (JArray)c["slide"])
                    Assert.AreEqual((float)sl["ms"], Motion.SlideMs(trace, arrow.Cells.Length, (float)sl["cps"]), 1e-3f, "slideMs at " + (float)sl["cps"] + " cps, " + where);
            }
        }

        [Test]
        public void Bump_timing_matches_motion_js()
        {
            var bump = (JArray)JObject.Parse(TestData.MotionFixtures)["bump"];
            Assert.AreEqual(13, bump.Count);
            foreach (var b in bump)
            {
                int gap = (int)b["gap"];
                Assert.AreEqual((float)b["ms"], Motion.BumpMs(gap), 1e-4f, "bumpMs gap " + gap);
                foreach (var p in (JArray)b["progress"])
                    Assert.AreEqual((float)p["v"], Motion.BumpProgress(gap, (float)p["u"]), PoseTol, "bumpProgress gap " + gap + " u " + (float)p["u"]);
            }
        }

        // ---------- properties, independent of the fixtures ----------

        static Level Board(int w, int h, Arrow arrow, params Mirror[] mirrors) => new Level("t", w, h, 3, new[] { arrow }, mirrors);

        // 3 x 1 board, two-cell arrow (0,0),(1,0) heading R: trace = own cells, ray (2,0), then len+1 = 3 cells off the board.
        static (Level level, Arrow arrow, Cell[] trace) Straight()
        {
            var a = new Arrow(0, new[] { new Cell(0, 0), new Cell(1, 0) }, Dir.R);
            var level = Board(3, 1, a);
            return (level, a, Motion.TraceFor(level, a));
        }

        [Test]
        public void Trace_is_own_cells_then_ray_then_len_plus_one_cells_off_the_board()
        {
            var (_, _, trace) = Straight();
            CollectionAssert.AreEqual(
                new[] { new Cell(0, 0), new Cell(1, 0), new Cell(2, 0), new Cell(3, 0), new Cell(4, 0), new Cell(5, 0) }, trace);
        }

        [Test]
        public void Trace_leaves_in_the_direction_the_ray_exits_after_a_mirror()
        {
            // head (0,0) faces R, '/' at (2,0) turns the ray up: ray (1,0),(2,0), exits U, so the tail runs (2,-1),(2,-2)
            var a = new Arrow(0, new[] { new Cell(0, 0) }, Dir.R);
            var trace = Motion.TraceFor(Board(3, 1, a, new Mirror(2, 0, '/')), a);
            CollectionAssert.AreEqual(
                new[] { new Cell(0, 0), new Cell(1, 0), new Cell(2, 0), new Cell(2, -1), new Cell(2, -2) }, trace);
        }

        [Test]
        public void Poses_at_zero_are_the_arrow_cells_tail_to_head()
        {
            var (_, a, trace) = Straight();
            var poses = Motion.PosesAt(trace, a.Cells.Length, 0f);
            for (int k = 0; k < poses.Length; k++)
            {
                Assert.AreEqual(a.Cells[k].X, poses[k].X, 1e-6f);
                Assert.AreEqual(a.Cells[k].Y, poses[k].Y, 1e-6f);
            }
        }

        [Test]
        public void Poses_never_go_backwards_a_negative_advance_is_clamped_to_zero()
        {
            var (_, a, trace) = Straight();
            var atZero = Motion.PosesAt(trace, a.Cells.Length, 0f);
            foreach (float s in new[] { -0.001f, -1f, -250f })
            {
                var poses = Motion.PosesAt(trace, a.Cells.Length, s);
                for (int k = 0; k < poses.Length; k++)
                {
                    Assert.AreEqual(atZero[k].X, poses[k].X, 1e-6f, "x at s=" + s);
                    Assert.AreEqual(atZero[k].Y, poses[k].Y, 1e-6f, "y at s=" + s);
                }
            }
        }

        [Test]
        public void Poses_stop_on_the_last_trace_cell_when_the_advance_runs_past_the_end()
        {
            var (_, a, trace) = Straight();
            var last = trace[trace.Length - 1];
            foreach (float s in new[] { (float)trace.Length, trace.Length + 0.5f, 1000f })
            {
                var poses = Motion.PosesAt(trace, a.Cells.Length, s);
                foreach (var p in poses)
                {
                    Assert.AreEqual(last.X, p.X, 1e-6f, "x at s=" + s);
                    Assert.AreEqual(last.Y, p.Y, 1e-6f, "y at s=" + s);
                }
            }
        }

        [Test]
        public void Whole_number_advance_moves_each_segment_to_the_trace_cell_k_plus_s_clamped()
        {
            var (_, a, trace) = Straight();
            for (int s = 0; s <= trace.Length + 2; s++)
            {
                var poses = Motion.PosesAt(trace, a.Cells.Length, s);
                for (int k = 0; k < poses.Length; k++)
                {
                    var expect = trace[Math.Min(k + s, trace.Length - 1)];
                    Assert.AreEqual(expect.X, poses[k].X, 1e-6f, "x, k=" + k + " s=" + s);
                    Assert.AreEqual(expect.Y, poses[k].Y, 1e-6f, "y, k=" + k + " s=" + s);
                }
            }
        }

        [Test]
        public void Half_advance_is_the_midpoint_between_two_trace_cells()
        {
            var (_, a, trace) = Straight();
            var poses = Motion.PosesAt(trace, a.Cells.Length, 0.5f);
            Assert.AreEqual(0.5f, poses[0].X, 1e-6f);   // between (0,0) and (1,0)
            Assert.AreEqual(1.5f, poses[1].X, 1e-6f);   // between (1,0) and (2,0)
        }

        [Test]
        public void Slide_duration_is_the_travel_after_the_tail_clears_at_the_given_speed()
        {
            var (_, a, trace) = Straight();                 // trace 6 cells, body 2 -> 4 cells of travel
            Assert.AreEqual(400f, Motion.SlideMs(trace, a.Cells.Length, 10f), 1e-3f);
            Assert.AreEqual(200f, Motion.SlideMs(trace, a.Cells.Length, 20f), 1e-3f);
        }

        [Test]
        public void Bump_duration_grows_with_the_gap_and_stops_growing_at_8()
        {
            Assert.AreEqual(120f, Motion.BumpMs(0), 1e-4f);
            Assert.AreEqual(155f, Motion.BumpMs(1), 1e-4f);
            Assert.AreEqual(400f, Motion.BumpMs(8), 1e-4f);
            Assert.AreEqual(400f, Motion.BumpMs(20), 1e-4f);
        }

        [Test]
        public void Bump_progress_starts_and_ends_at_zero_and_peaks_in_the_middle_at_gap_plus_0_3()
        {
            foreach (int gap in new[] { 0, 1, 5, 8, 30 })
            {
                Assert.AreEqual(0f, Motion.BumpProgress(gap, 0f), 1e-5f, "u=0, gap " + gap);
                Assert.AreEqual(0f, Motion.BumpProgress(gap, 1f), 1e-5f, "u=1, gap " + gap);
                Assert.AreEqual(Math.Min(gap, 8) + 0.3f, Motion.BumpProgress(gap, 0.5f), 1e-4f, "peak, gap " + gap);
            }
        }
    }
}
