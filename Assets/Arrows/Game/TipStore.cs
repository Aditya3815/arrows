using UnityEngine;

namespace Arrows.Game
{
    /// <summary>Which first-time tips the player has already been through (PlayerPrefs). Only the mirror tip needs memory; the first-level tips follow the saved stars.</summary>
    public static class TipStore
    {
        const string MirrorKey = "arrows.tip_mirror";

        /// <summary>True once the player has cleared a level with mirrors.</summary>
        public static bool MirrorDone
        {
            get => PlayerPrefs.GetInt(MirrorKey, 0) == 1;
            set { PlayerPrefs.SetInt(MirrorKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }
    }
}
