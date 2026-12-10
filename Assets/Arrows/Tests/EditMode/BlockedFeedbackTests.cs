using NUnit.Framework;

namespace Arrows.Core.Tests
{
    /// <summary>
    /// Harness H3, Core half: the blocked-tap feedback has to be big enough to see. Head recoil, the ripple along the body and the blocker's
    /// shudder are asserted separately. The pixel half (frames of a real render) is Tools/compare/blocked_check.py.
    /// </summary>
    public class BlockedFeedbackTests
    {
        static float Peak(System.Func<float, float> f)
        {
            float peak = 0f;
            for (float ms = 0f; ms <= 500f; ms += 1f) peak = System.Math.Max(peak, System.Math.Abs(f(ms)));
            return peak;
        }

        [Test]
        public void Head_recoil_peak_is_at_least_0_04_cells()
        {
            var t = new MotionTuning();
            Assert.GreaterOrEqual(Peak(ms => BumpMotion.SegmentOffset(t, 0, ms, false)), 0.04f);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void Ripple_reaches_the_first_three_body_segments(int cellsBehind)
        {
            var t = new MotionTuning();
            float peak = Peak(ms => BumpMotion.Ripple(t, cellsBehind, ms));
            Assert.GreaterOrEqual(peak, 0.012f, "ripple at " + cellsBehind + " cells behind the head peaks at " + peak);
        }

        [Test]
        public void Blocker_shudder_peak_is_at_least_0_02_cells()
        {
            var t = new MotionTuning();
            Assert.GreaterOrEqual(Peak(ms => BumpMotion.Shudder(t, ms)), 0.02f);
        }

        [Test]
        public void Reduced_motion_removes_recoil_ripple_and_shudder()
        {
            var t = new MotionTuning();
            Assert.AreEqual(0f, Peak(ms => BumpMotion.SegmentOffset(t, 0, ms, true)));
            Assert.AreEqual(0f, Peak(ms => BumpMotion.SegmentOffset(t, 2, ms, true)));
            Assert.AreEqual(0f, Peak(ms => BumpMotion.ShudderFor(t, ms, true)));
        }
    }
}
