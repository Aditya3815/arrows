using System;

namespace Arrows.Core
{
    /// <summary>
    /// Sizes in reference px (the 780 px wide screen of the mockups), measured on the three mockups with the same silver / tube detection on the
    /// mockup and on our capture (Tools: Docs/verify-report.md, "head sizes"): cable thickness 22 px (Showcase, 7 x 7), 26 px (Heart, 13 x 11),
    /// 17.6 px (Dog, 20 x 15); visible silver head 33 x 28, 31 x 27 and 22 x 17 px (the width is NOT a fixed share of the length: 0.77 on the Dog, 0.87 on the Heart, 0.82 on the Showcase; never less than 1.05 cable widths). Neither follows one simple law of the cell size, so both are
    /// piecewise linear through the three measurements (flat on boards bigger than the Showcase, proportional on boards smaller than the Dog).
    /// The visible silver is about 1 px shorter than the nominal head length used here (dark rim), hence the nominal length knots 34, 32 and 22.7. The visible silver is also about 0.85 of the nominal collar width (rim + flattening), hence the nominal width knots 20, 31.8 and 33 (measured on the verify-round-2 captures: 17 / 24 / 25 px visible against 17 / 27 / 28 on the mockups with the old constant 0.88).
    /// </summary>
    public static class CableGeometry
    {
        public const float ReferenceWidthPx = 780f, PlatePx = 700f, GridPx = 646f;
        public const float HeadWidthMinOverDiameter = 1.05f;

        // cell px of the Dog (20 cells), the Heart (13) and the Showcase (7), and what the mockups use there
        static readonly float[] KnotCell = { GridPx / 20f, GridPx / 13f, GridPx / 7f };
        static readonly float[] KnotCable = { 17.6f, 26f, 22f };
        static readonly float[] KnotHead = { 22.7f, 32f, 34f };
        static readonly float[] KnotHeadWidth = { 20f, 31.8f, 33f };

        static float Curve(float cell, float[] v)
        {
            if (cell <= KnotCell[0]) return v[0] * cell / KnotCell[0];
            if (cell >= KnotCell[2]) return v[2];
            int i = cell < KnotCell[1] ? 0 : 1;
            float t = (cell - KnotCell[i]) / (KnotCell[i + 1] - KnotCell[i]);
            return v[i] + t * (v[i + 1] - v[i]);
        }

        /// <summary>Pixels (at 780 px screen width) of one cell.</summary>
        public static float CellPx(Level l) => GridPx / Math.Max(l.W, l.H);
        /// <summary>The square plate's side in cells.</summary>
        public static float PlateCells(Level l) => PlatePx / CellPx(l);
        /// <summary>Tube thickness in px.</summary>
        public static float DiameterPx(Level l) => Math.Min(Curve(CellPx(l), KnotCable), 0.55f * CellPx(l));
        /// <summary>Tube radius in cells.</summary>
        public static float Radius(Level l) => 0.5f * DiameterPx(l) / CellPx(l);
        /// <summary>Head (collar + arrowhead) length in px at 780 px screen width.</summary>
        public static float HeadLengthPx(Level l) => Curve(CellPx(l), KnotHead);
        /// <summary>How far the head (collar + arrowhead) reaches beyond the last body segment's centre, in cells.</summary>
        public static float HeadLength(Level l) => HeadLengthPx(l) / CellPx(l);
        /// <summary>Half the head's width (collar radius) in cells.</summary>
        public static float HeadHalfWidth(Level l) => 0.5f * Math.Max(Curve(CellPx(l), KnotHeadWidth), HeadWidthMinOverDiameter * DiameterPx(l)) / CellPx(l);
    }
}
