using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Arrows.Core.Tests
{
    public class TeachingTests
    {
        [Test]
        public void The_first_two_levels_teach_until_they_are_cleared_and_other_levels_do_not()
        {
            var p = new PlayerProgress(10);
            Assert.IsTrue(Teaching.Applies(0, false, p, false));
            Assert.IsTrue(Teaching.Applies(1, false, p, false));
            Assert.IsFalse(Teaching.Applies(2, false, p, false));
            Assert.IsFalse(Teaching.Applies(9, false, p, false));
            p.Record(0, 1);
            Assert.IsFalse(Teaching.Applies(0, false, p, false), "a cleared first level no longer teaches");
            Assert.IsTrue(Teaching.Applies(1, false, p, false));
        }

        [Test]
        public void The_first_level_with_mirrors_teaches_until_the_mirror_tip_is_done()
        {
            var p = new PlayerProgress(30);
            Assert.IsTrue(Teaching.Applies(10, true, p, false));
            Assert.IsFalse(Teaching.Applies(10, true, p, true));
            Assert.IsFalse(Teaching.Applies(10, false, p, false), "no mirrors, no mirror tip");
        }

        [Test]
        public void The_coach_waits_1_5_s_for_the_first_hint_then_4_s_after_each_action_or_hint()
        {
            var c = new TeachingCoach(true, 1000);
            Assert.IsFalse(c.Due(2499));
            Assert.IsTrue(c.Due(2500));
            Assert.IsFalse(c.Due(2501), "one hint at a time");
            Assert.IsFalse(c.Due(6499));
            Assert.IsTrue(c.Due(6500), "4 s after the last hint");
            c.Activity(7000);
            Assert.IsFalse(c.Due(10999), "a tap restarts the idle time");
            Assert.IsTrue(c.Due(11000));
        }

        [Test]
        public void An_inactive_coach_never_shows_a_hint()
        {
            var c = new TeachingCoach(false, 0);
            for (double t = 0; t < 60000; t += 500) Assert.IsFalse(c.Due(t));
        }

        // cable 0 is blocked by cable 1, cable 1 is free: the engine's hint is cable 1
        static Level Small() => new Level("t", 3, 1, 3,
            new[] { new Arrow(0, new[] { new Cell(0, 0) }, Dir.R), new Arrow(1, new[] { new Cell(2, 0) }, Dir.R) }, new Mirror[0]);

        [Test]
        public void A_free_hint_highlights_a_free_cable_and_uses_up_nothing()
        {
            var s = new GameSession(Small(), new MotionTuning());
            int left = s.HintsLeft;
            Assert.AreEqual(1, s.ShowFreeHint(100));
            Assert.AreEqual(left, s.HintsLeft);
            Assert.AreEqual(1, s.HintHighlight(150));
            Assert.AreEqual(-1, s.HintHighlight(100 + new MotionTuning().HintMs + 1), "the ring ends after HintMs");
        }

        [Test]
        public void A_free_hint_is_refused_when_the_level_is_not_being_played()
        {
            var s = new GameSession(Small(), new MotionTuning());
            double now = 0;
            for (int k = 0; k < 3; k++) { var o = s.Tap(0, now); now = o.BumpEndMs + 1; }
            Assert.AreEqual(-1, s.ShowFreeHint(now));
        }
    }

    public class PlaylistTests
    {
        [Test]
        public void Parse_reads_the_order_and_rejects_bad_files()
        {
            CollectionAssert.AreEqual(new[] { "pack1", "dog" }, PlaylistOrder.Parse("{\"version\":1,\"order\":[\"pack1\",\"dog\"]}"));
            Assert.Throws<FormatException>(() => PlaylistOrder.Parse("not json"));
            Assert.Throws<FormatException>(() => PlaylistOrder.Parse("{\"order\":[]}"));
            Assert.Throws<FormatException>(() => PlaylistOrder.Parse("{\"order\":[\"pack1\",\"pack1\"]}"));
            Assert.Throws<FormatException>(() => PlaylistOrder.Parse("{\"order\":[\"pack1\",\"\"]}"));
            Assert.Throws<FormatException>(() => PlaylistOrder.Parse("{\"levels\":[\"pack1\"]}"));
        }

        [Test]
        public void The_shipped_playlist_has_every_level_once_and_starts_gently()
        {
            var order = PlaylistOrder.Parse(TestData.Playlist);
            var pack = LevelLoader.LoadPack(TestData.Levels);
            Assert.AreEqual(pack.Length + 3, order.Length, "every pack level plus Showcase, Heart and Dog");
            var expected = new HashSet<string>(Enumerable.Range(1, pack.Length).Select(i => "pack" + i)) { "showcase", "heart", "dog" };
            CollectionAssert.AreEquivalent(expected, order);
            Assert.AreEqual("pack1", order[0], "a new player starts on the smallest level");
            Assert.AreEqual("showcase", order[19]);
            Assert.AreEqual("heart", order[39]);
            Assert.AreEqual("dog", order[49]);
            // the pack levels keep their own order, so the difficulty curve is not scrambled
            var packOrder = order.Where(k => k.StartsWith("pack")).Select(k => int.Parse(k.Substring(4))).ToArray();
            CollectionAssert.AreEqual(Enumerable.Range(1, pack.Length).ToArray(), packOrder);
        }
    }
}
