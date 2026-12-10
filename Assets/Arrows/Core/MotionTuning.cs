using System;

namespace Arrows.Core
{
    /// <summary>
    /// Every number that shapes cable motion, in one plain data object. No logic: the motion code reads it, a dev-build
    /// panel writes it (M2 wraps one of these in a ScriptableObject). Units are in the field names.
    ///
    /// ALL DEFAULTS ARE STARTING GUESSES, not measured or approved values. Expect to change every one of them while
    /// watching the cables move on a phone.
    /// </summary>
    [Serializable]
    public sealed class MotionTuning
    {
        // --- slide (free tap) ---
        /// <summary>Guess: how far the cable lifts off the board before it moves.</summary>
        public float LiftCells = 0.12f;
        /// <summary>Guess: how long that lift takes.</summary>
        public float LiftMs = 80f;
        /// <summary>Guess: head acceleration while sliding out.</summary>
        public float AccelCellsPerSec2 = 80f;
        /// <summary>Guess: top head speed of a free slide.</summary>
        public float MaxSpeedCellsPerSec = 20f;
        /// <summary>Guess: head speed is capped at this when the tap turns out to be blocked, so the bump stays gentle.</summary>
        public float BlockedSpeedCapCellsPerSec = 8f;
        /// <summary>Guess: total slide time used where a fixed duration is needed instead of the speed model.</summary>
        public float SlideDurationMs = 180f;

        // --- blocked tap: contact, recoil wave, shudder ---
        /// <summary>Guess: how far the head squashes on contact. Raised from 0.05 (invisible on the emulator captures, ~2 px on the Dog) to 0.12.</summary>
        public float ContactCompressCells = 0.12f;
        /// <summary>Guess: how long that squash takes.</summary>
        public float ContactCompressMs = 50f;
        /// <summary>Guess: natural frequency of the recoil spring running down the body.</summary>
        public float RecoilOmegaRadPerSec = 38f;
        /// <summary>Guess: damping ratio of that spring (below 1 = it overshoots and rings).</summary>
        public float RecoilZeta = 0.35f;
        /// <summary>Guess: how much later each cell further from the contact starts to recoil.</summary>
        public float RecoilDelayMsPerCell = 12f;
        /// <summary>Guess: fraction of the recoil amplitude lost per cell away from the contact (amplitude x (1 - 0.35) per cell).</summary>
        public float RecoilDecayPerCell = 0.35f;
        /// <summary>Guess: sideways shudder of the cable that was hit.</summary>
        public float BlockerShudderCells = 0.08f;
        /// <summary>Guess: how long that shudder lasts.</summary>
        public float BlockerShudderMs = 90f;

        // --- feedback timing ---
        /// <summary>Guess: how long the hint highlight stays.</summary>
        public float HintMs = 800f;
        /// <summary>Guess: pause between the last cable leaving and the win screen.</summary>
        public float WinPauseMs = 400f;
    }
}
