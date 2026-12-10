using System;
using Arrows.Core;
using UnityEngine;

namespace Arrows.Game
{
    /// <summary>
    /// What the game needs from a board renderer. Views never change game state: they draw what <see cref="GameSession"/> decided.
    /// All times are the session clock in ms (the same clock the <see cref="SlidePlan"/>s use). The 3D view is provisional (perf gate
    /// not measured yet), so everything the controller does goes through this interface and <see cref="DebugBoardView"/> can replace it.
    /// </summary>
    public interface IBoardView : IDisposable
    {
        string Name { get; }

        /// <summary>Shows a level. <paramref name="colorIndex"/> is a palette index per cable; <paramref name="alive"/> says which are still on the board.</summary>
        void SetLevel(Level level, bool[] alive, int[] colorIndex, MotionTuning tuning);
        void SetReducedMotion(bool on);

        /// <summary>The cable slides out along <paramref name="plan"/> (clearance already applied).</summary>
        void StartSlide(int arrowId, SlidePlan plan);
        /// <summary>The cable bumps into <paramref name="blockers"/> after <paramref name="gap"/> free cells: approach, compress, recoil; blockers shudder.</summary>
        void StartBump(int arrowId, int gap, int[] blockers, double tapMs);

        /// <summary>Undo: the cable is back on the board at its starting place (the logic already restored it; no slide is running).</summary>
        void Restore(int arrowId);

        /// <summary>Highlights one cable (lift + brighter), or none with -1.</summary>
        void SetHint(int arrowId);
        /// <summary>Win visuals: the whole board slides out, 0..1.</summary>
        void SetSlideOut(float progress);
        /// <summary>Fail visuals: cables go dark (instant, no fade).</summary>
        void SetFailed(bool failed);

        void Tick(double nowMs);

        /// <summary>Hit data for picking: screen pixels to board cell units (cell centre = integer coordinates).</summary>
        bool TryScreenToBoard(Vector2 screen, out Vector2 board);

        /// <summary>How many cables are being rebuilt each frame right now.</summary>
        int MovingCount { get; }
    }
}
