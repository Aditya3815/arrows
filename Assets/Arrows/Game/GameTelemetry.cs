using System;
using System.IO;
using Arrows.Core;
using UnityEngine;

namespace Arrows.Game
{
    /// <summary>The file writer for <see cref="ITelemetry"/>: one JSON line per event appended to persistentDataPath/telemetry.jsonl.</summary>
    public static class GameTelemetry
    {
        public static string FilePath => Path.Combine(Application.persistentDataPath, "telemetry.jsonl");

        public static ITelemetry Create()
        {
            string path = FilePath;
            return new JsonLinesTelemetry(() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), line =>
            {
                try { File.AppendAllText(path, line + "\n"); }
                catch (Exception e) { Debug.LogWarning("Arrows: telemetry write failed: " + e.Message); }
                if (Debug.isDebugBuild) Debug.Log("ARROWS_TELEMETRY " + line);
            });
        }
    }
}
