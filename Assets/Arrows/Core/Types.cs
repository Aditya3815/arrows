using System;

namespace Arrows.Core
{
    /// <summary>Grid directions. Screen convention: U is y-1, D is y+1 (y grows downwards), like the JS reference.</summary>
    public enum Dir { U, D, L, R }

    public readonly struct Cell : IEquatable<Cell>
    {
        public readonly int X, Y;
        public Cell(int x, int y) { X = x; Y = y; }
        public bool Equals(Cell other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is Cell c && Equals(c);
        public override int GetHashCode() => unchecked(X * 397 ^ Y);
        public static bool operator ==(Cell a, Cell b) => a.Equals(b);
        public static bool operator !=(Cell a, Cell b) => !a.Equals(b);
        public override string ToString() => "(" + X + "," + Y + ")";
    }

    /// <summary>A cable. <see cref="Cells"/> run from tail to head; the head cell is the last one.</summary>
    public sealed class Arrow
    {
        public int Id { get; }
        public Cell[] Cells { get; }
        public Dir Dir { get; }

        public Arrow(int id, Cell[] cells, Dir dir)
        {
            Id = id;
            Cells = cells ?? throw new ArgumentNullException(nameof(cells));
            if (cells.Length == 0) throw new ArgumentException("An arrow needs at least one cell.", nameof(cells));
            Dir = dir;
        }
    }

    /// <summary>A mirror on a cell. T is '/' or '\\'.</summary>
    public readonly struct Mirror
    {
        public readonly int X, Y;
        public readonly char T;
        public Mirror(int x, int y, char t)
        {
            if (t != '/' && t != '\\') throw new ArgumentException("Mirror type must be '/' or '\\', got '" + t + "'.", nameof(t));
            X = x; Y = y; T = t;
        }
    }

    public sealed class Level
    {
        public string Name { get; }
        public int W { get; }
        public int H { get; }
        public int Hearts { get; }
        public Arrow[] Arrows { get; }
        public Mirror[] Mirrors { get; }

        readonly char[] _mirrorGrid; // '\0' where there is no mirror; the first mirror listed for a cell wins (as in the JS reference)

        public Level(string name, int w, int h, int hearts, Arrow[] arrows, Mirror[] mirrors)
        {
            Name = name; W = w; H = h; Hearts = hearts;
            Arrows = arrows ?? throw new ArgumentNullException(nameof(arrows));
            Mirrors = mirrors ?? Array.Empty<Mirror>();
            _mirrorGrid = new char[w * h];
            foreach (var m in Mirrors)
            {
                if (m.X < 0 || m.Y < 0 || m.X >= w || m.Y >= h) continue;
                int i = m.Y * w + m.X;
                if (_mirrorGrid[i] == '\0') _mirrorGrid[i] = m.T;
            }
        }

        /// <summary>Mirror type at (x, y), or '\0' when the cell has none. The cell must be on the board.</summary>
        public char MirrorAt(int x, int y) => _mirrorGrid[y * W + x];
    }
}
