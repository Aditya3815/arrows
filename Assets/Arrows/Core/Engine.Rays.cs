using System;
using System.Collections.Generic;

namespace Arrows.Core
{
    public enum RayStatus { Exits, Loop }

    /// <summary>The ray an arrow's head shoots: cells entered after the head (mirror cells included), how it ends.</summary>
    public sealed class Geometry
    {
        public Cell[] Ray { get; }
        public Dir ExitDir { get; }
        public RayStatus Status { get; }
        public bool SelfHit { get; }

        public Geometry(Cell[] ray, Dir exitDir, RayStatus status, bool selfHit)
        {
            Ray = ray; ExitDir = exitDir; Status = status; SelfHit = selfHit;
        }
    }

    public static partial class Engine
    {
        // y grows downwards: U is y-1, D is y+1.
        internal static int Dx(Dir d) => d == Dir.L ? -1 : d == Dir.R ? 1 : 0;
        internal static int Dy(Dir d) => d == Dir.U ? -1 : d == Dir.D ? 1 : 0;

        /// <summary>'/' : R to U, U to R, L to D, D to L.   '\' : R to D, D to R, L to U, U to L.</summary>
        public static Dir Reflect(Dir d, char t)
        {
            switch (t)
            {
                case '/':
                    switch (d)
                    {
                        case Dir.R: return Dir.U;
                        case Dir.U: return Dir.R;
                        case Dir.L: return Dir.D;
                        default: return Dir.L;
                    }
                case '\\':
                    switch (d)
                    {
                        case Dir.R: return Dir.D;
                        case Dir.D: return Dir.R;
                        case Dir.L: return Dir.U;
                        default: return Dir.L; // U to L
                    }
                default:
                    throw new ArgumentException("Mirror type must be '/' or '\\', got '" + t + "'.", nameof(t));
            }
        }

        /// <summary>
        /// Cells entered after (x, y) going <paramref name="dir"/>. Mirrors turn the ray. Stops at the board edge (Exits)
        /// or when the same (cell, direction) is entered twice (Loop). Mirrors engine.js rayFrom.
        /// </summary>
        static Geometry RayFrom(Level level, int x, int y, Dir dir, Cell[] ownCells)
        {
            var cells = new List<Cell>();
            var seen = new bool[level.W * level.H * 4]; // (cell, direction) visited
            int cx = x, cy = y;
            Dir d = dir;
            RayStatus status;
            for (;;)
            {
                cx += Dx(d); cy += Dy(d);
                if (cx < 0 || cy < 0 || cx >= level.W || cy >= level.H) { status = RayStatus.Exits; break; }
                int key = (cy * level.W + cx) * 4 + (int)d;
                if (seen[key]) { status = RayStatus.Loop; break; }
                seen[key] = true;
                cells.Add(new Cell(cx, cy));
                char m = level.MirrorAt(cx, cy);
                if (m != '\0') d = Reflect(d, m);
            }

            bool selfHit = false;
            foreach (var rc in cells)
            {
                foreach (var oc in ownCells) if (rc == oc) { selfHit = true; break; }
                if (selfHit) break;
            }
            return new Geometry(cells.ToArray(), d, status, selfHit);
        }

        /// <summary>Ray of an arrow from its head (last cell). Self hit: the ray passes over one of the arrow's own cells.</summary>
        public static Geometry GeometryOf(Level level, Arrow arrow)
        {
            var head = arrow.Cells[arrow.Cells.Length - 1];
            return RayFrom(level, head.X, head.Y, arrow.Dir, arrow.Cells);
        }
    }
}
