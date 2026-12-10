using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Arrows.Core.Tests
{
    public class ParityTests
    {
        // ---------- the oracle: replay every fixture step ----------

        [Test]
        public void Replays_every_fixture_step()
        {
            var root = JObject.Parse(TestData.Fixtures);
            var levels = LevelLoader.LoadFixtureLevels(TestData.Fixtures);
            var cases = (JArray)root["cases"];
            Assert.AreEqual(96, cases.Count);

            int steps = 0;
            foreach (var c in cases)
            {
                var level = levels[(int)c["level"]];
                string caseName = level.Name + " / " + (string)c["name"];
                var state = Engine.CreateState(level);

                var initial = c["initial"];
                CollectionAssert.AreEqual(Ints(initial["free"]), Engine.FreeArrows(state), "initial free, " + caseName);
                Assert.AreEqual(NullableInt(initial["hint"]), Engine.HintArrow(state), "initial hint, " + caseName);

                int stepNo = 0;
                foreach (var step in (JArray)c["steps"])
                {
                    stepNo++;
                    steps++;
                    string where = caseName + ", step " + stepNo + " (tap " + (int)step["tap"] + ")";
                    int id = (int)step["tap"];

                    if (step["throws"] != null)
                    {
                        Assert.Throws<IllegalTapException>(() => Engine.Tap(state, id), "should throw, " + where);
                        continue;
                    }

                    var result = Engine.Tap(state, id);
                    state = result.State;

                    AssertEvents((JArray)step["events"], result.Events, where);
                    Assert.AreEqual((string)step["alive"], AliveString(state), "alive, " + where);
                    Assert.AreEqual((int)step["hearts"], state.Hearts, "hearts, " + where);
                    Assert.AreEqual((string)step["status"], state.Status.ToString().ToLowerInvariant(), "status, " + where);
                    Assert.AreEqual((string)step["failReason"], state.FailReason, "failReason, " + where);
                    Assert.AreEqual((int)step["mistakes"], state.Mistakes, "mistakes, " + where);
                    Assert.AreEqual((int)step["moves"], state.Moves, "moves, " + where);
                    CollectionAssert.AreEqual(Ints(step["free"]), Engine.FreeArrows(state), "free, " + where);
                    Assert.AreEqual(NullableInt(step["hint"]), Engine.HintArrow(state), "hint, " + where);
                }
            }
            Assert.Greater(steps, 0);
        }

        // ---------- hand-made levels for the Review Focus items ----------

        static Level Make(int w, int h, params Arrow[] arrows) => new Level("t", w, h, 3, arrows, new Mirror[0]);
        static Arrow A(int id, Dir d, params (int x, int y)[] cells) =>
            new Arrow(id, cells.Select(c => new Cell(c.x, c.y)).ToArray(), d);

        // 0 is free; 1 is blocked by 0 (0 sits in 1's ray).  Row y=0: arrow1 head (0,0) facing R, arrow0 at (2,0) facing U.
        static Level BlockedPair() => Make(4, 2,
            A(0, Dir.U, (2, 1), (2, 0)),
            A(1, Dir.R, (0, 0)));

        [Test]
        public void Blocked_tap_costs_a_heart_and_reports_blockers_and_gap()
        {
            var s = Engine.CreateState(BlockedPair());
            var r = Engine.Tap(s, 1);
            Assert.AreEqual(2, r.State.Hearts);
            Assert.AreEqual(1, r.State.Mistakes);
            Assert.AreEqual(1, r.State.Moves);
            Assert.IsTrue(r.State.Alive[1]);
            Assert.AreEqual(2, r.Events.Length);
            Assert.AreEqual(EventKind.Blocked, r.Events[0].Kind);
            Assert.AreEqual(1, r.Events[0].Id);
            CollectionAssert.AreEqual(new[] { 0 }, r.Events[0].Blockers);
            Assert.AreEqual(1, r.Events[0].Gap);            // ray is (1,0),(2,0): first obstacle at index 1
            Assert.AreEqual(EventKind.Heart, r.Events[1].Kind);
            Assert.AreEqual(2, r.Events[1].Hearts);
        }

        [Test]
        public void Blocker_touching_the_head_has_gap_zero()
        {
            var level = Make(3, 2, A(0, Dir.U, (1, 1), (1, 0)), A(1, Dir.R, (0, 0)));
            // arrow 1 head (0,0) facing R: first ray cell (1,0) is arrow 0's head -> gap 0
            var r = Engine.Tap(Engine.CreateState(level), 1);
            Assert.AreEqual(EventKind.Blocked, r.Events[0].Kind);
            Assert.AreEqual(0, r.Events[0].Gap);
        }

        [Test]
        public void Review3_hearts_at_zero_fail_the_game_and_every_further_tap_throws()
        {
            var s = Engine.CreateState(BlockedPair());
            TapResult r = null;
            for (int i = 0; i < 3; i++) { r = Engine.Tap(s, 1); s = r.State; }
            Assert.AreEqual(GameStatus.Failed, s.Status);
            Assert.AreEqual("hearts", s.FailReason);
            Assert.AreEqual(0, s.Hearts);
            Assert.AreEqual(EventKind.Fail, r.Events[r.Events.Length - 1].Kind);
            Assert.AreEqual("hearts", r.Events[r.Events.Length - 1].Reason);
            for (int id = 0; id < 2; id++)
            {
                int tap = id;
                Assert.Throws<IllegalTapException>(() => Engine.Tap(s, tap));
            }
        }

        [Test]
        public void Review5_tap_returns_a_new_state_and_leaves_the_old_one_unchanged()
        {
            var s = Engine.CreateState(BlockedPair());
            var aliveBefore = (bool[])s.Alive.Clone();

            var freeTap = Engine.Tap(s, 0);
            Assert.AreNotSame(s, freeTap.State);
            CollectionAssert.AreEqual(aliveBefore, s.Alive);
            Assert.AreEqual(3, s.Hearts);
            Assert.AreEqual(0, s.Moves);
            Assert.AreEqual(GameStatus.Playing, s.Status);
            Assert.IsFalse(freeTap.State.Alive[0]);

            var blockedTap = Engine.Tap(s, 1);
            Assert.AreNotSame(s, blockedTap.State);
            Assert.AreEqual(3, s.Hearts);
            Assert.AreEqual(0, s.Mistakes);
            Assert.AreEqual(0, s.Moves);
        }

        [Test]
        public void Free_tap_slides_and_the_last_one_also_wins()
        {
            var level = Make(3, 1, A(0, Dir.R, (0, 0)));
            var r = Engine.Tap(Engine.CreateState(level), 0);
            Assert.AreEqual(2, r.Events.Length);
            Assert.AreEqual(EventKind.Slide, r.Events[0].Kind);
            Assert.AreEqual(0, r.Events[0].Id);
            Assert.AreEqual(EventKind.Win, r.Events[1].Kind);
            Assert.AreEqual(GameStatus.Won, r.State.Status);
            Assert.Throws<IllegalTapException>(() => Engine.Tap(r.State, 0));
        }

        [Test]
        public void Illegal_taps_throw_out_of_range_and_already_removed()
        {
            var s = Engine.CreateState(BlockedPair());
            Assert.Throws<IllegalTapException>(() => Engine.Tap(s, -1));
            Assert.Throws<IllegalTapException>(() => Engine.Tap(s, 2));
            var after = Engine.Tap(s, 0).State;
            Assert.Throws<IllegalTapException>(() => Engine.Tap(after, 0));
        }

        [Test]
        public void Arrow_with_a_self_hit_or_a_loop_is_never_free()
        {
            var loop = new Level("loop", 6, 6, 3,
                new[] { new Arrow(0, new[] { new Cell(2, 1) }, Dir.R) },
                new[] { new Mirror(1, 1, '/'), new Mirror(4, 1, '\\'), new Mirror(4, 4, '/'), new Mirror(1, 4, '\\') });
            var s = Engine.CreateState(loop);
            Assert.IsFalse(Engine.IsFree(s, 0));
            CollectionAssert.IsEmpty(Engine.FreeArrows(s));
            Assert.IsNull(Engine.HintArrow(s));                       // Review 4: nothing free -> null
        }

        [Test]
        public void Review4_hint_is_null_when_the_game_is_over()
        {
            var won = Engine.Tap(Engine.CreateState(Make(3, 1, A(0, Dir.R, (0, 0)))), 0).State;
            Assert.IsNull(Engine.HintArrow(won));

            var s = Engine.CreateState(BlockedPair());
            for (int i = 0; i < 3; i++) s = Engine.Tap(s, 1).State;
            Assert.AreEqual(GameStatus.Failed, s.Status);
            Assert.IsNull(Engine.HintArrow(s));
        }

        [Test]
        public void Review4_hint_prefers_the_free_arrow_that_unblocks_most_and_ties_go_to_lowest_id()
        {
            // 0 and 1 are both free; 2 is blocked only by 1 (1 sits above 2's head). So 1 scores 1, 0 scores 0 -> hint 1.
            var scored = Make(5, 3,
                A(0, Dir.R, (0, 0)),
                A(1, Dir.R, (1, 1), (2, 1)),
                A(2, Dir.U, (2, 2)));
            var s = Engine.CreateState(scored);
            CollectionAssert.AreEqual(new[] { 0, 1 }, Engine.FreeArrows(s));
            CollectionAssert.AreEqual(new[] { 1 }, Engine.BlockersOf(s, 2));
            Assert.AreEqual(1, Engine.HintArrow(s));

            // two independent free arrows, equal score 0 -> lowest id
            var tie = Make(4, 2, A(0, Dir.R, (0, 0)), A(1, Dir.R, (0, 1)));
            Assert.AreEqual(0, Engine.HintArrow(Engine.CreateState(tie)));
        }

        [Test]
        public void BlockersOf_is_ascending_and_ignores_removed_arrows()
        {
            // arrow 0 head (0,0) facing R passes cells owned by arrows 2 (at 1,0) and 1 (at 3,0)
            var level = Make(5, 3,
                A(0, Dir.R, (0, 0)),
                A(1, Dir.U, (3, 1), (3, 0)),
                A(2, Dir.U, (1, 2), (1, 1), (1, 0)));
            var s = Engine.CreateState(level);
            CollectionAssert.AreEqual(new[] { 1, 2 }, Engine.BlockersOf(s, 0));
            var after = Engine.Tap(s, 2).State;
            CollectionAssert.AreEqual(new[] { 1 }, Engine.BlockersOf(after, 0));
        }

        // ---------- helpers ----------

        static int[] Ints(JToken arr) => ((JArray)arr).Select(t => (int)t).ToArray();
        static int? NullableInt(JToken t) => t.Type == JTokenType.Null ? (int?)null : (int)t;
        static string AliveString(State s) => new string(s.Alive.Select(a => a ? '1' : '0').ToArray());

        static void AssertEvents(JArray expected, GameEvent[] actual, string where)
        {
            Assert.AreEqual(expected.Count, actual.Length, "event count, " + where);
            for (int i = 0; i < actual.Length; i++)
            {
                var e = expected[i];
                var a = actual[i];
                string w = "event " + i + ", " + where;
                switch ((string)e["t"])
                {
                    case "slide":
                        Assert.AreEqual(EventKind.Slide, a.Kind, w);
                        Assert.AreEqual((int)e["id"], a.Id, w);
                        break;
                    case "win":
                        Assert.AreEqual(EventKind.Win, a.Kind, w);
                        break;
                    case "blocked":
                        Assert.AreEqual(EventKind.Blocked, a.Kind, w);
                        Assert.AreEqual((int)e["id"], a.Id, w);
                        CollectionAssert.AreEqual(Ints(e["blockers"]), a.Blockers, "blockers, " + w);
                        Assert.AreEqual((int)e["gap"], a.Gap, "gap, " + w);
                        break;
                    case "heart":
                        Assert.AreEqual(EventKind.Heart, a.Kind, w);
                        Assert.AreEqual((int)e["hearts"], a.Hearts, w);
                        break;
                    case "fail":
                        Assert.AreEqual(EventKind.Fail, a.Kind, w);
                        Assert.AreEqual((string)e["reason"], a.Reason, w);
                        break;
                    default:
                        Assert.Fail("unknown fixture event " + (string)e["t"]);
                        break;
                }
            }
        }
    }
}
