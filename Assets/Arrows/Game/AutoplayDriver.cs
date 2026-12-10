using Arrows.Core;
using UnityEngine;

namespace Arrows.Game
{
    /// <summary>
    /// Dev flag "autoplay" (intent extra on Android, ARROWS_AUTOPLAY in the editor). Taps free cables in planner order with one deliberate blocked tap
    /// early (to see the recoil), through the same controller entry points as a finger, then runs the win flow and moves to the next level.
    /// "shots" mode freezes the clock at the interesting moments and logs <c>ARROWS_SHOT name</c> so adb can take a screenshot.
    /// </summary>
    public sealed class AutoplayDriver
    {
        readonly GameController _c;
        readonly bool _shots;
        int _state; double _until; bool _mistakeDone; int _levelsDone; TapOutcome _last;
        const double TapEveryMs = 650;

        public AutoplayDriver(GameController c, bool shots) { _c = c; _shots = shots; }

        void Shot(string name) { Debug.Log("ARROWS_SHOT " + name + " level=" + _c.LevelIndex + " " + _c.Session.Level.Name); if (_shots) _c.Freeze(4.0); }

        public void Update(double now)
        {
            if (_c.Frozen) return;
            var s = _c.Session;
            switch (_state)
            {
                case 0:                                                           // new level: sit idle so the idle shot can be taken
                    _until = now + (_shots ? 4500 : 1200); _state = 1; _mistakeDone = false;
                    if (_shots) Debug.Log("ARROWS_SHOT idle level=" + _c.LevelIndex + " " + s.Level.Name);
                    break;
                case 1:
                    if (now < _until) break;
                    _last = _c.TapArrow(LongestFree(s));
                    _until = now + 140; _state = 2;
                    break;
                case 2:                                                           // shortly after the first slide started: freeze mid-slide
                    if (now < _until) break;
                    Shot("mid-slide"); _until = now + (_last.Plan != null ? _last.Plan.FinishMs - now : 0) + 200; _state = 3;
                    break;
                case 3:
                    if (now < _until) break;
                    int blocked = AutoplayPlanner.Next(s.State, true);
                    if (!_mistakeDone && blocked >= 0 && !Engine.IsFree(s.State, blocked))
                    {
                        _last = _c.TapArrow(blocked); _mistakeDone = true;
                        _until = _last.ContactAtMs + 35; _state = 4;
                    }
                    else _state = 6;
                    break;
                case 4:                                                           // just after contact: the recoil ripple is visible
                    if (now < _until) break;
                    Shot("blocked"); _until = _last.BumpEndMs + 400; _state = 5;
                    break;
                case 5:
                    if (now < _until) break;
                    _until = now; _state = 6;
                    break;
                case 6:                                                           // play on
                    if (s.Phase == SessionPhase.Playing)
                    {
                        if (now < _until) break;
                        int next = AutoplayPlanner.Next(s.State, false);
                        if (next >= 0) { _c.TapArrow(next); _until = now + TapEveryMs; }
                    }
                    else if (s.Phase == SessionPhase.Cleared || s.Phase == SessionPhase.Failed) { _until = now + (_shots ? 600 : 800); _state = 7; }
                    break;
                case 7:
                    if (now < _until) break;
                    Shot(s.Phase == SessionPhase.Cleared ? "win" : "failed"); _until = now + 4600; _state = 8;
                    break;
                case 8:
                    if (now < _until) break;
                    _levelsDone++;
                    if (_levelsDone >= _c.LevelCount) { Debug.Log("ARROWS_AUTOPLAY_DONE levels=" + _levelsDone); _state = 99; }
                    else { _c.LoadLevel((_c.LevelIndex + 1) % _c.LevelCount); _state = 0; }
                    break;
            }
        }

        static int LongestFree(GameSession s)
        {
            int best = -1, bestLen = -1;
            for (int i = 0; i < s.Level.Arrows.Length; i++)
                if (s.State.Alive[i] && Engine.IsFree(s.State, i) && s.Level.Arrows[i].Cells.Length > bestLen) { best = i; bestLen = s.Level.Arrows[i].Cells.Length; }
            return best >= 0 ? best : AutoplayPlanner.Next(s.State, false);
        }
    }
}
