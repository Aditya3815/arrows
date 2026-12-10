using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Arrows.Core.Tests
{
    /// <summary>The player cannot read Assets/Arrows/Data, so the game loads copies from Resources. They must never drift from the originals.</summary>
    public class ResourceCopiesTests
    {
        [TestCase("levels.json")]
        [TestCase("levels-shape.json")]
        [TestCase("levels-showcase.json")]
        [TestCase("playlist.json")]
        public void The_Resources_copy_is_byte_identical_to_the_data_file(string name)
        {
            var original = File.ReadAllBytes(Path.Combine(Application.dataPath, "Arrows/Data", name));
            var copy = File.ReadAllBytes(Path.Combine(Application.dataPath, "Arrows/Game/Resources/Levels", name));
            CollectionAssert.AreEqual(original, copy, name + " in Resources differs from Assets/Arrows/Data");
        }

        [Test]
        public void The_dog_and_the_11_cable_level_the_game_starts_with_exist()
        {
            var shapes = LevelLoader.LoadPack(TestData.LevelsShape);
            Assert.IsTrue(System.Array.Exists(shapes, l => l.Name.Contains("Dog")));
            var pack = LevelLoader.LoadPack(TestData.Levels);
            Assert.AreEqual(11, pack[LevelPick.ClosestToCableCount(pack, 11)].Arrows.Length);
        }
    }
}
