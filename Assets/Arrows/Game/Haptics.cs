using System;
using UnityEngine;

namespace Arrows.Game
{
    public enum HapticKind { Tick, Click, Heavy }

    /// <summary>
    /// Android vibration through AndroidJavaObject. API 29+: predefined effects (tick, click, heavy click); older: a short one-shot.
    /// Does nothing off Android, when the player turned haptics off, or if the device has no vibrator. Never throws.
    /// </summary>
    public static class Haptics
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        const int EffectClick = 0, EffectTick = 2, EffectHeavyClick = 5;
        static AndroidJavaObject _vibrator;
        static AndroidJavaClass _effect;
        static int _sdk = -1;
        static bool _failed;
#endif
        public static void Perform(HapticKind kind)
        {
            if (!GameSettings.Haptics) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_failed) return;
            try
            {
                if (_vibrator == null)
                {
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                        _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                    using (var version = new AndroidJavaClass("android.os.Build$VERSION")) _sdk = version.GetStatic<int>("SDK_INT");
                    _effect = new AndroidJavaClass("android.os.VibrationEffect");
                }
                if (_vibrator == null || !_vibrator.Call<bool>("hasVibrator")) return;
                AndroidJavaObject fx;
                if (_sdk >= 29)
                {
                    int id = kind == HapticKind.Tick ? EffectTick : kind == HapticKind.Heavy ? EffectHeavyClick : EffectClick;
                    fx = _effect.CallStatic<AndroidJavaObject>("createPredefined", id);
                }
                else
                {
                    long ms = kind == HapticKind.Heavy ? 25 : kind == HapticKind.Click ? 15 : 8;
                    fx = _effect.CallStatic<AndroidJavaObject>("createOneShot", ms, -1);   // -1 = default amplitude
                }
                _vibrator.Call("vibrate", fx);
                fx.Dispose();
            }
            catch (Exception e) { _failed = true; Debug.LogWarning("Arrows: haptics disabled: " + e.Message); }
#endif
        }
    }
}
