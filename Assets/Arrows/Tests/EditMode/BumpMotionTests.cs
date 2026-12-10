using NUnit.Framework;

namespace Arrows.Core.Tests
{
    public class BumpMotionTests
    {
        static readonly MotionTuning T = new MotionTuning();

        [Test]
        public void Nothing_moves_during_the_lift()
        {
            Assert.AreEqual(0f, BumpMotion.Advance(T, 3, 0), 1e-6f);
            Assert.AreEqual(0f, BumpMotion.Advance(T, 3, T.LiftMs), 1e-6f);
        }

        [Test]
        public void The_cable_reaches_the_obstacle_but_never_goes_past_it()
        {
            for (int gap = 0; gap <= 10; gap++)
            {
                float max = 0;
                for (float t = 0; t <= BumpMotion.TotalMs(T, gap) + 50; t += 1f) max = System.Math.Max(max, BumpMotion.Advance(T, gap, t));
                Assert.AreEqual(gap, max, 1e-3f, "gap " + gap);
            }
        }

        [Test]
        public void Contact_comes_after_the_lift_and_grows_with_the_gap()
        {
            Assert.AreEqual(T.LiftMs, BumpMotion.ContactMs(T, 0), 1e-3f, "blocked at once: contact right after the lift");
            float last = -1;
            for (int g = 0; g <= 8; g++) { float c = BumpMotion.ContactMs(T, g); Assert.Greater(c, last); last = c; }
            // gap 1: 0.4 cells of acceleration (0.1 s) to the 8 cells/s cap, then 0.6 cells at the cap (75 ms)
            Assert.AreEqual(T.LiftMs + 100 + 75, BumpMotion.ContactMs(T, 1), 1e-2f);
        }

        [Test]
        public void The_approach_never_exceeds_the_blocked_speed_cap()
        {
            const float dt = 0.5f;
            float cap = T.BlockedSpeedCapCellsPerSec;
            for (int gap = 1; gap <= 8; gap++)
                for (float t = 0; t < BumpMotion.ContactMs(T, gap); t += dt)
                {
                    float v = (BumpMotion.Advance(T, gap, t + dt) - BumpMotion.Advance(T, gap, t)) / (dt / 1000f);
                    Assert.LessOrEqual(v, cap + 0.05f, "gap " + gap + " t " + t);
                }
        }

        [Test]
        public void After_contact_the_cable_holds_then_returns_home_and_stays_there()
        {
            int gap = 4;
            float contact = BumpMotion.ContactMs(T, gap);
            Assert.AreEqual(gap, BumpMotion.Advance(T, gap, contact + T.ContactCompressMs * 0.5f), 1e-4f, "held while compressing");
            float total = BumpMotion.TotalMs(T, gap);
            Assert.Greater(total, contact + T.ContactCompressMs);
            Assert.AreEqual(0f, BumpMotion.Advance(T, gap, total), 1e-3f);
            Assert.AreEqual(0f, BumpMotion.Advance(T, gap, total + 500), 1e-6f);
            float prev = gap;
            for (float t = contact + T.ContactCompressMs; t <= total; t += 1f)
            {
                float s = BumpMotion.Advance(T, gap, t);
                Assert.LessOrEqual(s, prev + 1e-4f, "only moves back");
                prev = s;
            }
        }

        [Test]
        public void The_head_compresses_a_little_and_lets_go_in_the_compress_time()
        {
            Assert.AreEqual(0f, BumpMotion.Compress(T, -5), 1e-6f);
            Assert.AreEqual(0f, BumpMotion.Compress(T, 0), 1e-6f);
            Assert.AreEqual(T.ContactCompressCells, BumpMotion.Compress(T, T.ContactCompressMs * 0.5f), 1e-6f);
            Assert.AreEqual(0f, BumpMotion.Compress(T, T.ContactCompressMs), 1e-6f);
            Assert.AreEqual(0f, BumpMotion.Compress(T, T.ContactCompressMs + 100), 1e-6f);
        }

        [Test]
        public void The_recoil_ripple_runs_down_the_body_later_and_weaker_per_cell()
        {
            Assert.AreEqual(0f, BumpMotion.Ripple(T, 0, -1), 1e-9f);
            Assert.AreEqual(0f, BumpMotion.Ripple(T, 0, 0), 1e-9f);
            // segment j starts T.RecoilDelayMsPerCell * j after the head
            Assert.AreEqual(0f, BumpMotion.Ripple(T, 3, 3 * T.RecoilDelayMsPerCell - 0.01f), 1e-9f);
            Assert.AreNotEqual(0f, BumpMotion.Ripple(T, 3, 3 * T.RecoilDelayMsPerCell + 5f));
            float p0 = Peak(0), p1 = Peak(1), p2 = Peak(2);
            Assert.AreEqual(T.ContactCompressCells, p0, 0.12f * T.ContactCompressCells, "head amplitude is about the compress distance (the spring is damped)");
            Assert.AreEqual(1f - T.RecoilDecayPerCell, p1 / p0, 0.02f);
            Assert.AreEqual((1f - T.RecoilDecayPerCell) * (1f - T.RecoilDecayPerCell), p2 / p0, 0.02f);
            Assert.Less(System.Math.Abs(BumpMotion.Ripple(T, 0, 600)), 1e-3f * T.ContactCompressCells + 1e-5f, "settled");
        }

        [Test]
        public void The_ripple_is_a_damped_spring_whose_swings_shrink_and_alternate()
        {
            // zero crossings every half period of the damped frequency, each swing smaller than the last
            float wd = T.RecoilOmegaRadPerSec * (float)System.Math.Sqrt(1 - T.RecoilZeta * T.RecoilZeta);
            float halfPeriodMs = 1000f * (float)System.Math.PI / wd;
            float s1 = BumpMotion.Ripple(T, 0, halfPeriodMs * 0.5f), s2 = BumpMotion.Ripple(T, 0, halfPeriodMs * 1.5f), s3 = BumpMotion.Ripple(T, 0, halfPeriodMs * 2.5f);
            Assert.Less(s1, 0f, "the first swing pushes back along the cable");
            Assert.Greater(s2, 0f);
            Assert.Less(s3, 0f);
            Assert.Greater(System.Math.Abs(s1), System.Math.Abs(s2));
            Assert.Greater(System.Math.Abs(s2), System.Math.Abs(s3));
        }

        [Test]
        public void The_blocker_shudder_is_small_short_and_ends_at_exactly_zero()
        {
            Assert.AreEqual(0f, BumpMotion.Shudder(T, -1), 1e-9f);
            Assert.AreEqual(0f, BumpMotion.Shudder(T, 0), 1e-9f);
            Assert.AreEqual(0f, BumpMotion.Shudder(T, T.BlockerShudderMs), 1e-9f);
            Assert.AreEqual(0f, BumpMotion.Shudder(T, T.BlockerShudderMs + 40), 1e-9f);
            float peak = 0;
            for (float t = 0; t <= T.BlockerShudderMs; t += 0.5f) peak = System.Math.Max(peak, System.Math.Abs(BumpMotion.Shudder(T, t)));
            Assert.LessOrEqual(peak, T.BlockerShudderCells + 1e-6f);
            Assert.Greater(peak, 0.3f * T.BlockerShudderCells);
        }

        [Test]
        public void Reduced_motion_removes_compress_ripple_and_shudder_but_keeps_the_path()
        {
            Assert.AreEqual(0f, BumpMotion.SegmentOffset(T, 0, 15f, true), 1e-9f);
            Assert.AreEqual(0f, BumpMotion.SegmentOffset(T, 2, 40f, true), 1e-9f);
            Assert.AreNotEqual(0f, BumpMotion.SegmentOffset(T, 0, 15f, false));
            Assert.AreEqual(0f, BumpMotion.ShudderFor(T, 20f, true), 1e-9f);
            Assert.AreNotEqual(0f, BumpMotion.ShudderFor(T, 20f, false));
        }

        [Test]
        public void Blocked_feedback_is_big_enough_to_see_on_the_smallest_board()
        {
            // M2 captures showed no visible recoil or shudder: 0.05 / 0.03 cell is ~2 px on the Dog. Head swing >= 0.06 cell, shudder >= 0.03 cell.
            float head = 0, shud = 0;
            for (float t = 0; t <= 400f; t += 0.5f) head = System.Math.Max(head, System.Math.Abs(BumpMotion.SegmentOffset(T, 0, t, false)));
            for (float t = 0; t <= T.BlockerShudderMs; t += 0.5f) shud = System.Math.Max(shud, System.Math.Abs(BumpMotion.Shudder(T, t)));
            Assert.GreaterOrEqual(head, 0.06f, "head swing in cells");
            Assert.GreaterOrEqual(shud, 0.03f, "shudder peak in cells");
        }

        float Peak(int j)
        {
            float peak = 0;
            for (float t = 0; t < 120; t += 0.25f) peak = System.Math.Max(peak, System.Math.Abs(BumpMotion.Ripple(T, j, t + j * T.RecoilDelayMsPerCell)));
            return peak;
        }
    }
}
