using System;

namespace Arrows.Game
{
    /// <summary>The rewarded ad a player watches to revive a failed level. The real SDK comes later behind this interface.</summary>
    public interface IRewardedAd
    {
        /// <summary>Shows the ad and reports whether the player earned the reward (watched it to the end). May call back at once.</summary>
        void Show(Action<bool> done);
    }

    /// <summary>PLACEHOLDER: no ad is shown, the reward is granted immediately. Replace with the ad SDK before release.</summary>
    public sealed class PlaceholderRewardedAd : IRewardedAd
    {
        public void Show(Action<bool> done) { done?.Invoke(true); }
    }
}
