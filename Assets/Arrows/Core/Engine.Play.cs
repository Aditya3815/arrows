using System;
using System.Collections.Generic;

namespace Arrows.Core
{
    public static partial class Engine
    {
        /// <summary>Fresh state: everything alive, full hearts. Arrow ids must equal their index in <c>Level.Arrows</c>.</summary>
        public static State CreateState(Level level)
        {
            int n = level.Arrows.Length;
            var owner = new int[level.W * level.H];
            for (int i = 0; i < owner.Length; i++) owner[i] = -1;

            var geo = new Geometry[n];
            var alive = new bool[n];
            for (int i = 0; i < n; i++)
            {
                var a = level.Arrows[i];
                if (a.Id != i) throw new ArgumentException("Arrow ids must equal their index; arrow at index " + i + " has id " + a.Id + ".", nameof(level));
                foreach (var c in a.Cells) owner[c.Y * level.W + c.X] = a.Id;
                geo[i] = GeometryOf(level, a);
                alive[i] = true;
            }
            return new State(level, geo, owner, alive, level.Hearts, GameStatus.Playing, null, 0, 0);
        }

        /// <summary>Alive arrows other than <paramref name="id"/> that occupy a cell of its ray, ascending, no duplicates.</summary>
        public static int[] BlockersOf(State s, int id)
        {
            var found = new List<int>();
            int w = s.Level.W;
            foreach (var c in s.Geo[id].Ray)
            {
                int o = s.Owner[c.Y * w + c.X];
                if (o >= 0 && o != id && s.Alive[o] && !found.Contains(o)) found.Add(o);
            }
            found.Sort();
            return found.ToArray();
        }

        /// <summary>Alive, its ray exits the board, it does not cross itself, and no alive arrow is in the way.</summary>
        public static bool IsFree(State s, int id)
        {
            var g = s.Geo[id];
            return s.Alive[id] && g.Status == RayStatus.Exits && !g.SelfHit && BlockersOf(s, id).Length == 0;
        }

        public static int[] FreeArrows(State s)
        {
            var free = new List<int>();
            for (int i = 0; i < s.Alive.Length; i++) if (IsFree(s, i)) free.Add(i);
            return free.ToArray();
        }

        // Index in the ray of the first cell held by an alive arrow (the arrow's own cells count too, as in JS); 0 if none.
        static int FirstObstacleIndex(State s, int id)
        {
            var ray = s.Geo[id].Ray;
            int w = s.Level.W;
            for (int i = 0; i < ray.Length; i++)
            {
                int o = s.Owner[ray[i].Y * w + ray[i].X];
                if (o >= 0 && s.Alive[o]) return i;
            }
            return 0;
        }

        /// <summary>
        /// Plays one tap and returns the new state plus the events, in order. Never modifies <paramref name="s"/>.
        /// Throws <see cref="IllegalTapException"/> if the game is not Playing, the id is out of range or the arrow is gone.
        /// </summary>
        public static TapResult Tap(State s, int id)
        {
            if (s.Status != GameStatus.Playing)
                throw new IllegalTapException("Game is " + s.Status + ", tap " + id + " is not allowed.");
            if (id < 0 || id >= s.Alive.Length)
                throw new IllegalTapException("Arrow id " + id + " is out of range (0.." + (s.Alive.Length - 1) + ").");
            if (!s.Alive[id])
                throw new IllegalTapException("Arrow " + id + " is already removed.");

            var alive = (bool[])s.Alive.Clone();
            int hearts = s.Hearts, mistakes = s.Mistakes;
            var status = GameStatus.Playing;
            string failReason = null;
            var events = new List<GameEvent>(3);

            if (IsFree(s, id))
            {
                alive[id] = false;
                events.Add(GameEvent.Slide(id));
                if (Array.IndexOf(alive, true) < 0)
                {
                    status = GameStatus.Won;
                    events.Add(GameEvent.Win());
                }
            }
            else
            {
                hearts--; mistakes++;
                events.Add(GameEvent.Blocked(id, BlockersOf(s, id), FirstObstacleIndex(s, id)));
                events.Add(GameEvent.Heart(hearts));
                if (hearts <= 0)
                {
                    status = GameStatus.Failed;
                    failReason = "hearts";
                    events.Add(GameEvent.Fail("hearts"));
                }
            }

            var next = new State(s.Level, s.Geo, s.Owner, alive, hearts, status, failReason, mistakes, s.Moves + 1);
            return new TapResult(next, events.ToArray());
        }

        /// <summary>
        /// The free arrow that is the only remaining blocker of the most other arrows; ties go to the lowest id.
        /// Null when the game is not Playing or nothing is free.
        /// </summary>
        public static int? HintArrow(State s)
        {
            if (s.Status != GameStatus.Playing) return null;
            var free = FreeArrows(s);
            if (free.Length == 0) return null;

            var isFree = new bool[s.Alive.Length];
            var score = new int[s.Alive.Length];
            foreach (var f in free) isFree[f] = true;

            for (int x = 0; x < s.Alive.Length; x++)
            {
                if (!s.Alive[x] || isFree[x]) continue;
                var b = BlockersOf(s, x);
                if (b.Length == 1 && isFree[b[0]]) score[b[0]]++;
            }

            int best = free[0];
            foreach (var f in free) if (score[f] > score[best]) best = f;
            return best;
        }
    }
}
