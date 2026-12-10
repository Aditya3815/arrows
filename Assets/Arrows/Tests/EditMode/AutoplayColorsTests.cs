using System.Collections.Generic;
using NUnit.Framework;

namespace Arrows.Core.Tests
{
    public class AutoplayColorsTests
    {
        [Test]
        public void Autoplay_clears_every_level_in_the_pack_with_no_mistakes_when_none_is_asked_for()
        {
            foreach (var level in LevelLoader.LoadPack(TestData.Levels))
            {
                var s = Engine.CreateState(level);
                int guard = 0;
                while (s.Status == GameStatus.Playing && guard++ < 1000) s = Engine.Tap(s, AutoplayPlanner.Next(s, false)).State;
                Assert.AreEqual(GameStatus.Won, s.Status, level.Name);
                Assert.AreEqual(0, s.Mistakes, level.Name);
            }
        }

        [Test]
        public void Autoplay_taps_one_deliberate_blocked_cable_when_asked_and_still_wins()
        {
            int levelsWithMistake = 0;
            foreach (var level in LevelLoader.LoadPack(TestData.Levels))
            {
                var s = Engine.CreateState(level);
                bool asked = true; int guard = 0;
                while (s.Status == GameStatus.Playing && guard++ < 1000)
                {
                    int id = AutoplayPlanner.Next(s, asked);
                    if (asked && !Engine.IsFree(s, id)) asked = false;
                    s = Engine.Tap(s, id).State;
                }
                Assert.AreEqual(GameStatus.Won, s.Status, level.Name);
                Assert.LessOrEqual(s.Mistakes, 1, level.Name);
                levelsWithMistake += s.Mistakes;
            }
            Assert.Greater(levelsWithMistake, 20, "almost every level has a blocked cable at the start");
        }

        [Test]
        public void Autoplay_returns_minus_one_when_nothing_is_left()
        {
            var level = LevelLoader.LoadPack(TestData.Levels)[1];
            var s = Engine.CreateState(level);
            while (s.Status == GameStatus.Playing) s = Engine.Tap(s, AutoplayPlanner.Next(s, false)).State;
            Assert.AreEqual(-1, AutoplayPlanner.Next(s, false));
        }

        [Test]
        public void Neighbouring_cables_never_share_a_colour_with_the_six_cable_palette()
        {
            var levels = new List<Level>(LevelLoader.LoadPack(TestData.Levels));
            levels.AddRange(LevelLoader.LoadPack(TestData.LevelsShape));
            foreach (var level in levels)
            {
                var c = CableColors.Assign(level, 6);
                Assert.AreEqual(level.Arrows.Length, c.Length);
                foreach (var pair in Touching(level))
                    Assert.AreNotEqual(c[pair.Item1], c[pair.Item2], level.Name + ": cables " + pair.Item1 + " and " + pair.Item2 + " touch");
                foreach (var v in c) Assert.That(v, Is.InRange(0, 5));
            }
        }

        [Test]
        public void Colours_are_spread_over_the_palette_not_piled_on_one()
        {
            var pack = LevelLoader.LoadPack(TestData.Levels);
            var level = pack[LevelPick.ClosestToCableCount(pack, 500)];       // the level with the most cables
            int n = level.Arrows.Length;
            Assert.GreaterOrEqual(n, 20, "the colour spread needs a big level to mean anything");
            var c = CableColors.Assign(level, 6);
            var counts = new int[6];
            foreach (var v in c) counts[v]++;
            int min = 99, max = 0;
            foreach (var count in counts) { min = System.Math.Min(min, count); max = System.Math.Max(max, count); }
            Assert.Greater(min, 0, "every colour is used");
            Assert.LessOrEqual(max, 2 * n / 6 + 1);
        }

        [Test]
        public void Assignment_is_deterministic_and_works_with_a_smaller_palette()
        {
            var level = LevelLoader.LoadPack(TestData.LevelsShape)[1];        // Dog
            CollectionAssert.AreEqual(CableColors.Assign(level, 3), CableColors.Assign(level, 3));
            foreach (var v in CableColors.Assign(level, 3)) Assert.That(v, Is.InRange(0, 2));
            Assert.Throws<System.ArgumentException>(() => CableColors.Assign(level, 0));
        }

        [Test]
        public void The_level_closest_to_a_cable_count_is_found_and_ties_go_to_the_first()
        {
            var pack = LevelLoader.LoadPack(TestData.Levels);
            Assert.AreEqual(3, LevelPick.ClosestToCableCount(pack, 11), "levels 4 and 5 both have 11 cables, the first wins");
            Assert.AreEqual(0, LevelPick.ClosestToCableCount(pack, 6), "the smallest levels have 8 cables; level 1 is the first of them");
            Assert.AreEqual(116, LevelPick.ClosestToCableCount(pack, 500), "level 117 has the most cables (28), no other level has that many");
        }

        static List<(int, int)> Touching(Level level)
        {
            var owner = new int[level.W * level.H];
            for (int i = 0; i < owner.Length; i++) owner[i] = -1;
            foreach (var a in level.Arrows) foreach (var c in a.Cells) owner[c.Y * level.W + c.X] = a.Id;
            var set = new HashSet<(int, int)>();
            foreach (var a in level.Arrows)
                foreach (var c in a.Cells)
                    foreach (var (dx, dy) in new[] { (1, 0), (0, 1) })
                    {
                        int x = c.X + dx, y = c.Y + dy;
                        if (x >= level.W || y >= level.H) continue;
                        int o = owner[y * level.W + x];
                        if (o >= 0 && o != a.Id) set.Add((System.Math.Min(o, a.Id), System.Math.Max(o, a.Id)));
                    }
            return new List<(int, int)>(set);
        }
    }
}
