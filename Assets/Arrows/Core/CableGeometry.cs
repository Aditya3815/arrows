using System;

namespace Arrows.Core
{
    /// <summary>
    /// Drawn sizes of the cables and the plate, in cells, derived from the reference mockups (measured, see Docs/reference-metrics.json).
    /// At 780 px screen width the plate is a 700 px square and the grid fills 646 px of it, so one cell is 646 / max(W, H) px. A cable is
    /// min(0.52 cell, 24 px) thick, so dense shape levels get thick cables and big levels a thinner one. The head (collar + arrowhead) is 1.4
    /// cable widths long and 1.2 wide.
    /// </summary>
    public static class CableGeometry
    {
        public const float ReferenceWidthPx = 780f, PlatePx = 700f, GridPx = 646f, MaxCablePx = 24f, CableOfCell = 0.52f;
        public const float HeadLengthOverDiameter = 1.4f, HeadWidthOverDiameter = 1.2f;

        /// <summary>Pixels (at 780 px screen width) of one cell.</summary>
        public static float CellPx(Level l) => GridPx / Math.Max(l.W, l.H);
        /// <summary>The square plate's side in cells.</summary>
        public static float PlateCells(Level l) => PlatePx / CellPx(l);
        public static float DiameterPx(Level l) => Math.Min(CableOfCell * CellPx(l), MaxCablePx);
        /// <summary>Tube radius in cells.</summary>
        public static float Radius(Level l) => 0.5f * DiameterPx(l) / CellPx(l);
        /// <summary>How far the head (collar + arrowhead) reaches beyond the last body segment's centre, in cells.</summary>
        public static float HeadLength(Level l) => HeadLengthOverDiameter * 2f * Radius(l);
        /// <summary>Half the head's width (collar radius) in cells.</summary>
        public static float HeadHalfWidth(Level l) => 0.5f * HeadWidthOverDiameter * 2f * Radius(l);
    }
}
