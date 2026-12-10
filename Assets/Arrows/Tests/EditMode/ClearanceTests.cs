using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Arrows.Core.Tests
{
    public class ClearanceTests
    {
        // Defaults used below: lift 80 ms, accel 80 cells/s^2, max 20 cells/s  ->  from rest: s = 40 t^2 (t in s) until 2.5 cells (0.25 s), then 20 cells/s.
        const double LiftMs = 80, EpsMs = 1e-6;

        static Level Crossing()
        {
            // B (id 0) slides right along row 1; A (id 1) slides up column 2. Their rays cross on cell (2,1). Both are free from the start.
            var b = new Arrow(0, new[] { new Cell(0, 1), new Cell(1, 1) }, Dir.R);
            var a = new Arrow(1, new[] { new Cell(2, 4), new Cell(2, 3) }, Dir.U);
            return new Level("crossing", 5, 5, 3, new[] { b, a }, new Mirror[0]);
        }

        static bool InBoard(Level l, Cell c) => c.X >= 0 && c.Y >= 0 && c.X < l.W && c.Y < l.H;

        // ---------- exact numbers on a hand-made crossing ----------

        [Test]
        public void A_lone_cable_follows_the_free_profile_lift_then_accelerate_then_cruise()
        {
            var level = Crossing();
            var plan = new ClearanceSchedule(new MotionTuning()).Start(level, level.Arrows[0], 100);
            Assert.AreEqual(100, plan.TapMs, EpsMs);
            Assert.AreEqual(100 + LiftMs, plan.StartMs, EpsMs);
            Assert.AreEqual(0, plan.AdvanceAt(0), EpsMs, "before the tap");
            Assert.AreEqual(0, plan.AdvanceAt(100 + LiftMs), EpsMs, "the lift moves nothing along the path");
            Assert.AreEqual(0.4, plan.AdvanceAt(100 + LiftMs + 100), 1e-9, "1/2 a t^2 at 100 ms");
            Assert.AreEqual(2.5, plan.AdvanceAt(100 + LiftMs + 250), 1e-9, "end of the acceleration phase");
            Assert.AreEqual(4.5, plan.AdvanceAt(100 + LiftMs + 350), 1e-9, "cruising at 20 cells/s");
            // trace 2 own + 3 ray + 3 beyond = 8 cells, body 2 -> 6 cells of travel: 250 ms + (6 - 2.5) / 20 s
            Assert.AreEqual(6, plan.TravelCells, 1e-9);
            Assert.AreEqual(100 + LiftMs + 250 + 175, plan.FinishMs, 1e-6);
            Assert.AreEqual(6, plan.AdvanceAt(plan.FinishMs + 1000), 1e-9, "parked after the end");
        }

        [Test]
        public void Speed_is_zero_at_rest_rises_with_the_acceleration_then_cruises_and_is_zero_while_waiting()
        {
            var level = Crossing();
            var schedule = new ClearanceSchedule(new MotionTuning());
            var b = schedule.Start(level, level.Arrows[0], 0);
            var a = schedule.Start(level, level.Arrows[1], 0);
            Assert.AreEqual(0, b.SpeedAt(-5), 1e-9);
            Assert.AreEqual(0, b.SpeedAt(LiftMs), 1e-9);
            Assert.AreEqual(8, b.SpeedAt(LiftMs + 100), 1e-6, "80 cells/s^2 for 100 ms");
            Assert.AreEqual(20, b.SpeedAt(LiftMs + 300), 1e-6, "cruise");
            Assert.AreEqual(0, b.SpeedAt(b.FinishMs + 1), 1e-9);
            Assert.AreEqual(0, a.SpeedAt(300), 1e-9, "A is holding at the crossing until 330 ms");
        }

        [Test]
        public void Release_time_of_a_cell_is_when_the_tail_has_left_it()
        {
            var level = Crossing();
            var schedule = new ClearanceSchedule(new MotionTuning());
            schedule.Start(level, level.Arrows[0], 0);
            // cell at trace index i is free once the tail passed its far edge: advance >= i + 0.5
            Assert.AreEqual(80 + 1000 * Math.Sqrt(0.5 / 40), schedule.ReleaseTimeMs(new Cell(0, 1)), 1e-6, "index 0");
            Assert.AreEqual(80 + 1000 * Math.Sqrt(1.5 / 40), schedule.ReleaseTimeMs(new Cell(1, 1)), 1e-6, "index 1");
            Assert.AreEqual(80 + 250, schedule.ReleaseTimeMs(new Cell(2, 1)), 1e-6, "index 2 = end of acceleration");
            Assert.AreEqual(80 + 250 + 100, schedule.ReleaseTimeMs(new Cell(4, 1)), 1e-6, "index 4: 2 cells at 20 cells/s");
            Assert.AreEqual(double.NegativeInfinity, schedule.ReleaseTimeMs(new Cell(4, 4)), "never occupied");
            Assert.AreEqual(double.NegativeInfinity, schedule.ReleaseTimeMs(new Cell(5, 1)), "off the board is hidden under the bezel, not tracked");
        }

        [Test]
        public void The_second_cable_waits_at_the_crossing_until_the_first_cables_tail_has_left_the_cell()
        {
            var level = Crossing();
            var schedule = new ClearanceSchedule(new MotionTuning());
            var b = schedule.Start(level, level.Arrows[0], 0);
            double release = schedule.ReleaseTimeMs(new Cell(2, 1));          // B's tail leaves (2,1): 330 ms
            Assert.AreEqual(330, release, 1e-6);
            var a = schedule.Start(level, level.Arrows[1], 0);
            // A (body 2) may enter (2,1), its trace index 3, only once advance > 3 - 2 + 0.5 = 1.5, and its head tip needs HeadMargin more room,
            // so it holds at 1.5 - HeadMargin. Alone it would get there a little later than that.
            double hold = 1.5 - ClearanceSchedule.HeadMargin(level);
            double reach = 80 + 1000 * Math.Sqrt(2 * hold / 80);
            Assert.AreEqual(hold, a.AdvanceAt(reach + 0.5), 1e-9, "stopped short of the cell's edge, tip clear of the crossing tube");
            Assert.AreEqual(hold, a.AdvanceAt(300), 1e-9, "still holding");
            Assert.AreEqual(hold, a.AdvanceAt(330), 1e-9, "released at 330 ms");
            Assert.AreEqual(hold + 0.4, a.AdvanceAt(330 + 100), 1e-9, "restarts from rest: 1/2 a t^2");
            Assert.Greater(a.FinishMs, b.FinishMs - 1000);                    // sanity: it still finishes
            double alone = new ClearanceSchedule(new MotionTuning()).Start(level, level.Arrows[1], 0).FinishMs;
            Assert.Greater(a.FinishMs, alone, "the wait costs time");
        }

        [Test]
        public void Without_the_rule_the_same_crossing_would_put_the_head_inside_the_other_cables_body()
        {
            var level = Crossing();
            var plans = new List<SlidePlan>
            {
                new ClearanceSchedule(new MotionTuning()).Start(level, level.Arrows[0], 0),   // independent schedules = no clearance
                new ClearanceSchedule(new MotionTuning()).Start(level, level.Arrows[1], 0),
            };
            Assert.Greater(CountHeadInBodyFrames(level, plans, 1), 0, "naive plans must collide, otherwise the check below proves nothing");

            var schedule = new ClearanceSchedule(new MotionTuning());
            var ruled = new List<SlidePlan> { schedule.Start(level, level.Arrows[0], 0), schedule.Start(level, level.Arrows[1], 0) };
            Assert.AreEqual(0, CountHeadInBodyFrames(level, ruled, 1));
        }

        // ---------- rapid double tap over every fixture level ----------

        [Test]
        public void Rapid_double_taps_50_ms_apart_never_put_a_head_inside_another_cables_body()
        {
            var levels = LevelLoader.LoadFixtureLevels(TestData.Fixtures);
            int crossingPairs = 0, naiveViolations = 0;
            for (int li = 0; li < levels.Length; li++)
                for (int seed = 1; seed <= 3; seed++)
                {
                    var level = levels[li];
                    var order = FreeTapOrder(level, 1000 * li + seed);
                    var plans = Plan(level, order, _ => 50.0, true);
                    crossingPairs += CountSharingPairs(level, plans);
                    Assert.AreEqual(0, CountHeadInBodyFrames(level, plans, 5), level.Name + " seed " + seed);
                    naiveViolations += CountHeadInBodyFrames(level, Plan(level, order, _ => 50.0, false), 5);
                }
            Assert.GreaterOrEqual(crossingPairs, 20, "need more than 20 cases where a later ray runs through an earlier cable's cells");
            Assert.Greater(naiveViolations, 0, "the check must be able to fail without the rule");
            TestContext.WriteLine("pairs sharing cells at 50 ms: " + crossingPairs + ", frames in conflict without the rule: " + naiveViolations);
        }

        [Test]
        public void Seeded_random_tap_gaps_on_the_30_level_pack_never_put_a_head_inside_another_cables_body()
        {
            var levels = LevelLoader.LoadPack(TestData.Levels);
            var gaps = new[] { 0.0, 10, 50, 50, 90, 200, 400 };
            for (int li = 0; li < levels.Length; li++)
            {
                var level = levels[li];
                var order = FreeTapOrder(level, 77 + li);
                uint g = (uint)(5000 + li);
                var plans = Plan(level, order, _ => gaps[(int)(Next(ref g) % (uint)gaps.Length)], true);
                Assert.AreEqual(0, CountHeadInBodyFrames(level, plans, 5), level.Name);
            }
        }

        [Test]
        public void Advance_never_goes_backwards_and_never_starts_before_the_lift_ends()
        {
            var level = LevelLoader.LoadPack(TestData.Levels)[10];
            var plans = Plan(level, FreeTapOrder(level, 3), _ => 20.0, true);
            foreach (var p in plans)
            {
                double prev = 0;
                for (double t = p.TapMs - 10; t <= p.FinishMs + 10; t += 3)
                {
                    double s = p.AdvanceAt(t);
                    Assert.GreaterOrEqual(s, prev - 1e-12);
                    if (t <= p.StartMs) Assert.AreEqual(0, s, 1e-12);
                    Assert.LessOrEqual(s, p.TravelCells + 1e-9);
                    prev = s;
                }
            }
        }

        // ---------- contract ----------

        [Test]
        public void Tap_times_must_not_go_backwards()
        {
            var level = Crossing();
            var schedule = new ClearanceSchedule(new MotionTuning());
            schedule.Start(level, level.Arrows[0], 100);
            Assert.Throws<ArgumentException>(() => schedule.Start(level, level.Arrows[1], 99));
        }

        [Test]
        public void A_cable_that_cannot_leave_the_board_cannot_be_scheduled()
        {
            var a = new Arrow(0, new[] { new Cell(2, 1) }, Dir.R);
            var loop = new Level("loop", 6, 6, 3, new[] { a },
                new[] { new Mirror(1, 1, '/'), new Mirror(4, 1, '\\'), new Mirror(4, 4, '/'), new Mirror(1, 4, '\\') });
            Assert.Throws<InvalidOperationException>(() => new ClearanceSchedule(new MotionTuning()).Start(loop, a, 0));
        }

        [Test]
        public void Scheduling_the_slide_never_changes_what_the_engine_decides()
        {
            var level = LevelLoader.LoadPack(TestData.Levels)[4];
            var order = FreeTapOrder(level, 9);

            var plain = Engine.CreateState(level);
            var plainEvents = new List<GameEvent>();
            foreach (var arrow in order) { var r = Engine.Tap(plain, arrow.Id); plain = r.State; plainEvents.AddRange(r.Events); }

            var schedule = new ClearanceSchedule(new MotionTuning());
            var withSchedule = Engine.CreateState(level);
            var scheduledEvents = new List<GameEvent>();
            double t = 0;
            foreach (var arrow in order)
            {
                t += 20;
                var before = (bool[])withSchedule.Alive.Clone();
                schedule.Start(level, arrow, t);
                CollectionAssert.AreEqual(before, withSchedule.Alive, "Start must not touch the state");
                var r = Engine.Tap(withSchedule, arrow.Id); withSchedule = r.State; scheduledEvents.AddRange(r.Events);
            }

            Assert.AreEqual(plainEvents.Count, scheduledEvents.Count);
            for (int i = 0; i < plainEvents.Count; i++)
            {
                Assert.AreEqual(plainEvents[i].Kind, scheduledEvents[i].Kind);
                Assert.AreEqual(plainEvents[i].Id, scheduledEvents[i].Id);
            }
            Assert.AreEqual(plain.Hearts, withSchedule.Hearts);
            Assert.AreEqual(plain.Moves, withSchedule.Moves);
            Assert.AreEqual(GameStatus.Won, withSchedule.Status);
        }

        // ---------- helpers ----------

        static uint Next(ref uint s) { s = unchecked(s * 1664525u + 1013904223u); return s >> 8; }

        /// <summary>Taps free arrows in a seeded random order until the level is won (every tap is legal and free).</summary>
        static List<Arrow> FreeTapOrder(Level level, int seed)
        {
            uint g = (uint)seed * 2654435761u + 1;
            var state = Engine.CreateState(level);
            var order = new List<Arrow>();
            while (state.Status == GameStatus.Playing)
            {
                var free = Engine.FreeArrows(state);
                Assert.IsNotEmpty(free, level.Name + " stuck");
                int id = free[(int)(Next(ref g) % (uint)free.Length)];
                order.Add(level.Arrows[id]);
                state = Engine.Tap(state, id).State;
            }
            return order;
        }

        static List<SlidePlan> Plan(Level level, List<Arrow> order, Func<int, double> gapBefore, bool withClearance)
        {
            var plans = new List<SlidePlan>();
            var shared = new ClearanceSchedule(new MotionTuning());
            double t = 0;
            for (int i = 0; i < order.Count; i++)
            {
                if (i > 0) t += gapBefore(i);
                var schedule = withClearance ? shared : new ClearanceSchedule(new MotionTuning());
                plans.Add(schedule.Start(level, order[i], t));
            }
            return plans;
        }

        static bool Shares(Level level, SlidePlan later, SlidePlan earlier)
        {
            var cells = new HashSet<Cell>();
            foreach (var c in earlier.Trace) if (InBoard(level, c)) cells.Add(c);
            for (int p = later.BodyLength; p < later.Trace.Length; p++)
                if (InBoard(level, later.Trace[p]) && cells.Contains(later.Trace[p])) return true;
            return false;
        }

        static int CountSharingPairs(Level level, List<SlidePlan> plans)
        {
            int n = 0;
            for (int i = 1; i < plans.Count; i++)
                for (int j = 0; j < i; j++) if (Shares(level, plans[i], plans[j])) n++;
            return n;
        }

        /// <summary>
        /// Frames (sampled every stepMs) in which the head of a later cable lies inside the open square of a board cell that
        /// an earlier cable's body is covering. Body = the stretch [advance, advance + len - 1] of its trace; a cell at trace
        /// index i is covered while advance &lt; i + 0.5 and the head end &gt; i - 0.5.
        /// </summary>
        static int CountHeadInBodyFrames(Level level, List<SlidePlan> plans, double stepMs)
        {
            const double m = 1e-4;
            int frames = 0;
            for (int i = 1; i < plans.Count; i++)
            {
                var a = plans[i];
                for (int j = 0; j < i; j++)
                {
                    var e = plans[j];
                    if (!Shares(level, a, e)) continue;
                    for (double t = a.TapMs; t <= a.FinishMs; t += stepMs)
                    {
                        var head = Motion.PosesAt(a.Trace, a.BodyLength, (float)a.AdvanceAt(t))[a.BodyLength - 1];
                        double tail = e.AdvanceAt(t), tip = tail + e.BodyLength - 1;
                        for (int idx = 0; idx < e.Trace.Length; idx++)
                        {
                            var c = e.Trace[idx];
                            if (!InBoard(level, c)) continue;
                            bool covered = tail < idx + 0.5 - m && tip > idx - 0.5 + m;
                            if (covered && Math.Abs(head.X - c.X) < 0.5 - m && Math.Abs(head.Y - c.Y) < 0.5 - m) { frames++; break; }
                        }
                    }
                }
            }
            return frames;
        }
    }
}
