using System;
using UnityEngine;

namespace Arrows.Game
{
    /// <summary>The player's settings (sound, haptics, reduced motion) plus the dev view switch. Stored in PlayerPrefs.</summary>
    public static class GameSettings
    {
        public static event Action Changed;

        public static bool Sound { get => Get("sound", true); set => Set("sound", value); }
        public static bool Haptics { get => Get("haptics", true); set => Set("haptics", value); }
        public static bool ReducedMotion { get => Get("reduced_motion", false); set => Set("reduced_motion", value); }
        /// <summary>Dev: draw with the debug view instead of the 3D one.</summary>
        public static bool DebugView { get => Get("debug_view", false); set => Set("debug_view", value); }

        static bool Get(string key, bool def) => PlayerPrefs.GetInt("arrows." + key, def ? 1 : 0) != 0;

        static void Set(string key, bool v)
        {
            PlayerPrefs.SetInt("arrows." + key, v ? 1 : 0);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
