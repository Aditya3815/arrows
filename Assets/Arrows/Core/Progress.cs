using System;
using System.Text;

namespace Arrows.Core
{
    /// <summary>Star rating of a cleared level (phase 0 design: 3 for no mistake, 2 for one, 1 for more).</summary>
    public static class Stars
    {
        public const int Max = 3;
        public static int For(int mistakes) => mistakes <= 0 ? 3 : mistakes == 1 ? 2 : 1;
    }

    /// <summary>
    /// What the player has achieved: the best star count per play-list level (0 = not cleared yet). Levels unlock in order: a level can be
    /// played once every level before it has been cleared (the first one that is not cleared yet is the open frontier); a level that is cleared stays playable. Pure data, no storage;
    /// <see cref="Serialize"/> / <see cref="Parse"/> give a short string a caller can keep anywhere.
    /// </summary>
    public sealed class PlayerProgress
    {
        const string Version = "1:";
        readonly int[] _stars;

        public PlayerProgress(int levelCount)
        {
            if (levelCount < 1) throw new ArgumentOutOfRangeException(nameof(levelCount), "at least one level");
            _stars = new int[levelCount];
        }

        public int LevelCount => _stars.Length;

        /// <summary>Best stars for a level, 0 when not cleared (or the index is outside the play-list).</summary>
        public int StarsOf(int level) => level >= 0 && level < _stars.Length ? _stars[level] : 0;

        public bool IsCleared(int level) => StarsOf(level) > 0;

        /// <summary>Index of the first level that is not cleared; <see cref="LevelCount"/> when every level is.</summary>
        public int FirstUncleared
        {
            get { for (int i = 0; i < _stars.Length; i++) if (_stars[i] == 0) return i; return _stars.Length; }
        }

        public bool IsUnlocked(int level) => level >= 0 && level < _stars.Length && (level <= FirstUncleared || _stars[level] > 0);

        public int TotalStars { get { int n = 0; foreach (int s in _stars) n += s; return n; } }

        /// <summary>Keeps the best result. Stars are clamped to 0..3; an index outside the play-list is ignored. True when the stored value went up.</summary>
        public bool Record(int level, int stars)
        {
            if (level < 0 || level >= _stars.Length) return false;
            if (stars > Stars.Max) stars = Stars.Max;
            if (stars <= _stars[level]) return false;
            _stars[level] = stars;
            return true;
        }

        /// <summary>"1:" followed by one digit (0-3) per level.</summary>
        public string Serialize()
        {
            var sb = new StringBuilder(Version, Version.Length + _stars.Length);
            foreach (int s in _stars) sb.Append((char)('0' + s));
            return sb.ToString();
        }

        /// <summary>Reads <see cref="Serialize"/> output. Anything unreadable gives an empty progress; extra digits are dropped, missing ones are 0, a character other than 0-3 counts as 0.</summary>
        public static PlayerProgress Parse(string text, int levelCount)
        {
            var p = new PlayerProgress(levelCount);
            if (string.IsNullOrEmpty(text) || !text.StartsWith(Version, StringComparison.Ordinal)) return p;
            for (int i = 0; i < levelCount && Version.Length + i < text.Length; i++)
            {
                char c = text[Version.Length + i];
                p._stars[i] = c >= '0' && c <= '3' ? c - '0' : 0;
            }
            return p;
        }
    }
}
