using NUnit.Framework;

namespace Arrows.Core.Tests
{
    public class ZoomPanTests
    {
        // base camera at (8, -8) seeing 20 x 36 world units; the plate is x 0..16, z -16..0
        static ZoomPan Make() { var z = new ZoomPan(); z.SetBase(8f, -8f, 10f, 18f, 0f, 16f, -16f, 0f); return z; }

        [Test]
        public void At_zoom_1_the_camera_cannot_pan()
        {
            var z = Make();
            z.PanBy(3f, 3f);
            Assert.AreEqual(8f, z.CentreX, 1e-5f);
            Assert.AreEqual(-8f, z.CentreZ, 1e-5f);
        }

        [Test]
        public void Zooming_about_a_point_keeps_that_point_at_the_same_screen_fraction()
        {
            var z = Make();
            z.ZoomAbout(2f, 12f, -8f);
            Assert.AreEqual(2f, z.Zoom, 1e-5f);
            Assert.AreEqual(10f, z.CentreX, 1e-4f);
            Assert.AreEqual(0.4f, (12f - z.CentreX) / z.ViewHalfWidth, 1e-4f);      // was (12 - 8) / 10 = 0.4 before
        }

        [Test]
        public void The_view_never_leaves_the_plate()
        {
            var z = Make();
            z.ZoomAbout(2.5f, 0f, -8f);                      // would put the centre at 3.2: the view (half width 4) would stick out on the left
            Assert.AreEqual(4f, z.CentreX, 1e-4f);
            z.PanBy(-100f, 0f);
            Assert.AreEqual(4f, z.CentreX, 1e-4f);
            z.PanBy(100f, 0f);
            Assert.AreEqual(12f, z.CentreX, 1e-4f);
        }

        [Test]
        public void Zoom_is_limited_to_1_through_2_5_and_returning_to_1_recentres()
        {
            var z = Make();
            z.ZoomAbout(10f, 12f, -8f);
            Assert.AreEqual(ZoomPan.MaxZoom, z.Zoom, 1e-5f);
            z.ZoomAbout(0.2f, 12f, -8f);
            Assert.AreEqual(ZoomPan.MinZoom, z.Zoom, 1e-5f);
            Assert.AreEqual(8f, z.CentreX, 1e-4f);
            Assert.AreEqual(-8f, z.CentreZ, 1e-4f);
        }

        [Test]
        public void Reset_returns_to_the_base_view()
        {
            var z = Make();
            z.ZoomAbout(2f, 12f, -8f);
            z.Reset();
            Assert.AreEqual(1f, z.Zoom, 1e-5f);
            Assert.AreEqual(8f, z.CentreX, 1e-5f);
        }

        [Test]
        public void Zoom_is_offered_only_for_small_cells()
        {
            Assert.IsTrue(ZoomPan.Wanted(17f));              // the Dog
            Assert.IsFalse(ZoomPan.Wanted(49f));             // the Showcase
        }
    }
}
