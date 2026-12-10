using NUnit.Framework;

namespace Arrows.Core.Tests
{
    public class ProgressTests
    {
        [TestCase(0, 3), TestCase(1, 2), TestCase(2, 1), TestCase(3, 1), TestCase(40, 1), TestCase(-1, 3)]
        public void Stars_follow_the_design_3_for_no_mistake_2_for_one_1_otherwise(int mistakes, int expected)
        {
            Assert.AreEqual(expected, Stars.For(mistakes));
        }

        [Test]
        public void A_new_player_has_no_stars_and_only_the_first_level_is_open()
        {
            var p = new PlayerProgress(5);
            Assert.AreEqual(0, p.TotalStars);
            Assert.AreEqual(0, p.FirstUncleared);
            Assert.IsTrue(p.IsUnlocked(0));
            Assert.IsFalse(p.IsUnlocked(1));
            Assert.IsFalse(p.IsCleared(0));
        }

        [Test]
        public void Record_keeps_the_best_result_and_clamps_to_three_stars()
        {
            var p = new PlayerProgress(3);
            Assert.IsTrue(p.Record(0, 2));
            Assert.IsFalse(p.Record(0, 1), "a worse run changes nothing");
            Assert.IsFalse(p.Record(0, 2), "the same run changes nothing");
            Assert.AreEqual(2, p.StarsOf(0));
            Assert.IsTrue(p.Record(0, 3));
            Assert.IsTrue(p.Record(1, 9));
            Assert.AreEqual(3, p.StarsOf(1), "clamped");
            Assert.IsFalse(p.Record(2, 0), "0 stars is not a clear");
            Assert.IsFalse(p.Record(-1, 3));
            Assert.IsFalse(p.Record(3, 3), "outside the play-list is ignored");
            Assert.AreEqual(6, p.TotalStars);
        }

        [Test]
        public void Levels_open_in_order_and_a_level_cleared_out_of_order_does_not_open_the_ones_before_it()
        {
            var p = new PlayerProgress(6);
            p.Record(0, 3); p.Record(1, 1);
            Assert.AreEqual(2, p.FirstUncleared);
            Assert.IsTrue(p.IsUnlocked(2));
            Assert.IsFalse(p.IsUnlocked(3));
            p.Record(5, 2);                                              // cleared through the dev menu
            Assert.AreEqual(2, p.FirstUncleared);
            Assert.IsFalse(p.IsUnlocked(4));
            Assert.IsTrue(p.IsUnlocked(5), "a cleared level stays playable");
        }

        [Test]
        public void When_every_level_is_cleared_every_level_is_open_and_nothing_beyond()
        {
            var p = new PlayerProgress(3);
            for (int i = 0; i < 3; i++) p.Record(i, 1);
            Assert.AreEqual(3, p.FirstUncleared);
            Assert.IsTrue(p.IsUnlocked(2));
            Assert.IsFalse(p.IsUnlocked(3));
        }

        [Test]
        public void Serialize_and_parse_round_trip()
        {
            var p = new PlayerProgress(4);
            p.Record(0, 3); p.Record(1, 2); p.Record(3, 1);
            Assert.AreEqual("1:3201", p.Serialize());
            var q = PlayerProgress.Parse(p.Serialize(), 4);
            for (int i = 0; i < 4; i++) Assert.AreEqual(p.StarsOf(i), q.StarsOf(i), "level " + i);
        }

        [Test]
        public void Parse_survives_garbage_and_a_changed_level_count()
        {
            Assert.AreEqual(0, PlayerProgress.Parse(null, 3).TotalStars);
            Assert.AreEqual(0, PlayerProgress.Parse("", 3).TotalStars);
            Assert.AreEqual(0, PlayerProgress.Parse("hello", 3).TotalStars);
            Assert.AreEqual(0, PlayerProgress.Parse("2:333", 3).TotalStars, "unknown version");
            var odd = PlayerProgress.Parse("1:9z1", 3);
            Assert.AreEqual(0, odd.StarsOf(0)); Assert.AreEqual(0, odd.StarsOf(1)); Assert.AreEqual(1, odd.StarsOf(2));
            var longer = PlayerProgress.Parse("1:32", 5);                // the play-list grew: the new levels start at 0
            Assert.AreEqual(3, longer.StarsOf(0)); Assert.AreEqual(2, longer.StarsOf(1)); Assert.AreEqual(0, longer.StarsOf(4));
            var shorter = PlayerProgress.Parse("1:3211", 2);             // the play-list shrank: extra digits are dropped
            Assert.AreEqual(5, shorter.TotalStars);
            Assert.AreEqual("1:32", shorter.Serialize());
        }

        [Test]
        public void A_play_list_needs_at_least_one_level()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new PlayerProgress(0));
        }
    }

    public class ReviveTests
    {
        // cable 0 is blocked by cable 1 (it sits in 0's way); cable 1 flies off to the right at once
        static Level Small() => new Level("r", 3, 1, 3,
            new[] { new Arrow(0, new[] { new Cell(0, 0) }, Dir.R), new Arrow(1, new[] { new Cell(2, 0) }, Dir.R) }, new Mirror[0]);

        static GameSession ThreeBlockedTaps(out double now)
        {
            var s = new GameSession(Small(), new MotionTuning());
            now = 0;
            for (int k = 0; k < 3; k++)
            {
                var o = s.Tap(0, now);
                Assert.IsTrue(o.Accepted, "tap " + k);
                now = o.BumpEndMs + 1;
            }
            return s;
        }

        [Test]
        public void Revive_is_refused_while_playing_and_while_the_fail_animation_still_runs()
        {
            var s = new GameSession(Small(), new MotionTuning());
            Assert.IsFalse(s.CanRevive);
            Assert.IsFalse(s.Revive());
            var failing = ThreeBlockedTaps(out _);
            Assert.AreEqual(SessionPhase.Failing, failing.Phase);
            Assert.IsFalse(failing.CanRevive);
            Assert.IsFalse(failing.Revive());
        }

        [Test]
        public void A_failed_level_can_be_revived_once_with_one_heart_and_keeps_its_mistakes()
        {
            var s = ThreeBlockedTaps(out double now);
            s.Update(now + 10000);
            Assert.AreEqual(SessionPhase.Failed, s.Phase);
            Assert.IsTrue(s.CanRevive);
            Assert.IsTrue(s.Revive());
            Assert.AreEqual(SessionPhase.Playing, s.Phase);
            Assert.AreEqual(GameSession.ReviveHearts, s.State.Hearts);
            Assert.AreEqual(GameStatus.Playing, s.State.Status);
            Assert.AreEqual(3, s.State.Mistakes, "mistakes keep counting, so the stars stay at 1");
            Assert.AreEqual(2, s.CablesLeft);
            Assert.IsTrue(s.Revived);
            Assert.IsFalse(s.CanRevive);
            Assert.IsFalse(s.Revive(), "one revive per attempt");
        }

        [Test]
        public void After_a_revive_the_level_can_be_finished_and_one_more_mistake_fails_it_again()
        {
            var s = ThreeBlockedTaps(out double now);
            s.Update(now + 10000); s.Revive();
            double t = now + 20000;
            var slide = s.Tap(1, t);
            Assert.IsTrue(slide.Accepted); Assert.IsNotNull(slide.Plan);
            var last = s.Tap(0, t + 5000);
            Assert.IsTrue(last.Accepted);
            Assert.AreEqual(GameStatus.Won, s.State.Status);
            Assert.AreEqual(1, Stars.For(s.State.Mistakes));

            var again = ThreeBlockedTaps(out double n2);
            again.Update(n2 + 10000); again.Revive();
            var blocked = again.Tap(0, n2 + 20000);
            Assert.IsTrue(blocked.Accepted);
            Assert.AreEqual(0, again.State.Hearts);
            Assert.AreEqual(SessionPhase.Failing, again.Phase);
            again.Update(n2 + 40000);
            Assert.AreEqual(SessionPhase.Failed, again.Phase);
            Assert.IsFalse(again.CanRevive, "the revive is used up");
        }

        [Test]
        public void Restart_gives_the_next_attempt_its_revive_back()
        {
            var s = ThreeBlockedTaps(out double now);
            s.Update(now + 10000); s.Revive();
            s.Restart();
            Assert.IsFalse(s.Revived);
            Assert.AreEqual(SessionPhase.Playing, s.Phase);
            Assert.AreEqual(3, s.State.Hearts);
        }
    }
}
