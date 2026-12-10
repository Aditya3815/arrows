using NUnit.Framework;

namespace Arrows.Core.Tests
{
    public class UndoTests
    {
        static readonly MotionTuning T = new MotionTuning();

        // Same board as SessionTests.Blocked: A (0) free, B (1) blocked by C (2), C free.
        static Level Board()
        {
            var a = new Arrow(0, new[] { new Cell(0, 0), new Cell(1, 0) }, Dir.R);
            var b = new Arrow(1, new[] { new Cell(0, 1), new Cell(1, 1) }, Dir.R);
            var c = new Arrow(2, new[] { new Cell(3, 2), new Cell(3, 1) }, Dir.U);
            return new Level("blocked", 4, 3, 3, new[] { a, b, c }, new Mirror[0]);
        }

        static void AssertSameState(State expected, State actual)
        {
            CollectionAssert.AreEqual(expected.Alive, actual.Alive);
            Assert.AreEqual(expected.Hearts, actual.Hearts);
            Assert.AreEqual(expected.Status, actual.Status);
            Assert.AreEqual(expected.Mistakes, actual.Mistakes);
            Assert.AreEqual(expected.Moves, actual.Moves);
        }

        [Test]
        public void Undo_after_a_slide_restores_the_state_exactly()
        {
            var s = new GameSession(Board(), T);
            var before = s.State;
            var o = s.Tap(0, 1000);
            Assert.IsTrue(o.Accepted);
            double later = o.Plan.FinishMs + 1;
            Assert.IsTrue(s.CanUndo(later));
            Assert.AreEqual(0, s.Undo(later));
            AssertSameState(before, s.State);
            Assert.AreEqual(3, s.CablesLeft);
            Assert.AreEqual(0, s.UndoDepth);
            Assert.IsTrue(Engine.IsFree(s.State, 0), "the restored cable can be tapped again");
        }

        [Test]
        public void Undo_gives_no_heart_back()
        {
            var s = new GameSession(Board(), T);
            var o = s.Tap(0, 1000);
            var bump = s.Tap(1, 1100);                       // blocked: costs a heart
            Assert.AreEqual(2, s.State.Hearts);
            double later = System.Math.Max(o.Plan.FinishMs, bump.BumpEndMs) + 1;
            Assert.AreEqual(0, s.Undo(later));
            Assert.AreEqual(2, s.State.Hearts, "no refund");
            Assert.AreEqual(1, s.State.Mistakes);
        }

        [Test]
        public void A_blocked_tap_is_not_undoable()
        {
            var s = new GameSession(Board(), T);
            var o = s.Tap(1, 500);
            Assert.AreEqual(EventKind.Blocked, o.Events[0].Kind);
            Assert.AreEqual(0, s.UndoDepth);
            Assert.IsFalse(s.CanUndo(o.BumpEndMs + 10));
            var heartsBefore = s.State.Hearts;
            Assert.AreEqual(-1, s.Undo(o.BumpEndMs + 10));
            Assert.AreEqual(heartsBefore, s.State.Hearts);
            Assert.IsTrue(s.State.Alive[1]);
        }

        [Test]
        public void Undo_is_disabled_with_an_empty_stack()
        {
            var s = new GameSession(Board(), T);
            Assert.IsFalse(s.CanUndo(10000));
            Assert.AreEqual(-1, s.Undo(10000));
        }

        [Test]
        public void Undo_waits_until_every_slide_has_finished()
        {
            var s = new GameSession(Board(), T);
            var o = s.Tap(0, 1000);
            Assert.IsFalse(s.CanUndo(1000 + 10), "the cable is still sliding out");
            Assert.AreEqual(-1, s.Undo(1000 + 10));
            Assert.IsTrue(s.CanUndo(o.Plan.FinishMs));
        }

        [Test]
        public void Undo_is_disabled_once_the_level_is_won()
        {
            var level = new Level("one", 4, 1, 3, new[] { new Arrow(0, new[] { new Cell(0, 0), new Cell(1, 0) }, Dir.R) }, new Mirror[0]);
            var s = new GameSession(level, T);
            var o = s.Tap(0, 0);
            Assert.AreEqual(SessionPhase.Winning, s.Phase);
            Assert.IsFalse(s.CanUndo(o.Plan.FinishMs + 1));
            Assert.AreEqual(-1, s.Undo(o.Plan.FinishMs + 1));
            Assert.AreEqual(0, s.CablesLeft);
        }

        [Test]
        public void Several_undos_walk_back_in_reverse_order()
        {
            var s = new GameSession(Board(), T);
            var o1 = s.Tap(0, 0);
            var o2 = s.Tap(2, o1.Plan.FinishMs + 1);
            double t = o2.Plan.FinishMs + 1;
            Assert.AreEqual(2, s.UndoDepth);
            Assert.AreEqual(2, s.Undo(t));
            Assert.AreEqual(0, s.Undo(t));
            Assert.AreEqual(3, s.CablesLeft);
        }

        [Test]
        public void Undo_telemetry_event_has_the_arrow_and_remaining_depth()
        {
            long now = 5;
            var t = new InMemoryTelemetry(() => now);
            t.UndoUsed("L1", 4, 2);
            Assert.AreEqual("undo_used", t.Events[0].Name);
            Assert.AreEqual("level", t.Events[0].Fields[0].Key);
            Assert.AreEqual(4, t.Events[0].Fields[1].Value);
            Assert.AreEqual(2, t.Events[0].Fields[2].Value);
        }
    }
}
