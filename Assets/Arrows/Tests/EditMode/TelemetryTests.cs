using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Arrows.Core.Tests
{
    public class TelemetryTests
    {
        static long _now;
        static InMemoryTelemetry Make() { _now = 1000; return new InMemoryTelemetry(() => _now); }

        [Test]
        public void Each_of_the_six_events_records_its_name_and_fields()
        {
            var t = Make();
            t.LevelStart("L1", 3);
            _now = 1500; t.Mistake("L1", 4, 2, 2);
            _now = 1600; t.HintUsed("L1", 7);
            _now = 1700; t.FailReason("L1", "hearts");
            _now = 1800; t.Revive("L1", 1);
            _now = 9000; t.LevelEnd("L1", "failed", 12, 3, 8000);

            var names = new List<string>();
            foreach (var e in t.Events) names.Add(e.Name);
            CollectionAssert.AreEqual(new[] { "level_start", "mistake", "hint_used", "fail_reason", "revive", "level_end" }, names);

            Assert.AreEqual(1000, t.Events[0].TimestampMs);
            Assert.AreEqual(1500, t.Events[1].TimestampMs, "timestamp comes from the injected clock at call time");
            Assert.AreEqual("level=L1,hearts=3", Flat(t.Events[0]));
            Assert.AreEqual("level=L1,arrow=4,gap=2,hearts_left=2", Flat(t.Events[1]));
            Assert.AreEqual("level=L1,arrow=7", Flat(t.Events[2]));
            Assert.AreEqual("level=L1,reason=hearts", Flat(t.Events[3]));
            Assert.AreEqual("level=L1,hearts=1", Flat(t.Events[4]));
            Assert.AreEqual("level=L1,outcome=failed,moves=12,mistakes=3,duration_ms=8000", Flat(t.Events[5]));
        }

        [Test]
        public void Json_line_has_name_timestamp_then_fields_in_order_with_no_whitespace()
        {
            var e = new TelemetryEvent("mistake", 1500, new[] { F("level", "L1"), F("arrow", 4), F("gap", 2), F("hearts_left", 2) });
            Assert.AreEqual("{\"event\":\"mistake\",\"ts\":1500,\"level\":\"L1\",\"arrow\":4,\"gap\":2,\"hearts_left\":2}", JsonLinesFormatter.Format(e));
        }

        [Test]
        public void One_event_is_one_line_even_when_a_value_contains_newlines_and_quotes()
        {
            var e = new TelemetryEvent("fail_reason", 1, new[] { F("level", "a\nb\r\n\"c\"\\"), F("note", "é€") });
            var line = JsonLinesFormatter.Format(e);
            Assert.False(line.Contains("\n") || line.Contains("\r"), line);
            var back = JObject.Parse(line);
            Assert.AreEqual("a\nb\r\n\"c\"\\", (string)back["level"]);
            Assert.AreEqual("é€", (string)back["note"]);
        }

        [Test]
        public void Json_lines_telemetry_writes_one_line_per_event_through_the_injected_writer()
        {
            _now = 42;
            var lines = new List<string>();
            ITelemetry t = new JsonLinesTelemetry(() => _now, lines.Add);
            t.LevelStart("L2", 3);
            _now = 43; t.Revive("L2", 1);
            Assert.AreEqual(2, lines.Count);
            Assert.AreEqual("{\"event\":\"level_start\",\"ts\":42,\"level\":\"L2\",\"hearts\":3}", lines[0]);
            Assert.AreEqual("{\"event\":\"revive\",\"ts\":43,\"level\":\"L2\",\"hearts\":1}", lines[1]);
        }

        [Test]
        public void Numbers_are_culture_independent()
        {
            var old = System.Threading.Thread.CurrentThread.CurrentCulture;
            try
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
                var line = JsonLinesFormatter.Format(new TelemetryEvent("x", 5, new[] { F("v", 1.5) }));
                Assert.AreEqual("{\"event\":\"x\",\"ts\":5,\"v\":1.5}", line);
            }
            finally { System.Threading.Thread.CurrentThread.CurrentCulture = old; }
        }

        [Test]
        public void Telemetry_is_driven_by_engine_events_without_changing_them()
        {
            // The engine knows nothing about telemetry; a caller maps TapResult events to ITelemetry calls.
            var level = new Level("t", 3, 1, 3,
                new[] { new Arrow(0, new[] { new Cell(0, 0) }, Dir.R), new Arrow(1, new[] { new Cell(2, 0) }, Dir.L) }, new Mirror[0]);
            var t = Make();
            var s = Engine.CreateState(level);
            t.LevelStart(level.Name, s.Hearts);
            var r = Engine.Tap(s, 0);
            foreach (var ev in r.Events) if (ev.Kind == EventKind.Blocked) t.Mistake(level.Name, ev.Id, ev.Gap, r.State.Hearts);
            Assert.AreEqual(1, t.Events.Count - 1, "one mistake recorded");
            Assert.AreEqual("mistake", t.Events[1].Name);
            Assert.AreEqual(2, r.State.Hearts);
        }

        static KeyValuePair<string, object> F(string k, object v) => new KeyValuePair<string, object>(k, v);
        static string Flat(TelemetryEvent e)
        {
            var parts = new List<string>();
            foreach (var f in e.Fields) parts.Add(f.Key + "=" + f.Value);
            return string.Join(",", parts);
        }
    }
}
