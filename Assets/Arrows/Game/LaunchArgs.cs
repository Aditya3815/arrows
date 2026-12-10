using System;
using UnityEngine;

namespace Arrows.Game
{
    /// <summary>
    /// Dev launch options. Android: intent extras (<c>adb shell am start -n pkg/activity -e autoplay shots</c>). Editor / desktop: environment
    /// variables <c>ARROWS_AUTOPLAY</c>, <c>ARROWS_LEVEL</c>. Returns null when not given.
    /// </summary>
    public static class LaunchArgs
    {
        public static string Get(string key)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var intent = activity.Call<AndroidJavaObject>("getIntent"))
                    return intent != null ? intent.Call<string>("getStringExtra", key) : null;
            }
            catch (Exception e) { Debug.LogWarning("Arrows: launch args unavailable: " + e.Message); return null; }
#else
            return Environment.GetEnvironmentVariable("ARROWS_" + key.ToUpperInvariant());
#endif
        }
    }
}
