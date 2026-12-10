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

    /// <summary>The play-list (Showcase, pack 1-30, Dog, Heart) and a key resolver for tools. Data comes from Resources/Levels.</summary>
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
            foreach (var l in _showcase) list.Add(Make(l, false, "showcase"));
            for (int i = 0; i < _pack.Length; i++) list.Add(Make(_pack[i], false, "pack" + (i + 1)));
            foreach (var name in new[] { "Dog", "Heart" })
            {
                var l = Array.Find(_shapes, s => s.Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0);
                if (l != null) list.Add(Make(l, true, name.ToLowerInvariant()));
            }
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
