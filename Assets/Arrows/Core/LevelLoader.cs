using System;
using Newtonsoft.Json.Linq;

namespace Arrows.Core
{
    /// <summary>Reads level JSON. Takes strings, so Core does no file IO. Malformed data throws <see cref="FormatException"/>.</summary>
    public static class LevelLoader
    {
        public const int DefaultHearts = 3;

        /// <summary>levels.json / levels-shape.json: an array of { level, seed, metrics, solution }; extra fields are ignored.</summary>
        public static Level[] LoadPack(string json)
        {
            var arr = Parse<JArray>(json, "level pack");
            var levels = new Level[arr.Count];
            for (int i = 0; i < levels.Length; i++)
                levels[i] = ParseLevel(Require(arr[i], "level"));
            return levels;
        }

        /// <summary>fixtures.json: reads its "levels" array.</summary>
        public static Level[] LoadFixtureLevels(string json)
        {
            var root = Parse<JObject>(json, "fixtures");
            var arr = Require(root, "levels") as JArray ?? throw new FormatException("fixtures: 'levels' is not an array.");
            var levels = new Level[arr.Count];
            for (int i = 0; i < levels.Length; i++) levels[i] = ParseLevel(arr[i]);
            return levels;
        }

        static T Parse<T>(string json, string what) where T : JToken
        {
            JToken tok;
            try { tok = JToken.Parse(json); }
            catch (Newtonsoft.Json.JsonException e) { throw new FormatException(what + ": invalid JSON. " + e.Message, e); }
            return tok as T ?? throw new FormatException(what + ": expected " + typeof(T).Name + " at the top level.");
        }

        static JToken Require(JToken parent, string name)
        {
            var t = parent[name];
            if (t == null || t.Type == JTokenType.Null) throw new FormatException("Missing field '" + name + "'.");
            return t;
        }

        static int Int(JToken parent, string name)
        {
            var t = Require(parent, name);
            if (t.Type != JTokenType.Integer) throw new FormatException("Field '" + name + "' must be an integer.");
            return (int)t;
        }

        static Level ParseLevel(JToken t)
        {
            string name = (string)Require(t, "name");
            int w = Int(t, "W"), h = Int(t, "H");
            var heartsTok = t["hearts"];
            int hearts = heartsTok == null || heartsTok.Type == JTokenType.Null ? DefaultHearts : Int(t, "hearts");

            var arrowArr = Require(t, "arrows") as JArray ?? throw new FormatException("'arrows' is not an array.");
            var arrows = new Arrow[arrowArr.Count];
            for (int i = 0; i < arrows.Length; i++) arrows[i] = ParseArrow(arrowArr[i]);

            Mirror[] mirrors = Array.Empty<Mirror>();
            if (t["mirrors"] is JArray mirrorArr)
            {
                mirrors = new Mirror[mirrorArr.Count];
                for (int i = 0; i < mirrors.Length; i++) mirrors[i] = ParseMirror(mirrorArr[i]);
            }
            return new Level(name, w, h, hearts, arrows, mirrors);
        }

        static Arrow ParseArrow(JToken t)
        {
            var cellArr = Require(t, "cells") as JArray ?? throw new FormatException("'cells' is not an array.");
            var cells = new Cell[cellArr.Count];
            for (int i = 0; i < cells.Length; i++)
            {
                if (!(cellArr[i] is JArray xy) || xy.Count != 2) throw new FormatException("A cell must be [x, y].");
                cells[i] = new Cell((int)xy[0], (int)xy[1]);
            }
            return new Arrow(Int(t, "id"), cells, ParseDir((string)Require(t, "dir")));
        }

        static Mirror ParseMirror(JToken t)
        {
            string s = (string)Require(t, "t");
            if (s.Length != 1 || (s[0] != '/' && s[0] != '\\')) throw new FormatException("Mirror type must be '/' or '\\', got '" + s + "'.");
            return new Mirror(Int(t, "x"), Int(t, "y"), s[0]);
        }

        static Dir ParseDir(string s)
        {
            switch (s)
            {
                case "U": return Dir.U;
                case "D": return Dir.D;
                case "L": return Dir.L;
                case "R": return Dir.R;
                default: throw new FormatException("Unknown direction '" + s + "'.");
            }
        }
    }
}
