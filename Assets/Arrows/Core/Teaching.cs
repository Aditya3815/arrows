using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Arrows.Core
{
    /// <summary>
    /// Wordless teaching: on the first levels a new player has not cleared yet, and on the first level with mirrors, the game shows the normal
    /// hint ring on a free cable whenever the player has been idle for a while (no hint is used up). Nothing else changes: the look stays as is.
    /// </summary>
    public static class Teaching
    {
        /// <summary>Play-list positions (0-based) that teach until the player has cleared them: the first two levels.</summary>
        public const int FirstLevels = 2;

        public static bool Applies(int playlistIndex, bool levelHasMirrors, PlayerProgress progress, bool mirrorTipDone)
        {
            if (playlistIndex < FirstLevels && !progress.IsCleared(playlistIndex)) return true;
            return levelHasMirrors && !mirrorTipDone;
        }
    }

    /// <summary>When to show the next idle hint of a teaching level: <see cref="FirstDelayMs"/> after the level starts, then <see cref="IdleMs"/> after the last player action or hint.</summary>
    public sealed class TeachingCoach
    {
        public const double FirstDelayMs = 1500, IdleMs = 4000;
        readonly bool _active;
        double _nextAt;

        public TeachingCoach(bool active, double startMs) { _active = active; _nextAt = startMs + FirstDelayMs; }

        public bool Active => _active;

        /// <summary>The player did something (tapped, used a hint): wait IdleMs again.</summary>
        public void Activity(double nowMs) { _nextAt = nowMs + IdleMs; }

        /// <summary>True once when a hint is due (and schedules the next one).</summary>
        public bool Due(double nowMs)
        {
            if (!_active || nowMs < _nextAt) return false;
            _nextAt = nowMs + IdleMs;
            return true;
        }
    }

    /// <summary>The order the levels are played in: a list of level keys ("pack1".."packN", "showcase", "heart", "dog"), stored as data so it can change without code.</summary>
    public static class PlaylistOrder
    {
        /// <summary>Reads {"version":1,"order":["pack1",...]}. Throws FormatException for anything else, an empty list or a repeated key.</summary>
        public static string[] Parse(string json)
        {
            JObject root;
            try { root = JObject.Parse(json); }
            catch (Newtonsoft.Json.JsonException e) { throw new FormatException("playlist: invalid JSON. " + e.Message, e); }
            if (!(root["order"] is JArray arr) || arr.Count == 0) throw new FormatException("playlist: \"order\" must be a non-empty array");
            var keys = new string[arr.Count];
            var seen = new HashSet<string>();
            for (int i = 0; i < keys.Length; i++)
            {
                var key = (string)arr[i];
                if (string.IsNullOrEmpty(key)) throw new FormatException("playlist: entry " + i + " is not a key");
                if (!seen.Add(key)) throw new FormatException("playlist: key " + key + " appears twice");
                keys[i] = key;
            }
            return keys;
        }
    }
}
