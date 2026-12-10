using System;

namespace Arrows.Core
{
    /// <summary>
    /// Drawn sizes of the cables and the plate, in cells, derived from the reference mockups (measured, see Docs/reference-metrics.json).
    /// At 780 px screen width the plate is a 700 px square and the grid fills 646 px of it, so one cell is 646 / max(W, H) px. A cable is
    /// min(0.52 cell, 24 px) thick, so dense shape levels get thick cables and big levels a thinner one. The head (collar + arrowhead) is NOT
    /// proportional to the cable: measured on the three mockups it is 34 x 28 px (Showcase, 7 x 7), 21.5 x 17 px (Dog, 20 x 15) and 31 x 27 px
    /// (Heart, 13 x 11), i.e. about 4 * sqrt(cell px) long and 0.82 of that wide, never narrower than 1.2 cable widths.
    /// </summary>
    public static class CableGeometry
    {
        public const float ReferenceWidthPx = 780f, PlatePx = 700f, GridPx = 646f, MaxCablePx = 24f, CableOfCell = 0.52f;
        public const float HeadLengthK = 4.0f, HeadWidthOverLength = 0.82f, HeadWidthMinOverDiameter = 1.2f;

        /// <summary>Pixels (at 780 px screen width) of one cell.</summary>
        public static float CellPx(Level l) => GridPx / Math.Max(l.W, l.H);
        /// <summary>The square plate's side in cells.</summary>
        public static float PlateCells(Level l) => PlatePx / CellPx(l);
        public static float DiameterPx(Level l) => Math.Min(CableOfCell * CellPx(l), MaxCablePx);
        /// <summary>Tube radius in cells.</summary>
        public static float Radius(Level l) => 0.5f * DiameterPx(l) / CellPx(l);
        /// <summary>Head (collar + arrowhead) length in px at 780 px screen width.</summary>
        public static float HeadLengthPx(Level l) => HeadLengthK * (float)Math.Sqrt(CellPx(l));
        /// <summary>How far the head (collar + arrowhead) reaches beyond the last body segment's centre, in cells.</summary>
        public static float HeadLength(Level l) => HeadLengthPx(l) / CellPx(l);
        /// <summary>Half the head's width (collar radius) in cells.</summary>
        public static float HeadHalfWidth(Level l) => 0.5f * Math.Max(HeadWidthOverLength * HeadLengthPx(l), HeadWidthMinOverDiameter * DiameterPx(l)) / CellPx(l);
    }
}
