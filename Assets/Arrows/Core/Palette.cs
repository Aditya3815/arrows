namespace Arrows.Core
{
    public readonly struct NamedColor
    {
        public readonly string Name;
        /// <summary>Lowercase "#rrggbb".</summary>
        public readonly string Hex;
        public NamedColor(string name, string hex) { Name = name; Hex = hex; }
    }

    /// <summary>
    /// Matte-hardware palette as hex strings (Core has no UnityEngine, so no Color). Views convert to their own colour type.
    /// Contrast against the board is enforced by PaletteTests (>= 3:1 for every cable colour).
    /// The cable-colour shape ramp is NOT here yet; it comes with a separate fix.
    /// </summary>
    public static class Palette
    {
        public const string Board = "#222830";

        public const string Teal = "#5b9690";
        public const string Ochre = "#c9a44c";
        public const string Cream = "#d8d2c4";
        public const string SlateBlue = "#7189ae";
        public const string Terracotta = "#c76a52";
        public const string Metal = "#a1a7af";

        public static readonly NamedColor[] Cables =
        {
            new NamedColor("teal", Teal),
            new NamedColor("ochre", Ochre),
            new NamedColor("cream", Cream),
            new NamedColor("slate-blue", SlateBlue),
            new NamedColor("terracotta", Terracotta),
            new NamedColor("metal", Metal),
        };
    }
}
