using NUnit.Framework;

namespace Arrows.Core.Tests
{
    public class PickingTests
    {
        // Two cables on a 6x4 board: A runs along row 0 (cells x 0..2, head right), B is an L on the lower left.
        static Level Board()
        {
            var a = new Arrow(0, new[] { new Cell(0, 0), new Cell(1, 0), new Cell(2, 0) }, Dir.R);
            var b = new Arrow(1, new[] { new Cell(0, 3), new Cell(0, 2), new Cell(1, 2) }, Dir.R);
            return new Level("pick", 6, 4, 3, new[] { a, b }, new Mirror[0]);
        }
        static bool[] Alive(params bool[] v) => v;

        [Test]
        public void A_touch_on_a_cable_picks_it()
        {
            var l = Board();
            Assert.AreEqual(0, Picking.Nearest(l, Alive(true, true), 1.0f, 0.0f, 0.9f));
            Assert.AreEqual(1, Picking.Nearest(l, Alive(true, true), 0.0f, 2.5f, 0.9f), "on the vertical part of the L");
        }

        [Test]
        public void The_nearest_cable_wins_when_the_touch_is_between_two()
        {
            var l = Board();                                  // row 0 and row 2 are two cells apart
            Assert.AreEqual(0, Picking.Nearest(l, Alive(true, true), 1.0f, 0.9f, 2f), "0.9 from A, 1.1 from B");
            Assert.AreEqual(1, Picking.Nearest(l, Alive(true, true), 1.0f, 1.2f, 2f), "closer to B");
        }

        [Test]
        public void A_touch_beside_a_bend_uses_the_distance_to_the_segment_not_to_the_cells()
        {
            var l = Board();
            // (0.4, 2.0) is 0 away from the L's segment (0,2)-(1,2) but 0.4 from cell (0,2) and 0.6 from (1,2)
            Assert.AreEqual(1, Picking.Nearest(l, Alive(true, true), 0.4f, 2.0f, 0.05f));
        }

        [Test]
        public void Nothing_is_picked_when_the_touch_is_farther_than_the_limit()
        {
            var l = Board();
            Assert.AreEqual(-1, Picking.Nearest(l, Alive(true, true), 4.0f, 3.0f, 0.9f));
            Assert.AreEqual(1, Picking.Nearest(l, Alive(true, true), 4.0f, 3.0f, 100f), "a huge limit always finds the nearest: B's tip is 2.7 away, A's is 3.4");
        }

        [Test]
        public void Removed_cables_are_never_picked()
        {
            var l = Board();
            Assert.AreEqual(1, Picking.Nearest(l, Alive(false, true), 1.0f, 0.0f, 3f), "A is gone, so the nearest alive cable is B");
            Assert.AreEqual(-1, Picking.Nearest(l, Alive(false, false), 1.0f, 0.0f, 3f));
        }

        [Test]
        public void The_tip_in_front_of_the_head_counts_as_part_of_the_cable()
        {
            var l = Board();
            // the head cell is (2,0) heading right; the metal tip reaches about 0.45 further
            Assert.AreEqual(0, Picking.Nearest(l, Alive(true, true), 2.4f, 0.0f, 0.05f));
            Assert.AreEqual(-1, Picking.Nearest(l, Alive(true, true), 2.6f, 0.0f, 0.05f), "past the tip");
        }

        [Test]
        public void Ties_go_to_the_lowest_id()
        {
            var a = new Arrow(0, new[] { new Cell(0, 0), new Cell(1, 0) }, Dir.R);
            var b = new Arrow(1, new[] { new Cell(0, 2), new Cell(1, 2) }, Dir.R);
            var l = new Level("tie", 3, 3, 3, new[] { a, b }, new Mirror[0]);
            Assert.AreEqual(0, Picking.Nearest(l, Alive(true, true), 0.5f, 1.0f, 2f));
        }

        [Test]
        public void A_one_cell_cable_is_picked_by_its_point()
        {
            var a = new Arrow(0, new[] { new Cell(1, 1) }, Dir.U);
            var l = new Level("one", 3, 3, 3, new[] { a }, new Mirror[0]);
            Assert.AreEqual(0, Picking.Nearest(l, Alive(true), 1.2f, 1.2f, 0.5f));
            Assert.AreEqual(-1, Picking.Nearest(l, Alive(true), 2.5f, 2.5f, 0.5f));
        }
    }
}
