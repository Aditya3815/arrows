using Arrows.Core;
using UnityEngine;

namespace Arrows.Game
{
    /// <summary>Keeps the player's <see cref="PlayerProgress"/> in PlayerPrefs ("arrows.progress", the string from <see cref="PlayerProgress.Serialize"/>).</summary>
    public static class ProgressStore
    {
        const string Key = "arrows.progress";

        public static PlayerProgress Load(int levelCount) => PlayerProgress.Parse(PlayerPrefs.GetString(Key, ""), levelCount);

        public static void Save(PlayerProgress progress)
        {
            PlayerPrefs.SetString(Key, progress.Serialize());
            PlayerPrefs.Save();
        }
    }
}
