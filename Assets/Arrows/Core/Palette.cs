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
    /// Shape levels (Dog, Heart) use <see cref="ShapeRamp"/>, one ochre hue in four tones (adjacent steps >= 1.3:1, each >= 3:1 against the board).
    /// A colour index is 0..5 into <see cref="Cables"/>, then 6..9 into <see cref="ShapeRamp"/>; <see cref="Colour"/> resolves either.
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

        /// <summary>Tonal ochre ramp, light to dark. Measured: adjacent 1.37 / 1.36 / 1.38 : 1, darkest 3.58 : 1 on the board.</summary>
        public static readonly string[] ShapeRamp = { "#ebc875", "#caab65", "#ac9256", "#907a48" };

        /// <summary>First colour index that refers to the ramp.</summary>
        public const int RampBase = 6;

        public static string Colour(int index) => index < RampBase ? Cables[index % Cables.Length].Hex : ShapeRamp[(index - RampBase) % ShapeRamp.Length];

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
