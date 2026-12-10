using System;
using System.Linq;
using NUnit.Framework;

namespace Arrows.Core.Tests
{
    public class LevelLoaderTests
    {
        [Test]
        public void Pack_loads_120_levels()
        {
            Assert.AreEqual(120, LevelLoader.LoadPack(TestData.Levels).Length);
        }

        [Test]
        public void First_level_has_expected_header_and_first_arrow()
        {
            var level = LevelLoader.LoadPack(TestData.Levels)[0];
            Assert.AreEqual("Level 1", level.Name);
            Assert.AreEqual(5, level.W);
            Assert.AreEqual(6, level.H);
            Assert.AreEqual(3, level.Hearts);
            var a = level.Arrows[0];
            Assert.AreEqual(0, a.Id);
            Assert.AreEqual(Dir.D, a.Dir);
            CollectionAssert.AreEqual(new[] { new Cell(2, 4), new Cell(1, 4), new Cell(0, 4), new Cell(0, 5) }, a.Cells);
        }

        [Test]
        public void Pack_follows_the_design_targets_long_cables_mirrors_from_level_11_every_level_winnable()
        {
            var pack = LevelLoader.LoadPack(TestData.Levels);
            for (int i = 0; i < pack.Length; i++)
            {
                var l = pack[i];
                var lens = l.Arrows.Select(a => a.Cells.Length).ToArray();
                Assert.GreaterOrEqual(lens.Min(), 3, l.Name + ": no cable shorter than 3 cells");
                Assert.LessOrEqual(lens.Max(), 8, l.Name + ": no cable longer than 8 cells");
                if (i >= 5) Assert.GreaterOrEqual(lens.Average(), 4.0, l.Name + ": mean cable length");
                if (i >= 20) Assert.GreaterOrEqual(lens.Average(), 5.0, l.Name + ": mean cable length on the big boards");
                if (i < 10) Assert.AreEqual(0, l.Mirrors.Length, l.Name + ": mirrors start at level 11");
                else Assert.That(l.Mirrors.Length, Is.InRange(1, 9), l.Name);
                Assert.LessOrEqual(l.W, 11, l.Name + ": boards stay within 11 x 16 until the phone perf gate");
                Assert.LessOrEqual(l.H, 16, l.Name + ": boards stay within 11 x 16 until the phone perf gate");
                Assert.LessOrEqual(l.Arrows.Length, 34, l.Name + ": fewer than 35 cables until the phone perf gate");
                var s = Engine.CreateState(l);
                while (s.Status == GameStatus.Playing) s = Engine.Tap(s, AutoplayPlanner.Next(s, false)).State;
                Assert.AreEqual(GameStatus.Won, s.Status, l.Name + ": solvable");
                Assert.AreEqual(0, s.Mistakes, l.Name + ": the planner never taps a blocked cable");
            }
        }

        [Test]
        public void Head_and_cable_sizes_follow_the_mockups_not_one_formula()
        {
            // Measured with the same detection on the mockups (px at 780 px width): cable 22 / 26 / 17.6, visible silver head 33 x 28 / 31 x 27 / 22 x 17
            // (Showcase / Heart / Dog). The nominal head length is ~1 px longer than the visible silver (dark rim).
            var shapes = LevelLoader.LoadPack(TestData.LevelsShape);
            var heart = shapes.Single(l => l.Name == "Heart"); var dog = shapes.Single(l => l.Name == "Dog");
            var showcase = LevelLoader.LoadPack(TestData.LevelsShowcase)[0];
            Assert.AreEqual(34f, CableGeometry.HeadLengthPx(showcase), 1f);
            Assert.AreEqual(22.7f, CableGeometry.HeadLengthPx(dog), 1f);
            Assert.AreEqual(32f, CableGeometry.HeadLengthPx(heart), 1f);
            Assert.AreEqual(33f, 2f * CableGeometry.HeadHalfWidth(showcase) * CableGeometry.CellPx(showcase), 0.5f);
            Assert.AreEqual(20f, 2f * CableGeometry.HeadHalfWidth(dog) * CableGeometry.CellPx(dog), 0.5f);
            Assert.AreEqual(31.8f, 2f * CableGeometry.HeadHalfWidth(heart) * CableGeometry.CellPx(heart), 0.5f);
            Assert.AreEqual(22f, CableGeometry.DiameterPx(showcase), 0.5f);
            Assert.AreEqual(17.6f, CableGeometry.DiameterPx(dog), 0.5f);
            Assert.AreEqual(26f, CableGeometry.DiameterPx(heart), 0.5f);
            var all = new System.Collections.Generic.List<Level>(LevelLoader.LoadPack(TestData.Levels)) { showcase, dog, heart };
            foreach (var l in all)
            {
                float cell = CableGeometry.CellPx(l);
                Assert.GreaterOrEqual(2f * CableGeometry.HeadHalfWidth(l) * cell, 1.05f * CableGeometry.DiameterPx(l) - 0.01f, l.Name + ": the head must be wider than the cable");
                Assert.LessOrEqual(CableGeometry.DiameterPx(l), 0.55f * cell + 0.01f, l.Name + ": cables must leave room between parallel runs");
                Assert.LessOrEqual(2f * CableGeometry.HeadHalfWidth(l) * cell, 0.9f * cell, l.Name + ": a head must not touch the next lane");
            }
        }

        [Test]
        public void Head_length_never_shrinks_when_the_cell_gets_bigger()
        {
            float prev = 0f;
            for (int m = 20; m >= 5; m--)            // 20 cells across (Dog) down to 5: the cell grows
            {
                var l = new Level("x", m, m, 3, new Arrow[0], new Mirror[0]);
                float len = CableGeometry.HeadLengthPx(l);
                Assert.GreaterOrEqual(len, prev - 1e-3f, m + " cells across");
                prev = len;
            }
        }

        [Test]
        public void Shape_pack_has_Heart_and_Dog_with_the_mockup_cable_counts()
        {
            var levels = LevelLoader.LoadPack(TestData.LevelsShape);
            CollectionAssert.AreEqual(new[] { "Heart", "Dog" }, levels.Select(l => l.Name).ToArray());
            Assert.AreEqual(21, levels.Single(l => l.Name == "Heart").Arrows.Length);
            Assert.AreEqual(32, levels.Single(l => l.Name == "Dog").Arrows.Length);
            Assert.AreEqual((13, 11), (levels[0].W, levels[0].H));
            Assert.AreEqual((20, 15), (levels[1].W, levels[1].H));
        }

        [Test]
        public void Fixture_levels_count_is_32()
        {
            Assert.AreEqual(32, LevelLoader.LoadFixtureLevels(TestData.Fixtures).Length);
        }

        [Test]
        public void Fixture_mirror_is_read_as_one_character()
        {
            var mirrors = LevelLoader.LoadFixtureLevels(TestData.Fixtures).SelectMany(l => l.Mirrors).ToArray();
            Assert.IsNotEmpty(mirrors);
            Assert.IsTrue(mirrors.All(m => m.T == '/' || m.T == '\\'));
            Assert.IsTrue(mirrors.Any(m => m.X == 4 && m.Y == 3 && m.T == '/'));
        }

        [Test]
        public void Missing_hearts_defaults_to_3_and_backslash_mirror_loads()
        {
            const string json = "{\"levels\":[{\"name\":\"m\",\"W\":3,\"H\":1," +
                                "\"arrows\":[{\"id\":0,\"cells\":[[0,0]],\"dir\":\"R\"}]," +
                                "\"mirrors\":[{\"x\":2,\"y\":0,\"t\":\"\\\\\"}]}]}";
            var level = LevelLoader.LoadFixtureLevels(json)[0];
            Assert.AreEqual(3, level.Hearts);
            Assert.AreEqual('\\', level.Mirrors[0].T);
        }

        [Test]
        public void Unknown_direction_throws_instead_of_loading_silently()
        {
            const string json = "{\"levels\":[{\"name\":\"bad\",\"W\":3,\"H\":1,\"hearts\":3," +
                                "\"arrows\":[{\"id\":0,\"cells\":[[0,0]],\"dir\":\"X\"}],\"mirrors\":[]}]}";
            Assert.Throws<FormatException>(() => LevelLoader.LoadFixtureLevels(json));
        }
    }
}
