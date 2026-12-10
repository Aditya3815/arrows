using System;

namespace Arrows.Core.Shapes
{
    /// <summary>Turns a <see cref="ShapeLevel"/> from <see cref="ShapeGenerator"/> into the game's <see cref="Level"/> (no mirrors).</summary>
    public static class ShapeLevelExport
    {
        /// <summary>
        /// Arrow id = index in <c>level.Cables</c>. NOTE: the generator lists cables in PLACEMENT order. A cable placed later can only have earlier
        /// cables in its way, so a valid solve order is the REVERSE of that list (see <see cref="SolveOrder"/>).
        /// </summary>
        public static Level ToLevel(ShapeLevel s, string name, int hearts = 3)
        {
            var arrows = new Arrow[s.Cables.Count];
            for (int k = 0; k < arrows.Length; k++)
            {
                var c = s.Cables[k];
                var cells = new Cell[c.Cells.Count];
                for (int q = 0; q < cells.Length; q++) cells[q] = new Cell(c.Cells[q] % s.Width, c.Cells[q] / s.Width);
                arrows[k] = new Arrow(k, cells, DirOf(c.Dx, c.Dy));
            }
            return new Level(name, s.Width, s.Height, hearts, arrows, new Mirror[0]);
        }

        /// <summary>Arrow ids in an order in which every tap is free (last placed cable first).</summary>
        public static int[] SolveOrder(ShapeLevel s)
        {
            var order = new int[s.Cables.Count];
            for (int k = 0; k < order.Length; k++) order[k] = order.Length - 1 - k;
            return order;
        }

        static Dir DirOf(int dx, int dy)
        {
            if (dx == 1 && dy == 0) return Dir.R;
            if (dx == -1 && dy == 0) return Dir.L;
            if (dx == 0 && dy == 1) return Dir.D;
            if (dx == 0 && dy == -1) return Dir.U;
            throw new ArgumentException("not a unit direction: " + dx + "," + dy);
        }
    }
}
