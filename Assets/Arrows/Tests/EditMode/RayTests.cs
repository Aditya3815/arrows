using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Arrows.Core.Tests
{
    public class RayTests
    {
        static Level Board(int w, int h, Arrow arrow, params Mirror[] mirrors) =>
            new Level("t", w, h, 3, new[] { arrow }, mirrors);

        static Arrow One(int x, int y, Dir d) => new Arrow(0, new[] { new Cell(x, y) }, d);

        // '/'  : R->U, U->R, L->D, D->L      '\' : R->D, D->R, L->U, U->L      (y grows downwards, U is y-1)
        [TestCase(Dir.R, '/', Dir.U)]
        [TestCase(Dir.U, '/', Dir.R)]
        [TestCase(Dir.L, '/', Dir.D)]
        [TestCase(Dir.D, '/', Dir.L)]
        [TestCase(Dir.R, '\\', Dir.D)]
        [TestCase(Dir.D, '\\', Dir.R)]
        [TestCase(Dir.L, '\\', Dir.U)]
        [TestCase(Dir.U, '\\', Dir.L)]
        public void Reflect_turns_the_ray(Dir incoming, char mirror, Dir expected)
        {
            Assert.AreEqual(expected, Engine.Reflect(incoming, mirror));
        }

        [Test]
        public void Reflect_rejects_unknown_mirror_type()
        {
            Assert.Throws<ArgumentException>(() => Engine.Reflect(Dir.R, 'x'));
        }

        [Test]
        public void Straight_ray_lists_cells_after_the_head_and_exits()
        {
            var a = One(0, 0, Dir.R);
            var g = Engine.GeometryOf(Board(3, 1, a), a);
            CollectionAssert.AreEqual(new[] { new Cell(1, 0), new Cell(2, 0) }, g.Ray);
            Assert.AreEqual(RayStatus.Exits, g.Status);
            Assert.AreEqual(Dir.R, g.ExitDir);
            Assert.IsFalse(g.SelfHit);
        }

        [Test]
        public void Head_on_the_edge_facing_out_has_an_empty_ray()
        {
            var a = One(2, 0, Dir.R);
            var g = Engine.GeometryOf(Board(3, 1, a), a);
            Assert.IsEmpty(g.Ray);
            Assert.AreEqual(RayStatus.Exits, g.Status);
            Assert.AreEqual(Dir.R, g.ExitDir);
        }

        [Test]
        public void Slash_mirror_turns_an_R_ray_up_and_it_exits_at_the_top()
        {
            var a = One(0, 0, Dir.R);
            var g = Engine.GeometryOf(Board(3, 1, a, new Mirror(2, 0, '/')), a);
            CollectionAssert.AreEqual(new[] { new Cell(1, 0), new Cell(2, 0) }, g.Ray); // the mirror cell is part of the ray
            Assert.AreEqual(RayStatus.Exits, g.Status);
            Assert.AreEqual(Dir.U, g.ExitDir);
        }

        [Test]
        public void Four_mirrors_form_a_loop_and_the_ray_terminates_with_Loop()
        {
            // clockwise circuit: (1,1)'/' (4,1)'\' (4,4)'/' (1,4)'\'; the head sits on the top edge of the circuit facing R
            var a = One(2, 1, Dir.R);
            var level = Board(6, 6, a,
                new Mirror(1, 1, '/'), new Mirror(4, 1, '\\'), new Mirror(4, 4, '/'), new Mirror(1, 4, '\\'));
            var g = Engine.GeometryOf(level, a);
            Assert.AreEqual(RayStatus.Loop, g.Status);
            Assert.AreEqual(12, g.Ray.Length);               // the circuit, ending back on the head cell
            Assert.AreEqual(new Cell(2, 1), g.Ray[g.Ray.Length - 1]);
            Assert.IsTrue(g.SelfHit);                        // the ray crosses its own head cell
        }

        [Test]
        public void Ray_crossing_the_arrows_own_body_sets_SelfHit()
        {
            // tail (1,2), (1,1), (0,1), head (0,0) facing R: the ray enters (1,0), the '\' mirror there turns it D,
            // and it runs straight over the arrow's own cells (1,1) and (1,2).
            var a = new Arrow(0, new[] { new Cell(1, 2), new Cell(1, 1), new Cell(0, 1), new Cell(0, 0) }, Dir.R);
            var g = Engine.GeometryOf(Board(3, 3, a, new Mirror(1, 0, '\\')), a);
            Assert.IsTrue(g.SelfHit);
            Assert.AreEqual(new Cell(1, 0), g.Ray[0]);
            Assert.AreEqual(new Cell(1, 1), g.Ray[1]);
        }

        [Test]
        public void GeometryOf_matches_initial_geo_of_every_fixture_case()
        {
            var root = JObject.Parse(TestData.Fixtures);
            var levels = LevelLoader.LoadFixtureLevels(TestData.Fixtures);
            var cases = (JArray)root["cases"];
            Assert.AreEqual(96, cases.Count);

            foreach (var c in cases)
            {
                var level = levels[(int)c["level"]];
                var geo = (JArray)c["initial"]["geo"];
                Assert.AreEqual(level.Arrows.Length, geo.Count, "arrow count, level " + level.Name);
                for (int i = 0; i < geo.Count; i++)
                {
                    var expected = geo[i];
                    var actual = Engine.GeometryOf(level, level.Arrows[i]);
                    string where = level.Name + " arrow " + i + " (case '" + (string)c["name"] + "')";

                    var expRay = ((JArray)expected["ray"]).Select(p => new Cell((int)p[0], (int)p[1])).ToArray();
                    CollectionAssert.AreEqual(expRay, actual.Ray, "ray, " + where);
                    Assert.AreEqual((string)expected["exitDir"], actual.ExitDir.ToString(), "exitDir, " + where);
                    Assert.AreEqual((string)expected["status"], actual.Status == RayStatus.Exits ? "exits" : "loop", "status, " + where);
                    Assert.AreEqual((bool)expected["selfHit"], actual.SelfHit, "selfHit, " + where);
                }
            }
        }
    }
}
