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

        [Test]
        public void Adjacent_shape_ramp_steps_have_at_least_1_3_to_1_contrast()
        {
            var field = typeof(Palette).GetField("ShapeRamp");
            Assert.NotNull(field, "Palette.ShapeRamp is missing");
            var raw = field.GetValue(null);
            var hexes = new System.Collections.Generic.List<string>();
            if (raw is string[] strings) hexes.AddRange(strings);
            else if (raw is NamedColor[] named) foreach (var n in named) hexes.Add(n.Hex);
            else Assert.Fail("Palette.ShapeRamp must be string[] or NamedColor[]");
            Assert.GreaterOrEqual(hexes.Count, 2, "a ramp needs at least two steps");
            for (int i = 1; i < hexes.Count; i++)
            {
                double ratio = Wcag.Ratio(hexes[i - 1], hexes[i]);
                Assert.GreaterOrEqual(ratio, 1.3, "steps " + (i - 1) + "->" + i + " (" + hexes[i - 1] + ", " + hexes[i] + ") are only " + ratio.ToString("F2") + ":1");
            }
        }

        [Test]
        public void Every_shape_ramp_step_has_at_least_3_to_1_contrast_against_the_board()
        {
            Assert.GreaterOrEqual(Palette.ShapeRamp.Length, 3);
            Assert.LessOrEqual(Palette.ShapeRamp.Length, 4);
            foreach (var hex in Palette.ShapeRamp)
            {
                double ratio = Wcag.Ratio(hex, Palette.Board);
                Assert.GreaterOrEqual(ratio, 3.0, hex + " on board is only " + ratio.ToString("F2") + ":1");
            }
        }

        [Test]
        public void The_shape_ramp_is_one_hue()
        {
            foreach (var hex in Palette.ShapeRamp)
            {
                var (r, g, b) = Wcag.Parse(hex);
                double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
                double h = max == r ? 60 * (((g - b) / (max - min)) % 6) : max == g ? 60 * ((b - r) / (max - min) + 2) : 60 * ((r - g) / (max - min) + 4);
                if (h < 0) h += 360;
                Assert.That(h, Is.InRange(36.0, 48.0), hex + " hue " + h.ToString("F0"));
            }
        }

        [Test]
        public void Colour_indices_resolve_to_cables_then_the_ramp()
        {
            Assert.AreEqual(Palette.Teal, Palette.Colour(0));
            Assert.AreEqual(Palette.ShapeRamp[0], Palette.Colour(Palette.RampBase));
            Assert.AreEqual(Palette.ShapeRamp[3], Palette.Colour(Palette.RampBase + 3));
        }

        [Test]
        public void The_heart_ramp_has_three_steps_that_are_1_3_to_1_apart_and_3_to_1_on_the_board()
        {
            Assert.AreEqual(3, Palette.HeartRamp.Length);
            for (int i = 0; i < Palette.HeartRamp.Length; i++)
            {
                double onBoard = Wcag.Ratio(Palette.HeartRamp[i], Palette.Board);
                Assert.GreaterOrEqual(onBoard, 3.0, Palette.HeartRamp[i] + " on board is only " + onBoard.ToString("F2") + ":1");
                if (i > 0)
                {
                    double step = Wcag.Ratio(Palette.HeartRamp[i - 1], Palette.HeartRamp[i]);
                    Assert.GreaterOrEqual(step, 1.3, "heart steps " + (i - 1) + "->" + i + " are only " + step.ToString("F2") + ":1");
                }
            }
        }

        [Test]
        public void Colour_indices_10_to_12_resolve_to_the_heart_ramp()
        {
            Assert.AreEqual(Palette.HeartRamp[0], Palette.Colour(Palette.HeartBase));
            Assert.AreEqual(Palette.HeartRamp[2], Palette.Colour(Palette.HeartBase + 2));
        }
    }
}
