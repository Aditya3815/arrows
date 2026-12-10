using System.Collections.Generic;
using NUnit.Framework;

namespace Arrows.Core.Tests
{
    public class SessionTests
    {
        static readonly MotionTuning T = new MotionTuning();

        // Three cables on a 4x3 board. A (id 0) at the top slides right, B (id 1) in the middle is blocked by C (id 2)
        // which sits in its ray. C is free.
        static Level Blocked()
        {
            var a = new Arrow(0, new[] { new Cell(0, 0), new Cell(1, 0) }, Dir.R);                 // free
            var b = new Arrow(1, new[] { new Cell(0, 1), new Cell(1, 1) }, Dir.R);                 // ray (2,1),(3,1)... blocked by c at (3,1)
            var c = new Arrow(2, new[] { new Cell(3, 2), new Cell(3, 1) }, Dir.U);                 // free: head (3,1), ray up (3,0) then out
            return new Level("blocked", 4, 3, 3, new[] { a, b, c }, new Mirror[0]);
        }

        static Level One()
        {
            var a = new Arrow(0, new[] { new Cell(0, 0), new Cell(1, 0) }, Dir.R);
            return new Level("one", 4, 1, 3, new[] { a }, new Mirror[0]);
        }

        [Test]
        public void An_accepted_tap_returns_the_engine_events_and_a_slide_plan_for_that_cable()
        {
            var s = new GameSession(Blocked(), T);
            var o = s.Tap(0, 1000);
            Assert.IsTrue(o.Accepted);
            Assert.AreEqual(TapIgnored.None, o.Ignored);
            Assert.AreEqual(EventKind.Slide, o.Events[0].Kind);
            Assert.IsNotNull(o.Plan);
            Assert.AreEqual(0, o.Plan.ArrowId);
            Assert.AreEqual(1000, o.Plan.TapMs, 1e-9);
            Assert.IsFalse(s.State.Alive[0]);
            Assert.AreEqual(2, s.CablesLeft);
        }

        [Test]
        public void A_blocked_tap_costs_a_heart_and_gives_a_bump_not_a_slide()
        {
            var s = new GameSession(Blocked(), T);
            var o = s.Tap(1, 500);
            Assert.IsTrue(o.Accepted);
            Assert.IsNull(o.Plan);
            Assert.AreEqual(EventKind.Blocked, o.Events[0].Kind);
            Assert.AreEqual(2, s.State.Hearts);
            CollectionAssert.AreEqual(new[] { 2 }, o.Blockers);
            Assert.AreEqual(o.Events[0].Gap, o.BumpGap);
            Assert.AreEqual(500 + BumpMotion.ContactMs(T, o.BumpGap), o.ContactAtMs, 1e-6);
            Assert.AreEqual(500 + BumpMotion.TotalMs(T, o.BumpGap), o.BumpEndMs, 1e-6);
            Assert.IsTrue(s.State.Alive[1], "a blocked cable stays");
        }

        [Test]
        public void A_repeat_tap_on_a_cable_that_is_still_bumping_is_ignored_and_costs_nothing()
        {
            var s = new GameSession(Blocked(), T);
            var first = s.Tap(1, 0);
            Assert.IsTrue(s.IsBumping(1, first.BumpEndMs - 1));
            var again = s.Tap(1, first.BumpEndMs - 1);
            Assert.IsFalse(again.Accepted);
            Assert.AreEqual(TapIgnored.Bumping, again.Ignored);
            Assert.AreEqual(2, s.State.Hearts);
            Assert.AreEqual(1, s.State.Mistakes);
            Assert.AreEqual(1, s.State.Moves, "an ignored tap is not a move");
        }

        [Test]
        public void After_the_bump_has_ended_the_same_cable_can_be_tapped_again()
        {
            var s = new GameSession(Blocked(), T);
            var first = s.Tap(1, 0);
            Assert.IsFalse(s.IsBumping(1, first.BumpEndMs));
            var again = s.Tap(1, first.BumpEndMs);
            Assert.IsTrue(again.Accepted);
            Assert.AreEqual(1, s.State.Hearts);
        }

        [Test]
        public void Other_cables_can_be_tapped_while_one_is_bumping()
        {
            var s = new GameSession(Blocked(), T);
            s.Tap(1, 0);
            var o = s.Tap(0, 10);
            Assert.IsTrue(o.Accepted);
            Assert.IsNotNull(o.Plan);
        }

        [Test]
        public void A_tap_on_a_removed_cable_is_ignored_without_throwing()
        {
            var s = new GameSession(Blocked(), T);
            s.Tap(0, 0);
            var o = s.Tap(0, 5);
            Assert.IsFalse(o.Accepted);
            Assert.AreEqual(TapIgnored.AlreadyRemoved, o.Ignored);
            var bad = s.Tap(99, 5);
            Assert.AreEqual(TapIgnored.AlreadyRemoved, bad.Ignored);
        }

        [Test]
        public void Three_blocked_taps_fail_the_level_after_the_last_bump_and_further_taps_are_ignored()
        {
            var s = new GameSession(Blocked(), T);
            double now = 0; TapOutcome o = null;
            for (int i = 0; i < 3; i++) { o = s.Tap(1, now); now = o.BumpEndMs; }
            Assert.IsTrue(o.Accepted);
            Assert.AreEqual(GameStatus.Failed, s.State.Status);
            Assert.AreEqual(SessionPhase.Failing, s.Phase);
            s.Update(o.BumpEndMs - 1); Assert.AreEqual(SessionPhase.Failing, s.Phase);
            s.Update(o.BumpEndMs + 1); Assert.AreEqual(SessionPhase.Failed, s.Phase);
            Assert.AreEqual(TapIgnored.NotPlaying, s.Tap(0, now + 10).Ignored);
        }

        [Test]
        public void The_win_flow_is_pause_400_then_board_out_180_then_cleared_after_the_last_cable_has_left()
        {
            var s = new GameSession(One(), T);
            var o = s.Tap(0, 1000);
            Assert.AreEqual(EventKind.Win, o.Events[o.Events.Length - 1].Kind);
            double exit = o.Plan.FinishMs;
            Assert.AreEqual(SessionPhase.Winning, s.Phase);
            s.Update(exit - 1); Assert.AreEqual(SessionPhase.Winning, s.Phase, "the last cable is still sliding out");
            s.Update(exit + T.WinPauseMs - 1); Assert.AreEqual(SessionPhase.Winning, s.Phase, "pause");
            s.Update(exit + T.WinPauseMs + 1); Assert.AreEqual(SessionPhase.SlidingOut, s.Phase);
            Assert.AreEqual(0.0, s.SlideOutProgress(exit + T.WinPauseMs), 1e-9);
            Assert.AreEqual(0.5, s.SlideOutProgress(exit + T.WinPauseMs + T.SlideDurationMs / 2), 1e-6);
            s.Update(exit + T.WinPauseMs + T.SlideDurationMs - 1); Assert.AreEqual(SessionPhase.SlidingOut, s.Phase);
            s.Update(exit + T.WinPauseMs + T.SlideDurationMs + 1); Assert.AreEqual(SessionPhase.Cleared, s.Phase);
            Assert.AreEqual(1.0, s.SlideOutProgress(exit + 10000), 1e-9);
        }

        [Test]
        public void Progress_is_the_fraction_of_cables_removed()
        {
            var s = new GameSession(Blocked(), T);
            Assert.AreEqual(0.0, s.Progress, 1e-9);
            s.Tap(0, 0);
            Assert.AreEqual(1.0 / 3.0, s.Progress, 1e-9);
            s.Tap(2, 1);
            Assert.AreEqual(2.0 / 3.0, s.Progress, 1e-9);
        }

        [Test]
        public void A_hint_highlights_the_hinted_cable_for_800_ms_and_uses_one_of_three_hints()
        {
            var s = new GameSession(Blocked(), T);
            Assert.AreEqual(3, s.HintsLeft);
            int id = s.UseHint(100);
            Assert.AreEqual(Engine.HintArrow(Engine.CreateState(Blocked())), id);
            Assert.AreEqual(2, s.HintsLeft);
            Assert.AreEqual(id, s.HintHighlight(100 + T.HintMs - 1));
            Assert.AreEqual(-1, s.HintHighlight(100 + T.HintMs));
            Assert.AreEqual(-1, s.HintHighlight(99));
        }

        [Test]
        public void Hints_run_out_and_cost_no_hearts()
        {
            var s = new GameSession(Blocked(), T);
            s.UseHint(0); s.UseHint(1000); s.UseHint(2000);
            Assert.AreEqual(0, s.HintsLeft);
            Assert.AreEqual(-1, s.UseHint(3000));
            Assert.AreEqual(3, s.State.Hearts);
        }

        [Test]
        public void Restart_gives_a_fresh_state_hints_and_clearance_schedule()
        {
            var s = new GameSession(Blocked(), T);
            s.Tap(0, 0); s.Tap(1, 10); s.UseHint(20);
            s.Restart();
            Assert.AreEqual(SessionPhase.Playing, s.Phase);
            Assert.AreEqual(3, s.State.Hearts);
            Assert.AreEqual(3, s.HintsLeft);
            Assert.AreEqual(3, s.CablesLeft);
            Assert.IsTrue(s.Tap(0, 0).Accepted, "tap times may start over after a restart");
        }

        [Test]
        public void The_session_never_changes_what_the_engine_decides()
        {
            var level = LevelLoader.LoadPack(TestData.Levels)[3];
            var plain = Engine.CreateState(level);
            var s = new GameSession(level, T);
            double now = 0;
            while (plain.Status == GameStatus.Playing)
            {
                int id = AutoplayPlanner.Next(plain, false);
                var r = Engine.Tap(plain, id); plain = r.State;
                now += 30;
                var o = s.Tap(id, now);
                Assert.AreEqual(r.Events.Length, o.Events.Length);
            }
            Assert.AreEqual(plain.Hearts, s.State.Hearts);
            Assert.AreEqual(GameStatus.Won, s.State.Status);
        }
    }
}
