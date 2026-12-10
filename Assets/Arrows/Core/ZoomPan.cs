using System;

namespace Arrows.Core
{
    /// <summary>
    /// Pinch-zoom and pan of the board camera (pure maths, no Unity types). The camera looks straight down, so everything is in world x/z.
    /// At zoom 1 the camera sits at its base position; zooming about a point keeps that point under the fingers; panning is clamped so that
    /// the view never leaves the plate (it may show less than the plate, never more than the plate plus the base view).
    /// </summary>
    public sealed class ZoomPan
    {
        public const float MinZoom = 1f, MaxZoom = 2.5f;
        /// <summary>Zoom is offered when a cell on screen is smaller than this many dp (the Dog is about 17 dp, big levels 40+).</summary>
        public const float ZoomWhenCellBelowDp = 28f;

        public float Zoom { get; private set; } = 1f;
        public float CentreX { get; private set; }
        public float CentreZ { get; private set; }
        /// <summary>Half the visible width / height in world units at the current zoom.</summary>
        public float ViewHalfWidth => _halfW / Zoom;
        public float ViewHalfHeight => _halfH / Zoom;
        public bool Zoomed => Zoom > 1.001f;

        float _baseX, _baseZ, _halfW, _halfH, _minX, _maxX, _minZ, _maxZ;

        public static bool Wanted(float cellDp) => cellDp < ZoomWhenCellBelowDp;

        /// <summary>Sets the zoom-1 camera (centre and half extents of its view) and the plate rectangle the view must stay inside. Resets to zoom 1.</summary>
        public void SetBase(float baseX, float baseZ, float halfW, float halfH, float minX, float maxX, float minZ, float maxZ)
        {
            _baseX = baseX; _baseZ = baseZ; _halfW = halfW; _halfH = halfH; _minX = minX; _maxX = maxX; _minZ = minZ; _maxZ = maxZ;
            Reset();
        }

        public void Reset() { Zoom = 1f; CentreX = _baseX; CentreZ = _baseZ; }

        /// <summary>Changes the zoom to <paramref name="newZoom"/> (clamped) so that world point (fx, fz) stays at the same place on screen.</summary>
        public void ZoomAbout(float newZoom, float fx, float fz)
        {
            newZoom = Math.Max(MinZoom, Math.Min(MaxZoom, newZoom));
            float ratio = Zoom / newZoom;                        // new world-units-per-pixel over the old one
            CentreX = fx - (fx - CentreX) * ratio;
            CentreZ = fz - (fz - CentreZ) * ratio;
            Zoom = newZoom;
            Clamp();
        }

        /// <summary>Moves the camera centre by (dx, dz) world units.</summary>
        public void PanBy(float dx, float dz) { CentreX += dx; CentreZ += dz; Clamp(); }

        void Clamp()
        {
            CentreX = ClampAxis(CentreX, _baseX, _halfW / Zoom, _minX, _maxX);
            CentreZ = ClampAxis(CentreZ, _baseZ, _halfH / Zoom, _minZ, _maxZ);
        }

        // The centre may go anywhere that keeps the view inside [bMin, bMax]; when the view is bigger than that range the base position is the only choice.
        static float ClampAxis(float c, float baseC, float viewHalf, float bMin, float bMax)
        {
            float lo = Math.Min(baseC, bMin + viewHalf), hi = Math.Max(baseC, bMax - viewHalf);
            return Math.Max(lo, Math.Min(hi, c));
        }
    }
}
