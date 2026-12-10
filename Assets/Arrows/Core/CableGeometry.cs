namespace Arrows.Core
{
    /// <summary>Sizes of the drawn cable, in cells, shared by the 3D view and the overlap tests (no UnityEngine here).</summary>
    public static class CableGeometry
    {
        /// <summary>Tube radius.</summary>
        public const float Radius = 0.155f;
        /// <summary>How far the head (collar + arrowhead) reaches beyond the last body segment's centre.</summary>
        public const float HeadLength = 0.48f;
    }
}
