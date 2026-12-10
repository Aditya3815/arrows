using System.Linq;
using Arrows.Core.Shapes;
using NUnit.Framework;

namespace Arrows.Core.Tests
{
    /// <summary>The reverse-construction shape generator (silhouette mask in, solvable level out), cross-checked against the real engine.</summary>
    public class ShapeGeneratorTests
    {
        static bool[] Mask(params string[] rows)
        {
            int w = rows[0].Length;
            var m = new bool[w * rows.Length];
            for (int y = 0; y < rows.Length; y++) for (int x = 0; x < w; x++) m[y * w + x] = rows[y][x] == '#';
            return m;
        }

        static readonly string[] Plus =
        {
            "...###...", "...###...", "...###...", "#########", "#########", "#########", "...###...", "...###...", "...###...",
        };

        static readonly string[] Heartish =
        {
            ".##...##.", "####.####", "#########", "#########", ".#######.", "..#####..", "...###...", "....#....",
        };

        static readonly string[] Ring =
        {
            "########", "########", "##....##", "##....##", "##....##", "##....##", "########", "########",
        };

        [TestCaseSource(nameof(Shapes))]
        public void Every_generated_level_is_valid_and_covers_the_mask_exactly(string[] rows)
        {
            var mask = Mask(rows); int w = rows[0].Length, h = rows.Length;
            var lvl = ShapeGenerator.Best(mask, w, h, 7, 12);
            Assert.IsTrue(ShapeGenerator.Verify(mask, w, h, lvl, out var err), err);
            Assert.AreEqual(mask.Count(b => b), lvl.Cables.Sum(c => c.Cells.Count), "every mask cell is covered exactly once");
        }

        [TestCaseSource(nameof(Shapes))]
        public void The_real_engine_agrees_the_level_is_solvable_in_reverse_placement_order(string[] rows)
        {
            var mask = Mask(rows); int w = rows[0].Length, h = rows.Length;
            var lvl = ShapeGenerator.Best(mask, w, h, 11, 12);
            var level = ShapeLevelExport.ToLevel(lvl, "t");
            var state = Engine.CreateState(level);
            foreach (int id in ShapeLevelExport.SolveOrder(lvl))
            {
                Assert.IsTrue(Engine.IsFree(state, id), "cable " + id + " should be free when its turn comes");
                state = Engine.Tap(state, id).State;
            }
            Assert.AreEqual(GameStatus.Won, state.Status);
            Assert.AreEqual(0, state.Mistakes);
        }

        [Test]
        public void The_same_seed_gives_the_same_level()
        {
            var mask = Mask(Heartish); int w = Heartish[0].Length, h = Heartish.Length;
            var a = ShapeGenerator.Best(mask, w, h, 5, 6); var b = ShapeGenerator.Best(mask, w, h, 5, 6);
            Assert.AreEqual(a.Cables.Count, b.Cables.Count);
            for (int k = 0; k < a.Cables.Count; k++) CollectionAssert.AreEqual(a.Cables[k].Cells, b.Cables[k].Cells);
        }

        [Test]
        public void Verify_rejects_a_cable_outside_the_mask_and_an_uncovered_mask_cell()
        {
            var mask = Mask("##", "##");
            var bad = new ShapeLevel { Width = 2, Height = 2 };
            var c = new Cable { Dx = 1, Dy = 0 }; c.Cells.Add(0); c.Cells.Add(1); bad.Cables.Add(c);
            Assert.IsFalse(ShapeGenerator.Verify(mask, 2, 2, bad, out var err));            // cells 2 and 3 are not covered
            StringAssert.Contains("not covered", err);
            var outside = Mask("#.", "..");
            Assert.IsFalse(ShapeGenerator.Verify(outside, 2, 2, bad, out err));
            StringAssert.Contains("outside", err);
        }

        [Test]
        public void Mask_cleanup_closes_cracks_and_drops_specks()
        {
            var m = Mask("###.###", "###.###", "###.###", "#######", "...#...", ".......", "......#");
            var closed = MaskPrep.Close(m, 7, 7);
            Assert.IsTrue(closed[0 * 7 + 3], "the one-cell crack is filled");
            var clean = MaskPrep.RemoveSmallComponents(closed, 7, 7, 3);
            Assert.IsFalse(clean[6 * 7 + 6], "a lone speck is removed");
            Assert.IsTrue(MaskPrep.Analyse(clean, 7, 7).Cells > 20);
        }

        static object[] Shapes() => new object[] { new object[] { Plus }, new object[] { Heartish }, new object[] { Ring } };
    }
}
