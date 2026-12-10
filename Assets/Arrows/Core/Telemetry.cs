using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;

namespace Arrows.Core
{
    /// <summary>One analytics event: a name, a timestamp (ms, supplied by the caller's clock) and ordered fields.</summary>
    public sealed class TelemetryEvent
    {
        public string Name { get; }
        public long TimestampMs { get; }
        public IReadOnlyList<KeyValuePair<string, object>> Fields { get; }

        public TelemetryEvent(string name, long timestampMs, IReadOnlyList<KeyValuePair<string, object>> fields)
        {
            Name = name; TimestampMs = timestampMs; Fields = fields;
        }
    }

    /// <summary>The events the game reports. Pure data out; where it goes (memory, a file in the Game assembly) is the implementation's business.</summary>
    public interface ITelemetry
    {
        void LevelStart(string level, int hearts);
        /// <summary>outcome: "won", "failed" or "quit".</summary>
        void LevelEnd(string level, string outcome, int moves, int mistakes, long durationMs);
        void Mistake(string level, int arrowId, int gap, int heartsLeft);
        void HintUsed(string level, int arrowId);
        void UndoUsed(string level, int arrowId, int undoDepthLeft);
        void FailReason(string level, string reason);
        void Revive(string level, int heartsAfter);
    }

    /// <summary>Builds the event objects with an injected clock; subclasses decide what to do with them.</summary>
    public abstract class TelemetryBase : ITelemetry
    {
        readonly Func<long> _clockMs;
        protected TelemetryBase(Func<long> clockMs) { _clockMs = clockMs ?? throw new ArgumentNullException(nameof(clockMs)); }

        protected abstract void Emit(TelemetryEvent e);

        void Send(string name, params (string, object)[] fields)
        {
            var list = new List<KeyValuePair<string, object>>(fields.Length);
            foreach (var (k, v) in fields) list.Add(new KeyValuePair<string, object>(k, v));
            Emit(new TelemetryEvent(name, _clockMs(), list));
        }

        public void LevelStart(string level, int hearts) => Send("level_start", ("level", level), ("hearts", hearts));
        public void LevelEnd(string level, string outcome, int moves, int mistakes, long durationMs) =>
            Send("level_end", ("level", level), ("outcome", outcome), ("moves", moves), ("mistakes", mistakes), ("duration_ms", durationMs));
        public void Mistake(string level, int arrowId, int gap, int heartsLeft) =>
            Send("mistake", ("level", level), ("arrow", arrowId), ("gap", gap), ("hearts_left", heartsLeft));
        public void HintUsed(string level, int arrowId) => Send("hint_used", ("level", level), ("arrow", arrowId));
        public void UndoUsed(string level, int arrowId, int undoDepthLeft) => Send("undo_used", ("level", level), ("arrow", arrowId), ("depth_left", undoDepthLeft));
        public void FailReason(string level, string reason) => Send("fail_reason", ("level", level), ("reason", reason));
        public void Revive(string level, int heartsAfter) => Send("revive", ("level", level), ("hearts", heartsAfter));
    }

    /// <summary>Keeps events in a list. For tests.</summary>
    public sealed class InMemoryTelemetry : TelemetryBase
    {
        readonly List<TelemetryEvent> _events = new List<TelemetryEvent>();
        public IReadOnlyList<TelemetryEvent> Events => _events;
        public InMemoryTelemetry(Func<long> clockMs) : base(clockMs) { }
        protected override void Emit(TelemetryEvent e) => _events.Add(e);
    }

    /// <summary>Formats each event as one JSON line and hands it to a writer (the Game assembly will pass a file appender).</summary>
    public sealed class JsonLinesTelemetry : TelemetryBase
    {
        readonly Action<string> _writeLine;
        public JsonLinesTelemetry(Func<long> clockMs, Action<string> writeLine) : base(clockMs)
        {
            _writeLine = writeLine ?? throw new ArgumentNullException(nameof(writeLine));
        }
        protected override void Emit(TelemetryEvent e) => _writeLine(JsonLinesFormatter.Format(e));
    }

    public static class JsonLinesFormatter
    {
        /// <summary>{"event":name,"ts":ms,...fields in order}, compact, no trailing newline. Newlines inside values are escaped, so it is always one line.</summary>
        public static string Format(TelemetryEvent e)
        {
            var sw = new StringWriter(CultureInfo.InvariantCulture);
            using (var w = new JsonTextWriter(sw) { Formatting = Formatting.None, Culture = CultureInfo.InvariantCulture })
            {
                w.WriteStartObject();
                w.WritePropertyName("event"); w.WriteValue(e.Name);
                w.WritePropertyName("ts"); w.WriteValue(e.TimestampMs);
                foreach (var f in e.Fields) { w.WritePropertyName(f.Key); w.WriteValue(f.Value); }
                w.WriteEndObject();
            }
            return sw.ToString();
        }
    }
}
