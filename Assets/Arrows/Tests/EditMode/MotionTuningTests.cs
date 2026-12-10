using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace Arrows.Core.Tests
{
    public class MotionTuningTests
    {
        [Test]
        public void Defaults_are_the_agreed_starting_values()
        {
            var t = new MotionTuning();
            Assert.AreEqual(0.12f, t.LiftCells);
            Assert.AreEqual(80f, t.LiftMs);
            Assert.AreEqual(80f, t.AccelCellsPerSec2);
            Assert.AreEqual(20f, t.MaxSpeedCellsPerSec);
            Assert.AreEqual(8f, t.BlockedSpeedCapCellsPerSec);
            Assert.AreEqual(0.12f, t.ContactCompressCells);
            Assert.AreEqual(50f, t.ContactCompressMs);
            Assert.AreEqual(38f, t.RecoilOmegaRadPerSec);
            Assert.AreEqual(0.35f, t.RecoilZeta);
            Assert.AreEqual(12f, t.RecoilDelayMsPerCell);
            Assert.AreEqual(0.35f, t.RecoilDecayPerCell);
            Assert.AreEqual(0.08f, t.BlockerShudderCells);
            Assert.AreEqual(90f, t.BlockerShudderMs);
            Assert.AreEqual(800f, t.HintMs);
            Assert.AreEqual(400f, t.WinPauseMs);
            Assert.AreEqual(180f, t.SlideDurationMs);
        }

        [Test]
        public void Is_data_only_public_float_fields_and_no_methods_or_properties()
        {
            const BindingFlags own = BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly;
            var type = typeof(MotionTuning);
            Assert.IsEmpty(type.GetMethods(own).Where(m => !m.IsSpecialName).Select(m => m.Name).ToArray(), "no logic");
            Assert.IsEmpty(type.GetProperties(own).Select(p => p.Name).ToArray(), "fields, not properties");
            var fields = type.GetFields(own);
            Assert.AreEqual(16, fields.Length);
            Assert.IsTrue(fields.All(f => f.FieldType == typeof(float) && !f.IsInitOnly), "plain mutable floats so a tuning panel can write them");
        }

        [Test]
        public void Instances_are_independent_so_a_tuning_panel_can_edit_one_without_touching_the_defaults()
        {
            var a = new MotionTuning { MaxSpeedCellsPerSec = 99f };
            Assert.AreEqual(20f, new MotionTuning().MaxSpeedCellsPerSec);
            Assert.AreEqual(99f, a.MaxSpeedCellsPerSec);
        }
    }
}
