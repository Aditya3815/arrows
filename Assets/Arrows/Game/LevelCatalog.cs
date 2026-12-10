using System;
using System.Collections.Generic;
using Arrows.Core;
using UnityEngine;

namespace Arrows.Game
{
    /// <summary>One playable level with everything the HUD and view need.</summary>
    public sealed class LevelEntry
    {
        public string Key;
        public int Number;                 // 1-based position in the play-list
        public Level Level;
        public int[] Colours;              // per cable: index, see Palette.Colour
        public string Title, Subtitle;     // Subtitle is the part before "N CABLES LEFT" ("" for plain levels, "DOG" for shape levels)
        public string NextLabel = "NEXT";
        public bool Shape;
    }

    /// <summary>The play-list (order from Resources/Levels/playlist.json: pack levels with Showcase, Heart and Dog at fixed positions) and a key resolver for tools. Data comes from Resources/Levels.</summary>
    public static class LevelCatalog
    {
        static Level[] _pack, _shapes, _showcase;
        static List<LevelEntry> _playlist;

        static void Load()
        {
            if (_pack != null) return;
            _pack = LevelLoader.LoadPack(Resources.Load<TextAsset>("Levels/levels").text);
            _shapes = LevelLoader.LoadPack(Resources.Load<TextAsset>("Levels/levels-shape").text);
            var sc = Resources.Load<TextAsset>("Levels/levels-showcase");
            _showcase = sc != null ? LevelLoader.LoadPack(sc.text) : new Level[0];
        }

        public static IReadOnlyList<LevelEntry> Playlist()
        {
            if (_playlist != null) return _playlist;
            Load();
            var list = new List<LevelEntry>();
            foreach (var key in PlaylistOrder.Parse(Resources.Load<TextAsset>("Levels/playlist").text)) list.Add(Build(key));
            for (int i = 0; i < list.Count; i++) { list[i].Number = i + 1; list[i].Title = "LEVEL " + (i + 1); }
            _playlist = list;
            return list;
        }

        /// <summary>Keys: showcase, dog, heart, packN (1-based), pack4 is the closest pack level to 11 cables when N is "close11".</summary>
        public static LevelEntry Resolve(string key)
        {
            foreach (var e in Playlist()) if (e.Key == key) return e;
            Load();
            if (key == "pack4") return Make(_pack[LevelPick.ClosestToCableCount(_pack, 11)], false, key);
            throw new ArgumentException("unknown level key " + key);
        }

        /// <summary>Key -> entry: "packN" (1-based), "showcase", "dog", "heart".</summary>
        static LevelEntry Build(string key)
        {
            if (key == "showcase" && _showcase.Length > 0) return Make(_showcase[0], false, key);
            if (key.StartsWith("pack", StringComparison.Ordinal) && int.TryParse(key.Substring(4), out int n) && n >= 1 && n <= _pack.Length) return Make(_pack[n - 1], false, key);
            if (key == "dog" || key == "heart")
            {
                var l = Array.Find(_shapes, s => s.Name.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0);
                if (l != null) return Make(l, true, key);
            }
            throw new ArgumentException("playlist: unknown level key " + key);
        }

        static LevelEntry Make(Level level, bool shape, string key)
        {
            int[] palette = shape ? ShapeColours(level) : new[] { 0, 1, 2, 3, 4 };
            var assigned = CableColors.Assign(level, palette.Length);
            var colours = new int[assigned.Length];
            for (int i = 0; i < colours.Length; i++) colours[i] = palette[assigned[i]];
            return new LevelEntry
            {
                Key = key, Level = level, Colours = colours, Shape = shape,
                Title = "LEVEL",
                Subtitle = shape ? level.Name.ToUpperInvariant() : "",
            };
        }

        static int[] ShapeColours(Level level) =>
            level.Name.IndexOf("Heart", StringComparison.OrdinalIgnoreCase) >= 0
                ? new[] { Palette.HeartBase, Palette.HeartBase + 1, Palette.HeartBase + 2 }
                : new[] { Palette.RampBase, Palette.RampBase + 1, Palette.RampBase + 2, Palette.RampBase + 3 };
    }
}
