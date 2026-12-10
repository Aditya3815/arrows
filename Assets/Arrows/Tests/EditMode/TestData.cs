using System.IO;
using UnityEngine;

namespace Arrows.Core.Tests
{
    /// <summary>Reads the shipped data files for tests. Core itself never touches the file system.</summary>
    internal static class TestData
    {
        public static string Levels => Read("Arrows/Data/levels.json");
        public static string LevelsShape => Read("Arrows/Data/levels-shape.json");
        public static string LevelsShowcase => Read("Arrows/Data/levels-showcase.json");
        public static string Playlist => Read("Arrows/Data/playlist.json");
        public static string Fixtures => Read("Arrows/Tests/Fixtures/fixtures.json");
        public static string MotionFixtures => Read("Arrows/Tests/Fixtures/motion-fixtures.json");

        static string Read(string relativeToAssets) =>
            File.ReadAllText(Path.Combine(Application.dataPath, relativeToAssets));
    }
}
