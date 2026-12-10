using System;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Arrows.Core.Tests
{
    /// <summary>WCAG 2.x relative luminance and contrast ratio. Shared by later palette tests (ramp steps).</summary>
    internal static class Wcag
    {
        public static (int r, int g, int b) Parse(string hex)
        {
            if (!Regex.IsMatch(hex, "^#[0-9a-fA-F]{6}$")) throw new FormatException("Not a #rrggbb colour: " + hex);
            return (Convert.ToInt32(hex.Substring(1, 2), 16), Convert.ToInt32(hex.Substring(3, 2), 16), Convert.ToInt32(hex.Substring(5, 2), 16));
        }

        static double Linear(int channel)
        {
            double c = channel / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        public static double Luminance(string hex)
        {
            var (r, g, b) = Parse(hex);
            return 0.2126 * Linear(r) + 0.7152 * Linear(g) + 0.0722 * Linear(b);
        }

        public static double Ratio(string hexA, string hexB)
        {
            double la = Luminance(hexA), lb = Luminance(hexB);
            double hi = Math.Max(la, lb), lo = Math.Min(la, lb);
            return (hi + 0.05) / (lo + 0.05);
        }
    }

    public class PaletteTests
    {
        [Test]
        public void Wcag_helper_gives_the_known_reference_ratios()
        {
            Assert.AreEqual(21.0, Wcag.Ratio("#000000", "#ffffff"), 0.001);
            Assert.AreEqual(1.0, Wcag.Ratio("#5b9690", "#5b9690"), 1e-9);
            Assert.AreEqual(4.54, Wcag.Ratio("#767676", "#ffffff"), 0.01);   // the classic "just passes AA" grey
            Assert.AreEqual(Wcag.Ratio("#222830", "#d8d2c4"), Wcag.Ratio("#d8d2c4", "#222830"), 1e-12, "order does not matter");
        }

        [Test]
        public void Board_and_cable_colours_are_the_agreed_hex_values()
        {
            Assert.AreEqual("#222830", Palette.Board);
            CollectionAssert.AreEqual(
                new[] { "teal=#5b9690", "ochre=#c9a44c", "cream=#d8d2c4", "slate-blue=#7189ae", "terracotta=#c76a52", "metal=#a1a7af" },
                Array.ConvertAll(Palette.Cables, c => c.Name + "=" + c.Hex));
        }

        [Test]
        public void Every_colour_is_a_lowercase_rrggbb_hex_string()
        {
            Assert.IsTrue(Regex.IsMatch(Palette.Board, "^#[0-9a-f]{6}$"), Palette.Board);
            foreach (var c in Palette.Cables) Assert.IsTrue(Regex.IsMatch(c.Hex, "^#[0-9a-f]{6}$"), c.Name + " " + c.Hex);
        }

        [Test]
        public void Every_cable_colour_has_at_least_3_to_1_contrast_against_the_board()
        {
            foreach (var c in Palette.Cables)
            {
                double ratio = Wcag.Ratio(c.Hex, Palette.Board);
                Assert.GreaterOrEqual(ratio, 3.0, c.Name + " " + c.Hex + " on board " + Palette.Board + " is only " + ratio.ToString("F2") + ":1");
            }
        }
    }
}
