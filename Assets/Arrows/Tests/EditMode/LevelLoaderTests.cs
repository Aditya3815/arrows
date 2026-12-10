using System;
using System.Linq;
using NUnit.Framework;

namespace Arrows.Core.Tests
{
    public class LevelLoaderTests
    {
        [Test]
        public void Pack_loads_30_levels()
        {
            Assert.AreEqual(30, LevelLoader.LoadPack(TestData.Levels).Length);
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
            Assert.AreEqual(Dir.U, a.Dir);
            CollectionAssert.AreEqual(new[] { new Cell(0, 2), new Cell(0, 1) }, a.Cells);
        }

        [Test]
        public void Head_size_follows_the_mockups_not_the_cable_width()
        {
            // measured on the three mockups (px at 780 px width): Showcase 34 x 28, Dog 21.5 x 17, Heart 31 x 27
            var shapes = LevelLoader.LoadPack(TestData.LevelsShape);
            var heart = shapes.Single(l => l.Name == "Heart"); var dog = shapes.Single(l => l.Name == "Dog");
            var showcase = LevelLoader.LoadPack(TestData.LevelsShowcase)[0];
            Assert.AreEqual(34f, CableGeometry.HeadLengthPx(showcase), 5f);
            Assert.AreEqual(21.5f, CableGeometry.HeadLengthPx(dog), 5f);
            Assert.AreEqual(31f, CableGeometry.HeadLengthPx(heart), 5f);
            foreach (var l in new[] { showcase, dog, heart })
                Assert.GreaterOrEqual(2f * CableGeometry.HeadHalfWidth(l) * CableGeometry.CellPx(l), 1.2f * CableGeometry.DiameterPx(l) - 0.01f, l.Name + ": the head must be visibly wider than the cable");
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
